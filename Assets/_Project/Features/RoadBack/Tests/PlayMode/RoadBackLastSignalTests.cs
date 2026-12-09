using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>Production scene entry, dark beacon, relay puzzle and the escape ending.</summary>
    public class RoadBackLastSignalTests
    {
        private static IEnumerator Load(bool lastSignal)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = lastSignal ? 1 : 0;
            RoadBackState.RescueLoopCompleted = lastSignal;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator FirstLoop_HasNoRelaysAndDyingDoesNotSkipIt()
        {
            yield return Load(false);
            var state = RoadBackState.Instance;
            Assert.IsNull(Object.FindAnyObjectByType<TowerRelayPuzzle>(), "Relays belong to the last-signal loop only.");
            Assert.AreEqual(RoadBackCheckpoint.Wreck, state.ActiveCheckpoint);

            state.TakeDamage();
            state.TakeDamage();
            state.TakeDamage();
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 8; i++) yield return null;
            Assert.AreEqual(1, RoadBackState.LoopCount);
            Assert.IsFalse(RoadBackState.RescueLoopCompleted, "Dying in loop 1 must not skip to the last signal.");
            Assert.AreEqual(RoadBackCheckpoint.Wreck, RoadBackState.Instance.ActiveCheckpoint);
        }

        [UnityTest]
        public IEnumerator FirstLoop_StationLogPointsToTheBoatRampTarp()
        {
            yield return Load(false);
            var log = Object.FindObjectsByType<RoadBackNoteInteractable>()
                .Single(note => note.Prompt == "Inspect Station Log & Torn Note");
            log.Interact(null);
            var clue = RoadBackState.Instance.DiscoveredClues.Single(record => record.Id == "station_handwriting_reveal");
            StringAssert.Contains("Spare battery under the tarp by the wreck.", clue.Body);
        }

        [UnityTest]
        public IEnumerator LastSignal_StartsAtTheShoreWithoutPartsOrHandset()
        {
            yield return Load(true);
            var state = RoadBackState.Instance;
            Assert.AreEqual(RoadBackCheckpoint.Wreck, state.ActiveCheckpoint);
            Assert.IsFalse(state.FuseCollected || state.CableCollected || state.GeneratorRunning);
            Assert.IsFalse(Object.FindAnyObjectByType<RoadBackFieldKit>().HasHandset);
            StringAssert.Contains("tarp by the wreck", state.CurrentObjective);

            state.GetCheckpointSpawn(out Vector3 spawn, out _);
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.Less(Vector3.Distance(player.transform.position, spawn), 2f, "Player starts at the shore.");
            Assert.IsNotNull(Object.FindAnyObjectByType<TowerRelayPuzzle>());
        }

        [UnityTest]
        public IEnumerator LastSignal_BeaconStaysDarkAndRelaysSendTheSignal()
        {
            yield return Load(true);
            var state = RoadBackState.Instance;
            RecoverJeepRadioAndInstallGeneratorParts(state);
            Assert.IsTrue(state.StartGenerator());
            Assert.IsTrue(state.LatchRadioRoom());
            Assert.IsTrue(state.AcknowledgeSos());

            Assert.IsFalse(Object.FindAnyObjectByType<BeaconInteractable>().CanInteract, "Beacon stays dark.");
            Assert.IsFalse(state.ActivateBeacon());

            var puzzle = Object.FindAnyObjectByType<TowerRelayPuzzle>();
            var transmitter = Object.FindAnyObjectByType<TowerRelayTransmitter>();
            Assert.IsFalse(transmitter.CanInteract, "Transmitter waits for all three relays.");

            puzzle.Flip(2);
            Assert.IsFalse(puzzle.Solved);
            puzzle.Flip(2); // back to the start
            puzzle.Flip(0);
            puzzle.Flip(1);
            Assert.IsTrue(puzzle.Solved);
            Assert.IsTrue(transmitter.CanInteract);

            transmitter.Interact(null);
            Assert.AreEqual(RoadBackEnding.SignalReceived, state.Ending);
            Assert.IsTrue(state.EndingPlayed);
            yield return null;
        }

        internal static void RecoverJeepRadioAndInstallGeneratorParts(RoadBackState state)
        {
            Assert.IsTrue(state.TryTakeJeepBattery());
            Assert.IsTrue(state.TryFitJeepBattery());
            Assert.IsTrue(state.TryRemoveJeepRadio(Object.FindAnyObjectByType<RoadBackFieldKit>()));
            Assert.IsTrue(state.CollectFuse());
            Assert.IsTrue(state.CollectCable());
            Assert.IsTrue(state.InstallFuse());
            Assert.IsTrue(state.InstallCable());
        }
    }
}
