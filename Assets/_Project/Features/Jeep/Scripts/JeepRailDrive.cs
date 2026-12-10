using System.Collections;
using FWF.RoadBack;
using UnityEngine;

namespace FWF.Jeep
{
    /// <summary>
    /// The one Jeep, on rails: up the forest track to the station (parks), and in loop one back down into the crash.
    /// No physics. Both legs follow the same waypoints, the way down in reverse.
    /// </summary>
    [RequireComponent(typeof(JeepChaseCamera), typeof(JeepCrashFx))]
    public class JeepRailDrive : MonoBehaviour
    {
        [Header("Assign in the scene")]
        [SerializeField] private Transform vehicle;
        [Tooltip("Optional: a marker on the front of the vehicle (e.g. its Hood). Otherwise the vehicle's own forward.")]
        [SerializeField] private Transform noseMarker;
        [Tooltip("From the wreck up to the parking spot, at the height of the vehicle's own pivot.")]
        [SerializeField] private Transform[] waypoints;
        [Tooltip("Counted from the start of the way DOWN. From here on the brakes are gone.")]
        [SerializeField] private int brakeFailWaypoint = 3;
        [Tooltip("Where the player stands when the Jeep parks, and which way they face.")]
        [SerializeField] private Transform playerExit;
        [Tooltip("Switched on when the Jeep parks, so the player cannot walk through it.")]
        [SerializeField] private GameObject parkedBody;

        [Tooltip("Hidden the first time the Jeep drives and kept hidden: barriers and cones on the way.")]
        [SerializeField] private GameObject[] hideDuringDrive;
        [Tooltip("Hidden when the Jeep leaves the wreck's spot: the wreck's own hull, parts and hazard light.")]
        [SerializeField] private GameObject[] hideWhileAway;

        [Header("Tuning")]
        [Tooltip("Seconds for the way up. It eases in and out and stops.")]
        [SerializeField] private float upSeconds = 16f;
        [Tooltip("Seconds for the way down. It speeds up all the way to the crash.")]
        [SerializeField] private float downSeconds = 10f;
        [SerializeField] private float startFadeSeconds = 0.6f;
        [Tooltip("Speedometer reading (km/h) over the fraction of the way up.")]
        [SerializeField] private AnimationCurve upSpeedKmh = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, 32f), new Keyframe(0.7f, 38f), new Keyframe(1f, 0f));
        [Tooltip("Speedometer reading (km/h) over the fraction of the way down.")]
        [SerializeField] private AnimationCurve downSpeedKmh = new AnimationCurve(
            new Keyframe(0f, 18f), new Keyframe(0.3f, 62f), new Keyframe(0.6f, 96f), new Keyframe(1f, 134f));
        [SerializeField] private float swayDegrees = 2.5f;
        [SerializeField] private float turnSharpness = 8f;

        private RoadBackState state;
        private JeepChaseCamera chase;
        private JeepCrashFx fx;
        private Transform pivot;
        private Vector3 homePivotPosition;
        private Quaternion homePivotRotation;
        private Vector3[] points;
        private float[] distances; // metres from the start to each point
        private Quaternion heading;
        private JeepLeg leg;
        private float elapsed;
        private int segment;
        private bool hidden;
        private bool parking;

        public bool IsDriving { get; private set; }

        public void Configure(Transform car, Transform[] route, int brakeWaypoint, float downDuration = 10f,
            float startFade = 0.6f, GameObject[] hide = null, float upDuration = 16f)
        {
            upSeconds = upDuration;
            downSeconds = downDuration;
            startFadeSeconds = startFade;
            hideDuringDrive = hide;
            vehicle = car;
            waypoints = route;
            brakeFailWaypoint = brakeWaypoint;
        }

        public void ConfigureStops(Transform exit, GameObject body, GameObject[] awayHide)
        {
            playerExit = exit;
            parkedBody = body;
            hideWhileAway = awayHide;
        }

        private void Awake()
        {
            chase = GetComponent<JeepChaseCamera>();
            fx = GetComponent<JeepCrashFx>();
        }

        private void Start()
        {
            state = RoadBackState.Instance;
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

        private void Begin(JeepLeg requested)
        {
            // Set at once, so nothing can ask twice while the screen fades.
            state.SetJeepDriving(true);
            leg = requested;
            StartCoroutine(StartRoutine());
        }

        private IEnumerator StartRoutine()
        {
            while (parking) yield return null; // the fade of the last stop must finish first
            yield return fx.Fade(0f, 1f, startFadeSeconds);
            SetUpDrive();
            yield return fx.Fade(1f, 0f, startFadeSeconds);
            IsDriving = true;
        }

        private void SetUpDrive()
        {
            if (!hidden)
            {
                hidden = true;
                SetActive(hideDuringDrive, false);
                CreatePivot();
            }
            if (leg == JeepLeg.Up) SetActive(hideWhileAway, false);
            if (parkedBody != null) parkedBody.SetActive(false);

            int count = waypoints.Length;
            points = new Vector3[count];
            distances = new float[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = waypoints[leg == JeepLeg.Up ? i : count - 1 - i].position;
                if (i > 0) distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            }

            heading = Quaternion.LookRotation(points[1] - points[0]);
            pivot.SetPositionAndRotation(points[0], heading);
            elapsed = 0f;
            segment = 0;
            chase.Begin(pivot);
            fx.BeginDrive(pivot);
            state.SetJeepSpeed(0f);
        }

        // A pivot facing along +Z lets the model keep whatever import rotation it has.
        private void CreatePivot()
        {
            Vector3 nose = noseMarker != null ? noseMarker.position - vehicle.position : vehicle.forward;
            nose = Vector3.ProjectOnPlane(nose, Vector3.up);
            pivot = new GameObject("JeepPivot").transform;
            pivot.SetPositionAndRotation(vehicle.position, Quaternion.LookRotation(nose));
            homePivotPosition = pivot.position;
            homePivotRotation = pivot.rotation;
            vehicle.SetParent(pivot, true);
            foreach (var c in vehicle.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        private static void SetActive(GameObject[] objects, bool active)
        {
            if (objects == null) return;
            foreach (var each in objects)
                if (each != null) each.SetActive(active);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!IsDriving || dt <= 0f) return;
            elapsed += dt;

            bool up = leg == JeepLeg.Up;
            float length = distances[distances.Length - 1];
            float u = Mathf.Clamp01(elapsed / (up ? upSeconds : downSeconds));
            float rawKmh = (up ? upSpeedKmh : downSpeedKmh).Evaluate(u);
            // Boost serialized scene downhill curve once descending / after brake failure so needle slams dramatically into redline (M-7)
            float kmh = up
                ? rawKmh
                : (state.JeepBrakesFailed
                    ? Mathf.Min(136f, Mathf.Max(rawKmh, rawKmh * 1.45f + 16f))
                    : Mathf.Min(92f, Mathf.Max(rawKmh, rawKmh * 1.25f + 8f)));
            // Up: eases in and out and stops. Down: starts gently and ends at 1.6x the average speed.
            float travelled = length * (up ? u * u * (3f - 2f * u) : u * (0.4f + 0.6f * u));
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
            if (!up && travelled >= distances[Mathf.Clamp(brakeFailWaypoint, 0, distances.Length - 1)]) state.MarkBrakesFailed();

            if (u < 1f) return;
            IsDriving = false;
            state.SetJeepSpeed(0f);
            if (up) StartCoroutine(ParkRoutine());
            else
            {
                // The way down ends exactly where the wreck was found.
                fx.Crash(chase, state, homePivotPosition, homePivotRotation);
            }
        }

        private IEnumerator ParkRoutine()
        {
            parking = true;
            fx.StopEngine();
            yield return new WaitForSeconds(0.4f);
            yield return fx.Fade(0f, 1f, startFadeSeconds);
            chase.End();
            if (parkedBody != null) parkedBody.SetActive(true);
            var player = FindAnyObjectByType<RoadBackPlayerController>();
            if (player != null && playerExit != null) player.TeleportTo(playerExit.position, playerExit.eulerAngles.y, true);
            state.NotifyJeepParked();
            // The Jeep stops at the foot of the switchback, so the station's east side has to be open.
            var latch = FindAnyObjectByType<RadioRoomDoorLatch>();
            if (latch != null) latch.UnlockEastExitAndCheckpoint();
            yield return fx.Fade(1f, 0f, startFadeSeconds);
            parking = false;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
                           + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}
