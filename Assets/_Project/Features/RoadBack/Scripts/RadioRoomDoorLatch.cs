using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// West radio-room doorway latch at (145,8,76).
    /// Also drives the locked East exit door and Road Checkpoint barrier once SOS is confirmed.
    /// Grants a 1-second grace window when crossing inside to latch the door safely.
    /// </summary>
    public class RadioRoomDoorLatch : RoadBackInteractable
    {
        [SerializeField] private Transform westDoorLeaf;
        [SerializeField] private Collider westDoorBlocker;
        [SerializeField] private Transform eastDoorLeaf;
        [SerializeField] private Collider eastDoorBlocker;
        [SerializeField] private Transform checkpointBarrierArm;
        [SerializeField] private Collider checkpointBarrierBlocker;
        [SerializeField] private Light eastExitLamp;

        private bool westLatched;
        private bool eastUnlocked;
        private float westCloseLerp;
        private float eastOpenLerp;
        private float graceTimer;

        public bool IsWestLatched => westLatched;
        public bool IsEastUnlocked => eastUnlocked;
        public bool IsInEntryGraceWindow => graceTimer > 0f;

        public void Configure(
            Transform westDoor,
            Collider westBlocker,
            Transform eastDoor,
            Collider eastBlocker,
            Transform barrierArm,
            Collider barrierBlocker,
            Light eastLamp)
        {
            westDoorLeaf = westDoor;
            westDoorBlocker = westBlocker;
            eastDoorLeaf = eastDoor;
            eastDoorBlocker = eastBlocker;
            checkpointBarrierArm = barrierArm;
            checkpointBarrierBlocker = barrierBlocker;
            eastExitLamp = eastLamp;

            if (westDoorBlocker != null) westDoorBlocker.enabled = false;
            if (eastDoorBlocker != null) eastDoorBlocker.enabled = true;
            if (checkpointBarrierBlocker != null) checkpointBarrierBlocker.enabled = true;
            if (eastExitLamp != null) eastExitLamp.enabled = false;
            SetPrompt("Latch Radio Room Door");
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract || westLatched) return false;
                var state = RoadBackState.Instance;
                return state != null && state.GeneratorRunning;
            }
        }

        public void NotifyPlayerEnteredDoorway()
        {
            if (!westLatched && graceTimer <= 0f)
            {
                graceTimer = 1.0f;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (westLatched || state == null) return;
            // Prevent permanent outside-latch soft-lock: player must be inside the dispatch cabin (X >= 145.15).
            if (player != null && player.transform.position.x < 145.15f)
            {
                state.AddCaption("[Step inside the radio room before latching the door.]", 2.8f);
                return;
            }
            if (!state.LatchRadioRoom()) return;

            westLatched = true;
            if (westDoorBlocker != null) westDoorBlocker.enabled = true;

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.85f, 18f);
            }

            state.AddCaption("[West door latched shut]");

            var stalker = StalkerController.FindMain();
            if (stalker != null)
            {
                stalker.OnRadioRoomLatched(transform.position, player);
            }
        }

        public void UnlockEastExitAndCheckpoint()
        {
            if (eastUnlocked) return;
            eastUnlocked = true;
            if (eastDoorBlocker != null) eastDoorBlocker.enabled = false;
            if (checkpointBarrierBlocker != null) checkpointBarrierBlocker.enabled = false;
            if (eastExitLamp != null) eastExitLamp.enabled = true;

            if (RoadBackAudio.Instance != null)
            {
                Vector3 door = eastDoorLeaf != null ? eastDoorLeaf.position : transform.position;
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.MetalDoorClip, door, 0.16f, 16f);
            }
            RoadBackState.Instance?.AddCaption("[The east exit bolt snaps open and the Checkpoint 3 barrier lifts.]", 4.2f);
        }

        private void Update()
        {
            if (graceTimer > 0f) graceTimer -= Time.deltaTime;

            if (westLatched && westDoorLeaf != null && westCloseLerp < 1f)
            {
                westCloseLerp = Mathf.MoveTowards(westCloseLerp, 1f, Time.deltaTime * 6.5f);
                westDoorLeaf.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-95f, 0f, westCloseLerp), 0f);
            }

            if (eastUnlocked && eastOpenLerp < 1f)
            {
                eastOpenLerp = Mathf.MoveTowards(eastOpenLerp, 1f, Time.deltaTime * 2.2f);
                if (eastDoorLeaf != null)
                {
                    eastDoorLeaf.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 95f, eastOpenLerp), 0f);
                }
                if (checkpointBarrierArm != null)
                {
                    checkpointBarrierArm.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -75f, eastOpenLerp), 0f, 0f);
                }
            }
        }
    }
}
