# Normal Classic difficulty increase

Classic levels 11–6540, excluding `category == "shape"`: 5,170 changed levels. The first ten levels and all shape levels retain their previous layouts. Raw level shards and the Daily catalog are unchanged; only the Classic overlay is updated.

## Constraints and results

- Grid dimensions, packed fit frame and occupied content bounds are unchanged.
- Arrow count and identity are unchanged: 384,667 arrows total.
- Every arrow retains its geometric path length (maximum measured relative delta 1.16e-07, floating-point rounding).
- Initially blocked arrow count, blocked path length, blocking edges and maximum dependency depth never decrease on any target level.
- Each target level strictly increases blocking edges, blocked path length or dependency depth.
- Total blocking relations: 1,666,895 → 1,896,321.
- Sum of maximum prerequisite depths: 115,547 → 138,119.
- Every recorded solution replays successfully through the actual `ArrowBoard.Remove` logic with `fitInitialGaps: true`.
- Includes 431 levels using diagonal ray/segment collision logic. Shared legacy cells are modeled conservatively for safe solutions; reported initial metrics match the runtime's visible occupancy.

5,169 levels gain blocking relations; level 6026 deepens its prerequisite chain from 18 to 19 without reducing any blocking metric.

The generator mainly reverses arrows. Rare direction-only local optima use a rigid move/rotation/reflection of one arrow without changing its length or the board bounds. No new overlapping cells are introduced.

## Reproduce

Requires Node, Python 3, .NET 10 and a local Unity editor/compiler cache for this project.

```sh
node Tools/build_normal_difficulty.cjs
sh Tools/validate_normal_difficulty.sh
```

The generator always starts from `Recovery/NormalDifficulty/baseline-layouts.json.gz`, verifies the baseline and raw shard checksums, and writes the candidate to `Temp/NormalDifficulty/candidate-layouts.json`. It does not overwrite the live overlay. After the validator passes and its candidate SHA256 matches, copy the candidate to `Assets/Resources/Circuit/ClassicBlockingLayouts.json`.

Validation evidence: `normal-difficulty-runtime.json`; generation details: `normal-difficulty-generation.json`. Candidate SHA256: `2fe5d99ae44d77bf787803bbc23bd3e51032f4f659445b71f839a798c05a3944`.

`normal-difficulty-preview.png` is a geometry preview of levels 11, 12, 13 and 54. Left: previous layout; right: updated layout. It is not an in-game screenshot. Validation uses the actual compiled game logic under .NET, without interactive Unity play-mode testing.
