# Core
Shared code used by several features. Changes here go in small, separate PRs (see AGENTS.md).
Namespace `FWF.Core`. Features reference only Core, never each other.

| Name | What it is |
|---|---|
| `GameState.Instance.Events` | the event hub; one `GameState` per scene |
| `GameEvents` | `NoiseEmitted`, `TraceChanged`, `TraceTriggered`, `AlertChanged`, `CreatureStateChanged`, `PartCollected`, `MessageRequested`, `PlayerHit`, `PlayerDowned`, `GameWon` |
| `IInteractable`, `IDamageable`, `ISignalSource` | interfaces your components implement |
| `NoiseEvent`, `MessageRequest`, `CreatureState`, `MessageLevel` | event data |
| `Condition` | base class for requirements; call `SetMet` |

Send with the matching method (`RaiseNoise`, `RaisePartCollected`, …). Listen like this, and always unsubscribe:

```csharp
void OnEnable()  => GameState.Instance.Events.NoiseEmitted += OnNoise;
void OnDisable()
{
    if (GameState.Instance != null) GameState.Instance.Events.NoiseEmitted -= OnNoise;
}
```
