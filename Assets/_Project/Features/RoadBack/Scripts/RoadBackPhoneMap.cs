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
        static readonly Color SearchingColour = new Color(1f, 0.85f, 0.5f);
        static readonly Color FoundColour = new Color(0.55f, 1f, 0.65f);
        static readonly Color UnlitColour = new Color(0.16f, 0.2f, 0.2f);

        [SerializeField] Transform phone;
        [SerializeField] MeshRenderer screen, dot;
        [SerializeField] Transform walkable;
        [SerializeField] Vector2 screenSize = new Vector2(0.085f, 0.15f);

        readonly Vector2[] uv = new Vector2[4];
        Material panelMaterial, signalMaterial, unlitMaterial;
        readonly MeshRenderer[] bars = new MeshRenderer[4];
        GameObject cross;
        TextMesh label;
        readonly System.Collections.Generic.List<Mesh> signalMeshes = new System.Collections.Generic.List<Mesh>();
        Mesh screenMesh, dotMesh;
        Material screenMaterial;
        Texture2D map;
        RoadBackFieldKit kit;
        RoadBackPlayerController player;
        Vector3 heldPosition;
        float lift;

        public bool Raised { get; private set; }
        public bool Shown => phone && phone.gameObject.activeSelf;
        public Texture2D Map => map;
        /// <summary>Lit bars out of 4. 0 until the radio gets through to someone.</summary>
        public int SignalBars { get; private set; }

        public void Configure(Transform body, MeshRenderer mapScreen, MeshRenderer playerDot, Transform walkRoot,
            Vector2 size)
        {
            phone = body;
            screen = mapScreen;
            dot = playerDot;
            walkable = walkRoot;
            screenSize = size;
        }

        public void Toggle() => Raised = !Raised;

        void Start()
        {
            if (!phone || !screen || !dot || !walkable) { enabled = false; return; }
            kit = GetComponent<RoadBackFieldKit>();
            player = GetComponent<RoadBackPlayerController>();
            heldPosition = phone.localPosition;

            screenMesh = Quad(screenSize * 0.5f);
            screen.GetComponent<MeshFilter>().sharedMesh = screenMesh;
            map = Paint(walkable);
            screenMaterial = screen.material; // instance, so the saved asset is never touched
            screenMaterial.mainTexture = map;

            dotMesh = Disc(screenSize.x * 0.045f, 20);
            dot.GetComponent<MeshFilter>().sharedMesh = dotMesh;

            BuildSignalStrip();
            phone.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var state = RoadBackState.Instance;
            // When the mainland answers, the phone comes up on its own while the reply plays.
            bool mainland = state && state.Ending == RoadBackEnding.SignalReceived;
            ShowSignal(BarsFor(state));
            bool allowed = mainland ? !state.IsPaused :
                           Raised && state && !state.IsPaused && !state.IsInModalPanel && !state.IsTransitioning &&
                           !state.EndingPlayed && !state.IsInStartFlow && !(kit && kit.Climbing) && !(player && player.IsOnWreckBonnet);

            lift = Mathf.MoveTowards(lift, allowed ? 1f : 0f, Time.unscaledDeltaTime / RaiseSeconds);
            bool visible = lift > 0f;
            if (phone.gameObject.activeSelf != visible) phone.gameObject.SetActive(visible);
            if (!visible) return;

            float fieldOfView = player && player.PlayerCamera ? player.PlayerCamera.fieldOfView : 70f;
            phone.localPosition = RoadBackFieldKit.FrameHeldItem(heldPosition, fieldOfView)
                + Vector3.down * (LoweredDrop * (1f - Mathf.SmoothStep(0f, 1f, lift)));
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

        // Weak after the distress call is answered, a little better once the mainland replies.
        static int BarsFor(RoadBackState state)
        {
            if (!state) return 0;
            bool mainland = state.Ending == RoadBackEnding.SignalReceived;
            if (!mainland && !state.SosAcknowledged) return 0;
            // The storm makes the top bar come and go on a slow, uneven beat.
            bool extra = Mathf.PerlinNoise(Time.unscaledTime * 0.7f, 0.3f) > 0.55f;
            return (mainland ? 2 : 1) + (extra ? 1 : 0);
        }

        void ShowSignal(int count)
        {
            if (count == SignalBars || !label) return;
            if (SignalBars == 0 && count > 0)
                RoadBackState.Instance.AddCaption("[Your phone buzzes: signal found. Press M to look.]", 4.5f);
            SignalBars = count;

            bool found = count > 0;
            var colour = found ? FoundColour : SearchingColour;
            signalMaterial.color = colour;
            for (int i = 0; i < bars.Length; i++)
                bars[i].sharedMaterial = !found || i < count ? signalMaterial : unlitMaterial;
            cross.SetActive(!found);
            label.text = found ? "SIGNAL FOUND" : "NO SIGNAL";
            label.color = colour;
            label.characterSize = screenSize.x * (found ? 0.0135f : 0.018f); // the longer words must still fit
        }

        // A strip across the top: signal bars and the only words on the phone.
        // With no signal (bars struck through) the player has to rely on the radio.
        void BuildSignalStrip()
        {
            float w = screenSize.x, top = screenSize.y * 0.5f;
            panelMaterial = new Material(dot.sharedMaterial) { color = new Color(0.03f, 0.04f, 0.05f) };
            signalMaterial = new Material(dot.sharedMaterial) { color = SearchingColour };
            unlitMaterial = new Material(dot.sharedMaterial) { color = UnlitColour };

            float stripY = top - w * 0.12f;
            Block("Signal strip", panelMaterial, new Vector2(0f, stripY), new Vector2(w, w * 0.24f), 0f, -0.0008f);
            for (int i = 0; i < bars.Length; i++)
            {
                float height = w * (0.035f + 0.028f * i);
                var centre = new Vector2(-w * 0.38f + i * w * 0.045f, stripY - w * 0.065f + height * 0.5f);
                bars[i] = Block("Signal bar", signalMaterial, centre, new Vector2(w * 0.028f, height), 0f, -0.0012f);
            }
            cross = Block("Signal cross", signalMaterial, new Vector2(-w * 0.31f, stripY), new Vector2(w * 0.02f, w * 0.21f), -50f, -0.0016f).gameObject;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label = new GameObject("Signal label").AddComponent<TextMesh>();
            label.transform.SetParent(screen.transform, false);
            label.transform.localPosition = new Vector3(w * 0.12f, stripY, -0.0016f);
            label.font = font;
            label.text = "NO SIGNAL";
            label.fontSize = 64;
            label.characterSize = w * 0.018f; // about 18 px or more at 1080p
            label.anchor = TextAnchor.MiddleCenter;
            label.color = SearchingColour;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        MeshRenderer Block(string name, Material material, Vector2 centre, Vector2 size, float roll, float depth)
        {
            var block = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            block.transform.SetParent(screen.transform, false);
            block.transform.localPosition = new Vector3(centre.x, centre.y, depth);
            block.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            var mesh = Quad(size * 0.5f);
            signalMeshes.Add(mesh);
            block.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = block.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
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
            Destroy(panelMaterial);
            Destroy(signalMaterial);
            Destroy(unlitMaterial);
            foreach (var mesh in signalMeshes) Destroy(mesh);
        }
    }
}
