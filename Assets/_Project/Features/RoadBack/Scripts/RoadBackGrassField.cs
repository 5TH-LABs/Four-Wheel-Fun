using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FWF.RoadBack
{
    // Each patch is independently culled. The terrain's conventional grass detail layer also
    // provides ground cover on a renderer without hardware instancing.
    [ExecuteAlways]
    public sealed class RoadBackGrassField : MonoBehaviour
    {
        [Serializable]
        public sealed class Patch
        {
            public Bounds bounds;
            public Vector4[] plants;
            [NonSerialized] public Matrix4x4[] matrices;
        }

        [SerializeField] private Mesh nearMesh, farMesh;
        [SerializeField] private Material surface;
        [SerializeField] private Patch[] patches;

        private readonly Plane[] planes = new Plane[6];
        private float maxDrawDistance = 48f;
        private float nearLodDistance = 16f;
        private float densityRatio = 1f;

        public float MaxDrawDistance => maxDrawDistance;
        public float NearLodDistance => nearLodDistance;
        public float DensityRatio => densityRatio;

        public void SetQuality(float maxDist, float nearDist, float density)
        {
            maxDrawDistance = Mathf.Clamp(maxDist, 12f, 80f);
            nearLodDistance = Mathf.Clamp(nearDist, 4f, maxDrawDistance);
            densityRatio = Mathf.Clamp(density, 0.1f, 1f);
        }

        public void Configure(Mesh near, Mesh far, Material material, Patch[] planting)
        {
            nearMesh = near;
            farMesh = far;
            surface = material;
            patches = planting;
            Prepare();
        }

        private void Prepare()
        {
            if (patches == null) return;
            for (int pIdx = 0; pIdx < patches.Length; pIdx++)
            {
                var patch = patches[pIdx];
                if (patch.plants == null) continue;
                if (patch.matrices != null && patch.matrices.Length == patch.plants.Length) continue;

                int len = patch.plants.Length;
                var mats = new Matrix4x4[len];
                for (int i = 0; i < len; i++)
                {
                    var p = patch.plants[i];
                    float yaw = Mathf.Repeat(p.x * 71.37f + p.z * 117.11f, 360f);
                    mats[i] = Matrix4x4.TRS(new Vector3(p.x, p.y, p.z),
                        Quaternion.Euler(0f, yaw, 0f), new Vector3(p.w, p.w, p.w));
                }

                // Deterministic shuffle so density scaling via instanceCount thins tufts uniformly across each patch.
                uint state = (uint)(pIdx * 747796405 + 2891336453);
                for (int i = len - 1; i > 0; i--)
                {
                    state = state * 1664525u + 1013904223u;
                    int j = (int)(state % (uint)(i + 1));
                    (mats[i], mats[j]) = (mats[j], mats[i]);
                }

                patch.matrices = mats;
            }
        }

#if UNITY_EDITOR
        public void RefitGround(Func<Vector4, bool> keep, Func<Vector4, float> height)
        {
            foreach (var patch in patches)
            {
                var plants = new System.Collections.Generic.List<Vector4>(patch.plants.Length);
                foreach (var existing in patch.plants)
                {
                    if (!keep(existing)) continue;
                    var plant = existing;
                    plant.y = height(plant);
                    plants.Add(plant);
                }
                patch.plants = plants.ToArray();
                patch.matrices = null;
            }
            Prepare();
        }
#endif

        private void OnEnable()
        {
            Prepare();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

        private void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (!surface || !nearMesh || !farMesh || patches == null || !SystemInfo.supportsInstancing) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;

            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 position = cam.transform.position;
            float maxDistSq = maxDrawDistance * maxDrawDistance;
            float nearDistSq = nearLodDistance * nearLodDistance;

            var draw = new RenderParams(surface)
            {
                camera = cam,
                layer = gameObject.layer,
                receiveShadows = densityRatio >= 0.5f,
                shadowCastingMode = ShadowCastingMode.Off,
                lightProbeUsage = densityRatio >= 0.5f ? LightProbeUsage.BlendProbes : LightProbeUsage.Off
            };

            for (int i = 0; i < patches.Length; i++)
            {
                var patch = patches[i];
                if (patch.matrices == null || patch.matrices.Length == 0) continue;

                float distanceSq = patch.bounds.SqrDistance(position);
                if (distanceSq > maxDistSq || !GeometryUtility.TestPlanesAABB(planes, patch.bounds)) continue;

                int count = densityRatio >= 0.999f
                    ? patch.matrices.Length
                    : Mathf.Clamp(Mathf.CeilToInt(patch.matrices.Length * densityRatio), 1, patch.matrices.Length);

                draw.worldBounds = patch.bounds;
                Graphics.RenderMeshInstanced(draw, distanceSq < nearDistSq ? nearMesh : farMesh, 0, patch.matrices, count);
            }
        }
    }
}
