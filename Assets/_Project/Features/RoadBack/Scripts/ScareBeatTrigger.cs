using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>The scripted scare beats along the route. See GDD D-042.</summary>
    public enum ScareBeat
    {
        /// <summary>The blockade settles as you clear the crouch gap. Nothing is there.</summary>
        CrouchGapSettle,

        /// <summary>A scripted strike lights a shape inside the compound fog. Also nothing.</summary>
        GateFlashSilhouette
    }

    /// <summary>
    /// One scripted scare beat, fired once when the player walks into its box.
    ///
    /// Every beat here obeys the same rules (D-042): it is something the world could actually
    /// have done, it never costs health, it captions itself, it holds while the game is paused,
    /// and it does nothing a player who asked for reduced motion would not want. Only the
    /// station door slam is the Butcher — these two are the world, so they can fire anywhere
    /// on the road without implying he is in two places at once.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ScareBeatTrigger : MonoBehaviour
    {
        [SerializeField] private ScareBeat beat;
        [SerializeField] private string caption = "";
        [SerializeField] private float shakeDuration = 0.3f;
        [SerializeField] private float shakeMagnitude = 0.1f;
        [SerializeField] private GameObject silhouette;

        // Set the moment the beat starts, never cleared. A checkpoint retry teleports the player
        // rather than reloading the scene, so this is all it takes to never scare twice.
        private bool fired;

        /// <summary>Which beat this box runs.</summary>
        public ScareBeat Beat => beat;

        /// <summary>True once it has gone off. It never re-arms.</summary>
        public bool HasFired => fired;

        /// <summary>The shape the gate beat lights, if this is that beat.</summary>
        public GameObject Silhouette => silhouette;

        /// <summary>The line this beat captions itself with.</summary>
        public string Caption => caption;

        public void Configure(ScareBeat kind, string captionLine, float shakeSeconds,
                              float shakeSize, GameObject shape = null)
        {
            beat = kind;
            caption = captionLine;
            shakeDuration = shakeSeconds;
            shakeMagnitude = shakeSize;
            silhouette = shape;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (fired) return;
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;

            // Never land a scare on top of something that needs concentration, or on top of a
            // sequence that is already doing the frightening (the brakes-fail drive).
            var state = RoadBackState.Instance;
            if (state == null || state.IsPaused || state.IsInModalPanel || state.IsInStartFlow) return;

            fired = true;
            StartCoroutine(beat == ScareBeat.GateFlashSilhouette
                ? PlayGateFlash(player)
                : PlayCrouchGapSettle(player));
        }

        /// <summary>
        /// The first scare of the run, and deliberately not a creature: the beam you just
        /// crawled under shifts and drops its dust. It lands as you clear the gap, where you
        /// are slow and committed and cannot turn around.
        /// </summary>
        private IEnumerator PlayCrouchGapSettle(RoadBackPlayerController player)
        {
            var audio = RoadBackAudio.Instance;
            var state = RoadBackState.Instance;
            Vector3 at = transform.position;

            if (audio != null) audio.PlayAtPoint(audio.DoorThudClip, at, 0.95f, 24f, 0.72f);
            if (state != null) state.AddCaption(caption, 3.2f);
            player.TriggerCameraShake(shakeDuration, shakeMagnitude);

            // The grit coming down after the beam moves — the part that says it was real.
            yield return AmbientCueTrigger.WaitPausable(0.18f, null);
            if (audio != null) audio.PlayAtPoint(audio.TinTagRattleClip, at + Vector3.up * 1.4f, 0.5f, 18f, 1.25f);

            yield return AmbientCueTrigger.WaitPausable(0.35f, null);
            if (audio != null) audio.PlayAtPoint(audio.FootstepSoftClip, at + Vector3.forward * 1.2f, 0.4f, 14f, 0.85f);
        }

        /// <summary>
        /// The false alarm. A strike fires on cue and prints a shape on the fog. The shape is a
        /// real post and tarp that stays in the world, so a player who walks over to check finds
        /// it — the game gets to frighten them without ever having lied.
        /// </summary>
        private IEnumerator PlayGateFlash(RoadBackPlayerController player)
        {
            var audio = RoadBackAudio.Instance;
            var state = RoadBackState.Instance;

            // Hold until they are actually facing the fog, or the flash is wasted on their back.
            if (silhouette != null)
            {
                float waited = 0f;
                while (waited < 3f &&
                       !AmbientCueTrigger.IsCameraLookingAt(silhouette.transform.position + Vector3.up * 1.2f, 0.5f))
                {
                    if (!AmbientCueTrigger.IsGamePaused()) waited += Time.deltaTime;
                    yield return null;
                }
            }

            var storm = RoadBackStorm.Instance;
            if (storm != null) yield return storm.StrikeNow();

            if (state != null) state.AddCaption(caption, 3.6f);
            if (audio != null)
                audio.PlayAtPoint(audio.GateRattleClip, transform.position, 0.55f, 26f, 0.9f);

            // No second flash and no shake here: the strike is the whole event, and D-015 means
            // the sky is the one thing allowed to brighten.
            yield return null;
        }
    }
}
