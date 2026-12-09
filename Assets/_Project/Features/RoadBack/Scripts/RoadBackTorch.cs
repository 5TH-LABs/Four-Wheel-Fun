using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Makes the inspection torch behave like something held in a hand rather than a lamp
    /// bolted to the eye.
    ///
    /// The light already casts soft shadows, but you could never see them. It sat 14 cm from
    /// the camera and aimed exactly where the camera aimed, and a light co-located with the
    /// viewer throws every shadow directly behind the thing casting it — hidden, by definition.
    /// The beam lit the world perfectly well; none of the evidence of it reached the player, so
    /// it read as a screen effect.
    ///
    /// Two changes fix that. The beam is pitched down and canted out, so it strikes the ground
    /// ahead at an angle: a cone meeting a plane obliquely is an ellipse, which is the long oval
    /// pool a real torch throws, and the offset between eye and beam means shadows now fall
    /// across your view instead of hiding behind their casters. Then the aim lags the camera and
    /// drifts slightly as you walk, so the pool slides when you turn rather than being welded to
    /// the middle of the screen.
    ///
    /// Angles are driven in <see cref="LateUpdate"/>, after the camera has finished moving, and
    /// are live-tunable from the calibrator (F9).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackTorch : MonoBehaviour
    {
        /// <summary>The scene this belongs to.</summary>
        public const string SceneName = RoadBackStartFog.SceneName;

        /// <summary>The light built by the graybox pass.</summary>
        public const string TorchName = "PlayerFlashlight";

        [Header("Beam aim, relative to where the camera looks")]
        // Down. This is what turns the pool from a circle in the middle of the screen into a
        // long oval on the ground ahead, and it is the single most important value here.
        [SerializeField, Range(0f, 35f)] private float beamPitch = 11f;
        // Out to the side the torch is held. Small: enough to break the symmetry.
        [SerializeField, Range(-20f, 20f)] private float beamYaw = 4f;

        [Header("Handheld feel")]
        // How fast the beam catches up with the camera. Lower lags more.
        [SerializeField, Range(1f, 30f)] private float followSpeed = 9f;
        // Degrees of idle drift, so the pool is never perfectly still.
        [SerializeField, Range(0f, 4f)] private float swayAmount = 0.9f;
        [SerializeField, Range(0.1f, 3f)] private float swaySpeed = 0.7f;

        private Light torch;
        private Transform view;
        private Quaternion aim;
        private bool aimReady;

        /// <summary>The light being driven, once found.</summary>
        public Light Torch => torch;

        /// <summary>Downward pitch of the beam below the camera's forward, in degrees.</summary>
        public float BeamPitch => beamPitch;

        /// <summary>Sideways cant of the beam, in degrees.</summary>
        public float BeamYaw => beamYaw;

        /// <summary>
        /// Creates the driver on load, so no scene edit (and no 34 MB scene diff) is needed.
        /// </summary>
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
            if (FindAnyObjectByType<RoadBackTorch>() != null) return;
            new GameObject(nameof(RoadBackTorch)).AddComponent<RoadBackTorch>();
        }

        private void Start() => Rebind();

        /// <summary>Finds the torch and the camera it hangs off.</summary>
        public void Rebind()
        {
            var go = GameObject.Find(TorchName);
            torch = go != null ? go.GetComponent<Light>() : null;

            // The torch is parented to the camera, which is the aim we follow. Camera.main is
            // the fallback so a test rig without that hierarchy still drives something sane.
            view = torch != null && torch.transform.parent != null
                ? torch.transform.parent
                : (Camera.main != null ? Camera.main.transform : null);

            aimReady = false;
        }

        /// <summary>Sets the beam angles and applies them on the spot. For the calibrator and tests.</summary>
        public void SetAim(float pitch, float yaw)
        {
            beamPitch = Mathf.Clamp(pitch, 0f, 35f);
            beamYaw = Mathf.Clamp(yaw, -20f, 20f);
            Aim(snap: true);
        }

        private void LateUpdate()
        {
            if (torch == null || view == null)
            {
                Rebind();
                if (torch == null || view == null) return;
            }

            // Nothing to drive while the torch is stowed or switched off.
            if (!torch.enabled || !torch.gameObject.activeInHierarchy) return;

            Aim(snap: false);
        }

        /// <summary>
        /// Points the beam. The aim chases the camera rather than matching it, which is what
        /// makes the pool swing wide when you turn quickly and settle afterwards.
        /// </summary>
        private void Aim(bool snap)
        {
            if (torch == null || view == null) return;

            if (snap || !aimReady)
            {
                aim = view.rotation;
                aimReady = true;
            }
            else
            {
                // Exponential catch-up, so the lag is the same at any frame rate.
                float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
                aim = Quaternion.Slerp(aim, view.rotation, t);
            }

            float drift = snap ? 0f : swayAmount;
            float bobPitch = Mathf.Sin(Time.time * swaySpeed * Mathf.PI * 2f) * drift;
            float bobYaw = Mathf.Sin(Time.time * swaySpeed * Mathf.PI * 2f * 0.63f) * drift;

            torch.transform.rotation = aim * Quaternion.Euler(beamPitch + bobPitch, beamYaw + bobYaw, 0f);
        }
    }
}
