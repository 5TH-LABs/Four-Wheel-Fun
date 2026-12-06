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
            foreach (var patch in patches)
            {
                if (patch.matrices != null && patch.matrices.Length == patch.plants.Length) continue;
                patch.matrices = new Matrix4x4[patch.plants.Length];
                for (int i = 0; i < patch.plants.Length; i++)
                {
                    var p = patch.plants[i];
                    float yaw = Mathf.Repeat(p.x * 71.37f + p.z * 117.11f, 360);
                    patch.matrices[i] = Matrix4x4.TRS(new Vector3(p.x,p.y,p.z),
                        Quaternion.Euler(0,yaw,0), new Vector3(p.w,p.w,p.w));
                }
            }
        }

#if UNITY_EDITOR
        public void RefitGround(System.Func<Vector4,bool> keep, System.Func<Vector4,float> height)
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
            var position = cam.transform.position;
            var draw = new RenderParams(surface) { camera=cam, layer=gameObject.layer, receiveShadows=true,
                shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.BlendProbes };
            foreach (var patch in patches)
            {
                float distance = patch.bounds.SqrDistance(position);
                if (distance > 72*72 || !GeometryUtility.TestPlanesAABB(planes,patch.bounds)) continue;
                draw.worldBounds=patch.bounds;
                Graphics.RenderMeshInstanced(draw, distance < 21*21 ? nearMesh : farMesh, 0, patch.matrices);
            }
        }
    }
}
