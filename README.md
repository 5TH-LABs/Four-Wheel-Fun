# Four-Wheel-Fun

3D game-jam project · **Unity 6000.6.10f1 · URP only** · Windows + WebGL (itch.io) · 4 remote devs · submission closes **Dec 10, 23:59 SLT**. To play, see [the supporting document](docs/SUBMISSION.md#2-setup).
Design lives in [`GDD.md`](GDD.md). AI-agent rules live in [`AGENTS.md`](AGENTS.md) (Claude, Codex, Gemini/Antigravity all follow it).

## 1. Get started (once per machine)
1. Install **Unity Hub**, then Unity **6000.6.10f1** with **WebGL** and **Windows Build Support (Mono)** modules.
2. Install **Git** and **[Git LFS](https://git-lfs.com)**.
3. `git clone https://github.com/5TH-LABs/Four-Wheel-Fun.git` (LFS files download automatically, ~200 MB).
4. Run `./scripts/setup.sh` (Windows: `./scripts/setup.ps1`). It sets rebase-only pulls, the commit hook, LFS and Unity's smart merge.
5. Open the folder in Unity Hub. First import takes a few minutes (Library is not committed).

## 2. Using an AI agent
- Open **Tools > MCP Unity**, click the button for **your** AI: *Claude Code (Project)*, *Codex CLI (Project)*, *Google Antigravity*, *Cursor*, *Copilot*…
  These write per-machine configs with absolute paths. They are git-ignored; never commit them.
- Codex: run `codex` once in the repo root and approve the project-trust prompt.
- Agents read `AGENTS.md` automatically. Default flow they follow: headless edit → visual check via MCP → tests → review-ready PR.
- Headless tests (editor closed): `./scripts/unity-test.sh` (`EditMode` / `PlayMode` / `all`). Editor open: ask the agent to use the MCP test tool.

## 3. Daily workflow (linear history)
```
git switch main && git pull            # rebase-only pulls (set by setup script)
git switch -c feat/<you>-<topic>
# ...work in Assets/_Project/Features/<YourFeature>/ ...
git rebase origin/main                 # before opening the PR, and whenever main moves
gh pr create --fill                    # PR template loads automatically
```
- **Rebase-merge only** (repo settings disable merge/squash). No merge commits.
- Conventional commits: `feat: …`, `fix: …`, `chore: …`. **No AI co-author or "generated with" lines**: a hook strips them and CI fails on them.
- Stay in your feature folder; integrate via prefabs; never edit someone else's scene. Details in `AGENTS.md`.

## 4. Builds & itch.io
- CI (`.github/workflows/ci.yml`): hygiene on every PR; Unity tests when `Assets/`, `Packages/` or `ProjectSettings/` change; WebGL + Windows builds on `main` and on manual dispatch.
- Local: `Tools > FWF > Build > WebGL / Windows`, or headless via `FWF.EditorTools.BuildTools`.
- **itch.io HTML5 limits** (verify on itch docs before submitting): ≤ 1000 files, ≤ 500 MB total, ≤ 200 MB per file. WebGL is set to **Gzip + decompression fallback** because itch doesn't reliably send `Content-Encoding`. Upload the zip with `index.html` at its root; tick "SharedArrayBuffer" **off** (threads are disabled).
- Optional auto-deploy: Actions > CI > *Run workflow* with `deploy_itch` (needs `BUTLER_API_KEY` secret + `ITCH_TARGET` variable like `user/game:web`).

### CI secrets (org admin does this once)
Unity Personal license for GameCI. Activate a free Personal license in Unity Hub, then add repository secrets:
`UNITY_LICENSE` (contents of `~/.local/share/unity3d/Unity/Unity_lic.ulf`), `UNITY_EMAIL`, `UNITY_PASSWORD`.
Until they exist, Unity jobs are **skipped with a warning** (hygiene still runs). If Hub produces no `.ulf` file, see [GameCI activation docs](https://game.ci/docs/github/activation).

## 5. Repo & size policy
- Binaries (fbx, png, wav…) are in **Git LFS** (free org quota: 10 GiB storage / 10 GiB bandwidth per month, so don't re-upload big files; CI caches LFS).
- Vendor demo scenes, tutorial popups and extracted `.unitypackage`s were pruned. Don't re-add them.
- Asset packs: Synty (Adventure/City/Knights/Prototype/Starter + samples), Polytope (Nature/Village), IgniteCoders water. All converted to URP; the `Materials_UseUrpCompatibleShaders` test keeps it that way.
- Official organizer assets live in `Assets/_Project/Art/Official`. Every asset's source and licence is recorded in [docs/ASSETS.md](docs/ASSETS.md).
- URP only: if importing a pack adds the HDRP package, remove it (a test fails otherwise).

## 6. Production-readiness notes (tier T1: small jam project)
| Area | Decision |
|---|---|
| Secrets | Only CI secrets in GitHub; nothing in git. Per-machine MCP configs ignored. |
| Rollback | Linear history; revert the offending commit. |
| Tests | EditMode project-health + PlayMode scene smoke test in CI. |
| Branch protection | **Later/N/A**: not available on free private repos. Replaced by rebase-only merge setting + CI hygiene checks. Trigger: org upgrades to Team. |
| Observability, scaling, DB, queues, rate limits | N/A (offline game, no servers). |
| Mac/Linux builds | Later; add a matrix entry if a teammate needs them. |
