using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class StalkerTerritoryTests
    {
        [Test]
        public void RavineTerritory_ClampsOutOfZoneTargetsStrictlyBetweenBridgeAndWindGate()
        {
            Vector3 tooWest = new Vector3(62f, 3f, 69f);
            Vector3 clampedWest = StalkerTerritory.ClampToAllowedArea(tooWest, inYardMode: false, radioRoomLatched: false);
            Assert.GreaterOrEqual(clampedWest.x, StalkerTerritory.RavineBounds.MinX);
            Assert.IsFalse(StalkerTerritory.IsForbidden(clampedWest, false, false));

            Vector3 tooEast = new Vector3(148f, 8f, 76f);
            Vector3 clampedEast = StalkerTerritory.ClampToAllowedArea(tooEast, inYardMode: false, radioRoomLatched: false);
            Assert.LessOrEqual(clampedEast.x, StalkerTerritory.RavineBounds.MaxX);
            Assert.IsFalse(StalkerTerritory.IsForbidden(clampedEast, false, false));
        }

        [Test]
        public void LowClearanceTunnels_AreStrictlyForbiddenForButcher()
        {
            Assert.IsTrue(StalkerTerritory.IsInLowClearanceTunnel(new Vector3(62.5f, 3f, 69.3f)), "Drainage culvert center.");
            Assert.IsTrue(StalkerTerritory.IsInLowClearanceTunnel(new Vector3(66.2f, 3f, 69.3f)), "Drainage culvert east mouth.");
            Assert.IsTrue(StalkerTerritory.IsInLowClearanceTunnel(new Vector3(45.0f, 3f, 43.0f)), "Fallen tree crouch gap.");
        }

        [Test]
        public void LockedRooms_AreForbiddenAndClampedOutsideWestDoorway()
        {
            Vector3 insideRadioRoom = new Vector3(148f, 8f, 77f);
            Assert.IsTrue(StalkerTerritory.IsForbidden(insideRadioRoom, radioRoomLatched: true, inYardMode: true));
            Assert.IsTrue(StalkerTerritory.IsForbidden(insideRadioRoom, radioRoomLatched: false, inYardMode: false));

            Vector3 clamped = StalkerTerritory.ClampToAllowedArea(insideRadioRoom, inYardMode: true, radioRoomLatched: true);
            Assert.Less(clamped.x, StalkerTerritory.RadioRoomInterior.MinX);
            Assert.IsFalse(StalkerTerritory.IsForbidden(clamped, radioRoomLatched: true, inYardMode: true));

            Vector3 towerAnnex = new Vector3(160f, 8f, 78f);
            Assert.IsTrue(StalkerTerritory.IsForbidden(towerAnnex, radioRoomLatched: false, inYardMode: true));
        }
    }
}
