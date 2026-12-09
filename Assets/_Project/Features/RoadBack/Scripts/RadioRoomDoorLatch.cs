using UnityEngine;
using UnityEngine.AI;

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
        private float westTarget;
        private bool unbolted;
        private float eastOpenLerp;
        private float graceTimer;
        private NavMeshObstacle westNavObstacle;
        private NavMeshObstacle eastNavObstacle;

        public bool IsWestLatched => westLatched;
        public bool IsEastUnlocked => eastUnlocked;
        public bool IsInEntryGraceWindow => graceTimer > 0f;

        private void Start()
        {
            EnsureDoorNavObstacles();
            SyncDoorNavObstacles();
        }

        private void EnsureDoorNavObstacles()
        {
            westNavObstacle = EnsureCarvingObstacle(westDoorBlocker);
            eastNavObstacle = EnsureCarvingObstacle(eastDoorBlocker);
        }

        private void SyncDoorNavObstacles()
        {
            if (westNavObstacle != null) westNavObstacle.enabled = westLatched;
            if (eastNavObstacle != null) eastNavObstacle.enabled = !eastUnlocked;
        }

        private static NavMeshObstacle EnsureCarvingObstacle(Collider col)
        {
            if (col == null) return null;
            var obs = col.GetComponent<NavMeshObstacle>();
            if (obs == null) obs = col.gameObject.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            if (col is BoxCollider box)
            {
                obs.center = box.center;
                // Slightly pad thickness so NavMeshAgents cannot clip across the threshold
                obs.size = new Vector3(Mathf.Max(box.size.x, 0.7f), Mathf.Max(box.size.y, 2.4f), Mathf.Max(box.size.z, 1.8f));
            }
            obs.carving = true;
            obs.carveOnlyStationary = false;
            return obs;
        }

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
            EnsureDoorNavObstacles();
            SyncDoorNavObstacles();
            SetPrompt("Latch Radio Room Door");
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract || unbolted) return false;
                var state = RoadBackState.Instance;
                if (state == null) return false;
                // Latched: the same handle unbolts both doors from inside, so the room is never a trap.
                if (westLatched) return true;
                return state.GeneratorRunning;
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
            if (state == null) return;
            if (westLatched)
            {
                Unbolt(state);
                return;
            }
            // Prevent permanent outside-latch soft-lock: player must be inside the dispatch cabin (X >= 145.15).
            if (player != null && player.transform.position.x < 145.15f)
            {
                state.AddCaption("[Step inside the radio room before latching the door.]", 2.8f);
                return;
            }
            if (!state.LatchRadioRoom()) return;

            westLatched = true;
            westTarget = 1f;
            if (westDoorBlocker != null) westDoorBlocker.enabled = true;
            SetPrompt("Unbolt both doors");
            EnsureDoorNavObstacles();
            SyncDoorNavObstacles();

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

        /// <summary>
        /// From inside the latched room: slide the west door open again and draw the east bolt. The Butcher has
        /// already withdrawn (the story state stays latched), so this only gives the way out.
        /// </summary>
        private void Unbolt(RoadBackState state)
        {
            westLatched = false;
            unbolted = true;
            westTarget = 0f;
            if (westDoorBlocker != null) westDoorBlocker.enabled = false;
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.7f, 14f, 0.8f);
            }
            state.AddCaption("[Both doors unbolted. The way out is open.]", 3.2f);
            UnlockEastExitAndCheckpoint();
        }

        public void UnlockEastExitAndCheckpoint()
        {
            if (eastUnlocked) return;
            eastUnlocked = true;
            if (eastDoorBlocker != null) eastDoorBlocker.enabled = false;
            if (checkpointBarrierBlocker != null) checkpointBarrierBlocker.enabled = false;
            if (eastExitLamp != null) eastExitLamp.enabled = true;
            EnsureDoorNavObstacles();
            SyncDoorNavObstacles();

            if (RoadBackAudio.Instance != null)
            {
                Vector3 door = eastDoorLeaf != null ? eastDoorLeaf.position : transform.position;
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.MetalDoorClip, door, 0.68f, 20f);
            }
            RoadBackState.Instance?.AddCaption("[The east exit bolt snaps open and the Checkpoint 3 barrier lifts.]", 4.2f);
        }

        private void Update()
        {
            if (graceTimer > 0f) graceTimer -= Time.deltaTime;

            if (westDoorLeaf != null && !Mathf.Approximately(westCloseLerp, westTarget))
            {
                westCloseLerp = Mathf.MoveTowards(westCloseLerp, westTarget, Time.deltaTime * (westTarget > 0f ? 6.5f : 2.5f));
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
