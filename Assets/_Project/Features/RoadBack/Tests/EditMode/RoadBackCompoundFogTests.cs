using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// Covers the fog maths and the conceal volume without opening the scene, so a regression
    /// in either is caught in milliseconds.
    /// </summary>
    public class RoadBackCompoundFogTests
    {
        private static float VisibilityAt(float density, float metres)
        {
            float dz = density * metres;
            return Mathf.Exp(-dz * dz);
        }

        [Test]
        public void DensityForVisibility_HitsTheRequestedVisibilityExactly()
        {
            foreach (float target in new[] { 0.5f, 0.1f, 0.02f, 0.005f })
            {
                foreach (float metres in new[] { 3f, 12f, 41f })
                {
                    float density = RoadBackCompoundFog.DensityForVisibility(target, metres);
                    Assert.AreEqual(target, VisibilityAt(density, metres), 1e-4f,
                        $"Density for {target:P1} at {metres} m should land on the target.");
                }
            }
        }

        [Test]
        public void DensityForVisibility_RisesAsThePlayerClosesIn()
        {
            float far = RoadBackCompoundFog.DensityForVisibility(0.02f, 41f);
            float near = RoadBackCompoundFog.DensityForVisibility(0.02f, 8f);
            Assert.Greater(near, far, "Fog must thicken as the compound gets nearer, not thin out.");
        }

        [Test]
        public void ConcealVolume_CoversTheWholeAuthoredCompound()
        {
            var go = new GameObject(nameof(RoadBackCompoundFog));
            try
            {
                var volume = go.AddComponent<RoadBackCompoundFog>().ConcealVolume;

                // The corners RoadBackPackDYard builds the compound to: west pier X=40.24,
                // east pier X=57.62, front wall Z=54.00, north wall Z=69.60, parapet top Y=6.02.
                foreach (var corner in new[]
                {
                    new Vector3(40.24f, 2.98f, 54.00f),
                    new Vector3(57.62f, 2.98f, 54.00f),
                    new Vector3(40.24f, 6.02f, 69.60f),
                    new Vector3(57.62f, 6.02f, 69.60f),
                    new Vector3(47.00f, 6.02f, 54.00f), // the gate and its lintel
                })
                {
                    Assert.IsTrue(volume.Contains(corner), $"Conceal volume should cover {corner}.");
                }

                // It must NOT swallow the wreck, the player start or the depot marker post out
                // on the road — those stay visible from the first frame.
                foreach (var outside in new[]
                {
                    new Vector3(18f, 2f, 25f),      // player start
                    new Vector3(20f, 2f, 29f),      // wreck
                    new Vector3(26.4f, 2.8f, 27.6f) // forestry depot marker post
                })
                {
                    Assert.IsFalse(volume.Contains(outside), $"Conceal volume must not reach {outside}.");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// The blockade volume must swallow Pack28_Crouch_Only_Blockade's whole silhouette, the
        /// lit crouch entrance included — its renderer bounds are centred (44.74, 3.74, 43.03),
        /// 9.25 x 2.47 x 2.34 as the Pack 26-31 pass leaves it.
        /// </summary>
        [Test]
        public void BlockadeVolumeCoversTheBlockade()
        {
            var go = new GameObject("BlockadeFogProbe");
            try
            {
                var fog = go.AddComponent<RoadBackCompoundFog>();
                var volume = fog.BlockadeVolume;
                var mesh = new Bounds(new Vector3(44.74f, 3.74f, 43.03f),
                                      new Vector3(9.25f, 2.47f, 2.34f));

                foreach (var corner in Corners(mesh))
                    Assert.IsTrue(volume.Contains(corner),
                        $"The blockade volume should cover its mesh corner {corner}.");

                // The ground under the entrance goes too, or the gap reads as a lit doorway.
                Assert.IsTrue(volume.Contains(new Vector3(44.74f, 1.0f, 43.03f)),
                    "The blockade volume should reach the road under the crouch gap.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void FogCurtainShader_LoadsFromResourcesWithoutStrippableTransparentFeature()
        {
            var shader = Resources.Load<Shader>("RoadBack/FogCurtain");
            Assert.IsNotNull(shader, "RoadBack/FogCurtain shader must live in Resources so standalone builds never strip it.");
            Assert.AreEqual("Universal Render Pipeline/Road Back/Fog Curtain", shader.name);

            var go = new GameObject("ShaderCheckFog");
            try
            {
                var fog = go.AddComponent<RoadBackCompoundFog>();
                fog.Conceal();
                var curtain = fog.GetCurtain(0);
                Assert.IsNotNull(curtain);
                var renderer = curtain.GetComponent<Renderer>();
                Assert.IsNotNull(renderer);
                Assert.AreEqual(shader, renderer.sharedMaterial.shader,
                    "Fog curtains must use the strip-proof RoadBack/FogCurtain shader rather than URP/Unlit.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        private static Vector3[] Corners(Bounds b)
        {
            var min = b.min; var max = b.max;
            return new[]
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z)
            };
        }
    }
}