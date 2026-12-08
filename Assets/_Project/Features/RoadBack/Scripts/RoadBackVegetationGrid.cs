using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    // Spatial partition for static trees: a flat grid of XZ cells (a one-level quadtree, which fits a
    // flat road map). A few times a second each cell is tested against a cone around the camera that
    // encloses the real view frustum plus fovMargin degrees, and against the far clip distance.
    // Cells that fail have their renderers switched off, so Unity's own per-renderer culling (which is
    // single-threaded on WebGL) only walks the trees near the view. The test is conservative: it never
    // hides a cell the camera can see. It does hide trees behind the camera, so RoadBackGraphicsSettings
    // only enables it while sun shadows are off (a hidden tree would lose its shadow).
    [DisallowMultipleComponent]
    public sealed class RoadBackVegetationGrid : MonoBehaviour
    {
        private sealed class Cell
        {
            public Bounds bounds;
            public Renderer[] renderers;
            public bool visible = true;
        }

        [Tooltip("Parents of static trees. Never add the player, vehicles or story props.")]
        [SerializeField] private Transform[] roots = new Transform[0];
        [SerializeField, Min(4f)] private float cellSize = 24f;
        [Tooltip("Extra degrees around the camera view, so cells are back on before they turn into view.")]
        [SerializeField, Range(0f, 60f)] private float fovMargin = 20f;
        [SerializeField, Min(0.02f)] private float refreshInterval = 0.1f;

        private static readonly Cell[] NoCells = new Cell[0];
        private Cell[] cells = NoCells;
        private float timer;
        private Vector3 lastPosition;
        private Vector3 lastForward;

        public int CellCount => cells.Length;
        public int RendererCount { get { int n = 0; foreach (var c in cells) n += c.renderers.Length; return n; } }
        public int VisibleCellCount { get { int n = 0; foreach (var c in cells) if (c.visible) n++; return n; } }
        public float CellSize => cellSize;
        public float FovMargin => fovMargin;
        public IReadOnlyList<Transform> Roots => roots;

        // Used by the editor installer; rebuilds the cells if the grid is running.
        public void SetRoots(Transform[] newRoots)
        {
            roots = newRoots ?? new Transform[0];
            if (!isActiveAndEnabled) return;
            ShowAll();
            Build();
        }

        private void OnEnable()
        {
            Build();
            timer = 0f;
        }

        private void OnDisable() => ShowAll();

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;

            // Refresh early if the camera turned or moved far enough to outrun the safety margin.
            var t = cam.transform;
            timer -= Time.unscaledDeltaTime;
            bool turned = Vector3.Angle(lastForward, t.forward) > fovMargin * 0.5f;
            bool moved = (t.position - lastPosition).sqrMagnitude > cellSize * cellSize * 0.25f;
            if (timer > 0f && !turned && !moved) return;
            Refresh(cam);
        }

        // Re-tests every cell against this camera now. Public for tests.
        public void Refresh(Camera cam)
        {
            if (cam == null) return;
            timer = refreshInterval;
            var t = cam.transform;
            lastPosition = t.position;
            lastForward = t.forward;

            float frustumHalf = HalfConeAngle(cam.fieldOfView, cam.aspect);
            float halfCone = frustumHalf + fovMargin;
            // Far clip is a depth, not a radius: the frustum corners reach farClip / cos(half angle).
            float maxDistance = cam.farClipPlane / Mathf.Max(0.1f, Mathf.Cos(frustumHalf * Mathf.Deg2Rad));

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                bool visible = IsCellVisible(lastPosition, lastForward, halfCone, maxDistance, cell.bounds);
                if (visible != cell.visible) SetCell(cell, visible);
            }
        }

        // Half-angle (degrees) of the smallest cone around the view direction that holds the whole
        // frustum: the angle to a frustum corner.
        internal static float HalfConeAngle(float verticalFovDeg, float aspect)
        {
            float tanV = Mathf.Tan(verticalFovDeg * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;
            return Mathf.Atan(Mathf.Sqrt(tanV * tanV + tanH * tanH)) * Mathf.Rad2Deg;
        }

        // True if any part of the cell can be inside the cone of halfConeDeg around forward and
        // within maxDistance of the camera.
        internal static bool IsCellVisible(Vector3 cameraPos, Vector3 forward, float halfConeDeg,
            float maxDistance, Bounds bounds)
        {
            if (bounds.SqrDistance(cameraPos) > maxDistance * maxDistance) return false;

            // Standing in the cell's footprint: always on (trees beside and above the camera).
            if (cameraPos.x >= bounds.min.x && cameraPos.x <= bounds.max.x &&
                cameraPos.z >= bounds.min.z && cameraPos.z <= bounds.max.z) return true;

            Vector3 toCenter = bounds.center - cameraPos;
            float distance = toCenter.magnitude;
            float radius = bounds.extents.magnitude;
            if (distance <= radius) return true;

            // Widen the cone by the angle the cell's bounding sphere covers.
            float sphereHalf = Mathf.Asin(radius / distance) * Mathf.Rad2Deg;
            return Vector3.Angle(forward, toCenter) - sphereHalf <= halfConeDeg;
        }

        private void Build()
        {
            cells = NoCells;
            if (roots == null || roots.Length == 0) return;

            var byKey = new Dictionary<Vector2Int, List<Renderer>>();
            var seen = new HashSet<Renderer>();
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    // Trees only (they all carry an LODGroup); road boards, signs and particles under the
                    // same parents stay out. Renderers another script already switched off are left alone.
                    if (!renderer.enabled || !(renderer is MeshRenderer || renderer is BillboardRenderer)) continue;
                    if (renderer.GetComponentInParent<LODGroup>(true) == null) continue;
                    if (!seen.Add(renderer)) continue;
                    Vector3 c = renderer.bounds.center;
                    var key = new Vector2Int(Mathf.FloorToInt(c.x / cellSize), Mathf.FloorToInt(c.z / cellSize));
                    if (!byKey.TryGetValue(key, out var list)) byKey[key] = list = new List<Renderer>();
                    list.Add(renderer);
                }
            }

            var built = new List<Cell>(byKey.Count);
            foreach (var list in byKey.Values)
            {
                var bounds = list[0].bounds;
                for (int i = 1; i < list.Count; i++) bounds.Encapsulate(list[i].bounds);
                built.Add(new Cell { bounds = bounds, renderers = list.ToArray() });
            }
            cells = built.ToArray();
        }

        private void ShowAll()
        {
            foreach (var cell in cells)
            {
                if (!cell.visible) SetCell(cell, true);
            }
        }

        private static void SetCell(Cell cell, bool visible)
        {
            cell.visible = visible;
            foreach (var renderer in cell.renderers)
            {
                if (renderer != null) renderer.enabled = visible;
            }
        }
    }
}
