using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackStoryTests
    {
        private static IEnumerator Load()
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 0;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackState.WakeOnNextLoad = false;
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator TowerAndTheButcher_ArePlayable()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            Assert.IsFalse(state.CanLightBeacon, "Beacon needs the relays first.");
            var gate = Object.FindAnyObjectByType<TowerAccessGate>();
            Assert.IsFalse(gate.IsOpen, "Tower is dead until the radio is tuned.");
            Assert.AreEqual(0, Object.FindObjectsByType<ClimbInteractable>().Length, "The teleport ladder is gone: you walk up.");

            var stalkers = Object.FindObjectsByType<StalkerController>();
            Assert.AreEqual(1, stalkers.Length, "There is exactly one Butcher.");
            Assert.IsFalse(stalkers[0].PatrolOnly);
            foreach (var stalker in stalkers)
                Assert.IsTrue(stalker.GetComponent<NavMeshAgent>().isOnNavMesh, stalker.name + " is off the NavMesh.");
        }

        [UnityTest]
        public IEnumerator WakeUp_BlinksOpenAndStandsBeforeControlReturns()
        {
            RoadBackState.WakeOnNextLoad = true; // as RestartRun sets it after a death or a loop
            yield return Load();
            var wake = RoadBackWakeUp.Current;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var cam = player.PlayerCamera.transform;
            Assert.IsNotNull(wake);
            Assert.IsTrue(wake.IsPlaying, "A wake reload opens with the wake-up.");
            Assert.Less(wake.Openness, 0.05f, "Eyes start shut.");
            Assert.Less(cam.localPosition.y, 0.6f, "You start lying down.");
            Assert.Less(cam.localEulerAngles.x > 180f ? cam.localEulerAngles.x - 360f : cam.localEulerAngles.x, -40f, "Looking up at the sky.");

            Vector3 start = player.transform.position;
            yield return new WaitForSeconds(wake.Duration + 0.3f);
            Assert.IsFalse(wake.IsPlaying);
            Assert.AreEqual(1f, wake.Openness, 0.001f);
            Assert.AreEqual(1.62f, cam.localPosition.y, 0.1f, "On your feet at eye height.");
            Assert.Less(Quaternion.Angle(cam.localRotation, Quaternion.identity), 2f, "Level view, no roll left over.");
            Assert.Less(Vector3.Distance(start, player.transform.position), 0.3f, "Waking up doesn't move you.");
        }

        [UnityTest]
        public IEnumerator ShoreStart_WalksUpToTheJeepWreck()
        {
            yield return Load();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var controller = player.GetComponent<CharacterController>();
            var car = GameObject.Find("Vintage coupe").transform;
            Assert.IsNotNull(car.Find("Wreck Jeep"), "The wreck on the road is the rescue Jeep.");
            Assert.IsTrue(car.GetComponentsInChildren<Renderer>().Where(r => r.enabled).All(r => r.transform.IsChildOf(car.Find("Wreck Jeep"))),
                "Only the Jeep is visible at the wreck, not the old coupe.");

            // Walk the real capsule from the sand, up the ramp, along the road to the wreck (as a player would).
            var route = new[] { new Vector3(-5f, 0f, 36f), new Vector3(-3f, 0f, 27f), new Vector3(10f, 0f, 25.5f), new Vector3(17f, 0f, 27f) };
            foreach (var target in route)
            {
                float time = 0f;
                while (true)
                {
                    var pos = player.transform.position;
                    var flat = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
                    if (flat.magnitude < 1.2f) break;
                    Assert.Less(time, 15f, $"Stuck at {pos} on the way to {target}.");
                    controller.Move(flat.normalized * 4f * 0.02f + Vector3.down * 4f * 0.02f);
                    time += 0.02f;
                }
                yield return null;
            }
            Assert.Less(Vector3.Distance(player.transform.position, car.position), 10f, "The walk should end beside the wreck.");
        }

        [UnityTest]
        public IEnumerator ThreeSpentRuns_EndTheLoopAndWakeOnTheShore()
        {
            yield return Load();
            var state = RoadBackState.Instance;

            // Three hits end a run and send the player back to a checkpoint with a full bar;
            // only the third spent run ends the loop itself (D-049).
            for (int run = 0; run < RoadBackState.MaxRunsPerLoop; run++)
            {
                state.RestoreHealth();
                for (int hit = 1; hit < RoadBackState.MaxHealth; hit++)
                    Assert.IsTrue(state.TakeDamage(), $"Hit {hit} of run {run + 1} must leave the player standing.");
                Assert.IsFalse(state.TakeDamage(), $"Run {run + 1} should end on the last hit.");
                Assert.AreEqual(run + 1, state.RunsEndedThisLoop);
                yield return new WaitForSecondsRealtime(0.2f);
            }

            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 6; i++) yield return null;
            Assert.AreEqual(1, RoadBackState.LoopCount);
            Assert.AreEqual(RoadBackState.MaxHealth, RoadBackState.Instance.Health, "A new loop starts healthy.");
        }
    }
}
