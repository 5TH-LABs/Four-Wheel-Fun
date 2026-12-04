# Core
Shared code used by several features. Changes here go in small, separate PRs (see AGENTS.md).
Namespace `FWF.Core`. Features reference only Core, never each other.

| Name | What it is |
|---|---|
| `GameState.Instance.Events` | the event hub; one `GameState` per scene |
| `GameEvents` | `NoiseEmitted`, `TraceChanged`, `TraceTriggered`, `AlertChanged`, `CreatureStateChanged`, `PartCollected`, `MessageRequested`, `PlayerHit`, `PlayerDowned`, `GameWon`, `InteractionChanged` |
| `IInteractable`, `IDamageable`, `ISignalSource` | interfaces your components implement |
| `NoiseEvent`, `MessageRequest`, `CreatureState`, `MessageLevel` | event data |
| `Checkpoint` | a fire: `IsLit`, `SetLit`, `SafeRadius`; `Checkpoint.IsSafe(point)` for creatures |
| `Condition` | base class for requirements; call `SetMet` |
| `Interactable` | tap or hold E, fires `Interacted` |
| `TriggerZone` | `Entered` / `Exited` for the player only |
| `ToggleCondition`, `AllConditions`, `ConditionGate` | a switch, an AND of conditions, a one-time `Opened` |

Send with the matching method (`RaiseNoise`, `RaisePartCollected`, …). Listen like this, and always unsubscribe:

```csharp
void OnEnable()  => GameState.Instance.Events.NoiseEmitted += OnNoise;
void OnDisable()
{
    if (GameState.Instance != null) GameState.Instance.Events.NoiseEmitted -= OnNoise;
}
```
