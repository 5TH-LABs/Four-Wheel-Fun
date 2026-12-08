# Survival Game Puzzle Design Library

**33 puzzle concepts | 13 foundational + 20 advanced | 2 combined encounters**

## 1. Design goals

Create item-finding, environmental deduction and NPC-manipulation puzzles that reward observation, planning and improvisation. The core loop is: **Observe → Discover → Plan → Distract/manipulate → Retrieve → Escape.** Avoid making every challenge a fetch quest or a timed stealth gate.

This document compiles the ideas from the two preceding discussions. Game names are design inspirations, not claims that every proposed puzzle exists in that exact form. No fresh source verification was performed for this compilation. Ratings and timings are design estimates, not playtest data.

## 2. Ranking methodology

| Criterion | Scale | Weight |
|---|---|---:|
| Fun | 1 = dull; 5 = highly engaging | 40% |
| Ease of implementation | 1 = expensive/complex; 5 = straightforward | 25% |
| Frustration | 1 = low; 5 = high (lower is better) | 20% |
| Player difficulty | 1 = trivial; 3 = moderate; 4 = challenging; 5 = very hard | 15% |

Overall score = `8 × Fun + 5 × Ease + 4 × (6 − Frustration) + 3 × (5 − abs(Difficulty − 4))`. Maximum 100. Difficulty 4 is the preferred target. Ties favor higher fun, then higher difficulty, then stable puzzle ID. All 33 concepts are recalculated under this single methodology, so some scores differ from the earlier chat rankings. Ease assumes basic inventory, interactions and NPC navigation already exist.

## 3. Unified ranked comparison

| Rank | ID | Puzzle | Tier | Fun ↑ | Ease ↑ | Frustration ↓ | Difficulty | Score / 100 |
|---:|---|---|---|---:|---:|---:|---:|---:|
| 1 | B01 | Delayed sound distraction | Foundational | 5 | 4 | 1 | 3 | 92 |
| 2 | A01 | Interconnected machine puzzle | Advanced | 5 | 4 | 2 | 4 | 91 |
| 3 | A02 | NPC behaviour deduction | Advanced | 5 | 4 | 2 | 4 | 91 |
| 4 | A03 | Evidence-based item identification | Advanced | 5 | 4 | 2 | 4 | 91 |
| 5 | A04 | Multi-stage NPC distraction | Advanced | 5 | 4 | 2 | 4 | 91 |
| 6 | A05 | Object substitution | Advanced | 5 | 4 | 2 | 4 | 91 |
| 7 | B02 | Environmental distraction | Foundational | 4 | 5 | 1 | 3 | 89 |
| 8 | B03 | NPC routine manipulation | Foundational | 5 | 4 | 2 | 3 | 88 |
| 9 | A09 | Hidden message reconstruction | Advanced | 4 | 5 | 2 | 4 | 88 |
| 10 | A10 | Logical item arrangement | Advanced | 4 | 5 | 2 | 4 | 88 |
| 11 | B06 | Multiple-solution obstacle | Foundational | 5 | 3 | 1 | 3 | 87 |
| 12 | A06 | Environmental chain reaction | Advanced | 5 | 3 | 2 | 4 | 86 |
| 13 | A07 | Limited electricity management | Advanced | 5 | 3 | 2 | 4 | 86 |
| 14 | A08 | NPC personality manipulation | Advanced | 5 | 3 | 2 | 4 | 86 |
| 15 | B04 | Throwable distraction | Foundational | 4 | 5 | 1 | 2 | 86 |
| 16 | B05 | Environmental clue hunting | Foundational | 4 | 5 | 2 | 3 | 85 |
| 17 | B07 | Hidden item investigation | Foundational | 4 | 5 | 2 | 3 | 85 |
| 18 | B08 | Resource-based decisions | Foundational | 5 | 3 | 2 | 3 | 83 |
| 19 | A11 | Voice authentication (fictional) | Advanced | 4 | 4 | 2 | 4 | 83 |
| 20 | A12 | Multi-layer hidden compartment | Advanced | 4 | 4 | 2 | 4 | 83 |
| 21 | A13 | NPC routine synchronization | Advanced | 5 | 3 | 3 | 4 | 82 |
| 22 | B09 | Power rerouting | Foundational | 4 | 4 | 2 | 3 | 80 |
| 23 | B10 | Physical object manipulation | Foundational | 4 | 4 | 2 | 3 | 80 |
| 24 | B11 | Item combination | Foundational | 4 | 4 | 2 | 3 | 80 |
| 25 | A14 | Sound frequency tuning | Advanced | 4 | 4 | 3 | 4 | 79 |
| 26 | A15 | Fluid transfer puzzle | Advanced | 4 | 4 | 3 | 4 | 79 |
| 27 | A16 | Map reconstruction | Advanced | 4 | 4 | 3 | 4 | 79 |
| 28 | A17 | Moving enemy as a puzzle tool | Advanced | 5 | 2 | 3 | 4 | 77 |
| 29 | A18 | Light and shadow manipulation | Advanced | 5 | 2 | 3 | 4 | 77 |
| 30 | B12 | Remote co-op assistance | Foundational | 5 | 2 | 3 | 4 | 77 |
| 31 | A20 | Dual-state environment puzzle | Advanced | 5 | 2 | 3 | 5 | 74 |
| 32 | A19 | Weight distribution puzzle | Advanced | 4 | 3 | 3 | 4 | 74 |
| 33 | B13 | Light-sensitive enemy | Foundational | 4 | 3 | 3 | 4 | 74 |

## 4. Foundational puzzle ideas

### B01. Delayed sound distraction

**Overall rank:** 1 / 33 · **Score:** 92/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 1/5 · **Difficulty:** 3/5

**Game inspiration:** Hello Neighbor; Alien: Isolation.

**Gameplay:** Find a timed alarm, place it in a different room and set it. When the NPC investigates, retrieve the guarded keycard.

**Implementation:** Countdown timer, sound event, investigation state, item placement.

**Anti-frustration design:** Provide audible countdown feedback and a reusable alarm.

### B02. Environmental distraction

**Overall rank:** 7 / 33 · **Score:** 89/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 1/5 · **Difficulty:** 3/5

**Game inspiration:** Hitman; Granny; Untitled Goose Game.

**Gameplay:** Use a radio, tap, washing machine or doorbell to make a caretaker leave a storage entrance. Different objects cause different responses.

**Implementation:** Interactable props, stimulus tags and shared NPC investigation behavior.

**Anti-frustration design:** Show the NPC reaction clearly; allow the disturbance to be reset.

### B03. NPC routine manipulation

**Overall rank:** 8 / 33 · **Score:** 88/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Hitman; Untitled Goose Game.

**Gameplay:** Observe an NPC who puts keys down while doing a task. Wait for the routine or trigger that task early, then steal the keys.

**Implementation:** Waypoints, scheduled actions, item attachments and state transitions.

**Anti-frustration design:** Use short, repeatable routines and recognizable animation cues.

### B04. Throwable distraction

**Overall rank:** 15 / 33 · **Score:** 86/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 1/5 · **Difficulty:** 2/5

**Game inspiration:** The Last of Us; Granny; Alien: Isolation.

**Gameplay:** Find stones, bottles, cans or toys and throw them away from the objective. Choose a prop based on noise, durability and investigation duration.

**Implementation:** Throw targeting, impact event, sound radius and NPC navigation.

**Anti-frustration design:** Use forgiving targeting and make basic distraction objects readily available.

### B05. Environmental clue hunting

**Overall rank:** 16 / 33 · **Score:** 85/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** The Last of Us Part II; Resident Evil.

**Gameplay:** A medicine cabinet code is linked to a birthday; compare a photo and marked calendar, then distract the patrolling NPC to enter the code.

**Implementation:** Inspectable notes, contextual clues and keypad validation.

**Anti-frustration design:** Keep clues accessible and record discovered information in a journal.

### B06. Multiple-solution obstacle

**Overall rank:** 11 / 33 · **Score:** 87/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 1/5 · **Difficulty:** 3/5

**Game inspiration:** Amnesia: The Bunker.

**Gameplay:** Access a locked medical storeroom by finding a key, luring the NPC into opening it, or spending a tool to open an alternate route.

**Implementation:** Shared objective state, multiple route conditions and resource consumption.

**Anti-frustration design:** At least one recoverable route remains available after mistakes.

### B07. Hidden item investigation

**Overall rank:** 17 / 33 · **Score:** 85/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Little Nightmares II.

**Gameplay:** Identify the correct teddy bear from a photograph, inspect its stitched compartment and extract a key while avoiding the NPC.

**Implementation:** Inspectable objects, hidden item flags and reveal animation.

**Anti-frustration design:** Use clear distinguishing features rather than pixel hunting.

### B08. Resource-based decisions

**Overall rank:** 18 / 33 · **Score:** 83/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Amnesia: The Bunker.

**Gameplay:** Decide whether a battery should power a distraction radio, flashlight or shortcut panel. Each option changes the route and risk.

**Implementation:** Inventory resource tracking, device states and alternate routes.

**Anti-frustration design:** Never make an irreversible resource choice block the main objective.

### B09. Power rerouting

**Overall rank:** 22 / 33 · **Score:** 80/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Resident Evil 2; Alien: Isolation; Poppy Playtime.

**Gameplay:** Install a missing fuse, power a radio to draw the guard away, then reroute electricity to unlock the storage door.

**Implementation:** Switches, circuit states, device interactions and investigation timer.

**Anti-frustration design:** Make current power routing visible and give enough time to switch devices.

### B10. Physical object manipulation

**Overall rank:** 23 / 33 · **Score:** 80/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Resident Evil 2; Little Nightmares II.

**Gameplay:** Move a trolley underneath a high ventilation opening. The trolley makes noise, so distract the NPC before moving it.

**Implementation:** Snapped movement positions, push animation, noise event and climb trigger.

**Anti-frustration design:** Avoid unreliable physics and allow interrupted movement to resume.

### B11. Item combination

**Overall rank:** 24 / 33 · **Score:** 80/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 3/5

**Game inspiration:** Resident Evil; Alien: Isolation.

**Gameplay:** Combine a radio and battery to make a distraction device; alternatively combine a magnet and string to retrieve an inaccessible key.

**Implementation:** Recipe data, inventory transformation and item-use targets.

**Anti-frustration design:** Telegraph plausible recipes and avoid arbitrary combinations.

### B12. Remote co-op assistance

**Overall rank:** 30 / 33 · **Score:** 77/100 · **Fun:** 5/5 · **Ease:** 2/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Lethal Company.

**Gameplay:** One player operates cameras, doors and speakers while another enters a dangerous room to retrieve supplies.

**Implementation:** Networked interaction states, operator UI and shared objective tracking.

**Anti-frustration design:** Provide a solo alternative if the game supports solo play; avoid long forced waits.

### B13. Light-sensitive enemy

**Overall rank:** 33 / 33 · **Score:** 74/100 · **Fun:** 4/5 · **Ease:** 3/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Little Nightmares II.

**Gameplay:** Find a portable lamp, position it to immobilize a creature and collect an item behind it.

**Implementation:** Light detection, enemy immobilization and lamp placement.

**Anti-frustration design:** Use wide detection angles, clear feedback and forgiving positioning.


## 5. Advanced puzzle ideas

### A01. Interconnected machine puzzle

**Overall rank:** 2 / 33 · **Score:** 91/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Amnesia: The Bunker; Resident Evil 2.

**Gameplay:** A basement is flooded. Inspect the pump, discover missing power, find a fuse, distract the electrical-room NPC, restore power and drain the basement. The running pump draws attention to the objective.

**Implementation:** Dependency flags, device states, water-level animation and sound events.

**Anti-frustration design:** Keep repaired machinery fixed after failure; give readable machine-status feedback.

### A02. NPC behaviour deduction

**Overall rank:** 3 / 33 · **Score:** 91/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman; Untitled Goose Game.

**Gameplay:** The cabinet requires a long safe opening. A radio draws the NPC briefly; a power outage or overflowing sink causes a longer task. Observe or test responses and select the appropriate disturbance.

**Implementation:** Stimulus priorities, investigation task durations and NPC animations.

**Anti-frustration design:** Communicate time through animations and sound, not exact hidden timers.

### A03. Evidence-based item identification

**Overall rank:** 4 / 33 · **Score:** 91/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman 3 (Dartmoor); Silent Hill 2.

**Gameplay:** Five similar briefcases are present. Use shift records, owner tags, photographs and damage marks to identify the case belonging to the correct employee before a patrol returns.

**Implementation:** Clue data, inspectable props, case IDs and validation.

**Anti-frustration design:** Author clues that uniquely identify the case; wrong choices cause recoverable setbacks.

### A04. Multi-stage NPC distraction

**Overall rank:** 5 / 33 · **Score:** 91/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman; Hello Neighbor.

**Gameplay:** Distract NPC A with a radio, steal a security key, use it at a panel to distract NPC B, then reach the target. The order of actions matters.

**Implementation:** Two NPC state machines, keyed interaction and timed events.

**Anti-frustration design:** Give a safe planning area, generous overlap and reusable distractions.

### A05. Object substitution

**Overall rank:** 6 / 33 · **Score:** 91/100 · **Fun:** 5/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman; Untitled Goose Game (systemic stealth inspiration).

**Gameplay:** An NPC checks an artifact on a table. Find or assemble a convincing replica and swap it during a distraction so the NPC does not immediately notice.

**Implementation:** Object tags, swap interaction, replica recipes and scripted inspection.

**Anti-frustration design:** Use visible matching criteria and let players correct an imperfect replica.

### A06. Environmental chain reaction

**Overall rank:** 12 / 33 · **Score:** 86/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hello Neighbor; Untitled Goose Game.

**Gameplay:** Arrange a toy car, ramp and trigger so the moving toy rings a distant bell. Use the resulting distraction to enter a workshop.

**Implementation:** Snapped component placement, scripted transitions and sound trigger.

**Anti-frustration design:** Preview the cause-and-effect chain; avoid dependence on erratic physics.

### A07. Limited electricity management

**Overall rank:** 13 / 33 · **Score:** 86/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Amnesia: The Bunker; Resident Evil.

**Gameplay:** A nine-unit generator must power a shutter (4), distraction radio (3) and protective lighting (2). Optional fan (3) and camera (2) compete for capacity. Discover which systems matter, then allocate power.

**Implementation:** Device cost data, capacity check, switches and NPC/device states.

**Anti-frustration design:** Overloads should be recoverable; show current load and device effects.

### A08. NPC personality manipulation

**Overall rank:** 14 / 33 · **Score:** 86/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman; Untitled Goose Game.

**Gameplay:** A fearful NPC avoids a disturbance, while a protective NPC follows them. Create the correct situation to move both away from the objective. Other traits include curiosity, aggression, orderliness and suspicion.

**Implementation:** Shared AI state machine with per-NPC stimulus priorities and social reactions.

**Anti-frustration design:** Teach each personality through consistent, observable behavior.

### A09. Hidden message reconstruction

**Overall rank:** 9 / 33 · **Score:** 88/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Silent Hill 2; Resident Evil 4.

**Gameplay:** Find three torn document fragments, arrange them, and interpret a message revealing an NPC’s hidden key location or routine.

**Implementation:** Drag-and-drop or snap slots, fragment IDs and clue journal.

**Anti-frustration design:** Use legible fragments and distinctive edges; save collected pieces.

### A10. Logical item arrangement

**Overall rank:** 10 / 33 · **Score:** 88/100 · **Fun:** 4/5 · **Ease:** 5/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Resident Evil 2 chess plugs; Dishonored 2 Jindosh Lock.

**Gameplay:** Find Eye, Moon, Key and Flame tokens. Clues: Eye immediately left of Moon; Flame at one end; Key right of Moon; Flame right of Key. Correct order: Eye, Moon, Key, Flame.

**Implementation:** Slot UI, token IDs and arrangement validation.

**Anti-frustration design:** Ensure one unique solution (the final clue resolves ambiguity); allow unlimited rearrangement.

### A11. Voice authentication (fictional)

**Overall rank:** 19 / 33 · **Score:** 83/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Prey (Gathering Echoes).

**Gameplay:** A fictional terminal needs several prerecorded authorization fragments. Collect available clips and trigger a scripted NPC dialogue event to obtain the last one; assemble the sequence.

**Implementation:** Prerecorded dialogue, collection flags and sequence validation.

**Anti-frustration design:** Avoid real voice recognition; offer subtitles and visible clip labels.

### A12. Multi-layer hidden compartment

**Overall rank:** 20 / 33 · **Score:** 83/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 2/5 · **Difficulty:** 4/5

**Game inspiration:** Resident Evil 4; Resident Evil Village.

**Gameplay:** Locate a music box handle, infer the melody from a clue, rotate the mechanism and reveal a concealed key. Playing the melody attracts an NPC.

**Implementation:** Item sockets, rotation or sequence minigame, reveal animation and sound event.

**Anti-frustration design:** Preserve completed stages and provide visual equivalents for melody clues.

### A13. NPC routine synchronization

**Overall rank:** 21 / 33 · **Score:** 82/100 · **Fun:** 5/5 · **Ease:** 3/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Hitman (routine-based stealth inspiration).

**Gameplay:** Two NPCs leave their rooms at different times. Delay one routine by moving a prop or triggering a conversation until both routes are temporarily unguarded.

**Implementation:** Routine scheduler, interruption events and NPC task states.

**Anti-frustration design:** Use obvious cues for the shared safe window and allow repeated attempts.

### A14. Sound frequency tuning

**Overall rank:** 25 / 33 · **Score:** 79/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Survival-horror sound systems; fictional adaptation.

**Gameplay:** Find a broken sound device, consult experiment notes or sample recordings and tune it to a pattern that lures a particular creature away.

**Implementation:** Discrete frequency/pattern controls, matching logic and sound events.

**Anti-frustration design:** Include visual waveform or symbol feedback and generous matching tolerance.

### A15. Fluid transfer puzzle

**Overall rank:** 26 / 33 · **Score:** 79/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Resident Evil 2 laboratory cartridge puzzle.

**Gameplay:** Measure exactly four units of coolant using only three- and five-unit containers. Operating the machine produces noise, so prepare a distraction first.

**Implementation:** Integer volume state, fill/empty/pour operations and machine activation.

**Anti-frustration design:** Unlimited water and retries; no enemy-triggered loss of completed measurements.

### A16. Map reconstruction

**Overall rank:** 27 / 33 · **Score:** 79/100 · **Fun:** 4/5 · **Ease:** 4/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Silent Hill 2; Resident Evil 2 (exploration inspiration).

**Gameplay:** Assemble torn floor-plan pieces to discover an unaccounted-for space between rooms. Locate the hidden entrance and bypass an NPC-controlled corridor.

**Implementation:** Map fragment placement, clue state and concealed entrance trigger.

**Anti-frustration design:** Use landmarks and room labels to avoid ambiguous assembly.

### A17. Moving enemy as a puzzle tool

**Overall rank:** 28 / 33 · **Score:** 77/100 · **Fun:** 5/5 · **Ease:** 2/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Amnesia; systemic survival-horror encounters.

**Gameplay:** A creature can break a barrier the player cannot move. Lure it to the designated obstacle, provoke a scripted reaction, then retrieve the exposed item.

**Implementation:** Enemy targeting, breakable object states and scripted attack reaction.

**Anti-frustration design:** Use generous trigger zones and alternate lures if an attempt fails.

### A18. Light and shadow manipulation

**Overall rank:** 29 / 33 · **Score:** 77/100 · **Fun:** 5/5 · **Ease:** 2/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Little Nightmares II; Resident Evil 7 shadow puzzles.

**Gameplay:** Reposition lamps, mirrors or blockers to form a safe lit route through a creature-filled room. Limited electricity may require changing the light configuration in stages.

**Implementation:** Predefined light zones, snapped mirror positions, power rules and NPC checks.

**Anti-frustration design:** Keep safe zones obvious; avoid precision aiming or real optical simulation.

### A19. Weight distribution puzzle

**Overall rank:** 32 / 33 · **Score:** 74/100 · **Fun:** 4/5 · **Ease:** 3/5 · **Frustration:** 3/5 · **Difficulty:** 4/5

**Game inspiration:** Adventure-game counterweight puzzles; original survival adaptation.

**Gameplay:** A six-unit artifact sits on a pressure-sensitive pedestal. Find and combine objects totaling six units (e.g. two plus four) and substitute them before the NPC inspection.

**Implementation:** Numeric weight tags, slot validation, swap interaction and alarm trigger.

**Anti-frustration design:** Provide weight clues and reversible swaps; use an atomic game interaction.

### A20. Dual-state environment puzzle

**Overall rank:** 31 / 33 · **Score:** 74/100 · **Fun:** 5/5 · **Ease:** 2/5 · **Frustration:** 3/5 · **Difficulty:** 5/5

**Game inspiration:** Systemic survival-horror and immersive sim design.

**Gameplay:** Switch a facility between normal and emergency mode. Normal mode opens storage and powers the elevator; emergency mode opens main doors, changes lighting and redirects NPCs. Carry items and reposition objects across both states in the right order.

**Implementation:** Global mode state, per-device rules, NPC behavior profiles and persistent object states.

**Anti-frustration design:** Show mode effects on a diagram, permit switching back and preserve progress.

## 6. Combined encounters

### C01. The guarded key (signature encounter)

**Goal:** Retrieve a key next to an NPC and unlock an escape route.

1. Observe the key and the guard’s routine.
2. Explore and discover a broken radio, battery and throwable objects.
3. Choose an approach: repair the radio, throw an object, or exploit the natural routine.
4. Create a safe opening and collect the key.
5. Escape before the NPC returns and notices the missing key.

**Advanced variation:** The NPC checks the key visually, so the player needs a replica or a second disturbance.

**Reusable concepts:** B01, B03, B04, B06, B11, A05.

### C02. The restricted facility (major chapter encounter)

**Goal:** Retrieve an emergency access card from restricted storage.

The maintenance room contains a fuse box and battery; the staff room has a radio and clue; security contains NPC A and a control panel; storage contains NPC B and the access card. The player can choose among three routes:

| Approach | Requirements | Target difficulty |
|---|---|---:|
| Technical | Restore power, operate control panel, redirect NPCs | 4/5 |
| Behavioral | Study routines, stage two distractions, obtain security key | 4/5 |
| Deduction | Interpret maintenance clues and find a hidden alternate entrance | 4/5 |

**Reusable concepts:** B05, B06, B09, A01, A02, A04, A07, A13, A16.

Keep routes independent enough that a failed plan does not block the others. Persist major progress after detection or retreat.

## 7. Difficulty progression and balancing

| Stage | Player experience | Example |
|---|---|---|
| 1 — Learn | One mechanic | Throw an object to distract the NPC |
| 2 — Understand | Compare effects | Discover which disturbance keeps the NPC away |
| 3 — Combine | Two or three dependencies | Repair a radio, find a clue and retrieve a key |
| 4 — Strategize | Plan interacting systems | Manipulate two NPCs while solving a machine puzzle |
| 5 — Master | Plan across changing states | Manage power, routines, doors and limited resources |

| Parameter | Initial playtest target |
|---|---|
| Small puzzle | 30–90 seconds |
| Normal puzzle | 2–4 minutes |
| Advanced puzzle | 4–7 minutes |
| Major chapter puzzle | 6–10 minutes |
| Required items per normal puzzle | 1–3 |
| Distraction duration | 10–25 seconds initially; longer when travel or interaction demands it |
| Major obstacle solutions | 2–3 where feasible |
| First subtle hint | 60–90 seconds of no progress |
| Failure recovery | Under 15 seconds where practical |
| Puzzle mix | 20% tutorial/simple; 45% medium; 25% advanced; 10% chapter puzzles |

These are starting targets to tune after observing players, not industry benchmarks. Provide clues before threats become urgent. Preserve collected items and solved sub-puzzles, make feedback readable, and offer graduated hints without immediately revealing solutions. Provide captions and visual cues for audio-dependent puzzles.

## 8. Development priorities

Build shared systems rather than 33 bespoke implementations.

| Priority | Reusable system | Enables |
|---:|---|---|
| 1 | Inventory, inspection, item use and persistent objective state | Nearly all puzzles |
| 2 | NPC sound detection, navigation and investigation states | Distractions, stealth, chain reactions |
| 3 | Environmental interactions and dependency flags | Machines, doors, power, hidden compartments |
| 4 | NPC routine scheduling and stimulus priorities | Behavioral deduction and synchronization |
| 5 | Timers and scripted event chains | Delayed and multi-stage distractions |
| 6 | Item combination, placement slots and validation | Crafting, substitution, arrangement and weight puzzles |
| 7 | Clue journal and reusable minigame UI | Evidence, documents, maps and tuning |

Recommended first prototypes: NPC behaviour deduction, interconnected machines, multi-stage distractions, object substitution, evidence-based deduction and environmental chain reactions. These cover both intellectual challenge and systemic stealth using reusable foundations.

## 9. Streaming and replayability potential

The most promising concepts for emergent clips are environmental chain reactions, moving enemies as puzzle tools, NPC personality manipulation, multi-stage distractions, object substitution, and routine synchronization. This is a qualitative design hypothesis, not a prediction of virality. Logical arrangements and fluid puzzles are useful for pacing but tend to produce fewer emergent outcomes.

## 10. Patterns to avoid

- Random drawer searches and long repetitive fetch chains.
- Complicated arithmetic or memorization unrelated to the setting.
- Arbitrarily short timers and inconsistent NPC responses.
- Pixel-perfect interactions, untelegraphed traps and mandatory long backtracking.
- Consumable puzzle items that can be permanently lost.
- Repeated full resets after a small mistake.
- Adding difficulty solely through more enemies or more required items.

## 11. Playtest checklist

- [ ] Can players infer the goal and the relevant rules from the environment?
- [ ] Is the solution logically valid, and are alternate answers handled?
- [ ] Can players recover after losing an item or being detected?
- [ ] Are NPC reactions and timing consistent and readable?
- [ ] Does the puzzle reward thinking rather than repeated searching?
- [ ] Are audio and visual clues accessible?
- [ ] Does the puzzle remain fun after the first attempt?
- [ ] Does completion time match the desired pacing?
- [ ] Are the implementation and QA costs appropriate for the game?

## 12. Reference games for further research

- AAA / immersive sim: Resident Evil 2 Remake, Resident Evil 4 Remake, Resident Evil 7, Resident Evil Village, The Last of Us Part II, Hitman: World of Assassination, Alien: Isolation, Silent Hill 2 Remake, Dishonored 2, Prey (2017).
- Indie / horror / systemic: Amnesia: The Bunker, Amnesia: The Dark Descent, Hello Neighbor, Little Nightmares II, Poppy Playtime, Untitled Goose Game, Granny, Lethal Company, Escape the Backrooms, The Outlast Trials.

These titles are a research shortlist from the earlier discussion. The proposed concepts are adaptations, not instructions to reproduce particular levels or copyrighted assets.
