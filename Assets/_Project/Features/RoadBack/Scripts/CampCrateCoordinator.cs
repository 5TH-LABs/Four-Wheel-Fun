using System;
using System.Linq;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Randomizes which of the three camp crates holds the fuse each run (swapping markings,
    /// prompts, and hidden contents consistently), mounts the Blender rotary padlock onto every
    /// crate latch, and stencils the 3-digit padlock combination onto yard landmarks.
    /// </summary>
    public sealed class CampCrateCoordinator : MonoBehaviour
    {
        public static int? ForceCorrectIndexForTest { get; set; }
        public static int[] ForceCombinationForTest { get; set; }

        public static CampCrateCoordinator Instance { get; private set; }

        public int[] Combination { get; private set; } = { 14, 27, 8 };
        public int WinningCrateIndex { get; private set; } = 1;

        private bool initialized;
        private readonly Vector3[] codePositions = new Vector3[3];
        private readonly bool[] codeLogged = new bool[3];
        private RoadBackPlayerController cachedPlayer;

        public static CampCrateCoordinator EnsureInitialized()
        {
            if (Instance != null)
            {
                if (!Instance.initialized) Instance.SetupCrates();
                return Instance;
            }

            var host = new GameObject("CampCrateCoordinator");
            Instance = host.AddComponent<CampCrateCoordinator>();
            Instance.SetupCrates();
            return Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void SetupCrates()
        {
            if (initialized) return;
            initialized = true;

            var crates = FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Include)
                .OrderBy(c => c.transform.position.x)
                .ToArray();
            if (crates.Length == 0) return;

            var rng = new System.Random(Environment.TickCount ^ (RoadBackState.LoopCount * 7919 + 131));
            Combination = ForceCombinationForTest != null && ForceCombinationForTest.Length == 3
                ? (int[])ForceCombinationForTest.Clone()
                : CampCrateLockLogic.GenerateCombination(rng);

            if (crates.Length == 3)
            {
                int originalCorrect = Array.FindIndex(crates, c => c.IsCorrectCrate);
                if (originalCorrect < 0) originalCorrect = 1;

                WinningCrateIndex = ForceCorrectIndexForTest.HasValue
                    ? Mathf.Clamp(ForceCorrectIndexForTest.Value, 0, 2)
                    : rng.Next(0, 3);

                if (WinningCrateIndex != originalCorrect)
                {
                    SwapCrateRoles(crates[originalCorrect], crates[WinningCrateIndex]);
                }
            }

            GameObject padlockPrefab = RoadBackPropVisuals.LoadPropPrefab("RotaryPadlock");
            Material ironMat = RoadBackPropVisuals.IronMat;
            Material brassMat = RoadBackPropVisuals.BrassMat;

            foreach (var crate in crates)
            {
                crate.InitializePuzzle(Combination, padlockPrefab, ironMat, brassMat);
            }

            PlaceYardCodeClues(crates);
            UpdateMaintenanceTagHint();
        }

        private static void SwapCrateRoles(CampCrateInteractable from, CampCrateInteractable to)
        {
            // Swap visual markings (Painted ring + Strap) by reparenting the "Crate markings" container on each crate root
            Transform fromRoot = from.CrateRoot;
            Transform toRoot = to.CrateRoot;
            Transform fromMarks = fromRoot != null ? fromRoot.Find("Crate markings") : null;
            Transform toMarks = toRoot != null ? toRoot.Find("Crate markings") : null;

            if (fromMarks != null && toMarks != null)
            {
                Vector3 fromDelta = toRoot.position - fromRoot.position;
                fromMarks.SetParent(toRoot, true);
                fromMarks.position += fromDelta;
                toMarks.SetParent(fromRoot, true);
                toMarks.position -= fromDelta;
            }

            // Move revealed contents (Fuse + Camp Warning) onto the new winning crate
            Vector3 contentShift = (toRoot != null && fromRoot != null)
                ? toRoot.position - fromRoot.position
                : to.transform.position - from.transform.position;
            from.TransferIdentityTo(to, contentShift);
        }

        private void PlaceYardCodeClues(CampCrateInteractable[] crates)
        {
            // Place subtle stencilled digits on three landmarks inside the camp yard
            Vector3 center = Vector3.zero;
            foreach (var c in crates) center += c.transform.position;
            center /= crates.Length;

            // 1. Near chopping stump / axe
            var axe = FindAnyObjectByType<AxePickupInteractable>();
            Vector3 spot1 = axe != null ? axe.transform.position + new Vector3(0f, 0.32f, -0.22f) : center + new Vector3(-3.2f, 0.8f, -1.8f);
            // 2. Near maintenance bench / handset
            var bench = FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include)
                .FirstOrDefault(y => y.Action == YardAction.Handset);
            Vector3 spot2 = bench != null ? bench.transform.position + new Vector3(0.42f, 0.15f, -0.18f) : center + new Vector3(2.8f, 1.1f, -2.2f);
            // 3. Near camp gate chain
            var chain = FindAnyObjectByType<YardChainInteractable>();
            Vector3 spot3 = chain != null ? chain.transform.position + new Vector3(0.95f, 0.15f, 0.25f) : center + new Vector3(0f, 1.2f, -4.5f);

            // Compute interior yard focus point so every chalk plaque & TextMesh faces inward toward the player
            Vector3 yardInterior = (center + spot1 + spot2) / 3f;
            if (chain != null) yardInterior = (yardInterior * 2f + chain.transform.position + chain.transform.forward * 4f) / 3f;

            SpawnStencil("YardCode_I", $"I: {Combination[0]:00}", spot1, yardInterior);
            SpawnStencil("YardCode_II", $"II: {Combination[1]:00}", spot2, yardInterior);
            SpawnStencil("YardCode_III", $"III: {Combination[2]:00}", spot3, yardInterior);
            codePositions[0] = spot1;
            codePositions[1] = spot2;
            codePositions[2] = spot3;
        }

        private void Update()
        {
            if (!initialized || RoadBackState.Instance == null || RoadBackState.IsLastSignalLoop) return;
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
            if (cachedPlayer == null) return;

            Vector3 p = cachedPlayer.transform.position;
            string[] labels = { "I (Axe Stump)", "II (Maintenance Bench)", "III (Yard Gate)" };
            for (int i = 0; i < 3; i++)
            {
                if (codeLogged[i]) continue;
                if ((p - codePositions[i]).sqrMagnitude <= 3.2f * 3.2f)
                {
                    codeLogged[i] = true;
                    // RB-06: Auto-log discovered yard chalk numbers into Field Kit -> Notes / Journal!
                    RoadBackState.Instance.RecordClue(
                        $"camp_code_{i}",
                        $"Camp Chalk Code {labels[i]}",
                        $"Scratched onto the yard plaque near {labels[i]}:\nDigit {i + 1}: {Combination[i]:00}");
                }
            }
        }

        private void SpawnStencil(string labelName, string text, Vector3 position, Vector3 viewerTarget)
        {
            var go = new GameObject(labelName);
            go.transform.SetParent(transform, false);
            go.transform.position = position;

            // Unity TextMesh reads left-to-right from its -Z side, with YardChalkPlate mounted behind it at +Z.
            // Point +Z away from viewerTarget so the readable face (-Z) always faces cleanly toward the yard interior.
            Vector3 toViewer = viewerTarget - position;
            toViewer.y = 0f;
            if (toViewer.sqrMagnitude > 0.001f)
            {
                go.transform.rotation = Quaternion.LookRotation(-toViewer.normalized, Vector3.up);
            }

            // Mount the weathered 3D YardChalkPlate.fbx behind the chalked Roman numeral code
            var plaquePrefab = RoadBackPropVisuals.LoadPropPrefab("YardChalkPlate");
            if (plaquePrefab != null)
            {
                var plaque = Instantiate(plaquePrefab, go.transform);
                plaque.name = labelName + "_Plaque3D";
                RoadBackPropVisuals.ApplyPbrMaterials(plaque);
                plaque.transform.localPosition = new Vector3(0f, 0f, 0.018f);
                plaque.transform.localRotation = Quaternion.identity;
                plaque.transform.localScale = Vector3.one * 1.15f;
            }

            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 0.030f;
            tm.fontSize = 36;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.92f, 0.85f, 0.68f, 0.95f);
        }

        private void UpdateMaintenanceTagHint()
        {
            var notes = FindObjectsByType<RoadBackNoteInteractable>(FindObjectsInactive.Include);
            foreach (var note in notes)
            {
                if (note.Prompt != null && note.Prompt.IndexOf("Tag", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    note.AppendPadlockHint(
                        "\n\nScratched below the tear: \"Three tumblers (CW / CCW / CW). " +
                        "Numbers I, II, III are chalked by the axe stump, bench, and yard gate, or listen for the heavy drop. " +
                        "Press Q to knock before forcing a rotten lid.\"");
                }
            }
        }

        internal static Material CreateUrpMaterial(Color color, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }
    }
}
