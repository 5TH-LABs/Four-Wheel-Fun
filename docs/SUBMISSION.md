# Last Signal: The Road Back

**Supporting document** · Team Four-Wheel-Fun
GAMORA Gaming Buildathon (SESA × IEEE Student Branch, University of Kelaniya) · Topic: **Last Signal**
Unity 6 (6000.6), URP · Windows 64-bit · single player, offline

## 1. Game overview

A small boat dies in a storm, steers for a light on the cliffs and hits the reef. You wake on the island's
shore, climb to the coast road and find a crashed station Jeep. Its handset speaks in your own voice.
A dog barking up the road becomes your companion. Sneak past the Butcher who patrols the compound, collect parts, restore power, repair the Jeep and send the signal.
A voice calls you back to the shore, the brakes fail, and you wake where you started: it is a time loop.
This time, answer the right voice, light the beacon and be found.

It is a first-person psychological mystery with stealth and no combat. A run is designed to take 10 to 20
minutes.

**Loop 1:** shore → wrecked Jeep → follow the barking to a Labrador at the road-closed barrier → something
in the woods spooks it, so follow it back and down the forest trail → ladder into the yard → walkie-talkie
and crate puzzle (fuse) → ravine (cable) → generator, then run and latch the radio room → battery → fit it to the Jeep and drive to the foot
of the station → walk up and fit the Jeep's radio into the desk → a voice says "come to the shore" → the
brakes fail on the way down.

**Loop 2:** use what you learned. Take the spare battery by the wreck, drive straight up, tune the correct
band, route the five tower relays and light the beacon. The coast guard answers: "SIGNAL RECEIVED".

### How it meets the topic

| Requirement | In the game |
|---|---|
| Explorable island | Shore cove, coast road, compound, ravine and relay tower, with sea on the open sides |
| Challenge | A stalker enemy (the Butcher), wind gate and ravine hazards, crate, generator, radio and relay puzzles |
| Companion | A Labrador you find early in the first loop stays with you through both loops, leads toward the next objective and waits if you fall behind |
| Item collection and interaction | Walkie-talkie, felling axe, fuse, power cable, medic packs, battery, Jeep radio |
| Survival | Three hits; captures, falls and mistakes cost one, and medic packs, which glow in the dark, restore them. At zero you restart from the last checkpoint with collected items kept |
| Restore communication | Power the station, repair the desk radio, tune and transmit, light the beacon |
| Clear ending | The loop twist, then the rescue ending in the second loop |

## 2. Setup

### Play the packaged game

1. Unzip the game folder anywhere. Keep all the files together.
2. Run `RoadBack.exe` (the download is about 870 MB zipped and 1.6 GB unzipped). If Windows SmartScreen appears, choose **More info → Run anyway**.
3. No installation or internet connection is needed.

You need a 64-bit Windows 10 or 11 PC with a keyboard and mouse. Headphones are recommended. If the frame
rate is low, choose a lower graphics preset under **Settings**.

### Open the project in Unity

1. Install Unity **6000.6.12f1** (the project's version; the packaged game was built with 6000.6.10f1) with Windows Build Support.
2. Unzip the project and open its folder from Unity Hub. The first import takes several minutes.
3. Open `Assets/_Project/Scenes/RoadBack_Graybox.unity` and press Play.
4. To build, use **Tools > FWF > Build > The Road Back (Windows 64-bit)**.

## 3. Controls

| Key | Action | Key | Action |
|---|---|---|---|
| W A S D | Move | Mouse | Look |
| Shift | Sprint | C / Ctrl | Crouch |
| Space | Hop a low log; brake in the Jeep | E | Use, read, transmit |
| Left click | Use the held tool | Tab | Field kit (torch, handset, tools) |
| R | Raise the walkie-talkie | Wheel, Z / X | Tune the walkie-talkie |
| M | Phone map | J | Journal |
| V | Wipe rain from your eyes | Q | Knock on a crate |
| A / D, W / S | Tune the desk radio | 1 to 5 | Choose switches, clamps and bolts at a workbench |
| Esc | Pause, close, step back | | |

## 4. Technical features

- **Stalker AI:** the Butcher is a state machine on a NavMesh that senses by sight (a vision cone with line of sight) and
  by hearing (noise from the player, which heavy rain masks).
- **Hands-on puzzles:** 3D interactions for the padlock, generator breakers, battery clamps, radio bolts,
  radio tuning and tower relays.
- **Weather:** a rain cycle that affects stealth, a lightning storm, fog, and a custom URP Render Graph pass
  that splashes rain on the player's eyes until wiped.
- **Dialogue and sound:** prominent lower-third typewriter subtitles with sequential queueing, procedural radio static vs. dead-clean Mimic audio cues, and ambient captions on by default; the handset rings until a call is answered, music follows the story, and a heartbeat fades in during a chase.
- **Companion dog:** an animated Labrador that barks until you find it, then leads the way, looks back and waits, follows during calls and puzzles, rides in the Jeep and rejoins after climbs and checkpoint restores. An on-screen marker shows its direction and distance.
- **Interface:** UI Toolkit screens, a health, stamina and compass gauge, a phone map with no signal, a field kit and a journal.
- **Accessibility and safety:** photosensitivity notice, reduce effects, reduce camera motion, captions,
  field of view, mouse sensitivity and separate volume settings.
- **Performance:** graphics presets, upscaling options, object pooling, vegetation culling and capped
  texture sizes.
- **Testing:** automated tests for the game rules and project health. On the submitted code, all 198 EditMode
  tests pass. The PlayMode tests were not re-run after the final medic pack, sound and companion dog changes.

### Architecture

The game is one scene. `RoadBackState` is the single source of truth: story flags only move forward, and
the other systems react to its events.

```mermaid
flowchart LR
    Player[Player controller] -->|noise| State[RoadBackState]
    Things[Interactables and hazards] -->|progress, damage| State
    Rain[Rain cycle] -->|masks noise| State
    State -->|events| HUD[HUD, field kit, voice]
    State -->|damage, checkpoint| FX[Screen effects]
    State <-->|noise, capture| AI[The Butcher]
    AI --> Nav[NavMesh]
```

### Stalker behaviour

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Patrol
    Patrol --> Investigate: hears noise
    Patrol --> Pursue: sees player
    Investigate --> Pursue: sees player
    Investigate --> Patrol: finds nothing
    Pursue --> Search: loses sight
    Search --> Pursue: sees player
    Search --> Investigate: hears noise
    Search --> Patrol: finds nothing
    Patrol --> YardApproach: generator starts
    YardApproach --> Pursue: reaches the yard
```

He stays inside set territories around the ravine and the station yard. Story moments add a scripted door slam
and a withdrawal.

### Design decisions

| Decision | Why |
|---|---|
| First person | A closer, more uneasy view, and no player body to animate |
| Stealth without combat | Tension comes from watching and timing |
| Rain masks footsteps | Weather the player can read and use |
| A phone map with no signal | Orientation without objective markers, and a reason to need the radio |
| Captions on by default | The story works without sound |
| Typewriter subtitles instead of generated voices | The generated voices sounded unnatural; subtitles with radio sound feel more grounded |
| A scripted Jeep drive | Delivers the climb and the crash reliably |
| No flashing, and a "Reduce effects" option | Photosensitivity safety |
| Time-loop ending | Turns the helpful voice into the twist |
| A companion dog | Makes the route readable without taking control from the player |

### Challenges and how we solved them

| Challenge | Solution |
|---|---|
| Every capture sent the player back to a checkpoint, so the three-hit health bar was never felt | A hit now costs one health and leaves you standing; only an empty bar restarts from the checkpoint |
| The stalker could appear twice, clip into rooms and wander out of his area | One Butcher, bounded patrol territories, doors that block his path and recovery when he gets stuck |
| The storm's lightning flickered quickly enough to be a photosensitivity risk | Capped at about 1.2 pulses a second and two per strike; reduced camera motion gets one slow swell |
| In playtests the two roads looked broken, and the radio and keys were never explained | A new road link, a station log that explains the radio, and one-time key prompts |
| Medic packs could not be found on the unlit road | Each pack has a small, slow glow that goes out when it is taken |
| Four people were merging changes into one scene | Features such as the scare beats are created by code at run time instead of being placed in the scene |

## 5. Known limitations

- No save system: closing the game starts the story again. Only settings are remembered.
- Keyboard and mouse only, with no gamepad support or key rebinding.
- English only.
- The submitted build is for Windows only.
- The frame rate can drop in dense woodland and heavy rain on weaker PCs.
- The organizer bridge and radio models came without textures, so they use flat colours.
- The Jeep drive is a scripted sequence, not free driving.

## 6. Team contributions

| Member | Contributions |
|---|---|
| Tharindu | Project setup and integration, level grey-box, player, story and loop structure, UI screens, phone map, screen effects, intro art |
| Bavindu | Radio and tower prototype, graphics settings and performance, safety and title screens, animated stalker, shore start and route polish, companion dog |
| Raheema | Road Back scene and environment art, field kit, puzzles and 3D mini-games, Jeep HUD, dog encounter, music, sound and subtitles, playtest guide |
| Thumindu | Lighting and atmosphere (fog, darkness grade, lightning storm, torch light, lighting calibrator), scare beats, health and medic packs (with their glow), health and compass gauge, chase heartbeat, handset ring, station circuit plate |

## 7. Assets

### Organizer-provided

All of these are used in the playable game.

| Asset | In the game | Changes |
|---|---|---|
| Bridge | Ravine crossing | Flat colours (no textures supplied), colliders added |
| Power cable (Quixel Megascans `vgyiea1aw`) | The cable that restores power | Textures resized |
| Wooden crate | Camp crate puzzle | Rescaled, texture channels packed |
| Radio kit | Station radio, handset, walkie-talkie and desk props | Flat colours (no textures supplied) |

The organizer delivery did not state authors or licences for the bridge, crate and radio kit.

### Self-sourced

| Source | Used for | Licence |
|---|---|---|
| Unity Asset Store: Free Scavenger (261065), Simple Water Shader URP (191449), Low Poly Environment Nature Free (187052), Realistic Tree Pack 1 (229716), POLYGON Sampler Pack (207048), Terrain Sample Asset Pack (145808), Particle Pack (127325), Yughues Free Ground Materials (13001) | Characters, environment, water, effects | Unity Asset Store EULA |
| Unity Asset Store: Modular First Person Controller (189884) | Not used by the game (see section 8) | Unity Asset Store EULA |
| [Poly Haven](https://polyhaven.com/) models, textures and sky | Environment | CC0 1.0 |
| mint.gg road-works models | Crashed car, shed, shack, container | CC0 |
| Gazebo model library vehicles (credits Nate Koenig, OSRF) | Hatchback, pickup, SUV | Not verified |
| Scene kits with Poly Haven textures | Shelter, tower, bridge and other set pieces | Textures CC0; model authorship not recorded |
| Team Blender and Python work | Inspection torch, handset, workbench, gate, masonry, puzzle props, interface textures | Own work |
| Labrador model (supplied base mesh, team-made animations) | Dog encounter and companion | Base mesh source not recorded |
| Black Ops One font (Google Fonts) | Interface | SIL Open Font License 1.1 |
| "Dase Angana Chandunu" (Maneth ft. Rashod Dewmin Perera) | Music on the wreck radio | Not verified |
| Music tracks (menu, game, chase, ending) | Soundtrack | Not verified |
| Sound effects, including Freesound community clips | Equip, door, generator, helicopter | Not verified |
| Heartbeat and ringtone clips | Chase and incoming call | Not verified |

The full per-file register is in the project at `docs/ASSETS.md`.

## 8. AI usage and pre-existing work

- **Code and documents:** we used AI coding assistants for code, tests, Blender scripts and documents.
- **Images:** the safety-notice background was generated with **Google Gemini**.
- **Pre-existing work:** the repository was set up on November 15, before the build window, with project
  configuration, editor tools, tests and the third-party Modular First Person Controller. The submitted
  game scene does not use that controller; player movement and interaction use code written during the jam.
