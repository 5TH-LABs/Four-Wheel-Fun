using System.Collections;
using FWF.RoadBack;
using UnityEngine;

namespace FWF.Jeep
{
    /// <summary>
    /// The scripted loop-1 drive: when the truck asks for it, moves the Jeep along the waypoints, fails the brakes,
    /// crashes at the last waypoint and ends the loop. No physics. Runs on scaled time, so pause stops it.
    /// </summary>
    [RequireComponent(typeof(JeepChaseCamera), typeof(JeepCrashFx))]
    public class JeepRailDrive : MonoBehaviour
    {
        [Header("Assign in the scene")]
        [SerializeField] private Transform vehicle;
        [Tooltip("In driving order, at the height of the vehicle's own pivot. The last one is the crash point.")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private int brakeFailWaypoint = 2;

        [Tooltip("Optional: objects hidden while the drive plays and after it, e.g. the wreck already at the end.")]
        [SerializeField] private GameObject[] hideDuringDrive;

        [Header("Tuning")]
        [Tooltip("Facing direction d needs LookRotation(d) * Euler(0, this, 0). RescueTruck's nose is -X: 90.")]
        [SerializeField] private float noseYawOffset = 90f;
        [Tooltip("How long the route takes, whatever its length. The Jeep speeds up as it goes.")]
        [SerializeField] private float driveSeconds = 10f;
        [SerializeField] private float startFadeSeconds = 0.6f;
        [Tooltip("Speedometer reading (km/h) over the fraction of the drive. Display and engine pitch only.")]
        [SerializeField] private AnimationCurve speedKmh = new AnimationCurve(
            new Keyframe(0f, 14f), new Keyframe(0.3f, 40f), new Keyframe(0.6f, 68f), new Keyframe(1f, 118f));
        [SerializeField] private float swayDegrees = 2.5f;
        [SerializeField] private float turnSharpness = 8f;

        private RoadBackState state;
        private JeepChaseCamera chase;
        private JeepCrashFx fx;
        private Transform pivot;
        private Vector3[] points;
        private float[] distances; // metres from the start to each waypoint
        private Quaternion heading;
        private float travelled;
        private float elapsed;
        private int segment;

        public bool IsDriving { get; private set; }

        public void Configure(Transform car, Transform[] route, int brakeWaypoint, float seconds = 10f,
            float startFade = 0.6f, GameObject[] hide = null)
        {
            driveSeconds = seconds;
            startFadeSeconds = startFade;
            hideDuringDrive = hide;
            vehicle = car;
            waypoints = route;
            brakeFailWaypoint = brakeWaypoint;
        }

        private void Awake()
        {
            chase = GetComponent<JeepChaseCamera>();
            fx = GetComponent<JeepCrashFx>();
        }

        private void Start()
        {
            state = RoadBackState.Instance;
            // Without a route we stay unsubscribed, so the truck keeps its old press-E ending.
            if (state == null || vehicle == null || waypoints == null || waypoints.Length < 2)
            {
                Debug.LogWarning("[Jeep] Needs a RoadBackState, a vehicle and at least two waypoints.", this);
                return;
            }
            state.JeepDriveRequested += Begin;
        }

        private void OnDestroy()
        {
            if (state != null) state.JeepDriveRequested -= Begin;
        }

        private void Begin()
        {
            // Set at once, so the truck cannot ask twice while the screen fades.
            state.SetJeepDriving(true);
            StartCoroutine(StartRoutine());
        }

        private IEnumerator StartRoutine()
        {
            yield return fx.Fade(0f, 1f, startFadeSeconds);
            SetUpDrive();
            yield return fx.Fade(1f, 0f, startFadeSeconds);
            IsDriving = true;
        }

        private void SetUpDrive()
        {
            if (hideDuringDrive != null)
                foreach (var hidden in hideDuringDrive)
                    if (hidden != null) hidden.SetActive(false);

            points = new Vector3[waypoints.Length];
            distances = new float[waypoints.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = waypoints[i].position;
                if (i > 0) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            }

            // A pivot that faces along +Z lets the model keep whatever import rotation it has.
            Vector3 nose = vehicle.rotation * Quaternion.Euler(0f, -noseYawOffset, 0f) * Vector3.forward;
            nose = Vector3.ProjectOnPlane(nose, Vector3.up);
            pivot = new GameObject("JeepPivot").transform;
            pivot.SetPositionAndRotation(vehicle.position, Quaternion.LookRotation(nose));
            vehicle.SetParent(pivot, true);
            foreach (var c in vehicle.GetComponentsInChildren<Collider>()) c.enabled = false;

            heading = Quaternion.LookRotation(points[1] - points[0]);
            pivot.SetPositionAndRotation(points[0], heading);
            travelled = elapsed = 0f;
            segment = 0;
            chase.Begin(pivot);
            fx.BeginDrive(pivot);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!IsDriving || dt <= 0f) return;
            elapsed += dt;

            float length = distances[distances.Length - 1];
            float u = Mathf.Clamp01(elapsed / driveSeconds);
            float kmh = speedKmh.Evaluate(u);
            travelled = length * u * (0.4f + 0.6f * u); // starts gently, ends at 1.6x the average speed
            while (segment < points.Length - 2 && travelled >= distances[segment + 1]) segment++;

            float t = Mathf.InverseLerp(distances[segment], distances[segment + 1], travelled);
            Vector3 p0 = points[Mathf.Max(segment - 1, 0)], p1 = points[segment];
            Vector3 p2 = points[segment + 1], p3 = points[Mathf.Min(segment + 2, points.Length - 1)];
            Vector3 position = CatmullRom(p0, p1, p2, p3, t);
            Vector3 ahead = CatmullRom(p0, p1, p2, p3, t + 0.05f) - position;
            if (ahead.sqrMagnitude > 0.0001f)
                heading = Quaternion.Slerp(heading, Quaternion.LookRotation(ahead), 1f - Mathf.Exp(-turnSharpness * dt));

            float sway = state.ReduceCameraMotion ? 0f : swayDegrees * Mathf.Clamp01(kmh / 100f);
            pivot.SetPositionAndRotation(position, heading * Quaternion.Euler(
                Mathf.Sin(elapsed * 17f) * sway * 0.3f, 0f, Mathf.Sin(elapsed * 5.3f) * sway));

            state.SetJeepSpeed(kmh);
            fx.SetEngine(kmh);
            if (travelled >= distances[Mathf.Clamp(brakeFailWaypoint, 0, distances.Length - 1)]) state.MarkBrakesFailed();

            if (u < 1f) return;
            IsDriving = false;
            state.SetJeepSpeed(0f);
            fx.Crash(chase, state);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                           + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
