using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 2 (optional): the cable shed's spring alarm. Winding the sheltered handle
    /// starts a four-second tick, then rings a bell out on the service fence so the patrolling
    /// stalker investigates away from the cable. The lure is one of several ways through — the
    /// natural patrol opening, heavy rain and the tied-back tin tag all still work.
    /// </summary>
    public sealed class DelayedShedBell : RoadBackInteractable
    {
        private const float WindUpSeconds = 4f;

        private RoadBackState state;
        private bool hooked;
        private Vector3 ringPoint;
        private float remaining;

        public bool Armed => remaining > 0f;
        public override string Prompt => Armed ? "Spring alarm ticking" : "Wind fence bell (4 seconds)";

        /// <summary>
        /// RoadBackState lives on its own object, so Instance can still be null while the shed
        /// props run their Start(). Resolve it on demand and hook the cancel events once.
        /// </summary>
        private RoadBackState State
        {
            get
            {
                if (state != null) return state;
                state = RoadBackState.Instance;
                if (state != null && !hooked)
                {
                    hooked = true;
                    state.CaptureTriggered += CancelCapture;
                    state.Died += Cancel;
                    state.CheckpointRestored += Cancel;
                }
                return state;
            }
        }

        internal static void Install(HangingTinTag tag)
        {
            var mount = tag.transform.parent.parent;
            var origin = tag.transform.position;
            var material = tag.GetComponent<Renderer>().sharedMaterial;
            var handle = EncounterFixture.Part(mount, "Spring alarm handle", PrimitiveType.Cube,
                origin + new Vector3(-1f, 0.15f, -0.65f), new Vector3(0.36f, 0.14f, 0.22f), material, true);
            EncounterFixture.Part(mount, "Alarm winding post", PrimitiveType.Cube,
                handle.transform.position + new Vector3(0f, -0.56f, 0.10f), new Vector3(0.10f, 1.24f, 0.12f), material);
            var bell = handle.AddComponent<DelayedShedBell>();
            var fence = origin + new Vector3(9f, 0f, -2f);
            bell.ringPoint = NavMesh.SamplePosition(fence, out var hit, 5f, NavMesh.AllAreas) ? hit.position : fence;
            EncounterFixture.Part(mount, "Service bell post", PrimitiveType.Cube,
                bell.ringPoint + new Vector3(0f, 0.63f, 0.16f), new Vector3(0.11f, 1.26f, 0.11f), material);
            EncounterFixture.Part(mount, "Service fence bell", PrimitiveType.Cylinder,
                bell.ringPoint + Vector3.up * 1.15f, new Vector3(0.34f, 0.15f, 0.34f), material);
            _ = bell.State;
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var game = State;
            if (Armed || game == null || game.IsTransitioning) return;
            remaining = WindUpSeconds;
            game.AddCaption("[The spring alarm starts ticking.]");
            TickSound();
        }

        private void TickSound()
        {
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.22f, 6f, 1.5f);
        }

        void Update()
        {
            var game = State;
            if (!Armed || game == null || game.IsPaused) return;
            if (game.IsTransitioning) { Cancel(); return; }
            int beat = Mathf.CeilToInt(remaining);
            remaining -= Time.deltaTime;
            if (remaining > 0f)
            {
                if (Mathf.CeilToInt(remaining) < beat) TickSound();
                return;
            }
            // Armed is now false, so the handle can be wound again straight away.
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.TinTagRattleClip, ringPoint + Vector3.up, 1f, 36f);
            game.AddCaption("[The service fence bell rings.]");
            game.EmitNoise(ringPoint, 40f, "service fence bell");
        }

        private void Cancel() => remaining = 0f;
        private void CancelCapture(string reason) => Cancel();

        void OnDestroy()
        {
            if (!hooked || state == null) return;
            hooked = false;
            state.CaptureTriggered -= CancelCapture;
            state.Died -= Cancel;
            state.CheckpointRestored -= Cancel;
        }
    }
}
