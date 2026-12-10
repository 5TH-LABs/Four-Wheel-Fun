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
        public IEnumerator Gauge_SitsInTheBottomLeftCornerClearOfWhatIsAlreadyThere()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var badge = Badge(hud);
            var root = hud.Root;

            // Let the layout settle before measuring anything.
            for (int i = 0; i < 4; i++) yield return null;

            Rect screen = root.worldBound;
            Rect gauge = badge.worldBound;
            Assert.Greater(gauge.width, 0f, "The gauge should have been laid out.");
            Assert.Less(gauge.center.x, screen.center.x, "The gauge belongs in the left half of the screen.");
            Assert.Greater(gauge.center.y, screen.center.y, "The gauge belongs in the bottom half of the screen.");

            // The corner already holds the posture badge and the key hints. The gauge shares the
            // column with them, so it must stack above rather than cover either one.
            var column = badge.parent?.parent;
            Assert.IsNotNull(column, "The gauge should live inside the bottom-left column.");
            Assert.IsTrue(column.ClassListContains("bottom-left"),
                "The gauge should share the corner's own column rather than float over it.");

            foreach (string neighbour in new[] { "posture", "hint" })
            {
                var other = neighbour == "hint"
                    ? root.Q<Label>(className: "hint")
                    : root.Q<Label>(neighbour);
                Assert.IsNotNull(other, $"The bottom-left corner should still carry its {neighbour}.");
                Assert.Less(column.IndexOf(badge.parent), column.IndexOf(other),
                    $"The gauge should come before the {neighbour} in the column, so it stacks above it.");

                // The posture badge only shows while crouched or in a tube, and a hidden element
                // has no meaningful rect to compare against.
                if (other.resolvedStyle.display == DisplayStyle.None || other.worldBound.width <= 0f) continue;
                Assert.IsFalse(gauge.Overlaps(other.worldBound),
                    $"The gauge should not overlap the {neighbour} it shares the corner with.");
                Assert.LessOrEqual(gauge.yMax, other.worldBound.yMin + 1f,
                    $"The gauge should sit above the {neighbour}.");
            }
        }

        [UnityTest]
        public IEnumerator Bars_CarryNoWrittenTagAndRunTheWidthOfThePlate()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var badge = Badge(hud);
            for (int i = 0; i < 4; i++) yield return null;

            foreach (var label in badge.Query<Label>().ToList())
                Assert.IsFalse(label.text == "HEALTH" || label.text == "STAMINA",
                    "The bars should be read by colour and percentage, not by a written tag.");

            var wells = badge.Query<VisualElement>(className: "vitals-well").ToList();
            Assert.AreEqual(2, wells.Count, "There should be one well for health and one for stamina.");
            Assert.AreEqual(wells[0].worldBound.width, wells[1].worldBound.width, 0.5f,
                "Both bars should run the same length.");

            // Whatever the dial and the percentage leave is what the bar takes, so "the whole
            // length" stays true if the plate is ever resized.
            float plate = badge.worldBound.width;
            Assert.Greater(wells[0].worldBound.width, plate * 0.5f,
                "The bars should stretch across the plate, not sit in a fixed short track.");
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
