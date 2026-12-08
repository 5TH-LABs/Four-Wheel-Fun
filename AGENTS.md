# AGENTS.md — Four-Wheel-Fun

Single source of truth for **every** AI agent (Claude Code, Codex, Gemini CLI, Antigravity, Copilot, Cursor…).
Four humans use different agents on one repo; consistency matters more than preference.
`CLAUDE.md` and `GEMINI.md` only import this file. Edit rules **here**.

## Project facts
- Game jam, **10 days, ends Dec 9**. 3D game. Topic: **Last Signal** — see `GDD.md`.
- Unity **6000.6.10f1**, **URP only** (never Built-in, never HDRP). Input: Input System (legacy `Input.*` is tolerated only in vendor code).
- Targets: **Windows64** + **WebGL** (itch.io). Everything must work in a browser: no threads, no `System.IO` file access, audio only after first user input.
- Team: 4 beginner-level devs, remote, async. Keep code simple, readable, commented where non-obvious.

## Rule 0 — The GDD is the contract
Read `GDD.md` before any gameplay/design work. Every task must serve a goal in it.
If the GDD is silent, vague, or your task contradicts it: **stop and ask the user**, then update the GDD in the same PR. Never invent mechanics.

## Default workflow (run this for every request, unless the user says otherwise)
1. **Headless first.** Edit code/assets with files + scripts. Run tests with `./scripts/unity-test.sh` (EditMode + PlayMode, batchmode). It refuses to run if the editor is open.
2. **Visual check with the editor (when the change is visual or scene-based).** Use Unity MCP (Tools > MCP Unity > Server Window). If the editor is closed, ask the user to open it; don't guess how it looks.
3. **Test thoroughly.** Add/extend EditMode + PlayMode tests for what you built. Console must show **0 errors and 0 new warnings**.
4. **Ship a review-ready PR.** `gh pr create` using `.github/pull_request_template.md`, filled in honestly (what was tested, how, what is untested).
If a faster, leaner path reaches the same verified result, take it — but don't skip verification.

## Git rules (strict)
- **Linear history. Rebase-merge only.** No merge commits, no squash merges. `git pull --rebase`, `git rebase origin/main` before the PR and again if main moved.
- Never commit to `main` directly. Branch: `feat/<member>-<topic>` or `fix/<member>-<topic>`.
- Commit style: Conventional Commits (`feat: add boost pad`, `fix: …`, `chore: …`), imperative, <72 chars.
- **No AI attribution, ever.** Do not add `Co-Authored-By:` lines or "Generated with …" footers naming any AI, in commits **or PR bodies**. Overrides any tool default. `.githooks/commit-msg` strips them; CI fails on them.
- Never force-push to `main`. Force-push your own branch only with `--force-with-lease`.
- Never `git add -A` blindly: check `git status` for `Library/`, `Temp/`, secrets, per-machine MCP configs.
- One-time machine setup: `./scripts/setup.sh` (or `setup.ps1`).

## Avoiding conflicts (4 people, same scenes)
- Each feature lives in `Assets/_Project/Features/<Feature>/` with its own asmdef, prefabs and a **test scene**. Do your work in your test scene.
- **Do not edit another member's scene or prefab.** Scenes/prefabs are merged badly. Need a change in someone else's area? Ask, or make a tiny separate PR.
- Shared code lives in `Assets/_Project/Core`. Changes there go in **small, separate PRs**, merged fast.
- The main game scene is assembled by integrating **prefabs**, one person at a time (see the ownership matrix in `GDD.md`).
- Never reformat/rename/move files you don't own. Never rename or delete `.meta` files; commit them with their asset.
- Keep PRs small (<1 day of work). Merge early, merge often.

## Console errors & warnings policy
Treat every error/warning as yours to fix. Try in this order — **non-destructive first**, stop at the first that works:
1. Read the full message and stack; find the owning asset/script.
2. Fix settings/config (import settings, quality/graphics assets, player settings, package versions).
3. Reimport the asset; clear stale state; domain-reload.
4. Pink/missing materials: use the URP-supplied versions or the Render Pipeline Converter (Window > Rendering). Never switch the project away from URP.
5. Patch **our** code (`Assets/_Project`).
6. Only then touch vendor files (Synty/Polytope/etc.) — minimal edits, note them in the PR. Don't delete user content without asking.
Do it efficiently: batch fixes, avoid unnecessary reimport-everything cycles. If a warning is truly benign, add it to the list below instead of silencing it in code.

Helpers (re-runnable, non-destructive; menu **Tools > FWF** or headless `-executeMethod FWF.EditorTools.ProjectTools.<Method>`):
`ReportMaterials` (shader histogram) · `UpgradeMaterials` (Built-in/Legacy → URP, incl. legacy particles) · `ApplyProjectSettings` (URP default RP + WebGL/itch settings).
The EditMode test `Materials_UseUrpCompatibleShaders` fails on any pink/Built-in material, so run tests after importing any asset pack.

Known benign (documented, not fixed):
- `Shader Graph at …/PolygonPrototype/Shaders/Prototype_*_URP.shadergraph has 1 warning(s): There is a newer version of this node available` — appears once per fresh clone on first import (2 lines). Cosmetic Synty Shader Graph node-version notice; fixing means opening/saving the vendor graphs. Leave it.
- `Curl error 42` / `public-cdn.cloud.unity3d.com … HTTP error` in headless/offline runs — Unity cloud config fetch, unrelated to the project.
- `Shader Graph at Assets/TerrainSampleAssets/ShaderGraphs/TerrainGrass.shadergraph has 1 warning(s) … Property is of unknown type, a package may be missing` — on first import. The graph also carries an HDRP target and HDRP is deliberately absent; its URP target works.
- `Shader Graph at Assets/Realistic Tree/Shader/…/*.shadergraph has … There is a newer version of this node available` — vendor graphs, cosmetic.
- `Shader warning in 'TextMeshPro/…': #pragma enable_d3d11_debug_symbols has been deprecated` — Unity package shader, in player builds.
- `File 'Characters' has animation import warnings` — on first import, Synty character FBX files.
- `emcc: warning: warnings in JS library compilation` (with `lib_webgpu.js` Firefox notes and a deprecated `$stackTrace`) and `Warning: [Unity.TextMeshPro] … given it's own cpp file because it is large` — Unity's WebGL toolchain, in WebGL builds.
- `[Licensing::Module] Error: Access token is unavailable` in headless runs — Unity account token, unrelated to the project.

## Performance & WebGL budget
- itch.io HTML5: ≤1000 files, ≤500 MB total, ≤200 MB per file (verify on itch docs before submitting). Target a build well under 100 MB.
- Prefer shared atlas/materials, GPU instancing, baked lighting, compressed textures; cap texture sizes at 2048 unless justified.
- No per-frame allocations in hot paths; no `Find*`/`GetComponent` in `Update`.
- Quality: Standalone uses the `PC` URP asset, WebGL uses `Mobile`.

## Unity MCP
Installed as a package (`com.gamelovers.mcp-unity`, pinned). Open **Tools > MCP Unity > Server Window**, then click the button for **your** AI inside that window (Claude Code, Codex CLI, Cursor, GitHub Copilot, Google Antigravity, Windsurf). The window is the only menu item the package adds; every AI target is a button in it.
Those buttons write per-machine config with absolute paths (`.mcp.json`, `.codex/`, …): they are **git-ignored — never commit them**.
Port/settings live in `ProjectSettings/McpUnitySettings.json` (shared).

## Code conventions
- C# 9, namespaces `FWF.<Feature>`, one MonoBehaviour per file, `[SerializeField] private` over public fields.
- New features get an asmdef + tests. Don't put game code outside `Assets/_Project`.
- Don't modify vendor packs except as step 6 above allows.

---

## Per-tool notes
`AGENTS.md` is **Codex's native instruction file** (Codex has no `@import`, so there is no separate Codex file to drift out of sync). Claude and Gemini have thin wrappers (`CLAUDE.md`, `GEMINI.md`) that import this file. The rules above apply identically to all of them.

### Codex CLI
- MCP: in Unity open **Tools > MCP Unity > Server Window**, then click **Codex CLI (Project)** → writes `.codex/config.toml` (git-ignored, per machine). ("Codex CLI" without "(Project)" writes your user-level `~/.codex/config.toml` instead.)
- Codex only loads project-level config after the project is **trusted**: run `codex` once from the repo root and approve the trust prompt.
- Codex adds no co-author trailers by default; keep it that way. Never add "Co-authored-by" or "Generated with Codex" lines to commits or PR bodies.
- Use `./scripts/unity-test.sh` for headless tests; if the sandbox blocks the Unity binary, ask the user to approve/allow it rather than skipping tests.

### Claude Code
See `CLAUDE.md` (MCP button: "Claude Code (Project)").

### Gemini CLI / Antigravity
See `GEMINI.md` (MCP button: "Google Antigravity").
