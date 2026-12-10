using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>The scripted scare beats along the route. See GDD D-046.</summary>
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
    /// Every beat here obeys the same rules (D-046): it is something the world could actually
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
        /// crawled under cracks, drops and spills the blockade's debris past your face. It
        /// lands as you clear the gap, where you are slow and committed and cannot turn around.
        ///
        /// Three layers on purpose — a crack you hear, debris you see fall through your
        /// eyeline, and the mass settling behind you. The sound alone was missable: the player
        /// is looking forward out of a crouch tunnel, so the scare has to enter the frame.
        /// </summary>
        private IEnumerator PlayCrouchGapSettle(RoadBackPlayerController player)
        {
            var audio = RoadBackAudio.Instance;
            var state = RoadBackState.Instance;
            Vector3 at = transform.position;

            // The crack and the mass together, both close and loud: one event, not two sounds.
            if (audio != null)
            {
                audio.PlayAtPoint(audio.BranchSnapClip, at + Vector3.up * 1.3f, 1f, 30f, 0.8f);
                audio.PlayAtPoint(audio.DoorThudClip, at, 1f, 30f, 0.62f);
            }
            if (state != null) state.AddCaption(caption, 3.4f);
            player.TriggerCameraShake(shakeDuration, shakeMagnitude);
            FlinchScreen(state);
            StartCoroutine(SpillDebris(at));

            // The grit coming down after the beam moves — the part that says it was real.
            yield return AmbientCueTrigger.WaitPausable(0.16f, null);
            if (audio != null)
            {
                audio.PlayAtPoint(audio.TinTagRattleClip, at + Vector3.up * 1.4f, 0.8f, 22f, 1.25f);
                audio.PlayAtPoint(audio.FootstepRockClip, at + Vector3.forward * 1.1f, 0.7f, 20f, 0.7f);
            }

            // A second, smaller settle a beat later: the blockade deciding whether it is done.
            yield return AmbientCueTrigger.WaitPausable(0.46f, null);
            player.TriggerCameraShake(shakeDuration * 0.5f, shakeMagnitude * 0.45f);
            if (audio != null)
            {
                audio.PlayAtPoint(audio.DoorThudClip, at + Vector3.right * 0.8f, 0.6f, 24f, 0.55f);
                audio.PlayAtPoint(audio.FootstepSoftClip, at + Vector3.forward * 1.2f, 0.45f, 14f, 0.85f);
            }
        }

        /// <summary>
        /// Debris that falls through the player's view and comes to rest on the ground, so the
        /// beat is something they saw and can still see, not only something they heard.
        ///
        /// Integrated by hand rather than given rigidbodies: no colliders means it can never
        /// shove or trap a crouched player, and no physics bodies means nothing to pay for on
        /// WebGL. It holds position while the game is paused, like every other beat here.
        /// </summary>
        private IEnumerator SpillDebris(Vector3 at)
        {
            float groundY = RoadBackJumpscares.SampleGround(at, 1.2f);
            Vector3 origin = new Vector3(at.x, groundY + 2.3f, at.z + 0.7f);

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            Material grit = null;
            if (shader != null)
            {
                grit = new Material(shader);
                grit.SetColor("_BaseColor", new Color(0.14f, 0.12f, 0.10f));
                grit.SetFloat("_Smoothness", 0.05f);
            }

            var root = new GameObject("CrouchGapDebris");
            root.transform.position = origin;

            const int count = 7;
            var chunks = new Transform[count];
            var velocities = new Vector3[count];
            var spins = new Vector3[count];
            var resting = new bool[count];

            for (int i = 0; i < count; i++)
            {
                var chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.name = "Chunk" + i;
                chunk.transform.SetParent(root.transform, false);
                chunk.transform.localPosition = new Vector3(
                    Random.Range(-1.3f, 1.3f), Random.Range(-0.3f, 0.5f), Random.Range(-0.4f, 0.4f));
                float s = Random.Range(0.07f, 0.19f);
                chunk.transform.localScale = new Vector3(s, s * Random.Range(0.5f, 1.1f), s);
                chunk.transform.localRotation = Random.rotation;
                if (grit != null) chunk.GetComponent<MeshRenderer>().sharedMaterial = grit;

                var col = chunk.GetComponent<Collider>();
                if (col != null) Destroy(col);

                chunks[i] = chunk.transform;
                velocities[i] = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.3f, 0.6f));
                spins[i] = Random.insideUnitSphere * 320f;
            }

            float lived = 0f;
            while (lived < 7f)
            {
                if (AmbientCueTrigger.IsGamePaused())
                {
                    yield return null;
                    continue;
                }

                float dt = Time.deltaTime;
                lived += dt;
                bool anyMoving = false;

                for (int i = 0; i < count; i++)
                {
                    if (resting[i] || chunks[i] == null) continue;
                    anyMoving = true;

                    velocities[i] += Physics.gravity * dt;
                    chunks[i].position += velocities[i] * dt;
                    chunks[i].Rotate(spins[i] * dt, Space.Self);

                    float rest = groundY + chunks[i].localScale.y * 0.5f;
                    if (chunks[i].position.y <= rest)
                    {
                        var p = chunks[i].position;
                        p.y = rest;
                        chunks[i].position = p;
                        resting[i] = true;
                    }
                }

                // Everything has landed: leave it lying there for the rest of the window.
                if (!anyMoving) break;
                yield return null;
            }

            // It stays in the world. The player can turn around and see what fell on them,
            // which is the whole reason this beat is allowed to frighten them (D-046).
        }

        /// <summary>
        /// The blink the player would make anyway. Gated here rather than downstream —
        /// TriggerBlinkOrWipe only resets the wipe timer and does not check the preference.
        /// </summary>
        private void FlinchScreen(RoadBackState state)
        {
            if (state != null && state.ReduceCameraMotion) return;

            var screenFx = FindAnyObjectByType<RoadBackScreenEffects>();
            var eyes = screenFx != null ? screenFx.Eyes : null;
            if (eyes != null) eyes.TriggerBlinkOrWipe();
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
