# The Road Back — Four-track soundtrack

Use Instrumental mode for every generation. Paste one prompt into the style field at a time and leave the lyrics field empty. Use E minor across the four core tracks. The descending E–D–B motif links the title, exploration, and encounters. Keep the motif instrumental so all four tracks leave room for dialogue.

## Track placement

| File | Where it plays | Transition |
|---|---|---|
| `MUS_01_Menu.wav` | Title/start screen and its menu panels | Start when the title becomes active and fade at Start. Return here when the player goes back to the title. |
| `MUS_02_Gameplay.wav` | One continuous loop from gameplay start through exploration, puzzles, tower, and return to the wreck | Play quietly under rain, footsteps, and radio. Keep the loop running at zero volume under encounter music so it comes back in at its current position. Use the same asset as a fallback bed for the opening and ending. |
| `MUS_03_Ravine.wav` | First encounter perimeter around the lookout and ravine crossing | Fade in on entry, keep it low during stealth, and raise it during pursuit. Fade back to gameplay music on exit or after the cable is collected. |
| `MUS_04_Station.wav` | Second encounter perimeter around the station yard and generator | Fade in low on entry. Bring it up after the generator starts and its first roar lands. Return to gameplay music when the player latches the west door or leaves the encounter area. |

The encounter locations are based on the current ravine and station chase set pieces. Give each a fixed area trigger. Use a roughly one-second crossfade and a short exit delay to prevent rapid switching at the boundary. Start boss music on area entry. Stalker state controls the level once inside. Station music takes priority if the areas overlap. At a checkpoint restore, select the music from the respawn area and its encounter state.

Leave room for rain on the tin roof, approaching footsteps, bridge creaks, gate warnings, and both radio signals. Duck music under the handset and dispatch voices. The title and both encounter tracks need a clean loop as well. Export one file for each row, trim an even-level section to make its loop, and audition the seam before import.

## Suno style prompts

### 1. Menu — The Road Back

```text
Instrumental orchestral psychological horror main-title music, E minor, 58 BPM. Lonely solo violin plays a slow descending E-D-B motif, with restrained cello harmonics, dark viola chords, low double bass and occasional soft timpani. Cold, intimate, rain-soaked atmosphere, long bowed notes and uneasy silences. Gradual tension with a steady middle section suitable for a seamless loop. No vocals, no choir, no spoken word, no heroic melody.
```

### 2. Gameplay — The Woods Are Listening

```text
Instrumental orchestral survival-horror exploration bed, E minor, slow 54 BPM pulse. Very sparse muted violas, bowed cello harmonics, soft double-bass drone, and an occasional distant descending three-note violin fragment. Dark forest at night, restrained and uneasy, long quiet gaps, smooth dynamics and a sustained seamless-loop feel. Leave space for footsteps, rain and radio dialogue. No vocals, no choir, no spoken word, no heavy drums, no jump-scare hits.
```

### 3. Encounter 1 — The Ravine

```text
Instrumental orchestral stealth-horror encounter cue, E minor, 92 BPM. Nervous pizzicato violins, dry col legno strings, a tight viola ostinato and restrained low toms. Small pauses between phrases, a sense of something stalking across a dark ravine, short uneasy violin figures over a stable pulse. Tense immediately, with a repeatable middle and no big ending. No vocals, no choir, no spoken word, no triumphant brass.
```

### 4. Encounter 2 — Station Three

```text
Instrumental orchestral horror chase cue, E minor, 144 BPM. Aggressive staccato violins, frantic low-string ostinato, short dissonant violin runs, heavy timpani and sparse metallic percussion. Dark and claustrophobic, with the E-D-B motif in the bass strings and a relentless rhythm from the opening bars. Steady energy across a loopable middle section. No vocals, no choir, no spoken word, no heroic ending.
```

## Priority extras

Generate these in order as credits allow. Each prompt produces one instrumental track. Cut the finished cue or radio fragment from that result.

### 5. Handwriting · the driver recognizes their own notes

- **File** `MUS_05_Handwriting.wav` · 30–45 second one-shot.
- **Placement** Play once per run when the player opens the `station_handwriting_reveal` note in the dispatch room. Fade the gameplay loop down as the note opens. Let the cue continue if the player closes the note early. Fade it under the radio preview as soon as the player tunes in, then return to the gameplay bed when the cue ends.
- **What the player should feel** Recognition. This is where the title motif becomes personal.

```text
Instrumental psychological horror reveal cue, E minor, around 60 BPM. Begin with a close solo violin quietly playing the descending E-D-B motif, one note at a time, with long space between phrases. Soft felt piano answers and a single low cello note slowly enters. Intimate, fragile, grief and recognition, a trace of tape instability in the final phrase. Small ensemble, quiet emotional peak, gentle unresolved tail. No vocals, choir, spoken word, drums, or jump-scare hits.
```

### 6. The Signal Comes Back · beacon and ending

- **File** `MUS_06_SignalComesBack.wav` · cut two sections from one generation.
- **Placement** Use the first 4–6 seconds when the beacon activates. Keep the beacon sound and the handset reply in front, then return to the gameplay loop for the descent. Use a 12–20 second edit of the second half when the player chooses **Step outside**, fading in as the brief cab-radio quotation tails off. Carry its tail into **Distress Signal Sent**, then fade back to gameplay on **Wake up**.
- **What the player should feel** Brief relief turning into recognition that the road has brought them back.

```text
Instrumental orchestral psychological horror ending cue, slow 64 BPM. Begin with a brief rising harmony on soft violas and cello that feels like relief. Leave a clear break, then bring back the descending E-D-B motif on an exposed solo violin. Each repetition becomes colder and subtly detuned. Sparse low strings underneath, fragile bow noise, final unresolved note decays into silence. Two clean, editable sections with a distinct gap. No vocals, choir, spoken word, drums, or victory fanfare.
```

### 7. The Same Song · in-world cab radio

- **File** `MUS_07_CabRadio.wav` · cut the clearest 8–12 seconds. Loop it quietly at the wreck and on Channel A. Use one short quotation after the last cab-radio voice line.
- **Placement** Play from the wrecked car, then use the exact same recording on **Channel A** in the dispatch room. Let the final echo lead into the same fragment as the player steps outside. Keep Channel B as static and Channel C as the distinct two-note rescue pulse. Apply the speaker filter and static in the game mix so the hook is clear in every version.
- **What the player should hear** The same unmistakable three-note tune in three different places.

```text
Instrumental late-night AM car-radio tune, vintage soft-rock instrumental, 74 BPM, E minor. A mellow electric piano states the descending E-D-B hook clearly in the first bar and repeats it often. Warm tremolo guitar, soft bass, lightly brushed kit, restrained and nostalgic with a faint unease. Short repeated phrases that can be cut cleanly into an eight-to-twelve-second loop. Keep the lead centered, simple and prominent. No vocals, humming, choir, spoken DJ, or sound effects.
```


<details>
<summary>Earlier full soundtrack plan</summary>


# Last Signal: The Road Back — Soundtrack & Music Placement

## 1. Sonic identity (read first)

| Pillar | Rule |
|---|---|
| **Key** | **E minor** for the whole game. Resolve to **E major / G major** only after the SOS is answered. |
| **The Motif** | **Three descending notes: E → D → B** (already in code as `CabTuneClip`). It's the hook of the in-car song, and it shows up warped in every big moment. Sung, the three notes are the words **"Take me back."** |
| **Palette** | Detuned felt piano, tape-warped synth pads, low bowed strings, scraped metal, rain, distant AM-radio texture. **No orchestral bombast, no EDM drops, no choirs** (the chase only gets hard percussion). |
| **Golden rule** | This is a **listening game**: the player survives by hearing rain, footsteps and planks. During stealth, music must sit **under** the sound design, stay sparse, and leave the 1–4 kHz band free for footsteps. **Silence is a cue too.** |
| **Arc** | Diegetic song → uneasy ambience → rain-driven tension → industrial chase → piano reveal → hope → bittersweet song. |

```mermaid
flowchart LR
  A["Title · MUS_00"] --> B["Cab Song + Crash · MUS_01"]
  B --> C["Wreck / Road drone · MUS_02"]
  C --> D["Return sting · MUS_03"]
  D --> E["Forest unease · MUS_04"]
  E --> F["Forestry Yard (safe) · MUS_06"]
  F --> G["Runoff · MUS_08"]
  G --> H["Ravine stealth, rain-reactive · MUS_10"]
  H --> I["Cable Shed relief · MUS_14"]
  I --> J["Wind Gate · MUS_15"]
  J --> K["Station approach · MUS_16"]
  K --> L["GENERATOR CHASE · MUS_17"]
  L --> M["Latched / Safe room · MUS_18"]
  M --> N["Reveal · MUS_19"]
  N --> O["We Hear You · MUS_20"]
  O --> P["Road Out · MUS_21"]
  P --> Q["Departure + Credits · MUS_22 / 23"]
```

---

## 2. How to get consistent results from Suno

1. **Make the motif first.** Play E4–D4–B3 on any piano app (or hum it), record 10 s, and **upload it to Suno**. Use *Cover* / *Extend* from that upload for the motif-based cues (MUS_00, 01, 19, 21, 23), so the hook is actually in them. Upload/Cover availability depends on your Suno plan; if you don't have it, write "three-note descending hook" in the style prompt and generate until one sounds right.
2. **Generate the cab song (MUS_01) first.** Then make it a **Persona** (or reuse its seed) so the credits reprise sounds like the same band.
3. **Instrumentals:** turn **Instrumental ON**, or put `[Instrumental]` in the lyrics box. Use the meta tags below (`[Intro]`, `[Build]`, `[Break]`, `[Outro]`, `[End]`) to shape them.
4. **Loops:** Suno doesn't make seamless loops. Generate **2–3 min**, then in Audacity or Reaper **cut at bar lines** and add a 50 ms crossfade. Tempos are given below so you can calculate bar lengths.
5. **Stingers:** Suno can't make 3-second clips. Generate one "stinger pack" track per cue (prompts below) and **slice out the best hit**.
6. **Exclude styles** (Suno's *Exclude* field) for every cue: `vocals, choir, EDM, drop, dubstep, orchestral epic, happy, upbeat pop`. Remove `vocals` only for MUS_01 and MUS_23.
7. **Don't use artist names** in prompts (Suno blocks them). The prompts below are written without them.

---

## 3. Cue sheet

> **Trigger** = the existing code event that should start or stop the cue. **Type**: 🎵 = music track, 📻 = diegetic (plays from an in-world speaker), ⚡ = stinger, 🔁 = loop.

### MUS_00 — "Last Signal" (Title / Main Menu / Trailer) 🎵🔁
- **Where:** main menu (no menu scene exists yet, so build one with this), pause → "Restart Run" transition, and trailer.
- **Vibe:** lonely, rainy, beautiful but wrong. A lighthouse on a dead coast. The motif played slowly on piano, with tape wobble.
- **Length:** 2:00, loop the middle 1:30. **72 BPM.**
- **Suno style:**
  ```
  dark ambient cinematic, slow felt piano, three-note descending motif, tape-warped synth pads, distant rain, low cello drone, E minor, 72 bpm, melancholic, lonely, analog hiss, minimal
  ```
- **Lyrics box:** `[Intro] [Instrumental] [Piano motif] [Swell] [Instrumental] [Outro] [End]`

### MUS_01 — "Take Me Back" (the Cab Song) 📻 ⭐ *most important asset*
- **What it is:** the song playing on the coupe's radio. **The whole story hangs on it.** You need it in 4 cuts:

| Cut | Where | Edit |
|---|---|---|
| **01a Opening** | Windscreen shot, ~20 s of the chorus | Hard-cut **mid-word** on the skid/impact → 2 s of total silence |
| **01b Wreck loop** | 3D from the car (replace `CabTuneClip` on the `WreckAmbience` tune source). Range 26 m | Just the **"Take me back"** three notes, cut off on the 3rd note, ~3 s of radio static, repeat. AM-radio EQ |
| **01c Radio Channel A** | Station Three radio desk, Channel A | Same chorus, heavier static, needle wobble, pitched down 30 cents |
| **01d Truck radio** | Ending, after the SOS echo | Chorus, warm, fading out as the truck pulls away |

- **Vibe:** 1970s AM-radio soft-rock ballad. Warm, sleepy, late-night driving. Innocent on the surface, haunting once you know the twist.
- **Suno style:**
  ```
  1970s soft rock ballad, AM radio, warm electric piano, mellow clean guitar, brushed drums, soft male vocal, nostalgic late night drive, E minor to G major, 80 bpm, vintage tape, lo-fi warmth
  ```
  *(Swap "soft male vocal" for "soft female vocal" if you'd like the song to contrast with your Driver actor.)*
- **Lyrics (original, write them in exactly; the hook "Take me back" should land on the 3 descending notes):**
  ```
  [Intro]
  [Electric piano, rain]

  [Verse 1]
  Wipers keep the time on the coast road
  Ten o'clock and the radio low
  Got a slip on the dash and a long way home
  Every mile is a mile I know

  [Pre-Chorus]
  And the rain says slow down, slow down
  But the lights of the town feel near

  [Chorus]
  Take me back
  Down the road I came
  Every bend looks the same in the rain
  Take me back
  If I lose my way
  I'll be right where I started again

  [Verse 2]
  There's a lamp in the trees I remember
  There's a sign that I swear I've passed
  So I write it all down so I won't forget
  But the pencil never seems to last

  [Pre-Chorus]
  And the rain says slow down, slow down
  But I'm closer than I've ever been

  [Chorus]
  Take me back
  Down the road I came
  Every bend looks the same in the rain
  Take me back
  If I lose my way
  I'll be right where I started again

  [Bridge]
  If you hear this, if you find me
  Leave a light where the road turns east

  [Outro]
  Take me back
  Take me back
  [Fade out]
  [End]
  ```
  *(The lyrics quietly plant the twist: the coast road, ten o'clock, the slip on the dash, the pencil, the lamp in the trees, "where the road turns east" = Checkpoint 3.)*

### MUS_02 — "Rain on Glass" (Wreck & Road Ambience) 🎵🔁
- **Where:** starts **4 s after the impact silence**, plays around the wreck and up the road. Fade out on `WashoutReached`.
- **Vibe:** dazed, concussed, alone. A barely-there drone with a faint high ringing (tinnitus). It shouldn't feel like music.
- **Mix:** very low, around −28 dB under the rain. The 3D cab-song loop (01b) must cut through it.
- **Suno style:**
  ```
  dark ambient drone, concussion, high tinnitus ring, sub bass hum, distant thunder, rain texture, no melody, no drums, E minor, eerie, isolated, slow evolving
  ```

### MUS_03 — "The Same Car" (Impossible Return) ⚡
- **Where:** `RoadReturned` — fires at the end of the return fade, the moment the player sees their own wreck again.
- **Vibe:** reality slipping. The motif played **backwards**, a reverse-cymbal swell into a detuned piano cluster, then silence. **4–6 s.**
- **Suno style (slice the best 5 s):**
  ```
  horror stinger, reversed piano, reverse cymbal swell, detuned piano cluster hit, tape stop, dissonant, unsettling, sudden silence, cinematic sound design
  ```

### MUS_04 — "Under the Canopy" (Forest Spur) 🎵🔁
- **Where:** from `RoadReturned` (+8 s) through the fallen tree, up to the forestry gate. Duck to silence for the branch-snap scare (`ForestBranchSnap`), then return 4 s later.
- **Vibe:** being watched. Low pulsing bowed strings, creaking wood, occasional detuned piano notes far apart. **60 BPM**, a heartbeat-like pulse.
- **Suno style:**
  ```
  horror ambient, low bowed strings, slow heartbeat pulse, creaking wood textures, sparse detuned piano notes, forest night, tension, E minor, 60 bpm, no melody, minimal, unsettling
  ```

### MUS_05 — Stinger Pack A (Forest & Camp scares) ⚡
Slice into: **05a Branch snap** (subtle low thump + string scrape), **05b Shoulder Stripe** (stalker glimpse at the camp fence: high string screech held 3 s, very quiet, *not* a jump-scare blast).
- **Suno style:**
  ```
  horror stingers collection, low thump hits, string scrapes, high violin harmonics screech, metallic shimmer, short isolated hits with silence between, cinematic sound design
  ```

### MUS_06 — "Forestry Yard" (Camp, the safe space) 🎵🔁
- **Where:** `CampCheckpoint` (after dropping into the yard) until the service door opens toward the runoff. Duck −8 dB during handset calls.
- **Vibe:** a moment to breathe, but sad. Soft felt piano, warm tape hiss, rain on canvas. The motif hidden in the left hand. Melancholic, not scary. **70 BPM.**
- **Suno style:**
  ```
  melancholic ambient, soft felt piano, warm tape hiss, rain on tarp, gentle pad, lonely, safe but sad, abandoned camp at night, E minor, 70 bpm, minimal, intimate
  ```

### MUS_07 — "Your Voice" (first handset call) ⚡
- **Where:** right after **VO_LOOP_CALL_01** finishes (first time only). Plays under the Driver's "That's my voice…" bark.
- **Vibe:** a music box playing the three-note motif **slightly out of tune**, then a low swell. 6–8 s.
- **Suno style:**
  ```
  music box melody, three-note descending motif, slightly out of tune, warped tape, low pad swell, eerie nostalgia, haunting, short
  ```

### MUS_08 — "Runoff" (Service door → Lookout) 🎵🔁
- **Where:** from the service door opening (`YardAction` service latch) through the runoff rocks and drainage tube, until the player reaches the lookout.
- **Vibe:** low and rushing. Sub-bass rumble that blends with the water. Inside the tube, filter it (low-pass 400 Hz) and let the overhead scrape be the scare.
- **Suno style:**
  ```
  dark ambient, rushing water rumble, sub bass drone, low brass swell, cold, wet, tension building slowly, no melody, E minor, cinematic horror underscore
  ```

### MUS_10 — "Cross When the Roof Gets Loud" (Ravine stealth) 🎵🔁 ⭐ *core gameplay track*
- **Where:** from the lookout until the cable is collected. **It follows the rain cycle** in `RainCycleController.CurrentPhase`:

| Rain phase | Music layer |
|---|---|
| **Drizzle** (10 s) | **10A**: sparse. A ticking pulse, a held low string. Quiet so footsteps are clearly audible, which is the player's "danger" signal. |
| **Rising** (2 s) | Crossfade 10A → 10B over the 2 s, plus a reverse swell |
| **Heavy** (8 s) | **10B**: fuller. Pounding low toms and a driving pulse. This is the **"GO" window**: the music tells the player it's safe to move. |
| **Taper** (2 s) | Crossfade back to 10A, plus a falling pitch whoosh as a warning |

- **How to make it with Suno:** generate **one 3-minute track** that starts sparse and turns heavy halfway. Cut the sparse section → **10A**, the heavy section → **10B** (same key and tempo, so they crossfade cleanly). **90 BPM.**
- **Suno style:**
  ```
  stealth horror underscore, ticking clock pulse, low sustained strings, sparse first half, second half heavy pounding low toms and driving pulse, rain storm, tension, E minor, 90 bpm, cinematic, no melody
  ```
- **Lyrics box:** `[Intro] [Sparse] [Instrumental] [Build] [Heavy] [Instrumental] [Break] [Outro] [End]`

### MUS_11 — Stinger Pack B (Detection) ⚡
- **11a "Heard"** → stalker enters `Investigate`: a single low string stab plus breath, 2 s. (It sits *on top* of the existing boot-scrape sound.)
- **11b "Spotted"** → stalker enters `Pursue`: a sharp brass/metal hit straight into MUS_12.
- **11c "Lost him"** → `Pursue` → `Search`: a descending filtered sweep, relief.
- **Suno style:**
  ```
  horror game stingers, low string stab, sharp metallic brass hit, descending filtered sweep, short isolated hits with silence between, aggressive, cinematic sound design
  ```

### MUS_12 — "Pursuit" (Ravine chase) 🎵🔁
- **Where:** while the stalker is in `Pursue` **outside** the yard. Fade out over 3 s when it drops back to `Search`.
- **Vibe:** sudden panic. Fast, but **lighter than the station chase** to save the big one for later. Frantic strings and pounding pulse. **130 BPM**, ~45 s loop.
- **Suno style:**
  ```
  horror chase music, frantic staccato strings, pounding low drums, panic, breathless, short loop, E minor, 130 bpm, cinematic, intense, no melody
  ```

### MUS_13 — "Caught" & "Again" (Capture / Respawn) ⚡
- **13a Caught** → `CaptureTriggered`: brutal low impact plus tape-stop as the screen fades. **Cut all music instantly.**
- **13b Again** → `CheckpointRestored`: 4 s. The motif's first note only, on detuned piano, then the area's music resumes from the start.
- **Suno style:**
  ```
  horror death stinger, massive low impact, tape stop slowdown, distorted, then silence, single detuned piano note with long reverb tail
  ```

### MUS_14 — "Cable Shed" (Checkpoint relief) ⚡
- **Where:** `CableCollected`. 6 s: warm low pad plus the motif in a **major** voicing, just once, as a small reward. Then the next track starts.
- **Suno style:**
  ```
  short relief cue, warm low synth pad swell, gentle piano, hopeful but fragile, three-note motif in major, soft, short
  ```

### MUS_15 — "Wind Gate" (Service trail) 🎵🔁
- **Where:** from leaving the shed until entering the station yard. Mix it so the **gate's rattle (the warning sound) is always on top**.
- **Vibe:** cold wind, rhythmic metal creaks as percussion, a slow climbing bass line. The station is close. **84 BPM.**
- **Suno style:**
  ```
  industrial dark ambient, howling wind, rhythmic metal creaks as percussion, slow rising bass line, cold, mechanical, tension, E minor, 84 bpm, cinematic
  ```

### MUS_16 — "Station Three" (Yard approach / repairs) 🎵🔁
- **Where:** from entering the yard through installing the fuse and cable. **Stop dead** (hard cut) the instant `GeneratorRunning` fires, so the generator roar takes over.
- **Vibe:** "almost there", and dread building. Electric hum, slow ticking, a hint of the motif on dulled synth. The calm before the storm. **96 BPM.**
- **Suno style:**
  ```
  dark synth underscore, electrical hum, slow ticking pulse, dull analog synth motif, abandoned radio station at night, anticipation, dread, E minor, 96 bpm, minimal, building
  ```

### MUS_17 — "Generator" (STATION CHASE) 🎵🔁 ⭐ *the action peak*
- **Where:** `GeneratorRunning` (after a **1 s gap** so the roar and the stalker's footsteps land first) → until `RadioRoomLatched`.
- **Vibe:** full industrial horror sprint. Machine rhythms, distorted bass, hammering metal percussion, screeching strings. The motif blasted on distorted synth in the drop. **145 BPM.** 60–75 s loop.
- **Suno style:**
  ```
  industrial horror chase, distorted bass, hammering metal percussion, machine rhythm, screeching strings, relentless, panic, aggressive, E minor, 145 bpm, cinematic action horror, dark synth
  ```
- **Lyrics box:** `[Intro] [Hit] [Instrumental] [Build] [Intense] [Instrumental] [Intense] [End]`

### MUS_18 — "Latched" (Door slam → Safe room) ⚡ + 🎵🔁
- **18a** on `RadioRoomLatched`: **hard-cut MUS_17**, then 1 s of silence. Let the stalker's door hit (VO_STK_08) land with **no music**.
- **18b** on `Withdrawn`: decompression bed. Low hum, slow breathing pad, rain on the window. Quiet so handset Call 4 is clear. Loop until the log is read.
- **Suno style (18b):**
  ```
  dark ambient decompression, low electrical hum, slow breathing synth pad, rain on window, exhausted, safe but shaken, E minor, very minimal, quiet
  ```

### MUS_19 — "Handwriting" (The Reveal) 🎵 ⭐ *emotional peak*
- **Where:** opening the **`station_handwriting_reveal`** note panel. Plays once, about 90 s, and keeps going after the panel closes.
- **Vibe:** the twist lands. Solo felt piano plays the **full motif** clearly for the first time, then strings join. Grief, recognition, "I've been here before." **66 BPM.**
- **Suno style:**
  ```
  emotional cinematic piano, solo felt piano, three-note descending motif stated clearly, slow strings join, grief, realization, bittersweet, E minor, 66 bpm, intimate, tape warmth
  ```

### Radio desk channels (diegetic) 📻
| Channel | Audio |
|---|---|
| **A** | MUS_01c (cab song through heavy static) |
| **B** | Static loop (already in code as `RadioStaticLoop`) |
| **C** | Two-note rescue pulse (already in code as `RescueTwoNoteClip`) |

### MUS_20 — "We Hear You" (SOS answered) 🎵
- **Where:** starts **under** the operator's reply line (`SosAcknowledged`). 30–40 s.
- **Vibe:** the first real hope. Warm strings swell and the motif finally resolves to **G major**. No triumph fanfare: relief, tears. **72 BPM.**
- **Suno style:**
  ```
  hopeful cinematic swell, warm strings, gentle piano, resolving to major key, relief, emotional, dawn feeling, G major, 72 bpm, intimate, not triumphant
  ```

### MUS_21 — "The Road Out" (East exit → Checkpoint 3) 🎵🔁
- **Where:** after the east door unlocks, down the switchback to the truck. Fade it under the truck's idle as you get close.
- **Vibe:** walking out of a nightmare. Rain easing, soft guitar and piano, the motif in **major** on the guitar. A little uncertainty underneath: is it really over? **80 BPM** (same tempo as the cab song, on purpose).
- **Suno style:**
  ```
  hopeful ambient, soft clean electric guitar, gentle piano, light rain easing, quiet uncertainty underneath, walking home at dawn, G major, 80 bpm, warm tape, cinematic indie
  ```

### MUS_22 — "Departure" (Truck ending) 📻 → 🎵
- **Where:** `EndingTriggered` (Board Rescue Truck).
- **Sequence:** truck idle → **SOS echo voice** (VO_DRV_SOS_ECHO) on the cab radio → **MUS_01d** (cab song) faint from the truck radio → it opens out from the radio into full stereo → fade to black → **MUS_23**.

### MUS_23 — "Take Me Back (Reprise)" (Credits) 🎵 vocal
- **Where:** end screen and credits.
- **Vibe:** the same song as MUS_01, stripped down: acoustic guitar, piano, close vocal. Bittersweet. The person escaped, but the island keeps playing the song.
- **Suno style:** *(use MUS_01's Persona, or Cover MUS_01)*
  ```
  acoustic ballad reprise, fingerpicked acoustic guitar, soft piano, intimate close vocal, rain, bittersweet, nostalgic, 1970s folk warmth, G major, 76 bpm, tape
  ```
- **Lyrics:** reuse MUS_01, but end with this new final verse and outro:
  ```
  [Final Verse]
  Now the road runs on past the turn-off
  And the lamp in the trees burns low
  If I wake in the car with the radio on
  There's a note — and the way to go

  [Outro]
  Take me back...
  ...or let me go
  [End]
  ```

### MUS_24 — Pause Menu
- **No new track.** Apply a **low-pass filter (≈ 600 Hz) and −10 dB** to whatever is playing (an AudioMixer snapshot). It feels like hearing the world through a closed door, and it's cheaper and more cohesive than a separate track.

---

## 4. Mix and ducking targets

| Bus | Level | Rule |
|---|---|---|
| Dialogue | 0 dB (ref) | Always on top |
| SFX (footsteps, planks, gate, generator) | −3 dB | **Gameplay-critical sounds always beat music** |
| Rain | −6 dB | Must stay readable: it's a mechanic |
| Music | −12 dB | **Ducks −8 dB** while any VO plays (handset calls, operator) |
| Diegetic radio (01b/c/d) | 3D on SFX bus | Not affected by music ducking |

**Music export spec:** WAV 48 kHz stereo → Unity *Streaming*, Vorbis quality 60. Stingers → *Decompress On Load*. Folder: `Assets/_Project/Audio/Music/`. Name files by cue ID, e.g. `MUS_10A_RavineDrizzle.wav`.

---

## 5. Generation checklist (in priority order)

1. ⭐ MUS_01 Cab Song (and its 4 cuts)
2. ⭐ MUS_10 Ravine stealth (A/B layers)
3. ⭐ MUS_17 Generator chase
4. ⭐ MUS_19 Reveal
5. MUS_23 Credits reprise
6. MUS_00, 02, 04, 06, 08, 15, 16, 18b, 20, 21 (beds)
7. Stinger packs: MUS_03, 05, 07, 11, 13, 14

</details>
