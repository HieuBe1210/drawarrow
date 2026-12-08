// Deterministic Classic-only variants; always start from the frozen effective
// baseline, so rerunning never compounds changes or the 10% allowance.
const fs = require('fs');
const crypto = require('crypto');
const zlib = require('zlib');
const g = require('./classic_blocking_geometry.cjs');
const {optimizePairs} = require('./optimize_blocking_pairs.cjs');
const {optimizePositions} = require('./optimize_blocking_positions.cjs');
const root = 'Temp/NormalDifficulty';
fs.mkdirSync(root,{recursive:true});
const baseline = JSON.parse(fs.readFileSync('Recovery/NormalDifficulty/baseline.json'));
for(const [file,hash] of Object.entries(baseline.sourceShards)) {
  if(crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex')!==hash)
    throw new Error('Source catalog changed; review the frozen baseline before rebuilding: '+file);
}
const levels = g.catalog();
const baselineJson=zlib.gunzipSync(fs.readFileSync('Recovery/NormalDifficulty/baseline-layouts.json.gz'));
if(crypto.createHash('sha256').update(baselineJson).digest('hex')!==baseline.layoutsSha256)
  throw new Error('Frozen layout baseline checksum mismatch');
fs.writeFileSync(`${root}/baseline-layouts.json`,baselineJson);
const original = JSON.parse(baselineJson);
const layouts = new Map(original.levels.map(l => [l.index, l]));
const rows = [];
function compact(level, paths, prior, solution, index) {
  const removed = prior?.removed || [], deleted = new Set(removed);
  const reversed = [], patches = [];
  let current = 0;
  for(let i=0;i<level.arrows.length;i++) {
    if(deleted.has(i))continue;
    const p=paths[current++].points, source=level.arrows[i].points;
    if(JSON.stringify(p)===JSON.stringify(source))continue;
    if(JSON.stringify(p)===JSON.stringify([...source].reverse()))reversed.push(i);
    else patches.push({arrow:i,points:p});
  }
  return {index,reversed,patches,removed,solution};
}
function score(m) { return -m.ready*1e8 + m.blockedLength*1e4 + m.edges*100 + m.depthSum; }
for(let index=10;index<levels.length;index++) {
  const source=levels[index];
  if(source.category==='shape')continue;
  const prior=layouts.get(index), level=g.applyLayout(source,prior);
  const lengths=level.arrows.map(a=>g.length(a,level.width));
  const geo=g.geometry(level), deps=geo.deps;
  const before=g.analyze(deps,lengths);
  const options=level.arrows.map((a,i)=>{
    const b=structuredClone(a);
    const path=g.points(a,level.width,level.followDiagonalPaths).reverse().map(([x,y])=>y*level.width+x);
    g.setPath(b,path,level.width);
    const own=g.points(b,level.width,level.followDiagonalPaths),d=g.direction(b,level.width,level.followDiagonalPaths);
    if(own.slice(1).some((p,k)=>g.hit(own[0],d,p,own[k+2]||p)))return null;
    return b;
  });
  const choices=options.map((a,i)=>a?geo.dependencies(i,a):null);
  const originalDeps=deps.map(d=>[...d]);
  const flipped=new Uint8Array(deps.length);let current=before;
  for(let pass=0;pass<12;pass++) {
    let changed=false;
    for(let i=0;i<deps.length;i++) {
      if(!options[i])continue;
      const old=deps[i];deps[i]=flipped[i]?originalDeps[i]:choices[i];
      const m=g.analyze(deps,lengths);
      if(m.solved&&m.ready<=before.ready&&m.blockedLength>=before.blockedLength-1e-6&&m.edges>=before.edges&&m.depth>=before.depth&&score(m)>score(current)+1e-5){
        flipped[i]^=1;current=m;changed=true;
      }else deps[i]=old;
    }
    if(!changed)break;
  }
  if(current.edges<=before.edges)
    current=optimizePairs(deps,originalDeps,choices,flipped,lengths,before,current,g.analyze);
  let arrows=level.arrows.map((a,i)=>flipped[i]?options[i]:a);
  let repositioned=0;
  if(current.edges<=before.edges) {
    const moved=optimizePositions({...level,arrows},before,g);
    if(moved) {
      repositioned=arrows.filter((a,i)=>JSON.stringify(a.points)!==JSON.stringify(moved.arrows[i].points)).length;
      arrows=moved.arrows;
      current=g.analyze(g.geometry(moved).deps,lengths);
    }
  }
  layouts.set(index,compact(source,arrows,prior,current.solution,index));
  const metrics=m=>({ready:m.ready,blockedLength:m.blockedLength,edges:m.edges,depth:m.depth,depthSum:m.depthSum});
  const visibleBefore=g.analyze(geo.visibleDeps,lengths);
  const visibleAfter=g.analyze(g.geometry({...level,arrows}).visibleDeps,lengths);
  rows.push({level:index+1,arrows:arrows.length,flips:[...flipped].reduce((s,n)=>s+n,0),repositioned,before:metrics(visibleBefore),after:metrics(visibleAfter)});
  if(rows.length%500===0)console.log(`Optimized ${rows.length}/5170`);
}
const candidate='{"levels":[\n'+[...layouts.values()].sort((a,b)=>a.index-b.index).map(l=>JSON.stringify(l)).join(',\n')+'\n]}\n';
fs.writeFileSync(`${root}/candidate-layouts.json`,candidate);
const unchanged=rows.filter(r=>JSON.stringify(r.before)===JSON.stringify(r.after));
fs.writeFileSync(`${root}/generation.json`,JSON.stringify({
  candidateSha256:crypto.createHash('sha256').update(candidate).digest('hex'),
  levels:rows.length,unchanged:unchanged.map(r=>r.level),
  constraints:{firstLevel:11,excludedCategory:'shape',arrowCountChangePercent:0,arrowLengthChangePercent:0,gridAndFramePreserved:true},
  rows
},null,2));
console.log('Unchanged',unchanged.length,unchanged.slice(0,30).map(r=>r.level));
