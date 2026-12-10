using UnityEngine;

namespace FWF.RoadBack
{
    // Resolve the current task from gameplay state. The dog never collects an item or opens a gate.
    internal sealed class LabradorWaypoints
    {
        readonly RoadBackState state;
        readonly RoadBackFieldKit kit;
        readonly RoadBackInteractable[] interactions;
        readonly Transform culvert, towerBase, towerTop;
        readonly RadioRoomDoorLatch latch;
        readonly RoadBackLastSignalLoop lastSignal;

        public LabradorWaypoints(RoadBackState state, RoadBackFieldKit kit)
        {
            this.state = state;
            this.kit = kit;
            interactions = Object.FindObjectsByType<RoadBackInteractable>(FindObjectsInactive.Include);
            culvert = GameObject.Find("RunoffWestApproach")?.transform;
            towerBase = GameObject.Find("TowerClimbUp")?.transform;
            towerTop = Object.FindAnyObjectByType<BeaconInteractable>()?.transform;
            latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            lastSignal = state.GetComponent<RoadBackLastSignalLoop>();
        }

        public Transform Next(Vector3 player)
        {
            if (state.SosAcknowledged)
            {
                if (!RoadBackState.IsLastSignalLoop) return Available<RescueTruckInteractable>();
                if (towerTop && towerBase && player.y < (towerTop.position.y + towerBase.position.y) * 0.5f)
                    return towerBase;
                return lastSignal && lastSignal.Puzzle ? lastSignal.Puzzle.transform : towerTop;
            }

            switch (state.JeepParts)
            {
                case JeepPartsStage.BatteryCarried:
                    if (latch && latch.IsWestLatched && !latch.IsEastUnlocked) return latch.transform;
                    return Named("Battery bay");
                case JeepPartsStage.BatteryFitted: return Yard(YardAction.Ignition);
                case JeepPartsStage.Parked: return Named("Cab radio");
                case JeepPartsStage.RadioCarried:
                case JeepPartsStage.RadioInstalled: return Available<RadioDeskInteractable>();
            }

            if (RoadBackState.IsLastSignalLoop) return Named("Jeep Spare Battery");
            if (state.RadioRoomLatched) return Named("Jeep Station Battery");
            if (state.GeneratorRunning) return Available<RadioRoomDoorLatch>();
            if (!kit) return null;
            if (!kit.Entered) return Yard(kit.GateChecked ? YardAction.Ladder : YardAction.Gate);
            if (!kit.HasHandset) return Yard(YardAction.Handset);
            if (kit.Pending || kit.IsSpeaking) return null;
            if (!state.FuseCollected)
            {
                var fuse = Available<PickupItemInteractable>(RepairPartType.Fuse);
                // Point to the storage area. The crate markings are the player's puzzle.
                return fuse ? fuse : Available<CampCrateInteractable>();
            }
            if (!state.CableCollected)
            {
                var exit = Yard(YardAction.Exit);
                if (exit && !kit.ClearedCulvert) return exit;
                return kit.ClearedCulvert ? Available<PickupItemInteractable>(RepairPartType.Cable) : culvert;
            }
            return Available<GeneratorSlotInteractable>(kind: !state.FuseInstalled ? GeneratorInteractKind.FuseSlot :
                !state.CableInstalled ? GeneratorInteractKind.CableSocket : GeneratorInteractKind.StartLever);
        }

        Transform Named(string name)
        {
            foreach (var hit in interactions)
                if (hit && hit.name == name && hit.CanInteract) return hit.transform;
            return null;
        }

        Transform Yard(YardAction action)
        {
            foreach (var hit in interactions)
                if (hit is RoadBackYardInteraction yard && yard.Action == action && yard.CanInteract) return yard.transform;
            return null;
        }

        Transform Available<T>(RepairPartType part = default, GeneratorInteractKind kind = default)
            where T : RoadBackInteractable
        {
            foreach (var hit in interactions)
            {
                if (!(hit is T item) || !item || !item.CanInteract) continue;
                if (item is PickupItemInteractable pickup && pickup.PartType != part) continue;
                if (item is GeneratorSlotInteractable slot && slot.Kind != kind) continue;
                return item.transform;
            }
            return null;
        }
    }
}
