# Tharindu Day 1–2 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.
> **Do not start any task before Nov 29, 12:00 Sri Lanka time.** For the same reason this plan holds names and assertions only, no code.

**Goal:** Shared contracts, a first-person player, reusable world components and a walkable grey-box island by the end of Nov 30.

**Architecture:** `FWF.Core` holds interfaces, events and shared components; features reference only Core. One `GameState` object owns the event hub; levels are wired with colliders and UnityEvents.

**Tech Stack:** Unity 6000.6.10f1, URP, Input System, C# 9, Unity Test Framework.

**Spec:** [`GDD.md`](../../../GDD.md) §5, §6, §7.3, §8, §13.

## Revised order (Dec 1)
Only Task 1 was done by Dec 1, so the rest runs **playable first**. Names and tests below still apply.

1. Share Task 1 and the asset work (one PR).
2. Task 2, player.
3. Task 5, island and main scene, with the first builds. A script generates a draft that is then tuned by hand;
   it never overwrites the saved prefab. The main-scene test checks one player and one `GameState`; the fire
   count is added with Task 4.
4. Task 3, interaction, plus a Core event `InteractionChanged(prompt, holdProgress)`, raised only on change, so
   the HUD can show the prompt without referencing Player (separate small Core PR).
5. Task 4, checkpoints and respawn; then put checkpoints on the fires.

Found in the vendor controller: it has no asmdef (add one so `FWF.Player` can reference it); its stamina refills
in 5 s, not 8; it needs public movement state and injectable move, sprint and look inputs (tests and gamepad);
jump and zoom are turned off (not in the GDD; right mouse is the radio).

## Global Constraints
- Windows64 and WebGL; no threads, no `System.IO`; no Ctrl bindings.
- No `Find*`/`GetComponent` in `Update`, no per-frame allocations.
- `[SerializeField] private`, one MonoBehaviour per file, tunables in ScriptableObjects.
- Console: 0 errors, 0 new warnings. Tests: `./scripts/unity-test.sh` (editor closed).
- Branch `feat/tharindu-<topic>`, small PRs, rebase only, no AI attribution.

## Review Focus
- Focus or pointer lock lost while sprinting or holding E → movement stops, hold cancels, game pauses (Tasks 2, 3).
- Interactable destroyed or disabled during a hold → hold cancels, no exception (Task 3).
- Hit while already down or respawning → ignored (Task 4).
- Trigger entered by something other than the player → ignored (Task 3).
- Very long frame (browser tab resumed) → player does not pass through walls (Task 2).

---

### Task 1: Core contracts (merge first, by Nov 29 evening)
**Files:** `Assets/_Project/Core/Contracts/*.cs`, `Core/GameState.cs`, `Core/GameEvents.cs`; test `Tests/EditMode/CoreContractTests.cs`.

**Produces** (namespace `FWF.Core`; teammates build against these):
- `IInteractable`: `string Prompt`, `float HoldSeconds`, `bool CanInteract`, `void Interact()`
- `IDamageable`: `void Hit()`
- `ISignalSource`: `Vector3 Position`, `bool IsAvailable`
- `NoiseEvent(Vector3 Position, float Radius)` readonly struct
- `enum CreatureState { Patrol, Investigate, Chase, Search }`
- `enum MessageLevel { Broken, Partial, Clear }`
- `MessageRequest(string Text, MessageLevel Level)` readonly struct
- `Condition : MonoBehaviour` (abstract): `bool IsMet`, `event Action Changed`
- `GameEvents`: events `NoiseEmitted(NoiseEvent)`, `TraceChanged(float)`, `TraceTriggered(Vector3)`, `AlertChanged(int)`, `CreatureStateChanged(CreatureState, Vector3)`, `PartCollected(string)`, `MessageRequested(MessageRequest)`, `PlayerHit()`, `PlayerDowned()`, `GameWon()`, each with a matching `Raise…` method
- `GameState : MonoBehaviour`: `static GameState Instance`, `GameEvents Events`

- [ ] Test `RaiseNoise_DeliversPositionAndRadius`: a subscriber receives the same values.
- [ ] Test `Raise_WithNoSubscribers_DoesNotThrow` for every event.
- [ ] Test `GameState_SecondInstance_IsDestroyed`: `Instance` stays the first.
- [ ] Run tests, see them fail; implement; run, see them pass.
- [ ] Commit `feat: add core contracts`; open PR; tell the team the names.

### Task 2: Player controller
**Files:** `Features/Player/FWF.Player.asmdef`, `Scripts/PlayerTuning.cs`, `PlayerNoise.cs`, `Player.prefab`, `Player_TestScene.unity`; tests in `Tests/PlayMode/PlayerTests.cs`. Build on `Assets/ModularFirstPersonController` (kept, GDD D-019). Its defaults differ from GDD §6: crouch is Left Ctrl (banned on WebGL), zoom is on right mouse (the radio button), Space jumps, FOV 60, walk 5, sprint 7, and it reads no gamepad. Set these on our prefab; keep vendor edits minimal.

**Consumes:** `GameEvents.RaiseNoise`. **Produces:** `Player.prefab` tagged `Player`.

Values: walk 4, sprint 6.5, crouch 2 m/s; stamina 5 s, refill 8 s; full speed in 0.15 s; FOV 70 (60–90); noise radius crouch 3, walk 8, sprint 18 m, emitted twice a second while moving.

- [ ] Tests: `Walk_Reaches4MetresPerSecond`, `Sprint_StopsAfter5Seconds`, `Crouch_EmitsRadius3`, `StandingStill_EmitsNoNoise`, `LongFrame_DoesNotPassThroughWall`, `FocusLost_StopsMovement`.
- [ ] See them fail; implement on the kept controller (it is Rigidbody-based, reads legacy input); see them pass.
- [ ] Check by hand in the test scene: mouse look, WASD, gamepad.
- [ ] Commit `feat: add first-person player`; PR.

### Task 3: Interaction, trigger and condition components
**Files:** `Core/Interaction/Interactable.cs`, `PlayerInteractor.cs` (in `Features/Player`), `Core/World/TriggerZone.cs`, `Core/World/AllConditions.cs`, `Core/World/ConditionGate.cs`, `Core/World/ToggleCondition.cs`; test `Tests/PlayMode/WorldComponentTests.cs`.

**Produces:** `Interactable` (UnityEvent `Interacted`), `TriggerZone` (UnityEvents `Entered`, `Exited`), `AllConditions : Condition`, `ConditionGate` (UnityEvent `Opened`), `ToggleCondition : Condition` with `void Toggle()`. Reach 2.5 m.

- [ ] Tests: `Tap_Interacts`, `Hold_FiresOnlyAfterHoldSeconds`, `HoldReleasedEarly_DoesNotFire`, `TargetDisabledDuringHold_CancelsWithoutError`, `BeyondReach_NoPrompt`, `TriggerZone_IgnoresNonPlayer`, `Gate_OpensOnce_WhenAllConditionsMet`.
- [ ] See them fail; implement (one raycast per frame, no allocations); see them pass.
- [ ] Commit `feat: add reusable world components`; PR.

### Task 4: Checkpoint, damage and respawn
**Files:** `Core/World/Checkpoint.cs`, `Features/Player/Scripts/PlayerHealth.cs`; test `Tests/PlayMode/RespawnTests.cs`.

**Produces:** `Checkpoint` (`float SafeRadius` = 12, `bool IsLit`, `static bool IsSafe(Vector3)`), `PlayerHealth : IDamageable`.

- [ ] Tests: `FirstHit_Wounds_RaisesPlayerHit`, `SecondHit_RaisesPlayerDowned`, `Downed_RespawnsAtLastCheckpoint_Within5Seconds`, `Rest5SecondsAtLitFire_Heals`, `HitWhileDowned_Ignored`, `IsSafe_FalseWhenFireUnlit`.
- [ ] See them fail; implement; see them pass.
- [ ] Commit `feat: add checkpoints and respawn`; PR.

### Task 5: Grey-box island and main scene (Nov 30)
**Files:** `Features/Island/Prefabs/*`, `Assets/_Project/Scenes/Main.unity`; test `Tests/PlayMode/MainSceneTests.cs`.

- [ ] Block out with primitives, about 250 × 250 m: beach, tower hill, relay ruins, wreck cove, drowned jungle; a fire at the beach, hill and each zone entrance.
- [ ] Add the NavMesh surface for Thumidu.
- [ ] Test `MainScene_HasOnePlayerOneGameStateAndFiveFires`.
- [ ] Walk it: about 30 s from hub to each zone, tower visible from each, no way off the map.
- [ ] Make one Windows and one WebGL build (**Tools > FWF > Build**); note FPS, size and load time against GDD §13.2.
- [ ] Commit `feat: add grey-box island`; PR.

## Not in this plan
Creature, radio, trace, messages, inventory, cipher and finale belong to the other owners (GDD §15). Each should write their own plan against Task 1's names.
