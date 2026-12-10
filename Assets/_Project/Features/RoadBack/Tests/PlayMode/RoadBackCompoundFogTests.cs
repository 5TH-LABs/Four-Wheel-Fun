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

        /// <summary>
        /// Turning on the spot must not move a curtain. The first version parked the plane
        /// relative to the camera's forward vector, so looking away yanked a 50 m quad to
        /// half a metre from the lens, edge-on — a hard line of fog across open ground.
        /// </summary>
        [UnityTest]
        public IEnumerator CurtainsIgnoreWhereTheCameraIsLooking()
        {
            yield return LoadRig();

            rigCamera.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            yield return null;
            var before = new[] { fog.GetCurtain(0).position, fog.GetCurtain(1).position };

            foreach (float yaw in new[] { 90f, 180f, 270f })
            {
                rigCamera.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                yield return null;

                for (int i = 0; i < before.Length; i++)
                    Assert.Less(Vector3.Distance(before[i], fog.GetCurtain(i).position), 0.01f,
                        $"Curtain {i} moved when the camera only turned to yaw {yaw}.");
            }
        }

        /// <summary>A curtain must never come near the lens, from any approach.</summary>
        [UnityTest]
        public IEnumerator CurtainsKeepTheirStandoffFromTheCamera()
        {
            yield return LoadRig();

            foreach (var volume in fog.Volumes)
            {
                // Walk in along one axis, from well outside to right up against the structure.
                for (float back = 60f; back >= 1f; back -= 6f)
                {
                    rigCamera.transform.position = volume.center + Vector3.back * back;
                    rigCamera.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    yield return null;

                    for (int i = 0; i < fog.CurtainCount; i++)
                    {
                        float d = Vector3.Distance(rigCamera.transform.position, fog.GetCurtain(i).position);
                        // Inside the structure's own standoff there is nothing left to hold back.
                        if (fog.Volumes[i].SqrDistance(rigCamera.transform.position) <= 0.01f) continue;
                        Assert.GreaterOrEqual(d, fog.MinCurtainDistance - 0.5f,
                            $"Curtain {i} came within {d:0.00} m of the camera.");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator ReturningFromWashoutRevealsCurtainsAndEasesDensity()
        {
            yield return LoadGrayboxScene();

            var fog = Object.FindAnyObjectByType<RoadBackCompoundFog>();
            var state = RoadBackState.Instance;
            Assert.IsNotNull(fog);
            Assert.IsNotNull(state);
            Assert.IsTrue(fog.IsConcealing, "Fog bank should conceal the compound at Loop 1 start.");

            state.MarkWashoutReached();
            state.MarkRoadReturned();

            // Wait through the 2.0s reveal fade.
            float waited = 0f;
            while (fog.CurtainFade > 0.001f && waited < 4f)
            {
                waited += Time.deltaTime;
                yield return null;
            }

            Assert.IsFalse(fog.IsConcealing, "Returning from the washout should reveal the compound fog.");
            Assert.AreEqual(0f, fog.CurtainFade, 0.01f, "Curtains should fade completely out after reveal.");
            Assert.LessOrEqual(RenderSettings.fogDensity, 0.05f,
                "Global fog density should ease down to authored gameplay visibility instead of staying at 0.082-0.17.");
        }

        [UnityTest]
        public IEnumerator ApproachingBlockadeAutoRevealsBeforeEnteringCurtain()
        {
            yield return LoadGrayboxScene();

            var fog = Object.FindAnyObjectByType<RoadBackCompoundFog>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.IsNotNull(fog);
            Assert.IsNotNull(player);
            Assert.IsTrue(fog.IsConcealing);

            // Walk within proximity of Pack28_Crouch_Only_Blockade without setting RoadReturned.
            player.TeleportTo(new Vector3(44.7f, 2.6f, 36.0f), 0f, true);
            yield return null;
            yield return null;

            Assert.IsFalse(fog.IsConcealing,
                "Approaching within proximity of the blockade must auto-reveal so the player never hits a blind fog wall or slicing quad.");
        }

        private static int rigCount;
        private Camera rigCamera;
        private RoadBackCompoundFog fog;

        /// <summary>
        /// A bare scene with our own main camera: the graybox player controller fights any
        /// camera we move, which would make these readings race.
        /// </summary>
        private IEnumerator LoadRig()
        {
            // An empty scene, so the graybox player controller is not around to fight the
            // camera we move. CreateScene is the only way to make one during play mode.
            var rig = SceneManager.CreateScene("CompoundFogRig" + (++rigCount));
            SceneManager.SetActiveScene(rig);
            yield return null;

            // Anything already loaded keeps its own camera; ours has to be the one Camera.main
            // finds, or the fog would place its curtains for somebody else's viewpoint.
            foreach (var other in Object.FindObjectsByType<Camera>())
                other.gameObject.SetActive(false);

            var camGo = new GameObject("RigCamera") { tag = "MainCamera" };
            rigCamera = camGo.AddComponent<Camera>();
            camGo.transform.position = new Vector3(18f, 2f, 25f);

            fog = new GameObject("RigFog").AddComponent<RoadBackCompoundFog>();
            yield return null;
        }

    }
}