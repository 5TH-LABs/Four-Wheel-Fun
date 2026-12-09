using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Lays the four medic packs out along the route. Like the storm and the compound fog, this
    /// builds itself at load instead of living in RoadBack_Graybox, so four people merging one
    /// scene never pay for it.
    ///
    /// One pack sits by the Jeep wreck where the player starts, and the other three sit near the
    /// later checkpoints, so there is something to patch up with wherever a run begins again.
    /// </summary>
    public sealed class RoadBackMedkits : MonoBehaviour
    {
        private const string SceneName = "RoadBack_Graybox";
        private const string ModelResource = "RoadBack/MedicPack/MedicPack";

        /// <summary>How far above a spot the grounding ray starts, and how far down it looks.</summary>
        private const float RayHeight = 4f, RayLength = 30f;

        /// <summary>A flat enough surface to leave a case on.</summary>
        private const float MinGroundNormalY = 0.6f;

        /// <summary>Half-extents of the trigger the player's interact ray has to find.</summary>
        private static readonly Vector3 TriggerSize = new Vector3(0.5f, 0.45f, 0.5f);

        /// <summary>
        /// The case is modelled lying flat, but the FBX reaches Unity with its depth on Y, so it
        /// would stand on one end. A quarter turn lays it down again; the pack is then dropped
        /// onto the ground by measuring it rather than by trusting the model's origin.
        /// </summary>
        private const float ModelPitch = -90f;

        /// <summary>
        /// A pack sits at each checkpoint, a couple of steps from where the player stands when a
        /// run begins there. The checkpoints are the only spots in the scene that are known to be
        /// standable, so anchoring to them is what keeps a pack out of a rock or the sea.
        /// </summary>
        public static readonly (RoadBackCheckpoint At, float Forward, float Side)[] Spots =
        {
            (RoadBackCheckpoint.Wreck, 2.2f, 1.4f),      // beside the Jeep, where the player starts
            (RoadBackCheckpoint.Camp, 2.4f, -1.6f),      // the camp, by the crates
            (RoadBackCheckpoint.CableShed, 2.0f, 1.8f),  // outside the cable shed
            (RoadBackCheckpoint.Generator, 2.4f, -1.5f), // the station, by the generator
        };

        private readonly List<MedkitPickupInteractable> packs = new List<MedkitPickupInteractable>();

        /// <summary>The packs this laid out, in the order of <see cref="Spots"/>.</summary>
        public IReadOnlyList<MedkitPickupInteractable> Packs => packs;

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
            if (FindAnyObjectByType<RoadBackMedkits>() != null) return;
            new GameObject(nameof(RoadBackMedkits)).AddComponent<RoadBackMedkits>();
        }

        private void Start() => Place();

        /// <summary>Drops a pack at every spot. Safe to call twice; it only builds once.</summary>
        public void Place()
        {
            if (packs.Count > 0) return;
            var model = Resources.Load<GameObject>(ModelResource);
            if (model == null)
            {
                Debug.LogWarning($"[{nameof(RoadBackMedkits)}] No medic pack model at Resources/{ModelResource}.");
                return;
            }

            var state = RoadBackState.Instance;
            if (state == null)
            {
                Debug.LogWarning($"[{nameof(RoadBackMedkits)}] No RoadBackState, so there are no checkpoints to lay the packs out from.");
                return;
            }

            foreach (var (at, forward, side) in Spots)
            {
                state.GetCheckpointSpawn(at, out Vector3 spawn, out float yaw);
                var facing = Quaternion.Euler(0f, yaw, 0f);
                Vector3 spot = spawn + facing * new Vector3(side, 0f, forward);
                // Turned a little off the player's facing, so it reads as dropped, not placed.
                packs.Add(Build(model, "Medkit_" + at, spot, yaw + 150f));
            }
        }

        private MedkitPickupInteractable Build(GameObject model, string packName, Vector3 spot, float yaw)
        {
            var holder = new GameObject(packName);
            holder.transform.SetParent(transform, false);
            holder.transform.SetPositionAndRotation(Ground(spot), Quaternion.Euler(0f, yaw, 0f));

            var art = Instantiate(model, holder.transform);
            art.name = "Art";
            art.transform.localPosition = Vector3.zero;
            art.transform.localRotation = Quaternion.Euler(ModelPitch, 0f, 0f);
            foreach (var stray in art.GetComponentsInChildren<Collider>()) Destroy(stray);
            SitOnTheGround(holder.transform, art.transform);

            // The player's interact ray is a thin line from the camera, so the pack needs a target
            // a little larger than the case itself to be comfortable to look at from standing.
            var trigger = holder.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = TriggerSize;
            trigger.center = new Vector3(0f, TriggerSize.y * 0.5f, 0f);

            return holder.AddComponent<MedkitPickupInteractable>();
        }

        /// <summary>
        /// Slides the case until it rests on the holder and is centred over the pickup trigger,
        /// so the pack sits on the ground whatever the model's own origin happens to be.
        /// </summary>
        private static void SitOnTheGround(Transform holder, Transform art)
        {
            var renderers = art.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var shift = new Vector3(
                holder.position.x - bounds.center.x,
                holder.position.y - bounds.min.y,
                holder.position.z - bounds.center.z);
            art.position += shift;
        }

        /// <summary>
        /// Drops a spot onto whatever is under it. Keeps the listed height when there is nothing
        /// below, or when the surface is too steep to leave a case standing on.
        /// </summary>
        public static Vector3 Ground(Vector3 spot)
        {
            var from = new Vector3(spot.x, spot.y + RayHeight, spot.z);
            if (Physics.Raycast(from, Vector3.down, out var hit, RayLength, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= MinGroundNormalY)
                return hit.point;
            return spot;
        }

        /// <summary>The spot a pack ends up at, for a checkpoint spawn and its offsets.</summary>
        public static Vector3 SpotFor(Vector3 spawn, float yaw, float forward, float side) =>
            Ground(spawn + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, 0f, forward));
    }
}
