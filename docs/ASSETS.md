# Asset register

Every third-party asset in the repo (rulebook: disclose sources, comply with licences).
Add a row in the same PR that adds an asset. Copy this into the supporting document before submission.

## Official organizer assets (received 2026-11-29)

Mandatory: they must appear in the **playable game**. Use the `OC_*` prefabs in
`Assets/_Project/Art/Official/<folder>/Prefabs`. See them together in `OfficialAssets_TestScene`.

| Folder | Original file (SHA-256, first 12) | Prefabs | What was changed | Source / licence |
|---|---|---|---|---|
| `Bridge` | `bridge.fbx` (`0d922c4239bf`) | `OC_Bridge` (6 × 11 m, with water and earth mounds) | Flat URP colours; colliders on deck, earth and bucket | **Licence not stated.** Blender export |
| `PowerCable` | `power_cable_vgyiea1aw_high.zip` (`7abb82bd35a4`) | `OC_PowerCable` | 4K maps resized to 1024; only colour, normal, AO and roughness kept | File data identifies Quixel Megascans asset `vgyiea1aw`. **Licence to confirm** |
| `Crate` | `wooden-crate-low-poly-pbr.zip` (`67ccbb4bf621`) | `OC_Crate` (scaled from 0.24 m to 0.8 m) | Metalness + roughness packed into one mask | **Author and licence not stated** |
| `RadioKit` | `source.zip` (`d9f8818ff99d`) | 13 prefabs: `OC_Radio`, `OC_Ampfilter`, `OC_HandRadio`, `OC_Telephone`, `OC_Headphones`, `OC_HeadphonesHolder`, `OC_RadioBattery`, `OC_WalkieTalkie*` | Flat URP colours; original pivots kept | **Author and licence not stated** |

Not in the delivery (flat colours are used instead, GDD D-018):
- Bridge textures: `Bridge_BaseColor.jpg`, `Bridge_Normal.jpg`, `Bucket_BaseColor.jpg`, `Bucket_Metallic.jpg`, `Bucket_Normal.jpg`.
- Radio kit textures: the FBX files reference none and none were supplied.

If textures arrive, add them under that folder's `Textures/` and assign them to its materials.
`Tools > FWF > Setup Official Assets` only creates what is missing, so it never overwrites hand edits.

## Team-sourced packs

All come from the Unity Asset Store (ID and version read from each pack's `.meta` files).
The Asset Store EULA is expected to apply; check each store page before submission.

| Folder | Pack | Store ID | Version |
|---|---|---|---|
| `Homeless_people` | Free Scavenger | 261065 | 1.0 |
| `IgniteCoders` | Simple Water Shader URP | 191449 | 1.0.0 |
| `ModularFirstPersonController` | Modular First Person Controller (**code**, unused in shipped `RoadBack_Graybox.unity` which runs custom `RoadBackPlayerController.cs`; kept only for parked legacy `Features/Player` prototype, see GDD D-019) | 189884 | 1.0.1 |
| `Polytope Studio` | Low Poly Environment, Nature Free | 187052 | 1.1.1 |
| `Realistic Tree` | Realistic Tree Pack 1 | 229716 | 1.0 |
| `SyntyStudios` | POLYGON Sampler Pack | 207048 | 1.1.0 |
| `TerrainSampleAssets` | Terrain Sample Asset Pack | 145808 | 2.1.0 |
| `UnityTechnologies`, `TutorialInfo` | Particle Pack | 127325 | 3.3 |
| `YughuesFreeGroundMaterials` | Yughues Free Ground Materials | 13001 | 1.1 |

Their materials were converted to URP on 2026-11-29 (`Tools > FWF > Upgrade Materials To URP`).

**Trimmed packs (2026-11-29):** only the parts the team picked are in the repo. Re-import from the
Asset Store if something else is needed.
- Terrain Sample: layers `Black_Sand`, `Grass_Dry`, `Grass_Soil`, `Muddy`, `Rock`, `Soil_Rocks`,
  `Tidal_Pools`; heightmaps `Island01` plus the two used by the soft brushes.
- Yughues: `Burnt`, `Dry02`, `GroundStones01`, `GroundStones02`, `Lava`, `MossStones`, `SoilGravel01`,
  `SoilMoss`, `SoilWeeds`.
- Particle Pack effects: `Candles`, `DustMotesEffect`, `ElectricalSparks`, `FireFlies`, `GroundFog`,
  `MediumFlames`, `RainEffect`, `RisingSteam`, `Shower`, `SmallExplosion`, `SmokeEffect`, `SparksEffect`,
  `Steam`, `TinyExplosion`, `TinyFlames`, `WaterFall`, `WaterLeak` (and the `ParticlesLight` helpers).
  Demo scenes were removed. Explosions must follow GDD 9.1 (no flashes).

**Realistic Tree:** use `Prefabs/Standard` (checked: renders correctly). `Prefabs/URP` renders bright red
leaves and black bark on 6000.6.10f1 (cause not investigated), and `Prefabs/HDRP` renders pink.

## Poly Haven CC0 assets (added 2026-12-05 for `RoadBack_Graybox.unity`)

All downloaded from [Poly Haven](https://polyhaven.com/) under the **CC0 1.0 Public Domain** licence into `Assets/_Project/Art/PolyHaven/`:

- **3D Models (`Models/`):** `Barrel_01`, `Barrel_02`, `boulder_01`, `concrete_road_barrier`, `covered_car`, `dead_tree_trunk`, `desk_lamp_arm_01`, `dry_branches_medium_01`, `fern_02`, `flood_lights`, `gate_latch_01`, `grass_medium_01`, `hanging_industrial_lamp`, `industrial_wall_lamp`, `large_iron_gate`, `metal_jerrycan`, `metal_office_desk`, `metal_stool_01`, `metal_tool_chest`, `modular_chainlink_fence`, `modular_electric_cables`, `modular_electricity_poles`, `modular_industrial_pipes_01`, `moss_01`, `pine_roots`, `portable_generator`, `power_box_01`, `propane_tank`, `rock_face_01`, `rock_moss_set_01`, `rock_moss_set_02`, `root_cluster_01`, `security_light`, `shrub_04`, `street_lamp_01`, `tree_stump_02`, `utility_box_01`, `vintage_oil_lamp`, `weed_plant_02`, `wooden_ladder`, `worn_metal_rack`.
- **2K PBR Textures (`Textures/`):** `brown_mud_leaves_01`, `brushed_concrete_2`, `cracked_concrete_wall`, `leaves_forest_ground`, `mossy_rock`, `mud_forest`, `rock_wall_10`, `rusty_corrugated_iron`, `rusty_metal_04`, `weathered_brown_planks`, `worn_asphalt`, `worn_corrugated_iron`.
- **HDRI Skybox (`HDRI/`):** `approaching_storm` (`approaching_storm_2k.hdr`).

## Road Back forestry yard and handhelds (Pack D)

Kits 21–25 are the team's custom Blender inspection torch, forestry handset, empty battery workbench, chained gate with fixed ladder, and modular masonry. The source handoff identifies Poly Haven CC0 scans and materials. The Unity meshes, texture bindings and PBR textures live in Assets/_Project/Art/RoadBackPackD. Their URP Lit materials live in the RoadBack feature's Materials/Blender folders 21–25.

## Other art used by The Road Back (added 2026-12-07 from the repository contents)

| Folder (`Assets/_Project/Art/`) | What | Source / licence |
|---|---|---|
| `RoadWorks` | Crashed car, shed, shack, office container | mint.gg, CC0 (links in its `SOURCES.md`) |
| `OpenVehicles` | Hatchback, pickup, SUV (Gazebo model folders; config names Nate Koenig, OSRF) | **Licence to confirm** |
| `RoadBackModels` | Numbered scene kits (shelter, tower, bridge, ...) with Poly Haven textures | **Author and tool to confirm** with whoever added them |

## Road Back UI

| Item | Source / licence |
|---|---|
| `Features/RoadBack/UI/Resources/Textures/ui_*.png` | Made in-house by `tools/ui/make_ui_textures.py` (procedural, no third-party images) |
| `Features/RoadBack/UI/Resources/Fonts/BlackOpsOne-Regular.ttf` | Black Ops One, Google Fonts, SIL Open Font License 1.1 (`OFL.txt` beside it) |

## Road Back audio

| Asset | Source and licence |
|---|---|
| `Assets/_Project/Audio/Resources/RoadBack/WreckRadio.ogg` | User-supplied `Audio assets/Dase Angana Chandunu Maneth ft. Rashod Dewmin Perera.mp3`, converted to a mono radio mix. Licence status unverified. |
| `Assets/_Project/Audio/Resources/RoadBack/Mix/{Menu,Game,Butcher,Ending}.ogg` | Team handoff in `../Audio/audio-assets`. Originals are `menu.MP3`, `Game audio.MP3`, `boss battle 01.MP3` and `game ending scene.MP3`. Source licences are unverified. |
| `Mix/{Equip,PlaceEquipment,MetalDoor,Generator,Helicopter}.ogg` | Team handoff in `../Audio/sfx`. Original filenames identify the item equip, rattling keys, opening metal door and small diesel generator clips as Freesound Community and the helicopter as clip 241421. Source licences are unverified. |
| `Mix/{Heartbeat,Ringtone}.mp3` | Chase heartbeat and handset ring, added Dec 10. Source and licence unverified. |
| Procedural dialogue & radio telemetry (`RoadBackAudio.cs`, `RadioSignals.cs`) | In-memory synthesized subtle typewriter ticks, radio squelch clicks, storm static, clean Mimic carrier hum, and walkie feedback shriek (no external TTS audio clips). |

## Custom 3D diegetic mini-game props & animated Labrador (added Dec 9–10)

| Folder / Assets | What | Source / licence |
|---|---|---|
| `Assets/_Project/Features/RoadBack/Resources/Props/*.fbx` (16 props) & `Textures/Props/*` | Custom weathered post-apocalyptic PBR 3D props (`CrackedChainLink`, `RotaryPadlock`, `RustedPryBar`, `YardChalkPlate`, `WalkieDialAssembly`, `SpringBellCrank`, `TinTagTwine`, `HeavyTimberWedge`, `GeneratorBreakerBox`, `DispatchShortwaveRadio`, `TornNoteHalves`, `CarBatteryAndClamps`, `JeepDashRadioAndBolts`, `SteelBoxWrench`, `RelaySwitchBox`, `MainlandTransmitterUnit`) + procedural PBR maps | Created in-house in Blender & Python during the jam window |
| `Assets/_Project/Features/RoadBack/Resources/Labrador/` | Animated Labrador Retriever model + custom Blender-authored gallop, walk, tail-wag, sniff, and jaw-opening bark animation clips | Team-supplied base mesh with custom in-jam Blender animation clips |
| `Assets/_Project/Features/RoadBack/Resources/Labrador/CompanionAnimations/` | In-place walk, trot, sit down, seated idle, stand up, and 90° left and right turn steps for the existing Labrador rig | Project-authored Unity animation clips |

The companion plays the walk and trot at a rate matched to distance travelled. Sit-down, seated idle, and stand-up share a seated pose. The in-place turns rotate the dog through 90° over the duration of the footwork.
| `Assets/_Project/Features/RoadBack/UI/Resources/Textures/ui_jeep_*.png`, `ui_tab_fault.png` | Salvaged-metal Jeep speedometer dial & crimson fault header textures | Made in-house by `tools/ui/make_ui_textures.py` |

The music transitions at menu entry, the first opening card, an active Butcher chase and the rescue after the coast guard reply. The existing rain leads the mix. The placement clip plays when the fuse, cable, gate wedge or Jeep battery is fitted.

The inside-car acceleration, driving ambience and crash clips stay in the handoff folder for Tharindu's rail start, speed and impact cues.
