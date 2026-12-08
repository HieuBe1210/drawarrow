const fs = require('fs');
const path = require('path');
function catalog() {
  const root = 'Assets/Resources/Circuit';
  return fs.readdirSync(path.join(root, 'LevelSet0')).filter(f => f.endsWith('.json')).sort()
    .flatMap(f => JSON.parse(fs.readFileSync(path.join(root, 'LevelSet0', f))).levels);
}
function applyLayout(level, layout) {
  const result = structuredClone(level);
  if (!layout) return result;
  for (const i of layout.reversed) setPath(result.arrows[i], [...result.arrows[i].points].reverse(), level.width);
  for (const patch of layout.patches) setPath(result.arrows[patch.arrow], patch.points, level.width);
  const removed = new Set(layout.removed || []);
  result.arrows = result.arrows.filter((_, i) => !removed.has(i));
  result.solution = layout.solution;
  return result;
}
function setPath(arrow, points, width) {
  arrow.points = points;
  arrow.dx = points[0] % width - points[1] % width;
  arrow.dy = Math.floor(points[0] / width) - Math.floor(points[1] / width);
}
function points(arrow, width, diagonal) {
  const p = arrow.points.map(n => [n % width, Math.floor(n / width)]);
  if (diagonal) return p;
  p.reverse();
  const result = [p[0]];
  for (let i = 1; i < p.length; i++) {
    let [x, y] = result.at(-1);
    while (x !== p[i][0]) { x += Math.sign(p[i][0] - x); result.push([x, y]); }
    while (y !== p[i][1]) { y += Math.sign(p[i][1] - y); result.push([x, y]); }
  }
  return result.reverse();
}
function direction(arrow, width, diagonal) {
  if (arrow.dx || arrow.dy) {
    const dx=arrow.dx||0, dy=arrow.dy||0;
    return diagonal ? [dx,dy] : Math.abs(dx)>=Math.abs(dy) ? [Math.sign(dx),0] : [0,Math.sign(dy)];
  }
  const p = points(arrow, width, diagonal);
  const dx = p[0][0] - p[1][0], dy = p[0][1] - p[1][1];
  return diagonal ? [dx, dy] : Math.abs(dx) >= Math.abs(dy) ? [Math.sign(dx), 0] : [0, Math.sign(dy)];
}
function hit(head, d, a, b) {
  const ox = a[0] - head[0], oy = a[1] - head[1];
  const sx = b[0] - a[0], sy = b[1] - a[1];
  const cross = d[0] * sy - d[1] * sx;
  if (cross !== 0) {
    const t = (ox * sy - oy * sx) / cross, u = (ox * d[1] - oy * d[0]) / cross;
    return t > 0 && u >= 0 && u <= 1;
  }
  if (ox * d[1] - oy * d[0] !== 0) return false;
  return Math.max(ox * d[0] + oy * d[1], (b[0] - head[0]) * d[0] + (b[1] - head[1]) * d[1]) > 0;
}
function geometry(level) {
  const w = level.width, h = level.height, diag = !!level.followDiagonalPaths;
  const paths = level.arrows.map(a => points(a, w, diag));
  const occ = new Int32Array(w * h).fill(-1);
  const owners = Array.from({length:w*h},()=>new Set());
  paths.forEach((p, i) => p.forEach(([x,y]) => { occ[y*w+x] = i; owners[y*w+x].add(i); }));
  function dependencies(i, arrow = level.arrows[i], allOwners = true) {
    const head = [arrow.points[0] % w, Math.floor(arrow.points[0]/w)];
    const d = direction(arrow, w, diag), result = new Set();
    if (diag) {
      paths.forEach((p, j) => {
        if (j === i) return;
        for (let k = 1; k < p.length; k++) if (hit(head, d, p[k-1], p[k])) { result.add(j); break; }
      });
    } else {
      for (let x=head[0]+d[0],y=head[1]+d[1];x>=0&&x<w&&y>=0&&y<h;x+=d[0],y+=d[1]) {
        if(allOwners) {
          // Rebuild reveals underlying owners after a removal on legacy boards
          // with shared cells. Include them for a solution safe at every step.
          for(const owner of owners[y*w+x])if(owner!==i)result.add(owner);
        } else if(occ[y*w+x]>=0&&occ[y*w+x]!==i)result.add(occ[y*w+x]);
      }
    }
    return [...result];
  }
  return {paths, occ, dependencies, deps: level.arrows.map((_,i)=>dependencies(i)),
    visibleDeps: level.arrows.map((a,i)=>dependencies(i,a,false))};
}
function analyze(deps, lengths) {
  const n=deps.length, state=new Uint8Array(n),depth=new Int32Array(n),solution=[];
  let solved=true;
  function visit(i) {
    if(state[i]===1){solved=false;return;}
    if(state[i]===2)return;
    state[i]=1;let d=1;
    for(const j of deps[i]){visit(j);d=Math.max(d,depth[j]+1);}
    state[i]=2;depth[i]=d;solution.push(i);
  }
  for(let i=0;i<n;i++)visit(i);
  return {solved,solution,edges:deps.reduce((s,d)=>s+d.length,0),ready:deps.filter(d=>!d.length).length,
    blockedLength:deps.reduce((s,d,i)=>s+(d.length?lengths[i]:0),0),depth:Math.max(...depth),depthSum:depth.reduce((s,d)=>s+d,0)};
}
function length(a,w) {
  let result=0;
  for(let k=1;k<a.points.length;k++)result+=Math.hypot(a.points[k]%w-a.points[k-1]%w,Math.floor(a.points[k]/w)-Math.floor(a.points[k-1]/w));
  return result;
}
module.exports={catalog,applyLayout,setPath,points,direction,geometry,analyze,length,hit};
