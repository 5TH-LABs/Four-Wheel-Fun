using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Left-hand phone with a simple heading-up GPS map. The map is painted once from the
    /// walkable boxes in the scene; moving only shifts the screen's UVs.
    /// </summary>
    public sealed class RoadBackPhoneMap : MonoBehaviour
    {
        // Area covered by the map texture, in world X/Z (the terrain footprint).
        public static readonly Rect World = new Rect(-20f, -20f, 220f, 150f);
        const float PixelsPerMetre = 2f;
        const float MetresAcross = 44f;      // how much ground the screen width shows
        const float RaiseSeconds = 0.25f;
        const float LoweredDrop = 0.35f;

        static readonly Color32 Ground = new Color32(22, 32, 30, 255);
        static readonly Color32 PathColour = new Color32(92, 106, 102, 255);

        [SerializeField] Transform phone;
        [SerializeField] MeshRenderer screen, dot;
        [SerializeField] Transform walkable;
        [SerializeField] Vector2 screenSize = new Vector2(0.085f, 0.15f);
        [SerializeField] string[] placeNames;
        [SerializeField] Vector2[] placePositions; // world X/Z

        readonly Vector2[] uv = new Vector2[4];
        Transform[] labels;
        Mesh screenMesh, dotMesh;
        Material screenMaterial;
        Texture2D map;
        RoadBackFieldKit kit;
        Vector3 heldPosition;
        float lift;

        public bool Raised { get; private set; }
        public bool Shown => phone && phone.gameObject.activeSelf;
        public Texture2D Map => map;

        public void Configure(Transform body, MeshRenderer mapScreen, MeshRenderer playerDot, Transform walkRoot,
            Vector2 size, string[] names, Vector2[] positions)
        {
            phone = body;
            screen = mapScreen;
            dot = playerDot;
            walkable = walkRoot;
            screenSize = size;
            placeNames = names;
            placePositions = positions;
        }

        public void Toggle() => Raised = !Raised;

        void Start()
        {
            if (!phone || !screen || !dot || !walkable) { enabled = false; return; }
            kit = GetComponent<RoadBackFieldKit>();
            heldPosition = phone.localPosition;

            screenMesh = Quad(screenSize * 0.5f);
            screen.GetComponent<MeshFilter>().sharedMesh = screenMesh;
            map = Paint(walkable);
            screenMaterial = screen.material; // instance, so the saved asset is never touched
            screenMaterial.mainTexture = map;

            dotMesh = Disc(screenSize.x * 0.045f, 20);
            dot.GetComponent<MeshFilter>().sharedMesh = dotMesh;

            BuildLabels();
            phone.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var state = RoadBackState.Instance;
            bool allowed = Raised && state && !state.IsPaused && !state.IsInModalPanel && !state.IsTransitioning &&
                           !state.EndingPlayed && !state.IsInStartFlow && !(kit && kit.Climbing);

            lift = Mathf.MoveTowards(lift, allowed ? 1f : 0f, Time.unscaledDeltaTime / RaiseSeconds);
            bool visible = lift > 0f;
            if (phone.gameObject.activeSelf != visible) phone.gameObject.SetActive(visible);
            if (!visible) return;

            phone.localPosition = heldPosition + Vector3.down * (LoweredDrop * (1f - Mathf.SmoothStep(0f, 1f, lift)));
            Redraw();
        }

        void Redraw()
        {
            var here = new Vector2(transform.position.x, transform.position.z);
            float yaw = transform.eulerAngles.y;
            float halfWidth = MetresAcross * 0.5f;
            float halfHeight = halfWidth * screenSize.y / screenSize.x;

            uv[0] = MapUv(here, yaw, new Vector2(-halfWidth, -halfHeight));
            uv[1] = MapUv(here, yaw, new Vector2(-halfWidth, halfHeight));
            uv[2] = MapUv(here, yaw, new Vector2(halfWidth, halfHeight));
            uv[3] = MapUv(here, yaw, new Vector2(halfWidth, -halfHeight));
            screenMesh.uv = uv;

            float metresToScreen = screenSize.x / MetresAcross;
            for (int i = 0; i < labels.Length; i++)
            {
                Vector2 offset = ToScreen(placePositions[i] - here, yaw);
                bool onScreen = Mathf.Abs(offset.x) < halfWidth * 0.6f && Mathf.Abs(offset.y) < halfHeight * 0.8f;
                if (labels[i].gameObject.activeSelf != onScreen) labels[i].gameObject.SetActive(onScreen);
                if (onScreen) labels[i].localPosition = new Vector3(offset.x * metresToScreen, offset.y * metresToScreen + screenSize.x * 0.05f, -0.001f);
            }
        }

        /// <summary>World X/Z offset from the player → metres right of / ahead of the player.</summary>
        public static Vector2 ToScreen(Vector2 offset, float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad, sin = Mathf.Sin(r), cos = Mathf.Cos(r);
            return new Vector2(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos);
        }

        /// <summary>Map texture coordinate of a point given in metres right of / ahead of the player.</summary>
        public static Vector2 MapUv(Vector2 player, float yawDegrees, Vector2 screenMetres)
        {
            Vector2 p = player + ToScreen(screenMetres, -yawDegrees);
            return new Vector2((p.x - World.xMin) / World.width, (p.y - World.yMin) / World.height);
        }

        static Texture2D Paint(Transform root)
        {
            int width = Mathf.RoundToInt(World.width * PixelsPerMetre);
            int height = Mathf.RoundToInt(World.height * PixelsPerMetre);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Ground;

            var corners = new Vector2[4];
            foreach (var box in root.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger) continue;
                // Top face of the box, seen from above, in pixel space.
                Vector3 h = box.size * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    var local = box.center + new Vector3(i == 0 || i == 3 ? -h.x : h.x, h.y, i < 2 ? -h.z : h.z);
                    Vector3 w = box.transform.TransformPoint(local);
                    corners[i] = new Vector2(w.x - World.xMin, w.z - World.yMin) * PixelsPerMetre;
                }
                Fill(pixels, width, height, corners);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static void Fill(Color32[] pixels, int width, int height, Vector2[] c)
        {
            Vector2 min = c[0], max = c[0];
            foreach (var p in c) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            // Keep a one pixel border of plain ground so clamped UVs never smear a path outwards.
            for (int y = Mathf.Max(1, (int)min.y); y <= Mathf.Min(height - 2, (int)max.y); y++)
                for (int x = Mathf.Max(1, (int)min.x); x <= Mathf.Min(width - 2, (int)max.x); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    int left = 0, right = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 a = c[i], edge = c[(i + 1) % 4] - a, to = p - a;
                        float cross = edge.x * to.y - edge.y * to.x;
                        if (cross > 0f) left++; else if (cross < 0f) right++;
                    }
                    if (left == 0 || right == 0) pixels[y * width + x] = PathColour;
                }
        }

        void BuildLabels()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int count = Mathf.Min(placeNames?.Length ?? 0, placePositions?.Length ?? 0);
            labels = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var label = new GameObject(placeNames[i]).AddComponent<TextMesh>();
                label.transform.SetParent(screen.transform, false);
                label.font = font;
                label.text = placeNames[i];
                label.fontSize = 64;
                label.characterSize = screenSize.x * 0.018f; // keeps names at about 18 px or more at 1080p
                label.anchor = TextAnchor.LowerCenter; // sits above its place, clear of the blue dot
                label.color = new Color(1f, 0.85f, 0.5f);
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                labels[i] = label.transform;
            }
        }

        static Mesh Quad(Vector2 half)
        {
            var mesh = new Mesh { name = "PhoneScreen" };
            mesh.vertices = new[]
            {
                new Vector3(-half.x, -half.y), new Vector3(-half.x, half.y),
                new Vector3(half.x, half.y), new Vector3(half.x, -half.y)
            };
            mesh.uv = new Vector2[4];
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Disc(float radius, int sides)
        {
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), Mathf.Cos(a)) * radius;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % sides + 1;
            }
            var mesh = new Mesh { name = "PhoneDot", vertices = vertices, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            Destroy(map);
            Destroy(screenMaterial);
            Destroy(screenMesh);
            Destroy(dotMesh);
        }
    }
}
