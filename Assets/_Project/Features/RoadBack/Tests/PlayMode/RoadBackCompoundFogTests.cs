using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The compound must be hidden by weather, never by switching the asset off. These tests
    /// guard that distinction: the wall stays lit, solid and enabled; a fog bank stands in
    /// front of it.
    /// </summary>
    public class RoadBackCompoundFogTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        private const string GateModel = "24_Compound_Brick_Wall_Gate_Ladder";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        private static Renderer[] GateRenderers()
        {
            var group = GameObject.Find(RoadBackCompoundFog.GroupName);
            Assert.IsNotNull(group, $"'{RoadBackCompoundFog.GroupName}' should be in the scene.");
            var gate = group.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == GateModel);
            Assert.IsNotNull(gate, $"'{GateModel}' should still be in the scene.");
            return gate.GetComponentsInChildren<Renderer>(true);
        }

        [UnityTest]
        public IEnumerator TheWallItselfIsNeverSwitchedOff()
        {
            yield return LoadGrayboxScene();

            var fog = Object.FindAnyObjectByType<RoadBackCompoundFog>();
            Assert.IsNotNull(fog, "RoadBackCompoundFog should bootstrap itself into the scene.");
            Assert.IsTrue(fog.IsConcealing, "The fog bank should be up from the first frame.");

            var renderers = GateRenderers();
            Assert.Greater(renderers.Length, 0, "The gate wall should have renderers.");
            Assert.Greater(renderers.Count(r => r.enabled), 0,
                "The compound must stay rendered — it is hidden by fog, not by disabling it.");
            Assert.IsTrue(renderers.All(r => r.gameObject.activeInHierarchy),
                "No part of the compound may be deactivated to hide it.");
        }

        [UnityTest]
        public IEnumerator FogBankStandsBetweenThePlayerAndTheCompound()
        {
            yield return LoadGrayboxScene();

            var fog = Object.FindAnyObjectByType<RoadBackCompoundFog>();
            var camera = Camera.main;
            Assert.IsNotNull(camera, "The scene needs a main camera for the bank to face.");
            Assert.IsNotNull(fog.Curtain, "The fog bank should exist while concealing.");

            Vector3 eye = camera.transform.position;
            float toCurtain = Vector3.Distance(eye, fog.Curtain.position);
            float toCompound = Vector3.Distance(eye, fog.ConcealVolume.center);

            Assert.Less(toCurtain, toCompound,
                "The bank must sit between the player and the compound, not behind it.");
            Assert.Greater(fog.CurtainFade, 0.9f, "The bank should be at full strength at the start.");
        }

        [UnityTest]
        public IEnumerator GateCollidersStayUp()
        {
            yield return LoadGrayboxScene();

            var colliders = GameObject.Find(RoadBackCompoundFog.GroupName)
                .GetComponentsInChildren<Collider>(true)
                .Where(c => !c.isTrigger && c.enabled)
                .ToArray();
            Assert.Greater(colliders.Length, 0, "The compound's collision must be untouched.");
        }

        [UnityTest]
        public IEnumerator RevealDropsTheBankAndLeavesTheWallAlone()
        {
            yield return LoadGrayboxScene();

            var fog = Object.FindAnyObjectByType<RoadBackCompoundFog>();
            int litBefore = GateRenderers().Count(r => r.enabled);

            fog.RevealInstantly();
            yield return null;

            Assert.IsFalse(fog.IsConcealing, "Reveal should drop the bank.");
            Assert.AreEqual(0f, fog.CurtainFade, 0.001f, "The bank should be gone after an instant reveal.");
            Assert.AreEqual(litBefore, GateRenderers().Count(r => r.enabled),
                "Revealing must not change the compound's renderers — it only clears the fog.");
        }
    }
}
