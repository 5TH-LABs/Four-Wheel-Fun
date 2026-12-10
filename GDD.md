# Game Design Document — LAST SIGNAL

> **This is the contract.** Agents follow it; change it here first.
> **Build order is law:** MVP → polish → extras (§14). Nothing from a later stage starts before the earlier gate passes.
> The design direction in §19 is approved. Numbers are first guesses; playtests tune them.
> Sources: the official topic PDF *"Last Signal"* (amended version of 2026-11-29, kept out of git) and the rulebook at <https://gamora.sesa.lk/#rules> (re-read 2026-11-29; the organizers' latest word wins).
> **PDF amendment:** the only text change is that the page *"Core Requirements (Minimum)"* was removed. We keep every row in §0.1: the rulebook still makes the official assets mandatory, and the rest is cheap to meet (see 0.3).

| | |
|---|---|
| Jam | **GAMORA** Game Buildathon (SESA × IEEE SB, University of Kelaniya) · topic **Last Signal** |
| Window (Sri Lanka time) | Build starts **Nov 29, 12:00** · submission closes **Dec 10, 23:59** (extended) |
| Team | Tharindu · Thumidu · Raheema · Bavindu (§15) |
| Engine / targets | Unity 6000.6.10f1 URP · **Windows64** (submission build) + **WebGL** |
| Goal | **Win.** Reach the finalists, then take the Dec 17 live final |
| Status | v2, approved · last updated 2026-11-29 |

## 0. Contest requirements (check before every merge to `main`)

### 0.1 Mandatory — missing one risks the entry
| Requirement | How we meet it | § |
|---|---|---|
| Single-player, playable offline | No network code; packaged Windows build | 13 |
| Explorable island | The Road Back: you wash up in a shore cove, climb to the coast road and explore the compound; sea on the open sides | 8 |
| Meaningful challenge (puzzle, hazard or enemy) | The Butcher, wind gate, ravine, crate and radio puzzles | 5 |
| Item collection and interaction | Walkie-talkie, felling axe, fuse, power cable | 5 |
| Survival and resource collection (topic story) | 3-hit health; collect parts to power the station | 5 |
| Communication-restoration objective | Power the station → tune the radio → loop 2: route the tower relays and transmit to the mainland | 4 |
| Clear, successful ending | Loop 1 ends "Distress signal sent" with the twist; loop 2 ends "SIGNAL RECEIVED": the coast guard answers, helicopter at dawn | 4 |
| **Meaningful use of the official organizer asset pack, in the playable game** | `OC_WalkieTalkie` (the held walkie-talkie), `OC_HandRadio`, `OC_Crate`, `OC_PowerCable`, `OC_Radio`, `OC_Bridge` | 8 |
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
2. **Pre-existing code (settled, D-019, audited Dec 10):** the repo was set up on Nov 15 with project config, editor tools, tests and a third-party first-person controller (`Assets/ModularFirstPersonController`). Static GUID & script audit confirmed **`RoadBack_Graybox.unity` (the only shipped scene in Build Settings) has zero references to `ModularFirstPersonController`** — the playable game runs 100% on custom-written `RoadBackPlayerController.cs`. The third-party folder remains only for the parked, unshipped legacy `Features/Player` prototype and is disclosed transparently in `docs/ASSETS.md` and `docs/SUBMISSION.md`.
3. **Submission format:** Google Drive folder (rulebook) or public GitHub link (site FAQ)? *Keep the repo private:* asset licences may forbid redistribution.
4. **Finalists:** top 5 (rulebook) or top 6 (FAQ)?


## 1. Pitch
**Last Signal: The Road Back.** A small boat dies in a storm, steers for a light on the cliffs and hits the
reef. You wake on the island's shore, climb to the coast road and find a crashed station Jeep, hazard light
still clicking. Its handset speaks in your own voice. Sneak, collect, restore power, repair the wreck, drive it up
and send the signal. A voice calls you to the shore; the brakes fail and you crash where you found the wreck.
Wake again. This time answer the right voice, light the beacon and be found. First-person psychological
mystery and stealth. No combat.

## 2. Pillars
1. Watch, then move. 2. Trust the voice. 3. Unsettling, not supernatural gore.

## 3. Player experience
10–20 minutes. Believe you are escaping; learn at the end you have been following yourself.

## 4. Core loop
1. Four illustrated intro cards (engine dies, storm, the light on the cliffs, the reef), then a cut to black; skippable. Wake on the shore, climb
to the road and the Jeep wreck. 2. The road bends back to the wreck. 3. Locked gate with a warning
sign; climb the ladder. 4. Camp: walkie-talkie, deduce the right crate, fuse; the axe can cut open the main gate. 5. Cross the ravine,
take the cable. 6. Station: fuse + cable, start the generator, run, latch the door. 7. The desk radio is gutted and
needs a car radio. A battery sits at the station; taking it opens the way out and keeps the Butcher away for the
errand. 8. Walk back to the wreck (the only Jeep), fit the battery, get in. A scripted third-person drive follows the
coast road and parks at the foot of the switchback below the station; the station's east door opens, so you walk up
(D-053). 9. Pull the Jeep radio, fit it into the desk, tune and send. A mimic
voice answers: "Come to the shore." Nothing else happens yet, and nothing points at the tower. 10. Drive down: the
speedometer replaces the gameplay widgets and captions stay visible. Mid-drive the brakes fail (Space bottoms the
pedal out, BRAKES appears, speed keeps rising); the Jeep hits the barrier and stops exactly where the wreck was
found. Black out, then the twist card; wake on the shore (D-036, D-038).
11. Loop 2 (last signal): a spare battery lies under the tarp by the wreck (the loop-1 station log says so). Fit it
and drive straight up. Pull the radio and fit it into the desk; the Jeep's power runs the desk, so no fuse, cable or
generator errand. The correct band answers: "Light the beacon so we can get your coordinates." Climb the tower, route
all five relays, light the beacon. The coast guard answers, helicopter at dawn, "SIGNAL RECEIVED". The mimic band
still hurts in loop 2.

## 5. Mechanics
| Mechanic | Rule |
|---|---|
| Move | Walk, sprint (stamina), crouch/crawl, hop a low log |
| Use | One key, one prompt |
| Health | 3 hits: capture, ravine fall, gate strike, wrong crate, transmitting on the mimic carrier. A hit never moves you; at 0 the run ends and you restart from the last checkpoint with a full bar. Three spent runs end the loop and you wake at the car (D-049) |
| The Butcher | One stalker, on the ravine and station. Sight cone and noise; rain masks steps |
| Checkpoints | Wreck, camp, cable shed, generator |
| Medic packs | Four along the route, one beside the Jeep at the start and one near each later checkpoint. Each is lit by its own small glow so it can be found in the dark, put out when taken (D-054). Taken into the field kit (Tab) and opened there; each fills the whole health bar (D-049) |
| Walkie-talkie | Captioned calls at each story step, and a tunable band (146–158 MHz) of clues and traps while it is held up; `RadioStations.cs` |
| Wreck respite | An optional seat on the bonnet with the cab radio, a limited camera view, and a single Exit button. The gameplay HUD is hidden while seated. |

## 6. Controls
WASD move · mouse look · Shift sprint · C/Ctrl crouch · Space hop · E use · J journal · M phone map · V wipe your eyes · Esc pause.
Keyboard and mouse only.

At the wreck, E uses the cab radio switch or takes a seat on the bonnet. While seated, hold the right mouse button and move the mouse to look around. Click Exit or press Esc to stand up.

## 8. Level
One scene, `Assets/_Project/Scenes/RoadBack_Graybox.unity`. Story objects live under `FWF_Story`, recreated by
**Tools > FWF > RoadBack > Apply story layer** (safe to re-run; do not hand-edit under that root).
Never run "Build Graybox Scene": it replaces the whole scene.

## 9. UI / UX
UI Toolkit: `Features/RoadBack/UI/Resources/` (`RoadBackUI.uxml` layout, `RoadBackUI.uss` look).
Screens, in launch order: safety notice (5 s, skippable) · studio logo (10 s video, skippable) · press to start (blinking
amber "click to start" with a rare glitch; any key or click) · title · intro cards · wake-up · HUD · note · radio · journal · pause · controls · settings · credits · ending.
**Wake-up** (D-027): every time you wake on the island (after the intro cards, after a death, at the start of a loop)
your eyes blink open from black while you lie on your back looking up into the rain, then you sit up and stand
(~4.4 s, no control, captions stay). Reduce camera motion keeps the blink only, already standing.
Settings include **Upscaling** (Off / DLSS / FSR): DLSS on NVIDIA RTX cards, FSR on other desktop GPUs, plain lower resolution (On) in the browser. DLSS adds about 55 MB to the Windows build.
**Vitals gauge** (D-048): health and stamina read together on one narrow salvaged-metal plate in the bottom-left
corner of the gameplay HUD, stacked above the posture badge and the key hints that already live there — a compass
dial showing the direction the player faces (N…NW) and the heading in degrees, and beside it the health and
stamina bars stacked in their wells, each running the full width of the plate with a percentage at its end. The
bars carry no written tag: red is health, amber is stamina, the same two colours the rest of the HUD uses. Built
from the same ui_plate frame as the badges and the same ui_well track as the other bars. Presentation only: the health
model, stamina drain and recovery are unchanged. The health bar is divided into one segment per hit left, and at
one hit from death it fades slowly between two reds at 0.5 Hz, holding a steady darker red under reduce effects
(D-015).

Text ≥ 18 px at 1080p; never colour alone; captions on by default; **Reduce effects** removes camera shake and keeps the rain in the eyes still and gentler.
The menu uses its own score. The game music starts on the first opening card, crossfades into the Butcher track during an active encounter, and gives way to the rescue track after the coast guard reply in loop 2. Rain leads the mix wherever it is active.
**Heartbeat** (D-051): while the Butcher is chasing, the player's own heartbeat loops under the mix — one lub-dub,
fading up over 0.6 s as he starts after them and away over 2.2 s once he has lost them. It is the one cue that
says "he has seen you" without a caption, and it reads off the same chase state that swaps the score to the
Butcher track, so the two never disagree. 2D, under the SFX volume, held where it is while paused.
Rain gets in the eyes: soft, irregular splashes and an edge film that bend and blur the view, more when looking
up, none under a roof; a blink (automatic, or V) sweeps them away. A hit darkens the screen edges red in one
slow fade; a new checkpoint shows "Checkpoint saved".
**Handset ring** (D-052): a waiting call rings on a loop until it is answered — the tone carries its own pauses
between rings, so it simply loops rather than being retriggered on a timer. It stops the moment the call is
taken, and holds quiet while paused, in a modal panel, while climbing or with the Butcher about. The ring has its
own source so the handset is free to play the call itself.

Driving (D-036): third-person camera, speedometer bottom-left, brake warning; the gameplay HUD is hidden.

## 13. Technical
Unity 6000.6.10f1, URP, Input System. Windows64 offline build is the submission; WebGL is secondary.

## 14. Scope
In: the loop above. Only if supplied: Labrador easter egg, comic art, voice audio.
Out: combat, more mini-games, gamepad, save slots.

## 15. Team
Anyone may work anywhere; say so in chat before editing the scene. The island build's `Main.unity` was removed (D-025); `RoadBack_Graybox` is the only game scene.

## 18. Playtest and submission
Windows build on a clean PC · full run to the ending and into loop 2 · 5-minute video · supporting document
(list every asset source in `docs/ASSETS.md`, and disclose AI assistance) · upload and check the link signed out.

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
| D-020 | 12-07 | Ship "The Road Back" (time-loop story) instead of the island build | it has a playable route; 2 days left | approved |
| D-021 | 12-08 | M raises a left-hand phone with a heading-up map: paths, player as a blue dot, "NO SIGNAL"; no place names, no objective marker | orientation without pointing the way | approved |
| D-022 | 12-08 | The wreck has a cab radio switch and an optional bonnet seat | give the player a quiet moment before continuing down the road | approved |
| D-023 | 12-08 | Rain in the eyes as soft refracting splashes with a blink or V wipe; replaces round screen drops | drops looked like stickers, not water | approved |
| D-024 | 12-08 | One Butcher only; patrol sketch (hold Q) removed; zone puzzles replace it | the sketch felt unnecessary | approved |
| D-025 | 12-08 | Remove the unused `Main.unity` (parked island build) and `SampleScene.unity`; build settings hold only `RoadBack_Graybox` | not shipped; keeps the build and smoke tests to the real game (history keeps both) | approved |
| D-026 | 12-08 | Story follows the PDF: boat crash → wake on the shore → one vehicle (the station Jeep from #24 is also the wreck) → loop 1 ends with the Jeep luring your own boat onto the reef → loop 2 "last signal": beacon dark, 3-relay tower puzzle, mainland reply, "SIGNAL RECEIVED". Shore cove built by Tools > FWF > RoadBack > Build shore cove and start (lowers terrain, trims the west road skirt, replaces the x = 3 road wall with cove bounds). Cut: tally plate, fog fold, Past Self, second ending | the PDF promises an island, a crash, and a rescue signal that gets through | approved |
| D-027 | 12-09 | The phone shows SIGNAL FOUND: 1–2 of 4 bars after the SOS, 2–3 when the mainland answers (amends D-021) | the player sees that the radio work reached someone | approved |
| D-028 | 12-09 | The relay tower stands in a walled annex behind the radio room with a spiral staircase you walk up and down like any ground (Far Cry 3 / Firewatch style); a gate at the foot opens once the SOS is answered. Replaces the fade-and-teleport ladder. Built by Tools > FWF > RoadBack > Build tower stairs | the tower foot could not be reached, and a climb you walk gives the finale its height | approved |
| D-029 | 12-09 | The walkie-talkie is held up (R) in the left hand in place of the torch, and is tuned by hand across clue and trap stations | light against information is a real choice | approved |
| D-030 | 12-09 | Mimic stations come through clean; real ones always carry static. Lingering on a mimic makes noise the Butcher hears, with no direct damage | traps that can be learned by ear (also written on screen) | approved |
| D-031 | 12-09 | The desk radio is a continuous dial: the rescue figures are pieced together from the log and the walkie, and a drifting carrier must be held (replaces channels A/B/C) | tuning now decides the outcome | approved |
| D-032 | 12-09 | The crate puzzle needs two clues: painted rings and straps, a torn tag and the walkie. Nothing else may tell the crates apart (replaces the named symbols) | the old tag named the answer | approved |
| D-033 | 12-09 | A felling axe inside the yard breaks the chain on the main gate from the inside in three loud blows; the gate stays open as a second way in and out. The ladder is still the only first way in | the user asked for the axe to open the chained entrance and give a second exit | approved |
| D-034 | 12-09 | Front end: warning → studio logo still → press-to-start art → title → intro cards (the two startup videos are replaced by stills); every wake opens with an eyelid blink and a stand-up from lying in the wreckage | the team's logo and art; standing up sells "you survived a crash" | approved |
| D-035 | 12-09 | Studio logo is the team's video again; press-to-start uses the storm tower art with a UI Toolkit prompt (supersedes the stills in D-034; the glitch is off with reduced camera motion) | the team wants the animated reveal | approved |
| D-036 | 12-09 | Loop 1 ends in a scripted, on-rails Jeep drive seen in third person (exception to D-002), with a speedometer and failing brakes. No free driving | the wreck becomes visibly your own doing; free driving does not fit the deadline | approved |
| D-037 | 12-09 | Loop 2 Jeep shortcut: loop-1 knowledge reveals a spare battery; fit it, take the cab radio to the station. The 3-relay puzzle stays | loop 2 should reward what you remember | approved |
| D-038 | 12-09 | The wreck is the only Jeep. Both loops power it, drive it up and move its radio into the station desk; loop 1 ends with the mimic reply and the crash back at the wreck; the beacon is lit only in loop 2. Replaces the parts order in D-037 | the team's story: you caused the wreck you found | approved |
| D-039 | 12-09 | The forestry compound (front brick wall, locked gate, ladder) and `Pack28_Crouch_Only_Blockade` are concealed from the first frame by weather, never by switching the asset off: every renderer and collider stays as the Pack passes left it, and a world-anchored fog curtain stands in front of each, so closing in does not reveal them. Reveal trigger chosen in D-055 | the wall sat on the skyline from the wreck and gave the gate away before the road led there; hiding renderers made the structures vanish instead of fogging over | approved (see D-055) |
| D-040 | 12-09 | The Road Back is graded darker, ambient harder than the sun (sun 0.36, ambient 0.17, fog colour dropped to match) so the torch and the flashes are the light that matters, and it carries a live storm: lightning on a random interval with a randomised multi-pulse flicker, and one of three recorded claps after a random 1.6-9 s gap, its volume set by that gap so distance reads. A flash lights the fog colour too, but never more than 45% of the way to white, and the fog returns to the weather's own colour when the flash ends | the scene was flat and the weather was silent; the storm sells "Last Signal" without new art. The lift cap and the restore exist because an uncapped, self-sampling lift bleached the whole scene white a strike at a time | approved |
| D-041 | 12-09 | Darkness is graded with an in-game calibrator (F9, editor and development builds only) rather than by editing numbers blind: sliders for the sun grade, the ambient fill and the fog colour, applied live, with the values printed to paste back into the code. Nothing is saved — the code stays the source of truth so everyone gets the same scene | night lighting cannot be judged from the inspector; the only real question is whether the road still reads by torchlight while you walk it | approved |
| D-042 | 12-09 | Harder survival-horror mini-games across both loops: randomized 3-stage camp crate encounter (knock test, 3-tumbler rotary padlock, pry tension bar), walkie drift + mimic hijack, axe timed link strike, variable shed bell wind-up + steady tin-tag hold, windowed wind-gate wedging, generator amperage breaker balancing (12A), dispatch dual-knob (frequency + gain) with storm gusts, journal torn-edge alignment, loop 2 battery terminal wiring + 3-bolt radio extraction, and 5-switch/5-lamp coupled tower relay matrix with storm surges | make every puzzle tense, tactile and non-trivial | approved |
| D-043 | 12-09 | Strictly one Butcher (remove disappearing decoy glimpse), bounded Ravine and Station Yard patrol territories, carving NavMeshObstacles on locked doors/gates and crouch-only tunnels, headroom/path/stuck guards, active cover-checking search, and periodic guttural growls | eliminate duplicate/vanishing Butcher, room/tunnel clipping, and out-of-zone wandering | approved |
| D-044 | 12-10 | The Labrador stays with the castaway through both Road Back loops. From the shore it leads a short distance toward the next available objective, looks back and waits if the player falls behind, and follows during calls, puzzles or exploration. Loop 1 retains the yellow barricade greeting and warning bark. Loop 2 starts with the spare battery under the tarp. The dog accompanies Jeep rides and rejoins the player after climbs and checkpoint restores. | Make the route readable while keeping the dog present and its barks tied to its location. | approved |
| D-045 | 12-09 | Full 3D diegetic mini-games overhaul replacing all flat UI panels, sliders, and HUD progress bars with 16 custom weathered post-apocalyptic PBR Blender 3D props (`CrackedChainLink`, `RotaryPadlock`, `RustedPryBar`, `YardChalkPlate`, `WalkieDialAssembly`, `SpringBellCrank`, `TinTagTwine`, `HeavyTimberWedge`, `GeneratorBreakerBox`, `DispatchShortwaveRadio`, `TornNoteHalves`, `CarBatteryAndClamps`, `JeepDashRadioAndBolts`, `SteelBoxWrench`, `RelaySwitchBox`, `MainlandTransmitterUnit`) dressed in 6 shared 1024×1024 URP PBR material sets (`_Albedo`, `_Normal`, `_MetallicSmoothness`) + 7 aged dial/gauge/note textures, powered by live in-world props and `RoadBack3DWorkbench` close-up raycast interaction | eliminates flat UI overlays in favour of tactile survival-horror hardware you physically aim at, spin, lever, ratchet, wire, and read in the flashlight beam | approved |
| D-046 | 12-09 | Four scripted scare beats, each one something the world could actually have done: the blockade settles as you clear the crouch gap, a scripted strike prints a post-and-tarp silhouette on the compound fog, the radio room door slam gets a second blow and a held silence, and the walkie shriek finally makes a sound. None costs health, all caption themselves, all hold while paused, all fire once and never re-arm. Only the door slam is the Butcher; the two road beats are the world, because line 101 keeps him on the ravine and station and a figure on the coast road would imply he is in two places at once | the route was tense but never startled anyone, and the rubric rewards intensity. Built as runtime triggers rather than scene objects so four people merging one scene do not pay for it | approved |
| D-047 | 12-09 | Lightning is capped at one pulse per 0.85 s (1.2 Hz) and at two pulses per strike, and reduced motion gets a single slow swell instead | the storm shipped with 2-4 pulses 0.04-0.19 s apart, a 2.5-8 Hz strobe, and honoured no motion preference. D-015 bars flashing and the lookout lamp dip already documents 1.2 Hz as the house standard, so the storm was simply in breach | approved |
| D-048 | 12-10 | Health and stamina share one narrow plate with a compass dial, in the bottom-left corner of the HUD above the posture badge and key hints, with untagged full-width bars read by colour and percentage, drawn from the HUD's own plate and well frames | the two readouts sat apart (a label in the objective card, a bar bottom-left) and neither told the player which way they were facing. A first pass drew it as a wide winged emblem, which read as a fighting game and took the whole width; the plate keeps the three readings together and still looks like salvaged kit | approved |
| D-049 | 12-10 | A hit costs one health and leaves you standing. An empty bar ends the run and restarts it from the last checkpoint with a full bar; three spent runs end the loop and you wake at the car. A stalker hit is followed by 2.5 s in which another stalker hit is shrugged off and the stalker loses you; the world (ravine, gate, crate, mimic carrier) is never graced. Four medic packs along the route go into the field kit and fill the bar | every capture used to yank the player back to a checkpoint, so one touch read as a death and the 3-hit bar in the GDD was never felt. Hits now have weight of their own, and the packs give the health bar something to spend | approved |
| D-050 | 12-10 | Remove all 58 ElevenLabs TTS voice clips and replace spoken audio with a prominent, Genshin-inspired lower-third typewriter subtitle banner (unified warm-gold nameplate, thin centered divider, `27px` ivory text, smooth fade-in, strictly sequential non-overlapping queue) across gameplay dialogue, opening comic cards, and walkie intercepts. Real vs. Mimic lines share identical spoiler-free subtitle colors and neutral speaker tags; audio cues (crackling storm static + squelch clicks + organic cadence for real signals vs. abrupt dead-clean silence + glassy carrier hum + uniform cadence for Mimic) and the 3D hardware LEDs (flickering amber vs. steady green, hinted in Handset Call 1) carry the distinction | ElevenLabs clips sounded unnatural and robotic; stylized typewriter subtitles with grounded radio SFX feel more atmospheric, shrink the audio footprint, and keep dialogue unmistakably noticeable without spoiling the Mimic twist | approved |
| D-051 | 12-10 | A looping heartbeat fades in while the Butcher chases and fades out when he loses the player, driven by the HUD's existing chase state | the chase had music and captions but nothing bodily; the player could not tell by ear alone that they had been seen, and a one-shot sting would not carry a chase that lasts | approved |
| D-052 | 12-10 | The handset rings on a looping tone until the call is answered, on its own audio source, falling back to the shipped clip when no ring is set on the component | the ring slot had been left empty since it was added, so a waiting call announced itself only with a blinking LED and a line of text | approved |
| D-053 | 12-10 | In both loops the Jeep follows Old through road and a new link to RescueRoad and parks at the foot of the switchback descent; parking opens the station's east door and checkpoint barrier. The station log explains how to hold the desk carrier, and one-time prompts teach R (walkie) on pickup and M (phone) at the wreck | playtest: the two roads looked broken, and the radio and keys were never explained | approved |
| D-054 | 12-10 | Each medic pack carries its own small point light and lit panel, breathing at 0.25 Hz, put out the moment the pack is taken | a 30 cm case on an unlit night road could not be found; the scene's bloom is at zero, so emission alone would not have read | approved |
| D-055 | 12-10 | `RoadBackCompoundFog` automatically reveals the blockade and forestry compound curtains (fading out over 2 s and easing `RenderSettings.fogDensity` from start concealment down to the authored `0.042` gameplay density while retaining the calibrated dark storm fog colour) as soon as the player returns from the washout (`RoadReturned`), starts a Jeep drive, or approaches within `14 m` of either structure — and reveals immediately in Loop 2 or on post-camp checkpoint restores. `RoadBackCompoundFog` also yields fog density control whenever `ButcherFogBank` is active | with no reveal trigger wired, the fog curtains stayed opaque all game, driving density to `0.17` right at the gate/ladder, slicing a 107 m billboard quad diagonally through the woodshed/camp yard, and clobbering the Butcher's sea-fog surge | approved |

### The Road Back playable branch — forestry yard and handset

The castaway wakes in the shore cove with an inspection torch and climbs to the stationary Jeep wreck on the road. At the washout the driver turns around and walks back. The forestry spur leads to a chained yard gate. Inspect the lock, find the recessed maintenance ladder, climb, and drop inside. The empty battery bay holds a receiving handset. The driver carries the fuse and cable through the culvert, lookout and station, then sends the SOS from the powered dispatch desk and follows the reply past Checkpoint 3 to activate the relay beacon, descend, and discover the loop.

Tab opens the field kit. Click a tool to equip it and use the primary button to operate it. Pickup, fuse recovery, cable recovery and the west-door latch queue four silent, captioned calls from the player's own voice. The handset keeps its transcript through checkpoint retries. The rescue operator responds on the dispatch set. The Road Back Windows build has its own entry under Tools > FWF > Build.

**Walkie-talkie.** R raises it in the left hand and lowers the torch: you can listen or see, not both. The wheel or Z/X tunes it (Shift for big steps) and it always hisses. Real voices break up through the static and give clues: which crate strap to trust, what the Butcher is doing, and the last two figures of the rescue band. One rule, taught on the first call: *a voice that comes through clean isn't us*. Clean voices are mimics that lie, or your own voice pleading; stay on one for a few seconds and the walkie shrieks, drawing the Butcher.

**Dispatch radio.** A dial from 150 to 153 MHz (A/D tune and creep, W/S jump, wheel, E send). The station log gives `151.6`; the walkie gives `25`. The rescue carrier at 151.625 drifts, so the needle must be held on it until the lock fills. A clean carrier on the swapped figures (151.265) locks at once: transmitting on it costs one health and draws the Butcher. Sending into empty air costs nothing.

**Felling axe.** It stands in the chopping stump inside the yard. Click to swing; the torch stays lit, clipped to the collar. Three blows on the inside of the chained gate drop the chain and open it for good, including after a checkpoint retry. Each blow is heard by the Butcher.

M raises or lowers the phone in the left hand. The map shows only on its screen: walkable paths and the player as a centred blue dot, turned to face the way the player is looking, under a crossed-out signal icon reading NO SIGNAL (which is why the player relies on the radio). Once the dispatch SOS is answered it reads SIGNAL FOUND with one or two of four bars and a caption says the phone buzzed. In the last-signal loop, when the mainland replies, the phone comes up on its own with two or three bars until the ending card. It shows no place names. It is put away while a menu or panel is open and while climbing.

### Approved encounter revision
All three camp crates carry a painted ring, a coloured strap, and a weathered rotary padlock; the winning crate (along with its markings and contents) is randomized across the three positions each run. The torn maintenance tag says the ring is broken at the **top**; the real voice on the walkie says the strap is **blue**; only one crate is both. The clean mimic voice says red, which also fits the tag. Pressing **Q** knocks on a crate lid (hollow rattle vs. dense metallic thud, emitting noise). Opening a crate runs a live-world **3-tumbler rotary padlock** (crackable by ear/feel or three yard clues; overshooting snaps loudly) followed by a **rotten lid pry tension bar** (over-straining cracks the wood loudly). Opening or snapping a wrong crate breaks its lid inward once and costs one health.

Across the rest of the route: real walkie stations drift and nearby mimics slide toward your dial; the axe chain requires three timed strikes inside a moving sweet spot (misses clang loudly at 2x radius); the optional shed spring bell is wound by holding **E** for a 3–8 s delay (over-winding snaps it early) and the tin tag requires a steady hold; the wind-gate wedge must be jammed while the gate is open (not rattling or slamming); the station generator requires isolating the yard fault, selecting Dispatch, and balancing amperage breakers to an exact **12 A** without tripping the shorted/overload circuit; the dispatch radio adds a **Gain** knob alongside storm-gust frequency drift and mimic bleed-in; the journal compares torn notes via physical edge alignment; the Loop 1 truck escape drives a cliff-road speedometer and brake-failure overlay; Loop 2 adds battery polarity terminal wiring, 3-bolt cab radio extraction, and a **5-switch, 5-lamp coupled tower relay matrix** with periodic storm surges. Checkpoint retries preserve broken crates, collected parts and routing.
