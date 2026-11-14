## Summary
<!-- 1–3 sentences: what changed and why. -->

## GDD alignment
- GDD section / goal this serves: <!-- e.g. "§4 Core Loop – boost pads" -->
- [ ] Matches the GDD, **or** I updated `GDD.md` in this PR (and the user approved the design change)

## Owner / feature area
- Member: <!-- name -->   Feature folder: `Assets/_Project/Features/<Feature>/`

## Conflict radar
Files, scenes and prefabs touched outside my feature folder (should be empty or tiny):
-

## How it was tested
- [ ] Headless: `./scripts/unity-test.sh` — EditMode ___ / ___ passed, PlayMode ___ / ___ passed
- [ ] Editor/MCP visual check — done / not needed (why): 
- [ ] Console: **0 errors, 0 new warnings**
- [ ] Platforms: Windows ☐  WebGL ☐ (WebGL build size delta: ___ MB)
- Not tested / known limits: 

## Screenshots / GIF
<!-- Required for anything visual. -->

## Checklist
- [ ] Rebased on latest `main` (linear history, no merge commits)
- [ ] Conventional commit messages; **no AI co-author / "generated with" lines** in commits or this description
- [ ] No `Library/`, `Temp/`, per-machine MCP configs or secrets committed
- [ ] New `.meta` files committed with their assets; nothing renamed/deleted that I don't own
- [ ] Materials/shaders are URP-compatible (no pink)
- [ ] Docs updated if workflow/setup changed
