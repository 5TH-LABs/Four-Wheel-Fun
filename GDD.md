# Game Design Document — <TITLE>

> **How to use:** fill this in *before* the jam where you can (marked ⏳ = after theme drop), and keep it current — agents treat it as the contract.
> Cut anything that doesn't fit; a half-filled honest GDD beats a perfect fantasy. Everything here must be buildable by 4 people in 10 days.

| | |
|---|---|
| Jam | <name> · ends **Dec 9** · theme: ⏳ _TBA_ |
| Team | A: ___ · B: ___ · C: ___ · D: ___ |
| Engine / targets | Unity 6000.3.9f1 URP · Windows64 + WebGL (itch.io) |
| Status | Draft v0 · last updated: ___ |

## 1. Pitch & theme ⏳
- **One sentence:** "<Player> does <verb> to <goal> in <setting>, while <tension>."
- **Theme interpretation** (literal / twist / subversion?): 
- **Why it's fun:** the one feeling we're selling: 
- **Elevator test:** can a stranger understand it from a 15-second GIF? 

## 2. Design pillars (max 3)
Rules we use to say yes/no to ideas.
1. ___ — _means we do_ ___, _means we never_ ___
2. ___
3. ___

## 3. Player experience
- Target emotion arc (start → middle → end): 
- Session length target: ___ min · Skill floor / ceiling: 
- Audience (jam judges!): what do they see in the first 30 s?

## 4. Core loop
**Micro (≈30 s):** action → feedback → reward → repeat. 
**Meso (≈5 min):** goal → challenge → escalation → payoff. 
**Macro (full session):** progression arc and ending. 

**Loop solidity checklist** (all must be ✅ before feature work expands):
- [ ] Clear goal the player understands without text
- [ ] Instant, readable feedback (visual + audio + feel) on every core action
- [ ] Meaningful choice or skill expression (not just button mashing)
- [ ] Risk/reward tension
- [ ] Escalation (difficulty/novelty ramps) so minute 5 ≠ minute 1
- [ ] Fail → retry in <5 s; failing teaches
- [ ] A satisfying end state (win, score, or story beat)
- [ ] Loop is fun with **grey-box art and no audio**

## 5. Mechanics & game feel
| Verb / mechanic | Input | Rules & numbers | Feedback (VFX/SFX/camera) | Owner | Priority |
|---|---|---|---|---|---|
| _e.g. Drive_ | WASD / stick | accel, top speed, drift | engine pitch, FOV, dust | ___ | Must |

- **Game feel:** responsiveness targets (input latency, acceleration curves, hit-stop, screen shake, juice list): 
- **Physics:** realistic ↔ arcade? tunables exposed in ScriptableObjects: 

## 6. Controls & camera
- KB+Mouse and gamepad; **WebGL-safe** (no keys the browser eats, pointer-lock handled).
- Rebinding: Should / Could. Accessibility (hold vs toggle, colour-blind safe): 
- Camera: type (3rd-person/follow/top-down/fixed), collision, FOV, motion-sickness mitigations: 

## 7. Game systems
### 7.1 Economy (if any)
| Resource | Sources (how earned) | Sinks (how spent) | Rate / cap | Notes |
|---|---|---|---|---|
| _coins_ | | | | |
- Faucet/sink balance sanity check (does it inflate or starve?): 
- Prices/upgrade table: 

### 7.2 Progression & unlocks
- Structure (levels, waves, upgrades, meta): 
- Unlock table: 

### 7.3 Difficulty & balance
- Difficulty curve (per minute / per level): 
- Tuning knobs (ScriptableObject name → field → range): 
- Fail states and assists: 

### 7.4 Other systems (AI, combat, vehicles, inventory, scoring, save)
- Scoring/win/lose formulas: 
- AI behaviours & states: 
- Persistence: PlayerPrefs only (WebGL-safe) — what is saved? 

## 8. Content & level design
- Spaces/levels list, size, purpose, new-concept-per-level: 
- Onboarding: how each mechanic is taught without a manual: 
- Assets we own: Synty (Adventure/City/Knights/Prototype/Starter), Polytope (Nature/Village), water shader. Anything else is a **Could**.

## 9. UI / UX
- Screens: Title · HUD · Pause · Game over/Win · Settings · Credits 
- HUD info (only what's needed), readability at 1280×720 and in a small itch iframe: 
- Feedback of state changes, tutorial prompts: 

## 10. Art direction
- Style: stylised low-poly (Synty/Polytope) — palette (5 hex colours): 
- Lighting/post-processing (URP Volume), skybox, fog, time of day: 
- Silhouette/readability rules, VFX list: 
- Asset rules: URP materials only, texture ≤2048, shared atlas where possible.

## 11. Audio
- **Sound identity:** 3 adjectives: ___ / ___ / ___ · references: 
- **Music themes** (per game state): 
  | State | Mood | BPM / key | Instrumentation | Loop/transition |
  |---|---|---|---|---|
  | Title | | | | |
  | Gameplay (calm→intense layers) | | | | adaptive layers? |
  | Win / Lose sting | | | | |
- **SFX list** (action → sound → variation count → priority): 
- **Ambience:** 
- **Mix:** loudness targets, ducking rules (music vs SFX vs UI), volume sliders. 
- **Web:** audio starts after first click; keep files compressed (Vorbis, mono for SFX). 
- Sources & licences (CC0/own/asset): **record every one** for the credits.

## 12. Narrative (optional)
- Premise, tone, delivery (text/VO/environment only): 

## 13. Technical constraints & budgets
- WebGL build ≤ ___ MB (hard max: itch 500 MB total / 1000 files / 200 MB per file) · target ≥ 30 FPS on mid laptop browser
- Max draw calls / tris per scene: ___ · Texture memory: ___
- Save data: none or PlayerPrefs.

## 14. Scope & MoSCoW
| Must (jam fails without) | Should | Could | Won't (explicit cut list) |
|---|---|---|---|
| | | | |
- **Cut rule:** at end of Day 6, anything not playable moves to Won't.

## 15. Team ownership matrix (conflict avoidance)
| Member | Feature/mechanic | Folder `Assets/_Project/Features/…` | Scene / prefabs owned | Integrates via |
|---|---|---|---|---|
| A | | | | prefab |
| B | | | | prefab |
| C | | | | prefab |
| D | | | | prefab |
- Integrator for the main scene each day: ___ (rotate).
- Shared/Core changes: small separate PR, announce in chat.

## 16. Schedule (10 days) — fill dates after theme drop
| Day | Goal |
|---|---|
| 1 | Theme → ideation → vote → this GDD v1, pillars, scope |
| 2 | Grey-box core loop playable (one person), others prototype their mechanic in test scenes |
| 3 | Mechanics integrated into main scene; first WebGL build tested on itch (private) |
| 4–5 | Content, systems, economy tuning; loop-solidity checklist passes |
| 6 | **Feature freeze (cut rule).** Playtest #1 with outsiders |
| 7 | Art/audio/UI polish pass; performance pass on WebGL |
| 8 | Bug bash, balance, onboarding; playtest #2 |
| 9 | Release candidate, itch page (screenshots/GIF/description), credits, licences |
| 10 (Dec 9) | Submit **early**; buffer only for fixes |

## 17. Risks & mitigations
| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Scene/prefab merge conflicts | High | Med | ownership matrix, test scenes, prefab integration |
| WebGL perf/size | Med | High | budgets (§13), build on Day 3 |
| Scope creep | High | High | MoSCoW + cut rule |

## 18. Playtest & submission
- Playtest plan: who, what to observe, 3 questions: 
- itch checklist: HTML5 zip (index.html at root), "SharedArrayBuffer" off, viewport size set, fullscreen button, cover image 630×500, GIFs, controls listed, credits/licences, jam page linked, tested in Chrome + Firefox.

## 19. Changelog of design decisions
| Date | Decision | Why | Approved by |
|---|---|---|---|
