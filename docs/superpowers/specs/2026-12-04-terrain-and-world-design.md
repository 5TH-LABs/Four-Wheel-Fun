# Terrain, world components and dressing: design (2026-12-04)

## Context
`Main` is playable but flat: a box for ground and a cone for the tower hill, built by
`Features/Island/Editor/IslandBlockoutBuilder.cs` into `Island.prefab`. Tharindu wants Perlin-noise
terrain with highs and lows, then "the rest": plan Tasks 3 and 4 (`docs/superpowers/plans/2026-11-28-tharindu-day1-2.md`),
then island dressing. Chosen: **Unity Terrain**, **stacked PRs**. Today is Dec 4; feature freeze is Dec 7.

GDD §14 says **Won't: procedural island**. So noise is an editor tool that bakes terrain once; layout stays
hand-authored. PR 1 records this in GDD §8 (and saves this design under `docs/superpowers/specs/`).

Approaches considered: Unity Terrain (picked: hand-sculpting, painting, trees); noise mesh (cheaper,
low-poly look, no brushes); hill meshes on the flat box (too limited).

## PR stack
Each branch starts from the one below; each PR targets its parent branch.

| # | Branch (`feat/tharindu-…`) | Content |
|---|---|---|
| 1 | `terrain` | Perlin terrain |
| 2 | `world-components` | Core: interaction event, Interactable, TriggerZone, conditions |
| 3 | `interactor` | Player: E / gamepad A |
| 4 | `checkpoints` | Checkpoint, damage, respawn, on the fires |
| 5 | `dressing` | Zone dressing |

Rebase-merge only. After a parent merges: `git rebase --onto origin/main <old parent tip> <child>`,
`git push --force-with-lease`, `gh pr edit --base main`. No AI attribution. Merging is left to the user.

## PR 1: terrain
New in `Features/Island/Editor/`:
- `IslandTerrainSettings.cs` (ScriptableObject + asset): seed, noise scale, octaves, amplitude, sea level,
  coast falloff, flat pads (centre, radius, blend, height), path corridors.
- `IslandHeight.cs`: pure `Height(x, z, settings)`. fBm with `Mathf.PerlinNoise`, then pads, paths, hill, coast.
- `IslandTerrainBuilder.cs`: writes `TerrainData` (about 300 × 300 m, 257 heightmap), auto-paints 4 layers
  from `Assets/TerrainSampleAssets/TerrainLayers` by height and slope (`Black_Sand`, `Grass_Dry`, `Rock`,
  `Soil_Rocks`), URP Terrain Lit, draw instanced, pixel error about 8.

Starting numbers (tuned by eye):
- Relief about -2.5 to +9 m; sea lowered from -0.5 to about -3 so inland hollows stay dry.
- Flat at 0: beach (0,-105), ruins (-105,0), cove (105,0), jungle (0,105), the zone fires, and gentle paths hub → zones.
- Tower hill becomes part of the heightmap (8 m top, radius 20, base 46), replacing the cone and `TowerHill.asset`.
- Coast drops into the sea past the boundary; boundary walls extended downward.

Integration:
- Menu "Tools/FWF/Island/Apply Terrain": edits the **existing** `Island.prefab` (removes Ground and hill, adds
  Terrain, re-seats props by the height difference), so hand edits survive; then `RebakeNavMesh()`.
- It does nothing if terrain already exists. A separately named "Regenerate Terrain (overwrites sculpting)" menu rewrites heights.
- `IslandBlockoutBuilder.CreateIsland()` uses the same builder, so a fresh generate matches.

Tests: EditMode `IslandTerrainTests` (same seed → same heights, pads flat, relief range, path slope ≤ 20°,
map edge below sea); add `FWF.Island.Editor` to the EditMode asmdef. Existing `MainSceneTests` must pass
(walk times, tower visibility, no way off the map, climb the hill, spawn height), tuning the settings not the tests.

## PR 2: world components (`Core`)
- `GameEvents.InteractionChanged(prompt, holdProgress)` + Raise method, raised only on change.
- `Core/Interaction/Interactable.cs` (implements existing `IInteractable`, UnityEvent `Interacted`).
- `Core/World/TriggerZone.cs` (`Entered`, `Exited`; player tag only), `AllConditions.cs`, `ConditionGate.cs`
  (`Opened`, once), `ToggleCondition.cs` (extend existing `Condition`).
- Tests in `Tests/PlayMode/WorldComponentTests.cs` and `CoreContractTests.cs`. Announce Core change in chat.

## PR 3: interactor (`Features/Player`)
- `PlayerInteractor.cs`: one raycast per frame, 2.5 m, E / gamepad A via Input System, tap or hold, injectable
  input for tests; looks up `IInteractable` only when the hit collider changes. Works with Bavindu's
  `TowerCipher` and `RescueTransmitter` (PR #5), which implement the interface directly.
- Hold cancels on focus loss, disabled/destroyed target, looking away. Added to `Player.prefab` by builder/editor.
- Tests: `Tap_Interacts`, `Hold_FiresOnlyAfterHoldSeconds`, `HoldReleasedEarly_DoesNotFire`,
  `TargetDisabledDuringHold_CancelsWithoutError`, `BeyondReach_NoPrompt`. Demo object in `Player_TestScene`.

## PR 4: checkpoints
- `Core/World/Checkpoint.cs`: `SafeRadius` 12, `IsLit`, static `IsSafe(Vector3)`.
- `Features/Player/Scripts/PlayerHealth.cs : IDamageable`: 2 hits, 5 s at a lit fire heals, down → respawn at
  last fire in under 5 s, raises `PlayerHit` / `PlayerDowned`, ignores hits while down. Tunables in `PlayerTuning`.
- Add `Checkpoint` to the campfire prefab. Alert, battery and "what gave you away" stay with their owners.
- Tests `RespawnTests.cs`: the six named in Task 4.

## PR 5: dressing (`Features/Island`)
- Seeded editor placement of dead palms/trees, rocks, tall dead grass and wreck/ruin pieces from existing packs
  into the zones, replacing grey primitives where a good prefab exists; keeps paths, pads and tower sightlines clear.
- Cover/tall grass keeps colliders suitable for hiding; official `OC_*` assets stay.
- No lighting, fog or sound (Thumidu's area). Rebake NavMesh; check ≤ 500k triangles and ≤ 150 SetPass;
  Windows and WebGL builds, note FPS and size against GDD §13.2.

## Verification (every PR)
- Unity MCP while the editor is open: apply, inspect `Main`, check console, walk it in Play mode.
- Then close the editor (user allowed this), run `./scripts/unity-test.sh`; 0 errors, 0 new warnings.
- Before commit: `git status` for stray files; `.meta` files committed with assets.
- `gh pr create` with the repo template, stating what is untested (gamepad, slow-laptop WebGL FPS).
- PR 1 also gets a WebGL build check, since terrain is new for the budget.
- If time runs short, PR 5 is the one to trim; PRs 1–4 unblock the team.
