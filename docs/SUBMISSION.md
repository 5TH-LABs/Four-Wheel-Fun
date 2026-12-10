# Last Signal: The Road Back — supporting document

GAMORA Game Buildathon (SESA × IEEE SB, University of Kelaniya) · topic **Last Signal**
Unity 6000.6.10f1, URP · Windows (submission build) · single player, offline

> **Draft.** Lines marked **TEAM:** need a person to fill or confirm them. Delete the marks before submitting.

## 1. The game

A road trip ends with a punctured tyre beside a walled compound. A voice on a found handset says the
only way out is to restore the station and call for help. Sneak past what patrols the yard, recover the
parts, restore power, send the signal. Then wake beside the car: it is a time loop, and the voice is your
own, from an earlier attempt. First-person psychological mystery and stealth, with no combat.

**Route:** wreck → washout, turn back → chained yard gate and maintenance ladder → handset → crate puzzle
and fuse → culvert, lookout and cable → generator → latch the radio room → dispatch radio → relay tower
beacon → rescue → loop 2.

## 2. Controls

WASD move · mouse look · Shift sprint · C/Ctrl crouch · Space hop · E use · Tab field kit ·
hold Q sketch the patrol · J journal · M phone map · V wipe your eyes · Esc pause · F3 AI debug view.

## 3. Brief requirements

| Requirement | In the game |
|---|---|
| Explorable island | A coastal road and compound surrounded by sea |
| Meaningful challenge | Three stalkers, wind gate, ravine, crate and radio puzzles |
| Item collection and interaction | Handset, fuse, power cable, field kit |
| Survival | 3 hits; capture, falls and mistakes cost one; at 0 you wake at the car |
| Restore communication | Power the station, send on the double pulse, light the beacon |
| Clear ending | Rescue, "Distress signal sent", then the loop twist |
| Official organizer assets | `OC_HandRadio`, `OC_Crate`, `OC_PowerCable`, `OC_Radio`, `OC_Bridge` |
| Start, restart, feedback | Safety notice, title, controls, pause, checkpoints, captions |

## 4. Technical explanation

One game scene (`RoadBack_Graybox.unity`). Code lives in `Assets/_Project/Features/RoadBack/`.
`RoadBackState` is the single source of truth: story flags only move forward, and other systems react to
its events and properties.

```mermaid
flowchart LR
    Player[RoadBackPlayerController] -->|noise pulses| State[RoadBackState]
    Things[Interactables and hazards] -->|progress, damage| State
    Rain[RainCycleController] -->|masks noise| State
    State -->|events| HUD[RoadBackHUD, UI Toolkit]
    State -->|events| Kit[RoadBackFieldKit, handset calls]
    State -->|damage, checkpoint| FX[RoadBackScreenEffects]
    Rain -->|intensity, shelter| FX
    FX --> Eyes[WateryEyeController]
    Eyes --> Pass[URP Render Graph pass, WateryEyeRain shader]
    State <-->|noise, capture| AI[StalkerController x3]
    AI --> Nav[NavMesh]
```

### Stalker AI

Each stalker is a state machine on a NavMesh. It senses by **sight** (90° cone, 12 m, line of sight) and by
**hearing** (noise pulses from the player, which heavy rain masks).

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Investigate: hears a noise
    Patrol --> Pursue: sees the player for 0.7 s
    Investigate --> Pursue: sees the player
    Investigate --> Search: reaches the spot
    Pursue --> Search: out of sight for 2 s
    Search --> Patrol: 4 s, nothing found
    Pursue --> Patrol: capture, back to checkpoint
    Patrol --> ChaseApproach: generator started (story stalker)
    ChaseApproach --> DoorSlam: radio room latched
    DoorSlam --> Withdrawn
```

Speeds: patrol 1.9, investigate 3.0, pursue 4.9 m/s. Capture range 1.2 m. The bridge patrol pauses under
the beam, which the player can learn from the lookout and sketch. **F3** shows what the stalker is doing.

### Performance and platform

**TEAM:** add measured frame rate, test PC, build size and the optimisations made (graphics presets,
pooling, texture caps, LODs). Use only numbers measured on the final build.

## 5. Design decisions

| Decision | Why |
|---|---|
| First person | No player animation needed; closer, more uneasy view |
| Stealth with no combat | Keeps tension on watching and timing |
| Rain masks footsteps | Weather the player can read and use |
| Phone with a map and no signal | Orientation without an objective marker, and a reason to rely on the radio |
| Captions for every handset call, on by default | The story is readable without sound |
| No flashing; "Reduce effects" option | Photosensitivity safety |
| Time-loop ending | Turns the helpful voice into the twist |
| Ship the Road Back instead of the first island design | It had a playable route with two days left |

## 6. Challenges

- Changing direction late: the island prototype was parked on Dec 7 and the Road Back became the game.
- Four people working remotely on one Unity scene; scene and prefab merges are fragile.
- Frame rate with dense woodland and rain.

**TEAM:** add one challenge each, in your own words, and how you solved it.

## 7. Team contributions

| Member | Work |
|---|---|
| Tharindu | Project setup, level grey-box, player, story layer, UI Toolkit screens, phone map, screen effects |
| Bavindu | Radio and trace prototype, graphics settings and presets, safety and title screens, animated stalker, level fixes |
| Raheema | Road Back scene, environment models and art, field kit, audio, startup screens and comic |
| Thumidu | **TEAM:** fill in |

**TEAM:** confirm each row. Drawn from commit history; the `abdul6996` account is assumed to be Raheema.

## 8. Assets and licences

The full register is [`ASSETS.md`](ASSETS.md); paste it here for the submitted copy.
**TEAM:** it still lists licences "to confirm". Settle them, and add every new image, model and sound.

## 9. Disclosures

- **AI assistance:** AI coding assistants wrote and changed a significant share of the code, tests, Blender scripts, and documents under the team's direction. Spoken dialogue across both loops (58 clips in `Assets/_Project/Audio/Resources/RoadBack/Voices/`) was generated using **ElevenLabs** (`Eleven Multilingual v2`, voices `Callum` and `Daniel`) and post-processed via `ffmpeg`. **TEAM:** confirm any additional AI-generated art/video/music before submission.
- **Pre-existing code:** the repository was set up on Nov 15, before the build window, with project configuration, editor tools, tests and the third-party *Modular First Person Controller* (Unity Asset Store). Static scene/GUID audit confirms **the shipped game scene (`RoadBack_Graybox.unity`) has zero references to `ModularFirstPersonController`** — all shipped player movement, crouch/crawl, stamina, and interaction run 100% on custom-written `RoadBackPlayerController.cs` authored during the jam window (`Assets/ModularFirstPersonController` remains only in the unshipped legacy `Features/Player` prototype folder).
