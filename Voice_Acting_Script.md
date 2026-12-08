# Last Signal: The Road Back — Voice Acting Script

This script follows the game as it's built now in `RoadBack_Graybox.unity`: the wreck → washed-out road → impossible return → forestry yard → ravine → cable shed → wind gate → Station Three → Checkpoint 3 → rescue truck.

> [!IMPORTANT]
> **Lines marked 🔒 LOCKED** match subtitles that are hard-coded in the game. Actors should say them **word for word**, or the subtitles won't match the audio. Breaths, pauses and stumbles are fine. Changing or adding words is not.
> Lines marked **✏️ FREE** are new. Actors can adjust them a little. I'll add matching subtitles when the hooks are wired up.

**Status key**
- ✅ **Slot exists now**: drop the file into the Inspector and it plays. No code needed.
- 🔧 **Needs a hook**: a small audio trigger has to be added in code first (I can build this; see the end of the doc).

---

## 1. Cast

| Role | Who | Lines | Voice and direction |
|---|---|---|---|
| **THE DRIVER (Present)** | Lead actor (any gender: the game never says) | ~45 short barks | The player character. Confused and hurt at first, scared, then sharp and focused. Mostly **whispered or under the breath**, because this is a stealth game and loud lines feel wrong. |
| **THE DRIVER (Loop)** | **The same actor**, played as a different take | 4 handset calls and 1 SOS | The driver from an *earlier attempt* (4th try or later). Worn out, hoarse, calm and precise, like someone who has already died here several times. Kind but tired. Never panics. |
| **RESCUE OPERATOR** | Second actor | 3 lines | Coastal rescue dispatcher. Calm and practised, warm underneath. Heard only over radio. |
| **NIGHT DJ** *(optional)* | Third actor, or the operator actor doubling | 2 lines | Late-night AM radio host on the car radio in the opening. Velvet voice, unhurried, 1970s. |
| **THE STALKER** | Physical performer or the second actor | Non-verbal only | **Never speaks.** Breathing, sniffing, effort grunts, one door-slam roar. Heavy and wet, muffled by a rain poncho hood. |

> [!NOTE]
> The **Present** and **Loop** Driver must be the **same voice**. The whole twist is that the player hears their own voice on the handset before they understand why. Record the Loop takes in a **separate session or block**, played lower, slower and rougher (late night or end of session works well).

---

## 2. Scene-by-scene script

### SCENE 1 — The Crash *(0:00–0:20)*
**Where:** opening windscreen shot → impact → player wakes beside the wreck at (18, 2, 25).
**Hook:** [RoadBackOpeningImpact.cs](file:///C:/Games/Gamora/Four-Wheel-Fun-game/Assets/_Project/Features/RoadBack/Scripts/RoadBackOpeningImpact.cs)

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DJ_01 | NIGHT DJ *(car radio)* | "…ninety-one point four on the coast road. It's ten o'clock, and it's coming down out there. This one's for anybody still driving home." | Warm, slow, close to the mic. Processed as AM radio. Leads straight into the cab song ("Take Me Back"). | Plays over the windscreen shot before the song | 🔧 ✏️ |
| VO_DRV_001 | DRIVER | *(humming the three-note hook along with the radio: "mm-mm-mmm")* | Relaxed and a little sleepy. Cut off by the skid. | During the song, just before the skid | 🔧 ✏️ |
| VO_DRV_002 | DRIVER | *(sharp gasp)* "—No no no—" | Pure reflex, half a second. | On the skid | 🔧 ✏️ |
| VO_DRV_003 | DRIVER | *(impact grunt; one winded cough)* | Body slammed against the seatbelt. | On impact | 🔧 |
| VO_DRV_004 | DRIVER | *(slow, shaky breaths)* "…Okay. Okay. I'm okay." | Coming round. Talking to themselves to stay calm. | When control starts outside the car | 🔧 ✏️ |

### SCENE 2 — The Wreck and the Road *(0:20–0:50)*
**Where:** around the coupe, the dashboard slip, the starter, and the road north to the washout.

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_005 | DRIVER | "Ten o'clock. …Clock's stopped." | Quiet, puzzled. | Reading the dashboard slip (`wreck_delivery_slip`) | 🔧 ✏️ |
| VO_DRV_006 | DRIVER | "Come on… come on. *(click)* …Dead. Battery's dead." | Trying the key, then giving up. | "Try the starter" (YardAction.Ignition) | 🔧 ✏️ |
| VO_DRV_007 | DRIVER | "There's got to be someone up this road." | Talking themselves into it. | Objective: "Find a starter battery…" | 🔧 ✏️ |
| VO_DRV_008 | DRIVER | "Road's gone. It's just… gone." | Flat disbelief at the washout. | `WashoutReached` | 🔧 ✏️ |

### SCENE 3 — The Impossible Return *(0:50–1:10)*
**Where:** the return trigger at (21, 2, 46) fades the player back to their own wreck.

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_009 | DRIVER | "No. That's— that's my car. I *walked away* from this." | **Key beat.** Starts as a whisper and cracks on "walked away". Fear, not panic. | `RoadReturned` (after the fade) | 🔧 ✏️ |
| VO_DRV_010 | DRIVER | "Same song. Same light. …That light wasn't there before." | Noticing the orange spur lamp. Slower, more careful. | 3 s after VO_DRV_009 | 🔧 ✏️ |

### SCENE 4 — The Forest Spur *(1:10–1:40)*
**Where:** fallen tree (crouch/hop), branch snap, distant footsteps.

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_011 | DRIVER | "Under it, or over it." | Muttered as they size it up. | `FallenTreeHint` cue | 🔧 ✏️ |
| VO_DRV_012 | DRIVER | *(held breath)* "…Hello?" | **Whispered.** Instantly regrets saying anything. | `ForestBranchSnap` cue | 🔧 ✏️ |
| VO_DRV_013 | DRIVER | *(very quiet)* "Somebody's out here." | To themselves. | Distant footsteps cue | 🔧 ✏️ |

### SCENE 5 — Forestry Yard (the Camp) *(1:40–3:00)*
**Where:** padlocked gate → ladder → drop into the yard → empty battery bay → **flashing handset** → crates → fuse and warning → stalker glimpse → service door.

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_014 | DRIVER | "Locked. Course it is." | Dry, tired humour. | `InspectGate` | 🔧 ✏️ |
| VO_DRV_015 | DRIVER | *(effort grunt as they drop off the wall)* | | Landing inside the yard | 🔧 |
| VO_DRV_016 | DRIVER | "Empty. Somebody already took it." | Deflated. | Battery bay inspected | 🔧 ✏️ |
| VO_DRV_017 | DRIVER | "…A radio? Who's calling *me*?" | Wary. | "Take the flashing handset" | 🔧 ✏️ |
| **SFX_HANDSET_RING** | — | *(handset ring: 2 short warbles)* | Not a voice. Old forestry walkie chirp. | Repeats every 4.5 s while a call is waiting | ✅ `ringClip` |

#### 📻 HANDSET CALL 1 — "Empty tray"
| ID | Character | Line | Direction | Status |
|---|---|---|---|---|
| **VO_LOOP_CALL_01** | DRIVER (Loop) | 🔒 **"I know what you're looking for. The tray was empty when I got here, too."** *(beat)* 🔒 **"Find the station fuse. Dispatch has a transmitter that can reach the road."** | The first time the player hears their own voice. The Loop Driver sounds **gentle and exhausted**, as if they've rehearsed this. Small sad smile on "too". Practical and steady on the second sentence. | ✅ `callVoiceClips[0]` |

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_018 | DRIVER | "…That's my voice. How is that *my voice*?" | **Big beat.** Shaken whisper. Let it hang. | Right after Call 1 ends | 🔧 ✏️ |
| VO_DRV_019 | DRIVER | "Just tins." / "Rope. Useless." / "Not this one." | 3 variations, flat and quick. | Wrong crate opened | 🔧 ✏️ |
| VO_DRV_020 | DRIVER | "Broken circle. There you are." | Small win, quiet satisfaction. | Correct crate opened | 🔧 ✏️ |
| VO_DRV_021 | DRIVER | *(reading slowly)* "'Don't hide under the bridge. He checks there.' …Who's *he*?" | Reads the quote flatly, then the question slips out. | `CampWarningRead` | 🔧 ✏️ |
| VO_DRV_022 | DRIVER | *(sharp inhale)* "…There. By the fence." | **Barely audible.** Frozen still. | Stalker glimpse at the camp fence | 🔧 ✏️ |

#### 📻 HANDSET CALL 2 — "The far bank" *(unlocks after the fuse)*
| ID | Character | Line | Direction | Status |
|---|---|---|---|---|
| **VO_LOOP_CALL_02** | DRIVER (Loop) | 🔒 **"When the rain hits the roof, watch the far bank."** *(beat)* 🔒 **"He always comes back to the beam. Get to the lookout."** | Lower and more urgent. "He" is said like a name they hate. "Always" is weighted with experience: they've watched this many times. | ✅ `callVoiceClips[1]` |

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_023 | DRIVER | "Okay. The lookout." | Steadying themselves. Now they trust the voice. | After Call 2 | 🔧 ✏️ |
| VO_DRV_024 | DRIVER | *(effort)* "…Come on—" *(latch gives)* | Forcing the iron latch. | Service door opened | 🔧 ✏️ |

### SCENE 6 — Runoff and Drainage Tube *(3:00–3:30)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_025 | DRIVER | *(gasp, splash, spluttering cough)* | Swept off by the current. | `RunoffHazardTrigger` | 🔧 |
| VO_DRV_026 | DRIVER | *(held breath… then barely)* "Don't. Move." | Talking to themselves while something scrapes overhead. | Tube scrape (`FallenTreeClearanceZone`, tube mode) | 🔧 ✏️ |

### SCENE 7 — The Lookout and the Ravine *(3:30–5:00)*
**Where:** tin-roof lookout, rain cycle, patrol sketch (Q), bridge or ledge crossing.

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_027 | DRIVER | *(whisper)* "There. Under the bridge. …Just like the note said." | Awe and dread together. The note was right. | Lookout reached and stalker in view | 🔧 ✏️ |
| VO_DRV_028 | DRIVER | *(whisper)* "Wait for the roof…" | Patient. | First rain `Rising` phase at the lookout | 🔧 ✏️ |
| VO_DRV_029 | DRIVER | *(whisper)* "Now. Go, go." | Tight, urgent. | First `Heavy` phase while on the lookout/bridge (once) | 🔧 ✏️ |
| VO_DRV_030 | DRIVER | *(sharp hiss through teeth)* "Shh—" | Self-scolding when a plank creaks. | Bridge creak (max once per 20 s) | 🔧 ✏️ |
| VO_DRV_031 | DRIVER | *(sharp breath; frozen)* | Non-verbal. | Stalker → `Investigate` | 🔧 |
| VO_DRV_032 | DRIVER | "He's seen me—!" / "Go go go—" / "No—!" | 3 variations. **Full voice**: panic breaks the whisper. | Stalker → `Pursue` | 🔧 ✏️ |
| VO_DRV_033 | DRIVER | *(panting)* "…Lost him. I think I lost him." | Ragged relief. | Stalker → `Search` → `Patrol` after a chase | 🔧 ✏️ |

### SCENE 8 — The Cable Shed *(5:00–5:40)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_034 | DRIVER | *(whisper)* "Easy… easy." | Steadying the tin tag. | `TinTagTied` | 🔧 ✏️ |
| VO_DRV_035 | DRIVER | *(reading)* "'Fourth try. Cross when the roof gets loud.' …Fourth?" | Cold realisation creeping in. | Shed maintenance card read | 🔧 ✏️ |
| VO_DRV_036 | DRIVER | "Got it. Cable." | Quick, relieved. | `CableCollected` | 🔧 ✏️ |

#### 📻 HANDSET CALL 3 — "Pump yard" *(unlocks after the cable)*
| ID | Character | Line | Direction | Status |
|---|---|---|---|---|
| **VO_LOOP_CALL_03** | DRIVER (Loop) | 🔒 **"Take the service gate. The pump yard has the generator."** *(beat)* 🔒 **"Get power back to dispatch."** | Brisk and clipped, nearly there. A hint of warning on "generator", because they know what it brings. | ✅ `callVoiceClips[2]` |

### SCENE 9 — Service Trail and Wind Gate *(5:40–6:20)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_037 | DRIVER | *(winded grunt)* "Agh—!" | Struck by the gate. | Gate strike | 🔧 |
| VO_DRV_038 | DRIVER | *(effort)* "…That'll hold." | Jamming the wedge. | `GateWedged` | 🔧 ✏️ |
| VO_DRV_039 | DRIVER | "Station Three. …It's real." | First sight of the yard and mast. Quiet hope. | Entering the station yard | 🔧 ✏️ |

### SCENE 10 — Generator and Station Chase *(6:20–7:30)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_040 | DRIVER | "Fuse. In." | Methodical. | `FuseInstalled` | 🔧 ✏️ |
| VO_DRV_041 | DRIVER | "Cable. …Okay." | | `CableInstalled` | 🔧 ✏️ |
| VO_DRV_042 | DRIVER | *(breath)* "This is going to be loud." | Bracing. Says it **before** pulling the lever (prompt hover, both parts in). | Hovering the lever with both parts in | 🔧 ✏️ |
| VO_DRV_043 | DRIVER | *(under the generator roar)* "…He heard that. Move. **MOVE.**" | Builds from a whisper to a shout. | `GeneratorRunning` | 🔧 ✏️ |
| VO_DRV_044 | DRIVER | *(sprint breathing loop, 10–15 s, seamless)* | Running hard, scared. | While `ChaseActive` | 🔧 |
| VO_DRV_045 | DRIVER | *(slamming the latch)* "Hold— hold—!" | Back against the door. | `RadioRoomLatched` | 🔧 ✏️ |
| VO_STK_08 | STALKER | *(one huge door hit + furious roar through the door)* | See the Stalker section. | Stalker `DoorSlam` | 🔧 |
| VO_DRV_046 | DRIVER | *(long shaking exhale)* "…He's gone. …He's gone." | Silence afterwards. Let the room breathe. | Stalker `Withdrawn` | 🔧 ✏️ |

#### 📻 HANDSET CALL 4 — "Double pulse" *(unlocks once the door is latched)*
| ID | Character | Line | Direction | Status |
|---|---|---|---|---|
| **VO_LOOP_CALL_04** | DRIVER (Loop) | 🔒 **"My log is on the desk. Match the double pulse, then send."** *(longer beat)* 🔒 **"If someone else answers, listen to them."** | The last call. Something new in the voice: **hope**. Instructions first, then the last line almost tender, said by someone who never got this far. | ✅ `callVoiceClips[3]` |

### SCENE 11 — The Reveal and the Radio *(7:30–8:30)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_047 | DRIVER | *(reading)* "'Took the warning back to camp. If I wake up in the car again, start there.' *(pause)* …That's my arrow. That's *my handwriting*. *(breaking)* I wrote this. I've been here before." | **The emotional peak.** Reading, then recognising, then grief. Don't rush the pause. | Reading `station_handwriting_reveal` | 🔧 ✏️ |
| VO_DRV_048 | DRIVER | "…That song." | A whisper, haunted. | First time tuning to Channel A | 🔧 ✏️ |
| VO_DRV_049 | DRIVER | "Two notes. That's them." | Focused. | Tuning to Channel C | 🔧 ✏️ |
| **VO_DRV_SOS** | DRIVER (Present) | ✏️ "Station Three to anyone. Anyone copy? My coupe went off the road below the forestry yard. I need help. Please… please answer." | **Record this one very carefully.** Desperate but holding together. **The same recording is reused, degraded, in the ending** (see Scene 13), so the opening "Station Three, anyone copy? My coupe went off the road—" must be clean. | Press Send on Channel C, before the reply | 🔧 |
| **VO_OPR_01** | RESCUE OPERATOR | 🔒 **"Station Three, we hear you. Meet us at Checkpoint 3."** | Calm, clear, through static. The first other human voice in the game, so it should feel like a hand reaching out. | Reply after SOS (`AcknowledgeSos`) and the "Repeat" button in the Field Kit | 🔧 |
| VO_OPR_02 *(optional add-on)* | RESCUE OPERATOR | ✏️ "Follow the road east, past the barrier. We'll keep the lights on for you. Rescue out." | Warmer and more personal. Plays 1 s after OPR_01. | After VO_OPR_01 | 🔧 ✏️ |
| VO_DRV_050 | DRIVER | *(half-laugh, half-sob)* "…Someone answered." | Callback to Call 4's "If someone else answers". | After the operator reply | 🔧 ✏️ |
| VO_DRV_051 | DRIVER | *(writing, murmuring)* "If you wake up in the car again… start at the camp." | Optional copy-warning beat. Quiet and resigned: they're setting up the next loop. | `WarningCopied` | 🔧 ✏️ |

### SCENE 12 — The Road Out *(8:30–9:30)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_052 | DRIVER | "Same reflector. …But the road keeps going this time." | Wonder. The loop is broken. | Passing the familiar reflector on the switchback | 🔧 ✏️ |
| VO_OPR_03 *(optional, in person)* | RESCUE OPERATOR / crew | ✏️ "You the one from Station Three? Get in. Let's get you off this island." | Unfiltered, real voice, close. Only if a crew member is visible or implied at the truck. | "Board Rescue Truck" | 🔧 ✏️ |

### SCENE 13 — Ending: The Truck Radio *(9:30–end)*

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| **VO_DRV_SOS_ECHO** | DRIVER (Loop) — *degraded* | 🔒 **"Station Three, anyone copy? My coupe went off the road—"** *(cuts to static, then the three-note tune)* | **Not a new recording.** Reuse VO_DRV_SOS, cut at "road—", heavily radio-processed (more static, wobble, a slight pitch-down). The island is still replaying the call. | `RescueTruckInteractable` → `TriggerEnding` | 🔧 |
| VO_DRV_053 *(optional final line)* | DRIVER | *(after a long silence, barely)* "…Not this time." | Over the truck accelerating, just before the fade to credits. Or leave it out and let the silence hit harder; decide after a playtest. | 3 s after SOS_ECHO | 🔧 ✏️ |

### CAPTURE AND RETRY (any time)

| ID | Character | Line | Direction | Trigger | Status |
|---|---|---|---|---|---|
| VO_DRV_054 | DRIVER | *(choked cry cut short)* ×3 variations | Cut sharply at the fade-out. | `CaptureTriggered` | 🔧 |
| VO_DRV_055 | DRIVER | *(waking gasp)* "…Again." / *(gasp)* "Not again." / *(shaky breath)* | 3 variations. Ties capture into the loop theme. | `CheckpointRestored` | 🔧 ✏️ |

---

## 3. The Stalker (non-verbal library)

Record as **dry, close, mono** takes. All of these play in 3D from the stalker's position.

| ID | Sound | Direction | Hook (`StalkerState`) |
|---|---|---|---|
| VO_STK_01 | Slow heavy breathing loop (20 s, seamless) | Wet and nasal, muffled under a hood. Barely there. | `Patrol` |
| VO_STK_02 | Short sniff + "hhn?" exhale ×3 | An animal-like listening sound. | → `Investigate` |
| VO_STK_03 | Low throat hum while searching ×2 | Tuneless and unsettling. | `Search` |
| VO_STK_04 | Commit grunt / snarl ×3 | Short and violent: the "lean forward" moment. | → `Pursue` |
| VO_STK_05 | Running exertion breaths loop (10 s) | Heavy and rhythmic. | `Pursue`, `ChaseApproach` |
| VO_STK_06 | Frustrated exhale ×2 | Lost the player. | `Pursue` → `Search` |
| VO_STK_07 | Capture lunge roar | Loud. The last thing heard before the fade. | `CaptureTriggered` |
| VO_STK_08 | Door hit roar + 2 s of heavy breathing through the door | Peak scare of the game. | `DoorSlam` |
| VO_STK_09 | Low retreating growl, fading | | `Withdrawn` |

---

## 4. Recording and delivery specs

| Item | Spec |
|---|---|
| Format | WAV, 48 kHz, 24-bit, **mono**, recorded **dry** (no reverb or effects baked in) |
| Takes | 3 takes per line. Mark the best one in a note |
| Whispers | Record close (10–15 cm) with a pop filter. Keep breaths. They're part of the horror |
| Handset calls | Record dry; add effects after. **Don't add click sounds**: the game already plays a radio click at the start and end of each call |
| Handset processing | Band-pass 300 Hz–3.4 kHz, light saturation, faint static bed, slight compression |
| Operator processing | Same as the handset, but cleaner and a touch wider (base station quality) |
| SOS echo | Band-pass 400 Hz–2.8 kHz, heavy static, slight wow/flutter, pitch −0.5 semitone |
| Call length | **8–10 s per call**, with a natural **~0.8 s pause between the two sentences**. The game shows each sentence as a subtitle for ~4.4 s |
| Loudness | Dialogue master at about −16 LUFS integrated, peaks at −1 dBTP |
| Unity import | Load Type *Decompress On Load* for barks, *Streaming* for anything over 10 s; compression Vorbis, quality 70 |
| Naming | Use the IDs above exactly, e.g. `VO_LOOP_CALL_01.wav`, `VO_DRV_032_b.wav` (variation b) |
| Folder | `Assets/_Project/Audio/VO/` |

---

## 5. What works today vs. what needs code

| Works now (drag into the Inspector on the player's `RoadBackFieldKit`) | Needs a small VO/Music trigger system |
|---|---|
| `ringClip` ← SFX_HANDSET_RING | All Driver barks (VO_DRV_001–055) |
| `callVoiceClips[0..3]` ← VO_LOOP_CALL_01–04 | Operator reply, SOS, SOS echo |
| | DJ intro, Stalker sounds |

The hooks the system would listen to already exist in code: `RoadBackState.StateChanged` (`RoadReturned`, `FuseCollected`, `CampWarningRead`, `CableCollected`, `GeneratorRunning`, `RadioRoomLatched`, `SosAcknowledged`, `WarningCopied`, `EndingPlayed`…), `CaptureTriggered`, `CheckpointRestored`, `EndingTriggered`, plus `StalkerController.CurrentState` and `RainCycleController.CurrentPhase`.
