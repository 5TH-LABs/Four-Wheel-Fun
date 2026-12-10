#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackLabradorTests
    {
        RoadBackState state;
        LabradorEncounterController dog;
        RoadBackPlayerController player;

        IEnumerator Load(bool lastSignal)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.LoopCount = lastSignal ? 1 : 0;
            RoadBackState.RescueLoopCompleted = lastSignal;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 8; i++) yield return null;
            state = RoadBackState.Instance;
            dog = Object.FindAnyObjectByType<LabradorEncounterController>();
            player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.That(dog.IsDogVisible);
            if (lastSignal)
            {
                Assert.IsTrue(dog.IsDiscovered, "Loop 2 should start with the Labrador already discovered.");
                Assert.That(Distance(), Is.LessThan(3.5f));
            }
            else
            {
                Assert.IsFalse(dog.IsDiscovered, "Loop 1 should wait at the Road Closed post instead of spawning on the shore.");
                Assert.That(Vector3.Distance(dog.DogTransform.position, dog.RoadClosedSpot), Is.LessThan(2f));
                Assert.That(Distance(), Is.GreaterThan(10f));
                var hud = Object.FindAnyObjectByType<RoadBackHUD>();
                var indicator = hud?.Root?.Q("dog-indicator");
                Assert.IsNotNull(indicator, "HUD should contain the dog-indicator element.");
                Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, indicator.style.display.value,
                    "Companion indicator must stay hidden before the dog is discovered.");
            }
        }

        float Distance() => Vector3.Distance(player.transform.position, dog.DogTransform.position);

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.SkipStartFlowOnNextLoad = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Loop2_LeadsWaitsSitsAndResumesOnCatchUp()
        {
            yield return Load(true);
            Assert.That(dog.GuidanceTarget.name, Is.EqualTo("Jeep Spare Battery"));
            float until = Time.time + 22f;
            while (dog.Stage != LabradorStage.Waiting && Time.time < until) yield return null;
            Assert.AreEqual(LabradorStage.Waiting, dog.Stage, $"gap {Distance()}, dog {dog.DogTransform.position}");
            Vector3 stopped = dog.DogTransform.position;
            yield return new WaitForSeconds(5.6f);
            Assert.That(Vector3.Distance(stopped, dog.DogTransform.position), Is.LessThan(0.15f));
            Assert.That(Distance(), Is.InRange(11.5f, 15.5f));
            Assert.That(PlayingClip(), Is.EqualTo("Labrador_Idle_Seated"));
            // Walk close into the wider ResumeDistance (8.5m) without firing the checkpoint/ladder teleport signal.
            var motor = player.GetComponent<CharacterController>();
            motor.Move(Vector3.ClampMagnitude(stopped - player.transform.position, Distance() - 7.0f));
            yield return new WaitForSeconds(3.8f);
            Assert.That(Vector3.Distance(stopped, dog.DogTransform.position), Is.GreaterThan(0.55f));
            Assert.That(state.JeepParts, Is.EqualTo(JeepPartsStage.NoBattery));
        }

        string PlayingClip() => dog.CurrentClipName;

        [UnityTest]
        public IEnumerator Loop2_UsesActualJeepPartsAndRejoinsAfterDrive()
        {
            yield return Load(true);
            var sameDog = dog.DogTransform;
            var battery = dog.GuidanceTarget;
            player.TeleportTo(battery.position + Vector3.right * 1.6f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(battery, dog.GuidanceTarget);
            Assert.GreaterOrEqual(dog.InteractiveBarkCount, 1, "Dog should bark when arriving at an interactive place.");
            StringAssert.Contains("tarp", state.CurrentObjective);
            Assert.IsTrue(state.TryTakeJeepBattery());
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual("Battery bay", dog.GuidanceTarget.name);
            Assert.IsTrue(state.TryFitJeepBattery());
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(YardAction.Ignition, dog.GuidanceTarget.GetComponent<RoadBackYardInteraction>().Action);
            Assert.IsTrue(state.RequestJeepDrive());
            yield return null;
            Assert.AreEqual(LabradorStage.Riding, dog.Stage);
            float until = Time.time + 28f;
            while (state.JeepDriving && Time.time < until) yield return null;
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(JeepPartsStage.Parked, state.JeepParts);
            Assert.AreSame(sameDog, dog.DogTransform);
            Assert.That(Distance(), Is.LessThan(5f));
            Assert.AreEqual("Cab radio", dog.GuidanceTarget.name);
            Assert.IsTrue(state.TryRemoveJeepRadio(null));
            yield return new WaitForSeconds(0.35f);
            Assert.IsNotNull(dog.GuidanceTarget.GetComponent<RadioDeskInteractable>());
        }

        [UnityTest]
        public IEnumerator Loop1_BarricadeGreetingSurvivesCampAndCheckpoint()
        {
            yield return Load(false);
            var sameDog = dog.DogTransform;
            var audio = RoadBackAudio.Instance;
            Assert.IsNotNull(audio.DogWarningBarkClip);
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position = dog.DogTransform.position + Vector3.right + Vector3.up * 0.5f;
            Physics.SyncTransforms();
            Assert.IsTrue(dog.HasObstacleAhead(Vector3.right, 1.6f));
            Object.Destroy(blocker);

            player.TeleportTo(dog.RoadClosedSpot + Vector3.right * 3.5f, -90f);
            yield return new WaitForSeconds(3.8f);
            Assert.IsTrue(dog.IsDiscovered, "Approaching the washout Road Closed barricade should discover the Labrador.");
            Assert.IsTrue(state.WashoutReached);
            state.MarkRoadReturned();
            state.ReachCampCheckpoint();
            Assert.IsTrue(state.CollectFuse());
            player.TeleportTo(new Vector3(49f, 3f, 59f), 0f);
            state.NotifyCheckpointRestored();
            yield return new WaitForSeconds(0.5f);
            Assert.AreSame(sameDog, dog.DogTransform);
            Assert.IsTrue(dog.IsDogVisible);
            Assert.That(Distance(), Is.LessThan(4f));
        }
    }
}
#endif
