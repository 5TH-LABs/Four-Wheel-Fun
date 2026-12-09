using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Places the scripted scare beats (GDD D-042) when the route scene loads.
    ///
    /// Built at runtime rather than authored into the scene on purpose: the cue triggers that
    /// ship today are baked into RoadBack_Graybox, and adding more that way costs another
    /// several-thousand-line scene diff on a repo four people are merging into. Same
    /// self-bootstrapping pattern as RoadBackStorm, RoadBackCompoundFog and RoadBackTorch.
    /// </summary>
    public sealed class RoadBackJumpscares : MonoBehaviour
    {
        /// <summary>The scene these belong to. Other scenes are left alone.</summary>
        public const string SceneName = RoadBackStartFog.SceneName;

        /// <summary>Far mouth of Pack28_Crouch_Only_Blockade, on the north side you exit by.</summary>
        public static readonly Vector3 CrouchGapTrigger = new Vector3(44.74f, 3.0f, 44.9f);

        /// <summary>Where the player is first told to look, south of the compound fog.</summary>
        public static readonly Vector3 GateTrigger = new Vector3(48.9f, 4.0f, 53.6f);

        /// <summary>The shape the gate strike prints on the fog. A real post, really there.</summary>
        public static readonly Vector3 GateSilhouette = new Vector3(48.4f, 4.0f, 57.6f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureFor(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

        private static void EnsureFor(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<RoadBackJumpscares>() != null) return;
            new GameObject(nameof(RoadBackJumpscares)).AddComponent<RoadBackJumpscares>();
        }

        /// <summary>The beats this placed, so tests and tools can find them.</summary>
        public ScareBeatTrigger[] Beats { get; private set; } = new ScareBeatTrigger[0];

        private void Awake()
        {
            var shape = BuildGatePost();

            var gap = MakeTrigger(
                "ScareBeat_CrouchGapSettle", CrouchGapTrigger, new Vector3(3.4f, 2.4f, 1.6f));
            // A hard first jolt: the beam gives way rather than settling. Halved and repeated
            // half a second later by the beat itself, so it reads as a structure moving and
            // then thinking about it, not as one buzz. Reduce-motion drops the shake downstream.
            gap.Configure(ScareBeat.CrouchGapSettle,
                "[The beam above you cracks and drops — debris spills past your face.]",
                0.55f, 0.24f);

            var gate = MakeTrigger(
                "ScareBeat_GateFlashSilhouette", GateTrigger, new Vector3(6f, 2.6f, 2.2f));
            gate.Configure(ScareBeat.GateFlashSilhouette,
                "[Lightning. Something stood in the fog — or nothing did.]", 0f, 0f, shape);

            Beats = new[] { gap, gate };
        }

        private ScareBeatTrigger MakeTrigger(string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = center;

            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;

            return go.AddComponent<ScareBeatTrigger>();
        }

        /// <summary>
        /// A fence post with a tarp caught on its crossbar, standing inside the compound fog.
        /// At twenty metres through fog and a single flash it reads as a person; walk up to it
        /// and it is a post. It stays in the world either way — the scare is the player's own
        /// pattern-matching, not a thing the game took away before they could check.
        /// </summary>
        private GameObject BuildGatePost()
        {
            var root = new GameObject("GateFogPost");
            root.transform.SetParent(transform, false);

            Vector3 basePos = GateSilhouette;
            basePos.y = SampleGround(basePos);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, 16f, 0f);

            // Shader.Find only sees shaders that made it into the build, so fall back rather
            // than throw: a post with the wrong material still reads as a shape in fog.
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");

            Material dark = null;
            if (shader != null)
            {
                dark = new Material(shader);
                dark.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
                dark.SetFloat("_Smoothness", 0.08f);
            }

            AddPart(root, "Post", new Vector3(0f, 1.05f, 0f), new Vector3(0.17f, 2.1f, 0.17f), dark);
            AddPart(root, "Crossbar", new Vector3(0f, 1.62f, 0f), new Vector3(0.72f, 0.14f, 0.13f), dark);
            AddPart(root, "Tarp", new Vector3(0.04f, 1.0f, 0.02f), new Vector3(0.56f, 1.12f, 0.07f), dark);

            return root;
        }

        private static void AddPart(GameObject parent, string name, Vector3 local,
                                    Vector3 size, Material mat)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = local;
            part.transform.localScale = size;
            if (mat != null) part.GetComponent<MeshRenderer>().sharedMaterial = mat;

            // It is scenery, not a wall: never block the player who walks over to check it.
            var col = part.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        /// <summary>
        /// Ground height under a point, for anything that has to sit on the terrain. Shared with
        /// <see cref="ScareBeatTrigger"/> rather than copied, so the two cannot drift apart.
        ///
        /// Callers pass a point that may be well above the ground, so when neither the terrain
        /// nor a raycast answers, they say how far below themselves to assume it is.
        /// </summary>
        internal static float SampleGround(Vector3 at, float fallbackDrop = 0f)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain != null) return terrain.SampleHeight(at) + terrain.transform.position.y;

            return Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 12f,
                                   ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : at.y - fallbackDrop;
        }
    }
}
