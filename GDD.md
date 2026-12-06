# Game Design Document — LAST SIGNAL

> **This is the contract.** Agents follow it; change it here first.
> **Build order is law:** MVP → polish → extras (§14). Nothing from a later stage starts before the earlier gate passes.
> The design direction in §19 is approved. Numbers are first guesses; playtests tune them.
> Sources: the official topic PDF *"Last Signal"* (amended version of 2026-11-29, kept out of git) and the rulebook at <https://gamora.sesa.lk/#rules> (re-read 2026-11-29; the organizers' latest word wins).
> **PDF amendment:** the only text change is that the page *"Core Requirements (Minimum)"* was removed. We keep every row in §0.1: the rulebook still makes the official assets mandatory, and the rest is cheap to meet (see 0.3).

| | |
|---|---|
| Jam | **GAMORA** Game Buildathon (SESA × IEEE SB, University of Kelaniya) · topic **Last Signal** |
| Window (Sri Lanka time) | Build starts **Nov 29, 12:00** · submission closes **Dec 10, 00:00** (end of Dec 9) |
| Team | Tharindu · Thumidu · Raheema · Bavindu (§15) |
| Engine / targets | Unity 6000.6.10f1 URP · **Windows64** (submission build) + **WebGL** |
| Goal | **Win.** Reach the finalists, then take the Dec 17 live final |
| Status | v2, approved · last updated 2026-11-29 |

## 0. Contest requirements (check before every merge to `main`)

### 0.1 Mandatory — missing one risks the entry
| Requirement | How we meet it | § |
|---|---|---|
| Single-player, playable offline | No network code; packaged Windows build | 13 |
| Explorable island | One tropical island, hub + 3 zones | 8 |
| Meaningful challenge (puzzle, hazard or enemy) | Hunter, trace risk, cipher puzzle | 5, 7 |
| Item collection and interaction | Radio parts, batteries | 7.5 |
| Survival and resource collection (topic story) | Batteries power the radio; 2-hit survival | 7.3, 7.5 |
| Communication-restoration objective | Collect parts → repair tower → encrypt → transmit | 4 |
| Clear, successful ending | Rescue arrives; end screen | 4 |
| **Meaningful use of the official organizer asset pack, in the playable game** | Received and imported Nov 29: use the `OC_*` prefabs ([docs/ASSETS.md](docs/ASSETS.md)). **Not yet placed in the game** | 8 |
| Clear controls, start/restart flow, readable feedback | Title, controls screen, pause, restart | 6, 9 |
| No implementation before the start time | Planning only until Nov 29, 12:00 | 16 |
| Disclose significant AI assistance and all asset sources | Daily log; goes in the supporting document | 18 |

### 0.2 Scoring plan (100 points)
| Criterion | Pts | What earns it | Lead |
|---|---|---|---|
| Mechanics & functional completeness | 15 | Full start → ending loop, no soft-locks | Tharindu |
| Creativity & originality | 10 | Radio risk timing + half-decrypted enemy chatter | All |
| Level & environment design | 10 | Landmark tower, distinct zones, dead-island mood | Tharindu |
| AI programming & behaviour | 8 | Senses, search, trace response, alert escalation, debug view | Thumidu |
| Puzzle / challenge design | 7 | Cipher + finale; zone puzzles as first extras | Bavindu |
| UI & UX | 5 | Radio-centred HUD, safety and accessibility options | Raheema |
| Balance, pacing & engagement | 5 | Alert tuning, 2 outside playtests | Tharindu |
| Frame rate & stability | 8 | Budgets (§13), builds from Dec 1 | All |
| Assets, textures & memory | 5 | Shared atlases, capped textures | Thumidu |
| Rendering & lighting | 4 | One shadowed light, fog, culling, instancing | Thumidu |
| Loading & reliability | 3 | One game scene, clean-PC test | Tharindu |
| 5-minute gameplay video | 8 | Scripted route showing every system | Raheema |
| Technical explanation | 5 | Document with component and AI diagrams | Raheema + owners |
| Design decisions & challenges | 4 | §19 + daily devlog | Bavindu |
| Team contributions & completeness | 3 | §15 + submission checklist | Raheema |

The AI rubric also rewards a second creature, and the puzzle rubric rewards zone puzzles. Both are extras: protect the time to reach them.

### 0.3 Open questions and settled points
1. **Official assets (settled, D-018):** the organizers supplied links to four assets and all four are in the repo. The team is not asking them for anything more. The bridge and radio kit have no textures, so they use flat URP colours.
2. **Pre-existing code (settled, D-019):** the repo was set up on Nov 15 with project config, editor tools, tests and a third-party first-person controller (`Assets/ModularFirstPersonController`). The team keeps and uses the controller. No organizer authorization is recorded, and the rulebook bars pre-existing gameplay systems unless authorized, so it stays a risk (§17). Disclose it in the supporting document.
3. **Submission format:** Google Drive folder (rulebook) or public GitHub link (site FAQ)? *Keep the repo private:* asset licences may forbid redistribution.
4. **Finalists:** top 5 (rulebook) or top 6 (FAQ)?

## 1. Pitch & theme
- **One sentence:** Stranded on a dead island ruled by machines, you use a radio to find the parts to call for help, while every second it is on helps them trace you.
- **Theme interpretation:** the last signal must be found, hidden and encrypted. The same signal that saves you gives you away.
- **Inspirations (feel only, nothing copied):** *Five Nights at Freddy's* (nervous resource timing), *Firewatch* (a radio as your link to the world), *Subnautica* (radio messages that turn into dread).
- **Why it's fun:** *"One more second… switch it off NOW."*
- **15-second GIF:** radio on → needle climbs → `▒▒rget ▒▒cated` → a clear voice → radio off → a dark shape drifts past your hiding place.

## 2. Design pillars
1. **Every second on air costs you** — *means* information and risk rise together; *never* free information.
2. **Fair dread** — *means* warnings are truthful and come before danger; *never* teleporting enemies, fake warnings or flashing jump scares.
3. **Build small, reuse everything** — *means* each feature is assembled from shared components; *never* a one-off script where a component fits.

## 3. Player experience
- **Arc:** stranded → curious (first fragment) → paranoid → skilled at timing → desperate (transmission) → relief.
- **Session:** 12–18 min first run, ~6 min knowing the route. Floor: walk, look, press E. Ceiling: bait the hunter with trace and noise.
- **First 30 s:** wreckage on black sand, bare palms, a dead tower with one blinking light, a radio at your feet that mutters when picked up.

## 4. Core loop
- **Micro (≈30 s):** radio on → follow the signal → catch a warning → radio off → hide or move.
- **Meso (≈5 min):** reach a zone → home in on a part → deal with its hunter → take the part and its cipher clue → alert rises.
- **Macro:** crash → receiver → 3 parts → repair tower → decrypt the key → encrypt → transmit and survive → rescue.

**Loop solidity checklist** (all ✅ = MVP gate):
- [ ] Clear goal the player understands without text
- [ ] Instant, readable feedback on every core action
- [ ] Meaningful choice or skill expression
- [ ] Risk/reward tension
- [ ] Escalation so minute 5 ≠ minute 1
- [ ] Fail → retry in <5 s; failing teaches
- [ ] A satisfying end state
- [ ] Loop is fun with **grey-box art and no audio**

## 5. Mechanics & game feel
| Verb | Input | Rules | Feedback | Owner | Stage |
|---|---|---|---|---|---|
| Move | WASD | walk 4 m/s · sprint 6.5 m/s (5 s stamina, 8 s refill) · crouch 2 m/s | footsteps, light head bob | Tharindu | MVP |
| Interact | E (tap/hold) | 2.5 m reach | highlight + prompt | Tharindu | MVP |
| **Radio on/off** | RMB or Q (toggle) | §7.1 | needle, static, messages | Bavindu | MVP |
| Hide | C (crouch) | cover and tall dead grass block sight | screen edge darkens | Thumidu | MVP |
| Collect | E | parts, batteries | pickup sound, counter | Raheema | MVP |
| Cipher dials | E | §7.6 | click, glyph turns | Bavindu | MVP |
| Flare / flashlight | G / F | flare repels 8 s in 8 m; light adds 6 m to sight | light and hiss | Thumidu / Tharindu | Extra |

- **Feel:** input response within a frame; full speed in 0.15 s; hit = 0.1 s hit-stop, short camera kick, dark red edge. Shake can be turned off.
- Arcade physics. All tunables in ScriptableObjects.

## 6. Controls & camera
| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move / look | WASD / mouse | sticks |
| Sprint · crouch | Shift · C | L3 · B |
| Interact | E | A |
| Radio on/off | RMB or Q | LT |
| Flare · flashlight (extra) | G · F | RB · Y |
| Pause | Esc or P | Menu |

- **WebGL-safe:** no Ctrl bindings; losing pointer lock pauses; audio starts after the first click.
- **Options:** sensitivity, FOV 60–90 (default 70), hold/toggle sprint and crouch, head bob off, subtitles, reduce effects.
- **Camera:** first person; no cutaways except the ending.

## 7. Game systems
### 7.1 Radio and trace (the heart of the game)
- **Signal strength** `s` (0–1): rises as you get closer to the target (range 80 m), halved when facing away. Target = nearest part not yet taken, then the tower.
- **On:** static clears and the needle climbs with `s`. Uses battery.
- **Trace meter** (0–100): while on, `+3 + 9×s` per second. Off: after 1 s, `−10` per second.

| Trace | Player gets | World does |
|---|---|---|
| ≥ 25 | broken fragments | nothing yet |
| ≥ 50 | partial message naming a direction or zone | the hunter moves towards your zone |
| hidden trigger, random 70–95 | clear voice: *"Target located."* | 2 s later the hunter investigates your position (±10 m); meter drops to 40; alert +1 |

- At full strength the trigger arrives after about 6–8 s; at weak strength 15–20 s. Switching off during the 2 s warning does **not** cancel it, but gives time to move.
- The trigger point is rerolled after each trace, so timing is learned by listening, not counting.

### 7.2 Intercepted transmissions
Your damaged radio accidentally half-decrypts the machines' chatter.

| Level | Example | Delivery |
|---|---|---|
| Broken | `▒▒gnal ▒▒tect▒▒` | text + garbled audio |
| Partial | `unit ▒▒ … moving … north ▒▒ins` | text + broken voice |
| Clear | `Target located.` | text + cold voice |

- **Always truthful:** the zone, direction and state are filled in from what the hunter is really doing.
- Higher signal strength reveals more characters, so greed buys information.
- Story fragments and cipher clues arrive the same way and are saved to the journal.
- Masked characters appear once and stay still (no flicker). Voices can be added in polish; text works alone.

### 7.3 Alert, damage and failure
| Alert | Hunter sight | Chase speed | Reaction to a trace |
|---|---|---|---|
| 0 | 14 m | 5.0 m/s | 4 s |
| 1 | 16 m | 5.3 m/s | 3 s |
| 2 | 18 m | 5.6 m/s | 2 s |
| 3 | 20 m | 6.0 m/s | 1 s |

- **Raises:** each trace trigger +1; a wrong cipher code +1.
- **Lowers:** −1 after 45 s resting at a safe fire, or 90 s without a trace.
- **Floor:** 0 with 0–1 parts, 1 with 2, 2 with 3 (your radio gets "louder"). The finale forces 3.
- **Safe fires:** checkpoints at the beach, tower hill and each zone entrance. The hunter cannot enter 12 m around one. The tower fire goes out when transmission starts.
- **Damage:** 2 hits; the first heals after 5 s at a fire. Down → wake at the last fire in under 5 s, parts and journal kept, battery at least 1, alert back to its floor. A line says what gave you away.
- **Assist ("Story"):** hunter 20 % slower, 3 hits, trace fills 25 % slower.

### 7.4 AI — the Static
A tall dark shape that glides, with a slow shimmer. No walk animation needed; its look can swap to an official-pack model without touching behaviour.

| State | Enters when | Does | Leaves when |
|---|---|---|---|
| Patrol | default | walks points, favouring recent trace spots | senses something |
| Investigate | noise, or a trace | goes there, looks around 6 s | sees you → Chase; nothing → Patrol |
| Chase | awareness full | follows while visible, else heads to last seen spot | 6 s unseen → Search |
| Search | lost you | checks hiding spots near that spot, 12 s | sees you → Chase; timeout → Patrol |

- **Senses** (10 Hz, written to a blackboard; states never raycast): 110° sight cone, 2 rays; awareness fills in 0.8 s close, 2 s far.
- **Noise:** crouch 3 m · walk 8 m · sprint 18 m · switches 25 m · tower 60 m.
- **Fairness:** never spawns within 30 m; knows only what it senses or traces; audible before visible up close; slower than sprint.
- **Trace memory:** last 5 trace spots weight patrol choice.
- **Debug view (F1):** state, sight cone, noise rings, trace spots. For tuning, the video and Q&A.
- NavMesh + plain C# state machine.
- **Extra — Drone:** same `Sensor` and `StateMachine`, sight only, wide searchlight cone, calls the Static when it sees you.

### 7.5 Economy and progression
| Resource | Source | Sink | Start / cap |
|---|---|---|---|
| Battery | 3 per zone; hand crank at a fire gives 1, only at 0 | 45 s of radio each | 3 / 5 |
| Radio parts | one per zone | tower repair | 0 / 3 |
| Flare (extra) | zone pickups | throw | 0 / 2 |

- 12 charges = 9 min of radio. Starvation is impossible because of the crank.
- Order: Relay ruins first (teaches; the radio only tunes its part until taken), then the other two in any order.
- **MVP part gates:** one simple condition each, built from components (pull a lever, power a gate, wait out the hunter). Zone puzzles replace them as extras.

### 7.6 Cipher (final puzzle)
- The tower rejects a plain signal: set **3 dials**, 6 glyphs each.
- Each part carries a plate: *a dial number and a glyph*.
- One intercept, completed when you take the third part, reveals the rule: *"keys are written two steps early"* (shift randomized 1–5).
- Answer = each plate glyph advanced by the shift on its own dial. Exactly one solution, deducible, randomized per run. The journal keeps all clues.
- Wrong code: a loud reject, alert +1, trace 50. Never locks the player out.
- EditMode test: for every generated run, exactly one code is accepted.

### 7.7 Finale — transmission
- With the code accepted, switch the transmitter **on**: progress fills (90 s in total) while you stay within 10 m; trace fills too.
- Switch it **off** to hide: progress holds, trace drains. The core skill at full scale.
- Trace triggers send the hunter to the tower. Death restarts at the tower foot keeping 50 % progress.
- Complete → human reply on the radio → rescue plane fly-over → end screen (time, times traced, times caught).

### 7.8 Extras (in this order)
1. Zone puzzles: **Lockbox** (3-digit code from notes), **Breaker board** (4 switches, each toggles itself and neighbours, solvable from every state; do not use 5), **Echo masts** (repeat a pulse order).
2. **Drone.** 3. **Radio guide**: a voice that helps you, whose transmissions raise trace, and who you start to doubt. 4. Flare, flashlight, second Static in the finale, second ending.

### 7.9 Persistence
PlayerPrefs for settings only. Checkpoints live in memory.

## 8. Content & level design
**Setting:** a dead tropical island in a dark-fantasy broken world: black sand, bare palms, flooded ruins, rusted machines, Statics in the fog. It must always read as a tropical island.

About 250 × 250 m, ~30 s walk between hub and zones; the tower is visible from everywhere.

| Space | Purpose | Teaches / tests | Look |
|---|---|---|---|
| Crash beach | start | move, radio, battery | wreckage, open |
| Tower hill (hub) | repair, cipher, finale | everything | high, exposed |
| Relay ruins | part 1 | first intercept, first sighting at distance, hiding | broken stone, tall grass |
| Wreck cove | part 2 | little cover, longer exposure | rocks, hulls, shallow water |
| Drowned jungle | part 3 | dense, short sightlines | dead trees, mist |

| Beat | Intensity |
|---|---|
| Beach → tower | 0.1 |
| Relay ruins | 0.4 |
| Fire | 0.2 |
| Wreck cove | 0.6 |
| Fire | 0.2 |
| Drowned jungle | 0.7 |
| Cipher at tower | 0.3 |
| Transmission | 1.0 |
| Rescue | 0.1 |

- **Blockout first:** grey primitives at true scale → walk times and sightlines → playtest → dress.
- **Terrain:** one Unity Terrain with highs and lows. An editor tool bakes Perlin noise into it once (**Tools > FWF > Island**), then it is sculpted by hand. Zones, fires, paths and the tower hill stay level or gentle; the layout stays hand-authored, and nothing is generated at runtime (§14).
- Hazards: deep water pushes you back; cliffs are blocked.
- **Assets:** official organizer pack (use it for the tower, radio, parts and landmarks), the team's Synty packs (including those from the Unity student program), Polytope, water shader. Check and record every licence in [docs/ASSETS.md](docs/ASSETS.md). Placeholders sit inside prefabs so swapping is cheap.
- **Official pack** (`Assets/_Project/Art/Official`): bridge, power cable, wooden crate and a radio kit (field radio, amp filter, handset, telephone, headphones and stand, walkie-talkie parts, holder and battery). There is no tower model.

## 9. UI / UX
- **Screens:** safety notice · Title (Play, Controls, Settings, Credits, Quit — hidden on WebGL) · HUD · Journal · Pause (Resume, Restart, Settings, Title) · Caught · Win.
- **HUD:** the radio in hand (needle, trace lamp, battery) + message box + one objective line + prompt. Parts count shows on change.
- Text ≥ 18 px at 1080p, checked at 1280×720; never colour alone; every audio cue has a visual one.
- Menus work with mouse or gamepad; something is always focused.

### 9.1 Photosensitivity and comfort (MVP)
- No full-screen flashes, strobes or rapid flicker; nothing flashes more than 3 times a second.
- Static is mostly **audio + needle**; at most soft, low-contrast grain at screen edges.
- Creature shimmer is slow and low-contrast.
- **Reduce effects** toggle removes grain, shimmer and shake. Notice shown on first launch.

## 10. Art direction
- Stylised low-poly, dead and dim. Palette: ash sea `#14232B` · dead wood `#4A4038` · black sand `#2B2724` · signal amber `#FF9F1C` (helpful) · static cyan `#7FF9E3` (danger).
- Permanent overcast twilight (no day/night cycle), fog, one directional light.
- Readability: interactables amber; only enemies are cyan.
- VFX: tower beacon, pickup glint, Static shimmer, sparks.
- URP materials only, textures ≤ 2048, shared atlases; no water reflection camera on WebGL.

## 11. Audio
Identity: **lonely · crackling · watched.**

| State | Layers |
|---|---|
| Explore | wind, surf, distant metal |
| Radio on | static that clears with signal; pulse that rises with trace |
| Hunted | low drone, then percussion, driven by hunter state |
| Transmission | new layer at 30 s and 60 s |

- Priority SFX: radio on/off, static, trace warning, voices, hunter presence (3D), footsteps, pickup, dial, tower, hit.
- Master / Music / SFX / Voice sliders; music ducks under voice. Vorbis, mono SFX. Record sources.

## 12. Narrative
- **Premise:** your plane falls onto an island the machines took long ago. An earlier castaway repaired the tower but sent an unencrypted call; the machines answered it.
- **Told by:** intercepts, 5–6 journal notes, the environment.
- **Ending:** you send what they could not, hidden. Someone human replies.
- Raheema may rewrite within §2.

## 13. Technical design
### 13.1 Reusable components (build these, then assemble levels)
| Component | Does | Reused for | Owner |
|---|---|---|---|
| `IInteractable` / `Interactable` | tap or hold E, fires event | parts, dials, levers, notes | Tharindu |
| `TriggerZone` | enter/exit events for colliders | warnings, spawns, fires, tutorials | Tharindu |
| `Condition` (+ gate) | true/false requirement, combinable | doors, tower, cipher, part gates | Tharindu |
| `Checkpoint` | respawn + safe radius | every fire | Tharindu |
| `NoiseEmitter` | broadcasts position + radius | player, levers, tower | Thumidu |
| `Sensor` | sight and hearing → blackboard | Static, Drone | Thumidu |
| `StateMachine` | states and transitions | every creature | Thumidu |
| `SignalSource` | something the radio detects | parts, tower, decoys | Bavindu |
| `Receiver` · `TraceMeter` | strength, meter, trigger events | radio, transmitter | Bavindu |
| `MessagePlayer` | masked text + optional voice | intercepts, story, tutorial | Raheema |
| `Pickup` / `Inventory` | collect and count | parts, batteries, flares | Raheema |

**Rules**
- Shared components and interfaces live in `Assets/_Project/Core`; features never reference each other, only Core.
- Talk through C# events in code and UnityEvents on triggers in the editor. No `Find*`, no global singletons beyond one game-state object.
- Numbers and text live in ScriptableObjects.
- Each component has a test and a demo object in its owner's test scene.
- **Day 1 contract:** interfaces and event names merge to `main` first, so everyone builds against them.

### 13.2 Budgets
| Budget | Target |
|---|---|
| Frame rate | Windows ≥ 60, WebGL ≥ 30, on the team's slowest laptop |
| Rendering | ≤ 150 SetPass, ≤ 500k visible triangles, 1 shadowed light, ≤ 4 extra lights |
| Size / memory | textures ≤ 256 MB · WebGL build ≤ 100 MB |
| Load | ≤ 20 s WebGL, ≤ 10 s Windows |

No threads or `System.IO` (WebGL). No per-frame allocations in hot paths. Tier T1: server, database and scaling concerns are N/A (`README.md` §6).

## 14. Scope: MVP → polish → extras
| Stage | Contents | Gate to pass | By |
|---|---|---|---|
| **1. MVP** | components, movement, radio, trace, one Static, text intercepts, alert, 3 parts, batteries, cipher, transmission, safety rules, win/lose/restart, title/pause, grey-box island, official assets if received | full run start → ending in Windows **and** WebGL, no soft-lock, §4 checklist | **Dec 3** |
| **2. Polish** | art, official-asset pass, lighting, audio and voices, UI, options, assist, performance, outside playtest | budgets met, playtester finishes unaided | **Dec 6** |
| **3. Extras** | §7.8 in order | each lands playable and tested, or is removed | **Dec 7** |
| **Ship** | bug fixes, video, document, upload | §18 checklist | **Dec 8–9** |

- **Cut rule:** an extra not working by the end of Dec 7 is removed. If MVP misses Dec 3, extras are cancelled.
- **Won't:** crafting, hunger/thirst, weapons, multiplayer, teleporting enemies, procedural island, save slots.

## 15. Team ownership
| Member (agent) | Role | Folders (`Assets/_Project/…`) |
|---|---|---|
| **Tharindu** (Claude) | design, shared base, player, island, integration | `Core`, `Features/Player`, `Features/Island` |
| **Thumidu** (Codex) | creative direction, creature AI, look and sound | `Features/Creature`, `Features/Atmosphere`, `Features/Audio` |
| **Raheema** (Codex) | story, messages, items, interface, video + document | `Features/Story`, `Features/Inventory`, `Features/UI` |
| **Bavindu** (Codex) | radio, trace, alert, cipher, finale, devlog | `Features/Radio`, `Features/Cipher`, `Features/Finale` |

| Member | MVP (Nov 29 – Dec 3) | Polish (Dec 4 – 6) | Extras and ship (Dec 7 – 9) |
|---|---|---|---|
| Tharindu | contracts, controller, interact/trigger/condition/checkpoint, blockout, main scene, builds | level dressing, balance, performance checks, playtests | Lockbox/Breaker placement, final builds, clean-PC test |
| Thumidu | noise, sensor, state machine, Static, debug view | creature look, lighting, VFX, official assets, sound, optimization | Drone |
| Raheema | message player, intercept text, pickups, inventory, journal, HUD, menus, safety notice | story pass, voices text and subtitles, options, accessibility | record video, supporting document, upload |
| Bavindu | signal source, receiver, trace, alert, cipher, finale | radio feel, tuning, puzzle clarity | zone puzzles, devlog and AI-usage write-up |

- Tharindu owns the main scene; others hand over prefabs. Everyone works in their own test scene.
- Core changes: small separate PR, announced in chat. Component owners write their own Core component.
- Everyone must be able to explain their own work at the Q&A.

## 16. Schedule
| Date | Team goal |
|---|---|
| Nov 28 | **Planning only.** Read this GDD, ask §0.3, get the official pack |
| Nov 29 (12:00) | Contracts merged; controller; blockout started; component stubs |
| Nov 30 | Each component works in its test scene |
| Dec 1 | Grey-box loop in main scene: radio → trace → hunt → part. **First Windows + WebGL builds** |
| Dec 2 | 3 parts, alert, intercepts, HUD, journal |
| Dec 3 | Cipher, finale, win/lose. **MVP gate** |
| Dec 4 | Polish; playtest #1 |
| Dec 5 | Art, audio, lighting, official assets |
| Dec 6 | Performance, balance, playtest #2. **Polish gate** |
| Dec 7 | Extras. **Feature freeze** at end of day |
| Dec 8 | Release candidate, clean-PC test, video, document |
| Dec 9 | Upload by **18:00**, check the link signed out, submit |
| Dec 13 / 17 | Finalists announced / live final (20 min demo + 10 min Q&A) |

## 17. Risks
| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Official assets imported but barely used in the game | Med | Disqualify | place `OC_*` prefabs during blockout; check before the Dec 3 gate |
| Pre-start work counted against us (controller, D-019) | Med | Disqualify | disclose the controller and its source in the supporting document |
| MVP late (more systems than v1) | High | High | contracts day 1, gate Dec 3, extras cancelled first |
| Trace feels random or unfair | Med | High | visible lamp, warning lines, playtest tuning |
| Players never turn the radio on | Med | High | targets findable only by radio; short safe sweeps rewarded |
| Weak puzzle score if extras are cut | Med | Med | make the cipher clear and satisfying; Lockbox first |
| WebGL performance or size | Med | High | budgets, builds from Dec 1 |
| Merge conflicts | High | Med | ownership, test scenes, prefabs |

## 18. Playtest & submission
- **Playtests (Dec 4, 6):** outsiders, no help. Watch radio on-time, traces, deaths, stalls, run time. Ask: *What did the radio tell you? When did it feel unfair? What would you do differently?*
- **Log daily:** decisions, problems and fixes, who did what, AI tools and their use, assets with licences.
- **Video (5 min, real build; segment lengths):** beach and radio 0:45 · trace and intercepts 1:00 · AI with F1 view 0:45 · parts and cipher 1:00 · transmission and rescue 1:15 · options 0:15.

**Google Drive folder**
- [ ] Packaged Windows build + launch instructions (add WebGL with how to serve it locally)
- [ ] 5-minute gameplay video of that build
- [ ] Document: overview, controls, setup, technical features, known limitations, team contributions, organizer and own assets, AI usage
- [ ] Complete Unity project (no `Library/`, `Temp/`)
- [ ] Sharing checked from a signed-out browser
- [ ] Fresh-unzip run on a PC without Unity: start → ending → restart

## 19. Decisions
| ID | Date | Decision | Why | Status |
|---|---|---|---|---|
| D-001 | 11-28 | Concept: hunted survival with a repair chain | AI and challenge scores | approved |
| D-002 | 11-28 | First person | no player animation | approved |
| D-003 | 11-28 | Windows + WebGL; Windows submitted | team choice; offline build required | approved |
| D-004 | 11-28 | Team Synty packs alongside the official pack | team has them | team considering |
| D-005 | 11-28 | Hold receiver to listen, noise attracts hunter | → superseded by D-009 | superseded |
| D-006 | 11-28 | Day/night advances per part | → superseded by D-011 (felt odd) | superseded |
| D-007 | 11-28 | Radio on/off timing is the core | player skill, theme | approved |
| D-008 | 11-28 | Gliding creatures: Static first, drone extra | no animation; flexible look | approved |
| D-009 | 11-28 | Trace meter with a hidden, varying trigger | fairer than a pure dice roll | approved |
| D-010 | 11-28 | Truthful half-decrypted intercepts | warnings, story, dread | approved |
| D-011 | 11-28 | Alert level drives escalation | tied to the radio | approved |
| D-012 | 11-28 | Dead dark-fantasy tropical island with machines | team vision within the brief | approved |
| D-013 | 11-28 | Encrypt before sending (cipher finale) | payoff and puzzle | approved |
| D-014 | 11-28 | MVP → polish → extras; modular components | finish quality first | approved |
| D-015 | 11-28 | No flashing; safety options in MVP | epilepsy safety | approved |
| D-016 | 11-28 | Roles in §15 (sound moved to Thumidu to balance load) | team strengths | approved |
| D-017 | 11-29 | Engine moved from Unity 6000.3.9f1 to 6000.6.10f1; HDRP removed | project already upgraded on the lead machine; URP only | approved |
| D-018 | 11-29 | Official pack is complete as supplied; no questions to the organizers | the four linked assets are in the repo | approved |
| D-019 | 11-29 | Keep and use `ModularFirstPersonController` for the player | team choice; risk recorded in §0.3 and §17 | approved |

### The Road Back playable branch — forestry yard and handset

The driver starts beside the stationary wreck with an inspection torch. At the washout the driver turns around and walks back. The forestry spur leads to a chained yard gate. Inspect the lock, find the recessed maintenance ladder, climb, and drop inside. The empty battery bay holds a receiving handset. The driver carries the fuse and cable through the culvert, lookout and station, then sends the SOS from the powered dispatch desk and meets rescue at Checkpoint 3.

Tab opens the field kit. Click a tool to equip it and use the primary button to operate it. Pickup, fuse recovery, cable recovery and the west-door latch queue four silent, captioned calls from the player's own voice. The handset keeps its transcript through checkpoint retries. The rescue operator responds on the dispatch set. The Road Back Windows build has its own entry under Tools > FWF > Build.
