// Escape single-flip local optima without changing any arrow geometry.
// Both rows are changed before cycle detection: a useful pair may have a
// cyclic intermediate state even though its combined dependency graph is a DAG.
function optimizePairs(deps, originalDeps, choices, flipped, lengths, before, current, analyze) {
  const eligible = choices.flatMap((choice, i) => choice ? [i] : []);
  const rank = m => [m.edges > before.edges ? 1 : 0, -m.ready,
    m.blockedLength, m.edges, m.depth, m.depthSum];
  function better(a, b) {
    const x = rank(a), y = rank(b);
    for (let k = 0; k < x.length; k++) {
      if (Math.abs(x[k] - y[k]) > 1e-6) return x[k] > y[k];
    }
    return false;
  }
  function valid(m) {
    return m.solved && m.ready <= before.ready &&
      m.blockedLength >= before.blockedLength - 1e-6 &&
      m.edges >= before.edges && m.depth >= before.depth;
  }
  function toggle(i) {
    flipped[i] ^= 1;
    deps[i] = flipped[i] ? choices[i] : originalDeps[i];
  }
  // Most boards need a single pair. Extra passes can cross a neutral edge
  // plateau while increasing the blocked footprint or reducing initial exits.
  for (let pass = 0; pass < 4 && current.edges <= before.edges; pass++) {
    let best = current, pair = null;
    for (let a = 0; a < eligible.length; a++) {
      const i = eligible[a], oldI = deps[i];
      const nextI = flipped[i] ? originalDeps[i] : choices[i];
      deps[i] = nextI;
      for (let b = a + 1; b < eligible.length; b++) {
        const j = eligible[b], oldJ = deps[j];
        const nextJ = flipped[j] ? originalDeps[j] : choices[j];
        const edges = current.edges + nextI.length - oldI.length + nextJ.length - oldJ.length;
        const ready = current.ready + Number(!nextI.length) - Number(!oldI.length) +
          Number(!nextJ.length) - Number(!oldJ.length);
        const blockedLength = current.blockedLength +
          (Number(!!nextI.length) - Number(!!oldI.length)) * lengths[i] +
          (Number(!!nextJ.length) - Number(!!oldJ.length)) * lengths[j];
        if (edges < before.edges || ready > before.ready || blockedLength < before.blockedLength - 1e-6) continue;
        // These leading rank fields cannot be rescued by dependency depth.
        const preliminary = {edges, ready, blockedLength, depth: Infinity, depthSum: Infinity};
        if (!better(preliminary, best)) continue;
        deps[j] = nextJ;
        const candidate = analyze(deps, lengths);
        deps[j] = oldJ;
        if (valid(candidate) && better(candidate, best)) {
          best = candidate;
          pair = [i, j];
        }
      }
      deps[i] = oldI;
    }
    if (!pair) break;
    pair.forEach(toggle);
    current = best;
  }
  return current;
}
module.exports = {optimizePairs};
