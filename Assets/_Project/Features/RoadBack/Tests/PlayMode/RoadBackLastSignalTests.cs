using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>Loop 2, "the last signal": station start, dark beacon, relay puzzle and the escape ending.</summary>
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
        public IEnumerator LastSignal_StartsAtTheStationWithPartsAndHandset()
        {
            yield return Load(true);
            var state = RoadBackState.Instance;
            Assert.AreEqual(RoadBackCheckpoint.Generator, state.ActiveCheckpoint);
            Assert.IsTrue(state.FuseInstalled && state.CableInstalled, "Fuse and cable start installed.");
            Assert.IsFalse(state.GeneratorRunning, "The player still pulls the lever.");
            Assert.IsTrue(Object.FindAnyObjectByType<RoadBackFieldKit>().HasHandset);

            state.GetCheckpointSpawn(out Vector3 spawn, out _);
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.Less(Vector3.Distance(player.transform.position, spawn), 2f, "Player starts at the generator.");
            Assert.IsNotNull(Object.FindAnyObjectByType<TowerRelayPuzzle>());
        }

        [UnityTest]
        public IEnumerator LastSignal_BeaconStaysDarkAndRelaysSendTheSignal()
        {
            yield return Load(true);
            var state = RoadBackState.Instance;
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
    }
}
