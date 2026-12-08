using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    public sealed class DelayedShedBell : RoadBackInteractable
    {
        private RoadBackState state;
        private Vector3 ringPoint;
        private float remaining;
        public bool Armed => remaining > 0f;
        public override string Prompt => Armed ? "Spring alarm ticking" : "Wind fence bell (4 seconds)";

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
            bell.state = RoadBackState.Instance;
            if (bell.state)
            {
                bell.state.CaptureTriggered += bell.CancelCapture;
                bell.state.Died += bell.Cancel;
                bell.state.CheckpointRestored += bell.Cancel;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (Armed || !state || state.IsTransitioning) return;
            remaining = 4f;
            state.AddCaption("[The spring alarm starts ticking.]");
            TickSound();
        }

        private void TickSound()
        {
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.22f, 6f, 1.5f);
        }

        void Update()
        {
            if (!Armed || !state || state.IsPaused) return;
            if (state.IsTransitioning) { Cancel(); return; }
            int beat = Mathf.CeilToInt(remaining);
            remaining -= Time.deltaTime;
            if (remaining > 0f)
            {
                if (Mathf.CeilToInt(remaining) < beat) TickSound();
                return;
            }
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.TinTagRattleClip, ringPoint + Vector3.up, 1f, 36f);
            state.AddCaption("[The service fence bell rings.]");
            state.EmitNoise(ringPoint, 40f, "service fence bell");
        }

        private void Cancel() => remaining = 0f;
        private void CancelCapture(string reason) => Cancel();
        void OnDestroy()
        {
            if (!state) return;
            state.CaptureTriggered -= CancelCapture;
            state.Died -= Cancel;
            state.CheckpointRestored -= Cancel;
        }
    }
}
