using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    /// <summary>
    /// The mesh gate at the foot of the tower stairs. It is on the station circuit, so it swings open
    /// once the dispatch radio has been answered.
    /// </summary>
    public sealed class TowerAccessGate : RoadBackInteractable
    {
        const float OpenAngle = -100f;
        const float SwingDegreesPerSecond = 120f;

        [SerializeField] private Transform hinge;
        [SerializeField] private Collider barrier;

        private float angle;
        private NavMeshObstacle navObstacle;
        private bool openSoundPlayed;

        public bool IsOpen => barrier != null && !barrier.enabled;

        private void Start()
        {
            if (barrier != null)
            {
                navObstacle = barrier.GetComponent<NavMeshObstacle>();
                if (navObstacle == null) navObstacle = barrier.gameObject.AddComponent<NavMeshObstacle>();
                navObstacle.shape = NavMeshObstacleShape.Box;
                if (barrier is BoxCollider box)
                {
                    navObstacle.center = box.center;
                    navObstacle.size = new Vector3(Mathf.Max(box.size.x, 0.7f), Mathf.Max(box.size.y, 2.4f), Mathf.Max(box.size.z, 0.7f));
                }
                navObstacle.carving = true;
                navObstacle.carveOnlyStationary = false;
            }
        }
        public override string Prompt => "Tower gate (no power: reach rescue from the radio desk)";
        public override bool CanInteract => base.CanInteract && !IsOpen;

        public void Configure(Transform leafHinge, Collider block)
        {
            hinge = leafHinge;
            barrier = block;
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("The gate lock has no power. Reach rescue from the radio desk first.");
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            bool open = state != null && state.TowerOpen;
            if (open && !openSoundPlayed)
            {
                openSoundPlayed = true;
                if (RoadBackAudio.Instance != null)
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.MetalDoorClip, transform.position, 0.68f, 24f);
            }
            if (barrier != null) barrier.enabled = !open;
            if (navObstacle != null) navObstacle.enabled = !open;

            float target = open ? OpenAngle : 0f;
            if (hinge == null || Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, SwingDegreesPerSecond * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
