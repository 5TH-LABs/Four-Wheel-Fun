#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackLabradorTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static IEnumerator Load(bool lastSignal)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.LoopCount = lastSignal ? 1 : 0;
            RoadBackState.RescueLoopCompleted = lastSignal;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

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
        public IEnumerator Loop1_PassCarBark_YellowBarricadeScare_AndBuildingMistConcealment_RunCleanly()
        {
            yield return Load(false);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var audio = RoadBackAudio.Instance;
            var dog = Object.FindAnyObjectByType<LabradorEncounterController>();

            Assert.IsNotNull(audio);
            Assert.IsNotNull(audio.DogBarkClip);
            Assert.IsNotNull(audio.DogDoubleBarkClip);
            Assert.IsNotNull(audio.DogWarningBarkClip);

            // Verify boosted bark peak amplitude so barking rings out clearly over rain & car radio
            float[] barkSamples = new float[audio.DogDoubleBarkClip.samples];
            audio.DogDoubleBarkClip.GetData(barkSamples, 0);
            Assert.Greater(barkSamples.Max(Mathf.Abs), 0.85f, "Dog bark clip should be normalized loud.");

            Assert.IsNotNull(dog);
            Assert.IsTrue(dog.IsDogVisible, "Labrador should wait at the yellow hairpin dead-end barricade.");
            Assert.AreEqual(LabradorStage.WaitingForPassCar, dog.Stage);

            // Verify physics obstacle sweep detects solid barriers/guardrails (dog will not run through solid walls)
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position = dog.DogTransform.position + Vector3.right * 1.1f + Vector3.up * 0.5f;
            blocker.transform.localScale = new Vector3(0.4f, 1.4f, 3.0f);
            Physics.SyncTransforms();
            Assert.IsTrue(dog.HasObstacleAhead(Vector3.right, 1.8f),
                "Labrador physics collision sweep must detect solid obstacles ahead.");
            Object.Destroy(blocker);
            yield return null;

            // Walking along the early road before the car must NOT fire the bark prematurely
            player.TeleportTo(new Vector3(10f, 2f, 25.5f), 90f);
            yield return null;
            Assert.AreEqual(LabradorStage.WaitingForPassCar, dog.Stage, "Bark should wait until passing the car.");

            // 1. Passing the wrecked car triggers distant barking from the yellow barricade + caption + objective
            player.TeleportTo(new Vector3(26.0f, 2f, 25.5f), 90f);
            yield return new WaitForSeconds(0.85f);
            Assert.AreEqual(LabradorStage.BarkingAtBarricade, dog.Stage);
            Assert.IsTrue(
                (RoadBackVoicePlayer.Instance != null && RoadBackVoicePlayer.Instance.HasSpokenOrQueuedContaining("What is that barking sound"))
                || state.Captions.Any(c => c.Text.Contains("What is that barking sound")),
                "Expected player subtitle reacting to the dog bark when passing the car.");
            StringAssert.Contains("yellow barricade", state.CurrentObjective.ToLowerInvariant());

            // 2. Rounding the hairpin into view of the yellow barricade makes the dog step forward barking
            player.TeleportTo(new Vector3(31.5f, 2f, 45.8f), 270f);
            yield return WaitUntilStage(dog, 4.0f, LabradorStage.WaitingAtBarricade);
            Assert.AreEqual(LabradorStage.WaitingAtBarricade, dog.Stage);

            // 3. Approaching the dog at the yellow barricade triggers Idea #1 scare, marks washout, and gallops back toward wreck
            player.TeleportTo(dog.DogTransform.position + Vector3.right * 3.8f, 270f);
            yield return null;
            Assert.AreEqual(LabradorStage.GreetingThenScare, dog.Stage);
            Assert.IsTrue(state.WashoutReached, "Reaching the yellow barricade dog should register the washout.");

            yield return WaitUntilStage(dog, 4.5f,
                LabradorStage.RunningBackToWreck, LabradorStage.WaitingOnReturnBend);
            Assert.IsTrue(
                dog.Stage == LabradorStage.RunningBackToWreck || dog.Stage == LabradorStage.WaitingOnReturnBend,
                $"Expected Labrador to gallop back toward the wreck, actual stage: {dog.Stage}");
            Assert.IsTrue(
                (RoadBackVoicePlayer.Instance != null && RoadBackVoicePlayer.Instance.HasSpokenOrQueuedContaining("where are you going"))
                || state.Captions.Any(c => c.Text.Contains("where are you going")),
                "Expected player subtitle shouting after the fleeing dog.");

            // 4. Returning to the wreck unlocks RoadReturned -> dog leads down the forestry trail to the building mist
            state.MarkRoadReturned();
            yield return null;
            Assert.AreEqual(LabradorStage.WaitingByWreckForSpur, dog.Stage);
            Assert.IsTrue(dog.IsDogVisible);

            player.TeleportTo(dog.DogTransform.position + Vector3.left * 3f, 90f);
            yield return WaitUntilStage(dog, 10.0f, LabradorStage.WaitingBeforeFallenTree);
            Assert.AreEqual(LabradorStage.WaitingBeforeFallenTree, dog.Stage);

            player.TeleportTo(dog.DogTransform.position + Vector3.back * 3f, 0f);
            yield return WaitUntilStage(dog, 7.0f, LabradorStage.WaitingOutsideBuilding);
            Assert.AreEqual(LabradorStage.WaitingOutsideBuilding, dog.Stage);

            // 5. Approaching outside the Forestry Yard building erupts sudden thick mist and conceals the dog completely
            player.TeleportTo(dog.DogTransform.position + Vector3.back * 4f, 0f);
            yield return null;
            yield return null;
            Assert.AreEqual(LabradorStage.FleeingIntoBuildingFog, dog.Stage);
            Assert.IsNotNull(Object.FindAnyObjectByType<LabradorFogVeil>(),
                "A sudden rolling mist bank must conceal the Labrador before disappearance.");

            yield return WaitUntilStage(dog, 6.0f, LabradorStage.Completed);
            Assert.AreEqual(LabradorStage.Completed, dog.Stage);
            Assert.IsFalse(dog.IsDogVisible, "Labrador must be completely hidden after entering the mist.");
        }

        [UnityTest]
        public IEnumerator Loop2_LabradorGuidesToShoreTarpWithoutOverwritingObjective()
        {
            yield return Load(true);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var dog = Object.FindAnyObjectByType<LabradorEncounterController>();

            Assert.IsNotNull(dog);
            Assert.IsTrue(dog.IsDogVisible);
            Assert.AreEqual(LabradorStage.Loop2WaitingAtTarp, dog.Stage);
            StringAssert.Contains("tarp by the wreck", state.CurrentObjective);

            player.TeleportTo(dog.DogTransform.position + Vector3.right * 2.2f, 270f);
            yield return null;
            yield return null;
            Assert.AreEqual(LabradorStage.Loop2TrottingIntoMist, dog.Stage);
            StringAssert.Contains("tarp by the wreck", state.CurrentObjective);

            yield return WaitUntilStage(dog, 8.0f, LabradorStage.Completed);
            Assert.AreEqual(LabradorStage.Completed, dog.Stage);
            Assert.IsFalse(dog.IsDogVisible);
        }

        private static IEnumerator WaitUntilStage(LabradorEncounterController dog, float timeoutSeconds, params LabradorStage[] targets)
        {
            float deadline = Time.time + timeoutSeconds;
            while (Time.time < deadline && dog != null)
            {
                if (targets.Contains(dog.Stage)) yield break;
                yield return null;
            }
        }
    }
}
#endif
