using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The vitals gauge in the live HUD: it replaces the old health label and stamina bar, its
    /// two bars still track the values the game holds, and the compass follows the player.
    /// </summary>
    public class RoadBackVitalsBadgeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [TearDown]
        public void Restore() => RoadBackState.SkipStartFlowOnNextLoad = false;

        private static RoadBackVitalsBadge Badge(RoadBackHUD hud) => hud.Root.Q<RoadBackVitalsBadge>("vitals-badge");

        [UnityTest]
        public IEnumerator Badge_IsTheOnlyHealthAndStaminaReadoutInTheHud()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var badge = Badge(hud);

            Assert.IsNotNull(badge, "The HUD should build one vitals gauge.");
            Assert.IsNull(hud.Root.Q("stamina-fill"), "The old separate stamina bar should be gone.");
            Assert.IsNotNull(badge.Q<Label>("health"),
                "The health readout should live inside the gauge, where RoadBackScreenEffects can still find it.");
            Assert.AreSame(hud.Root.Q<Label>("health"), badge.Q<Label>("health"),
                "There should be exactly one health readout, and it should be the gauge's.");
            Assert.IsNotNull(hud.Root.Q<Label>("compass"), "The badge should carry a compass readout.");
        }

        [UnityTest]
        public IEnumerator HealthBar_TracksTheHealthTheStateHolds()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var state = RoadBackState.Instance;
            var badge = Badge(hud);

            Assert.AreEqual(RoadBackState.MaxHealth, state.Health, "A fresh loop should start at full health.");
            Assert.AreEqual(1f, badge.HealthFill, 0.001f);
            Assert.AreEqual("100%", badge.HealthText);
            Assert.IsFalse(badge.LowHealth);

            // Take hits through the game's own API: presentation must follow the model, not lead it.
            Assert.IsTrue(state.TakeDamage());
            yield return null;
            Assert.AreEqual(2f / RoadBackState.MaxHealth, badge.HealthFill, 0.001f);
            Assert.AreEqual("67%", badge.HealthText);
            Assert.IsFalse(badge.LowHealth);

            Assert.IsTrue(state.TakeDamage());
            yield return null;
            Assert.AreEqual(1f / RoadBackState.MaxHealth, badge.HealthFill, 0.001f);
            Assert.AreEqual("33%", badge.HealthText);
            Assert.IsTrue(badge.LowHealth, "The last hit before death should raise the warning colour.");
        }

        [UnityTest]
        public IEnumerator StaminaBar_TracksTheControllersStaminaWithoutChangingIt()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var badge = Badge(hud);

            yield return null;
            Assert.AreEqual(player.StaminaNormalized, badge.StaminaFill, 0.001f);
            Assert.AreEqual(RoadBackVitalsBadge.Percent(player.StaminaNormalized), badge.StaminaText);

            // Watch it for a second of idle time: stamina recovers to full and stays there, and
            // the bar reports whatever the controller says on every frame it is sampled.
            float deadline = Time.time + 1f;
            while (Time.time < deadline)
            {
                yield return null;
                Assert.AreEqual(player.StaminaNormalized, badge.StaminaFill, 0.001f,
                    "The stamina bar must mirror the controller exactly.");
            }

            Assert.AreEqual(1f, player.StaminaNormalized, 0.001f,
                "Idle stamina should still sit at full; the badge must not drain it.");
        }

        [UnityTest]
        public IEnumerator Compass_FollowsThePlayersFacing()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var badge = Badge(hud);
            Vector3 spot = player.transform.position;

            foreach (var turn in new[] { (yaw: 0f, text: "N"), (yaw: 90f, text: "E"),
                                         (yaw: 180f, text: "S"), (yaw: 270f, text: "W"),
                                         (yaw: 359f, text: "N") })
            {
                player.TeleportTo(spot, turn.yaw);
                yield return null;
                Assert.AreEqual(turn.text, badge.CardinalText, $"Facing {turn.yaw} degrees should read {turn.text}.");
                Assert.AreEqual(RoadBackVitalsBadge.NormalizeHeading(turn.yaw), badge.Heading, 0.5f);
            }
        }
    }
}
