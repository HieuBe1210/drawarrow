// Rare fallback for boards at a direction-only local optimum. Rigid motions
// preserve each arrow's length, identity and metadata, and never resize a board.
function optimizePositions(level, before, g) {
  const w=level.width,h=level.height,diagonal=!!level.followDiagonalPaths;
  const geo=g.geometry(level), paths=geo.paths;
  const lengths=level.arrows.map(a=>g.length(a,w));
  const bounds=p=>[Math.min(...p.map(v=>v[0])),Math.min(...p.map(v=>v[1])),
    Math.max(...p.map(v=>v[0])),Math.max(...p.map(v=>v[1]))];
  const all=bounds(paths.flat());
  const transforms=[(x,y)=>[x,y],(x,y)=>[-y,x],(x,y)=>[-x,-y],(x,y)=>[y,-x],
    (x,y)=>[-x,y],(x,y)=>[x,-y],(x,y)=>[y,x],(x,y)=>[-y,-x]];
  const inside=(p,b)=>p[0]>=b[0]&&p[1]>=b[1]&&p[0]<=b[2]&&p[1]<=b[3];
  function intersects(a,b,c,d) {
    const cross=(p,q,r)=>(q[0]-p[0])*(r[1]-p[1])-(q[1]-p[1])*(r[0]-p[0]);
    const x=cross(a,b,c),y=cross(a,b,d),z=cross(c,d,a),v=cross(c,d,b);
    if(x===0&&inside(c,bounds([a,b])))return true;
    if(y===0&&inside(d,bounds([a,b])))return true;
    if(z===0&&inside(a,bounds([c,d])))return true;
    if(v===0&&inside(b,bounds([c,d])))return true;
    return (x>0)!==(y>0)&&(z>0)!==(v>0);
  }
  function acceptable(m) {
    return m.solved&&m.ready<=before.ready&&m.blockedLength>=before.blockedLength-1e-6&&
      m.edges>=before.edges&&m.depth>=before.depth&&
      m.edges>before.edges;
  }
  // Local translations first; a second pass searches all positions and rigid
  // rotations/reflections. Stop as soon as the strict difficulty goal is met.
  for(let phase=0;phase<2;phase++) for(let i=0;i<paths.length;i++) {
    const rest=paths.flatMap((p,j)=>j===i?[]:p), restBounds=bounds(rest);
    const occupied=new Set(rest.map(([x,y])=>y*w+x));
    const original=level.arrows[i],seen=new Set();
    const raw=original.points.map(n=>[n%w,Math.floor(n/w)]);
    for(const transform of phase===0?transforms.slice(0,1):transforms) for(const reverse of [false,true]) {
      const p=raw.map(([x,y])=>transform(x-raw[0][0],y-raw[0][1]));
      if(reverse)p.reverse();
      const bb=bounds(p);
      const offsets=[];
      if(phase===0) {
        for(let radius=1;radius<=4;radius++)for(let dy=-radius;dy<=radius;dy++)for(let dx=-radius;dx<=radius;dx++)
          if(Math.max(Math.abs(dx),Math.abs(dy))===radius)offsets.push([raw[0][0]+dx,raw[0][1]+dy]);
      } else {
        for(let y=all[1]-bb[1];y<=all[3]-bb[3];y++)for(let x=all[0]-bb[0];x<=all[2]-bb[2];x++)offsets.push([x,y]);
      }
      for(const [x,y] of offsets) {
        const moved=p.map(([a,b])=>[a+x,b+y]);
        if(moved.some(v=>!inside(v,all)||v[0]<0||v[1]<0||v[0]>=w||v[1]>=h))continue;
        const mb=[bb[0]+x,bb[1]+y,bb[2]+x,bb[3]+y];
        if(Math.min(mb[0],restBounds[0])!==all[0]||Math.min(mb[1],restBounds[1])!==all[1]||
          Math.max(mb[2],restBounds[2])!==all[2]||Math.max(mb[3],restBounds[3])!==all[3])continue;
        const points=moved.map(([a,b])=>b*w+a),key=points.join(',');
        if(seen.has(key))continue;seen.add(key);
        const arrow={...original,points};
        // Classic overlay patches use ArrowData.WithPath, which derives the
        // new direction from the first segment. Match that exact loader rule.
        g.setPath(arrow,points,w);
        const expanded=g.points(arrow,w,diagonal),d=g.direction(arrow,w,diagonal);
        if(expanded.some(([a,b])=>occupied.has(b*w+a)))continue;
        if(expanded.slice(1).some((v,k)=>g.hit(expanded[0],d,v,expanded[k+2]||v)))continue;
        if(diagonal) {
          let collision=false;
          for(let j=0;j<paths.length&&!collision;j++)if(j!==i)
            for(let a=1;a<expanded.length&&!collision;a++)for(let b=1;b<paths[j].length;b++)
              if(intersects(expanded[a-1],expanded[a],paths[j][b-1],paths[j][b])){collision=true;break;}
          if(collision)continue;
        }
        if(Math.abs(g.length(arrow,w)-lengths[i])>1e-6)throw Error('Rigid motion changed arrow length');
        const candidate={...level,arrows:level.arrows.map((a,j)=>i===j?arrow:a)};
        const m=g.analyze(g.geometry(candidate).deps,lengths);
        if(acceptable(m)){candidate.solution=m.solution;return candidate;}
      }
    }
  }
  return null;
}
module.exports={optimizePositions};
