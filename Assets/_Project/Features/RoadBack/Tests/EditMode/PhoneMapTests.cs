using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using FWF.RoadBack.EditorTools;

namespace FWF.RoadBack.Tests.EditMode
{
    public class PhoneMapTests
    {
        [Test]
        public void MapIsHeadingUp()
        {
            // Facing east (yaw 90): a place further east is straight ahead.
            var ahead = RoadBackPhoneMap.ToScreen(new Vector2(10f, 0f), 90f);
            Assert.AreEqual(0f, ahead.x, 0.001f);
            Assert.AreEqual(10f, ahead.y, 0.001f);

            // The top of the screen therefore samples the map east of the player.
            var player = new Vector2(18f, 25f);
            var uv = RoadBackPhoneMap.MapUv(player, 90f, new Vector2(0f, 10f));
            Assert.AreEqual((28f - RoadBackPhoneMap.World.xMin) / RoadBackPhoneMap.World.width, uv.x, 0.001f);
            Assert.AreEqual((25f - RoadBackPhoneMap.World.yMin) / RoadBackPhoneMap.World.height, uv.y, 0.001f);
        }

        [Test]
        public void SceneHasPhoneInLeftHandPutAway()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            var map = Object.FindAnyObjectByType<RoadBackPhoneMap>();
            Assert.IsNotNull(map, "Run Tools > FWF > RoadBack > Install phone map.");
            var phone = map.GetComponentInChildren<Camera>().transform.Find("Held phone map");
            Assert.IsNotNull(phone);
            Assert.Less(phone.localPosition.x, 0f, "Left hand.");
            Assert.IsFalse(phone.gameObject.activeSelf);
        }
    }
}
