using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FWF.Core;
using FWF.Player;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace FWF.Tests.PlayMode
{
    /// <summary>The real Player prefab using things with E (GDD 5: tap or hold, 2.5 m reach).</summary>
    public class InteractionTests
    {
        const string PrefabPath = "Assets/_Project/Features/Player/Player.prefab";

        readonly List<GameObject> spawned = new List<GameObject>();
        PlayerInteractor interactor;
        string prompt;
        float progress;
        int used;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            used = 0;
            prompt = null;
            progress = 0f;
            var state = Spawn(new GameObject("state")).AddComponent<GameState>();
            state.Events.InteractionChanged += (text, amount) => { prompt = text; progress = amount; };

            var floor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);

            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, "missing " + PrefabPath);
            var player = Spawn(Object.Instantiate(prefab, new Vector3(0f, 1.05f, 0f), Quaternion.identity));
            interactor = player.GetComponent<PlayerInteractor>();
            Assert.IsNotNull(interactor, "the player prefab cannot interact");
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var item in spawned) if (item != null) Object.Destroy(item);
            spawned.Clear();
            yield return null;
        }

        GameObject Spawn(GameObject item)
        {
            spawned.Add(item);
            return item;
        }

        Interactable Lever(float distance, float holdSeconds)
        {
            var block = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            block.transform.position = new Vector3(0f, 1.5f, distance);
            block.transform.localScale = new Vector3(1f, 3f, 0.2f);
            var lever = block.AddComponent<Interactable>();
            lever.Configure("Pull", holdSeconds);
            lever.Interacted.AddListener(() => used++);
            Physics.SyncTransforms();
            return lever;
        }

        IEnumerator Press(float seconds)
        {
            interactor.externalInteract = true;
            yield return new WaitForSeconds(seconds);
        }

        IEnumerator Release()
        {
            interactor.externalInteract = false;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Tap_Interacts_OncePerPress()
        {
            Lever(1.5f, 0f);
            yield return null;
            Assert.AreEqual("Pull", prompt);

            yield return Press(0.3f);
            Assert.AreEqual(1, used);
            yield return Release();
            yield return Press(0.1f);
            Assert.AreEqual(2, used);
        }

        [UnityTest]
        public IEnumerator Hold_FiresOnlyAfterHoldSeconds()
        {
            Lever(1.5f, 1f);
            yield return Press(0.5f);
            Assert.AreEqual(0, used);
            Assert.That(progress, Is.InRange(0.2f, 0.9f));

            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(1, used);
            yield return new WaitForSeconds(1.3f);
            Assert.AreEqual(1, used, "keeping E down repeated it");
        }

        [UnityTest]
        public IEnumerator HoldReleasedEarly_DoesNotFire()
        {
            Lever(1.5f, 1f);
            yield return Press(0.6f);
            yield return Release();
            Assert.AreEqual(0f, progress);
            yield return Press(0.6f);
            Assert.AreEqual(0, used, "the first hold was kept");
        }

        [UnityTest]
        public IEnumerator TargetDisabledDuringHold_CancelsWithoutError()
        {
            var lever = Lever(1.5f, 1f);
            yield return Press(0.4f);
            lever.enabled = false;
            yield return new WaitForSeconds(1f);
            Assert.IsNull(prompt);

            lever.enabled = true;
            yield return Release();
            yield return Press(0.4f);
            Object.Destroy(lever.gameObject);
            yield return new WaitForSeconds(1f);

            Assert.AreEqual(0, used);
            Assert.IsNull(prompt);
        }

        [UnityTest]
        public IEnumerator FocusLost_CancelsTheHold()
        {
            Lever(1.5f, 1f);
            yield return Press(0.5f);
            interactor.gameObject.SendMessage("OnApplicationFocus", false);
            yield return new WaitForSeconds(0.8f);
            interactor.gameObject.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0, used);
        }

        static float Brightness(Interactable lever)
        {
            var renderer = lever.GetComponent<Renderer>();
            if (!renderer.HasPropertyBlock()) return renderer.sharedMaterial.GetColor("_BaseColor").grayscale;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, 0);
            return block.GetColor("_BaseColor").grayscale;
        }

        static Interactable Darken(Interactable lever)
        {
            lever.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(0.3f, 0.2f, 0.1f));
            return lever;
        }

        [UnityTest]
        public IEnumerator Target_IsHighlighted_AndRestoredWhenItStopsBeingUsable()
        {
            var lever = Darken(Lever(1.5f, 0f));
            float plain = Brightness(lever);
            yield return null;
            yield return null;
            Assert.Greater(Brightness(lever), plain + 0.1f, "no highlight on the target");

            lever.SetAvailable(false);
            yield return null;
            yield return null;
            Assert.IsFalse(lever.GetComponent<Renderer>().HasPropertyBlock(), "highlight left behind");
        }

        [UnityTest]
        public IEnumerator Highlight_IsRemoved_WhenTheInteractorIsSwitchedOff()
        {
            var lever = Darken(Lever(1.5f, 0f));
            yield return null;
            yield return null;
            Assert.IsTrue(lever.GetComponent<Renderer>().HasPropertyBlock());

            interactor.enabled = false;
            Assert.IsFalse(lever.GetComponent<Renderer>().HasPropertyBlock());
        }

        [UnityTest]
        public IEnumerator BeyondReach_NoPrompt()
        {
            Lever(4f, 0f);
            yield return Press(0.3f);
            Assert.IsNull(prompt);
            Assert.AreEqual(0, used);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator TestSceneLever_OpensTheDemoDoor()
        {
            foreach (var item in spawned) Object.Destroy(item);
            spawned.Clear();
            yield return null;
            const string path = "Assets/_Project/Features/Player/Player_TestScene.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            var door = GameObject.Find("Demo_Door");
            Assert.IsNotNull(door, "no demo door");

            GameObject.Find("Demo_Lever").GetComponent<Interactable>().Interact();
            Assert.IsFalse(door.activeSelf);

            yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(path));
        }
#endif
    }
}
