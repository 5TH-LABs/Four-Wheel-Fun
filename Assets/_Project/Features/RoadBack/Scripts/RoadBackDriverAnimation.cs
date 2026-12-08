using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace FWF.RoadBack
{
    /// <summary>Drives the visible legs from the existing first-person motor.</summary>
    internal sealed class RoadBackDriverAnimation : MonoBehaviour
    {
        internal const string Resource = "RoadBack/PlayerAnimation/Driver";
        private enum Motion { Idle, Walk, Run, Left, Right, Hop, Fall, CrouchIdle, CrouchLeft, CrouchRight, Look }
        private static readonly Motion[] Motions = (Motion[])Enum.GetValues(typeof(Motion));
        private readonly AnimationClipPlayable[] tracks = new AnimationClipPlayable[Motions.Length];

        private RoadBackPlayerController player;
        private CharacterController motor;
        private RoadBackFieldKit kit;
        private GameObject body;
        private Material material;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private Motion current;
        private bool airborne;
        private Vector3 previousPosition;
        private Vector3 toolOffset;
        private float stridePhase;
        private float idleTime;

        internal void Configure(RoadBackPlayerController owner, CharacterController controller, RoadBackFieldKit fieldKit)
        {
            var prefab = Resources.Load<GameObject>(Resource);
            if (!prefab) return;
            var clips = Resources.LoadAll<AnimationClip>(Resource);
            player = owner;
            motor = controller;
            kit = fieldKit;
            body = Instantiate(prefab, owner.transform, false);
            body.name = "First-person driver legs";
            body.transform.localPosition = Vector3.back * 0.30f;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader)
            {
                material = new Material(shader);
                material.SetTexture("_BaseMap", Resources.Load<Texture2D>("RoadBack/PlayerAnimation/DriverClothing"));
                material.SetFloat("_Smoothness", 0.16f);
            }
            foreach (var renderer in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (material) renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.updateWhenOffscreen = true;
            }

            var animator = body.GetComponent<Animator>();
            if (!animator) animator = body.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Road Back driver");
            mixer = AnimationMixerPlayable.Create(graph, tracks.Length);
            AnimationPlayableOutput.Create(graph, "Driver", animator).SetSourcePlayable(mixer);
            foreach (var motion in Motions)
            {
                var clip = Array.Find(clips, c => c.name == motion.ToString() ||
                    c.name.EndsWith("|" + motion, StringComparison.Ordinal));
                if (!clip)
                {
                    body.SetActive(false);
                    graph.Destroy();
                    return;
                }
                var track = AnimationClipPlayable.Create(graph, clip);
                track.SetApplyFootIK(false);
                tracks[(int)motion] = track;
                graph.Connect(track, 0, mixer, (int)motion);
            }
            mixer.SetInputWeight((int)Motion.Idle, 1f);
            previousPosition = owner.transform.position;
            graph.Play();
        }

        private void LateUpdate()
        {
            if (!graph.IsValid()) return;
            Vector3 position = player.transform.position;
            Vector3 movement = player.transform.InverseTransformDirection(position - previousPosition);
            previousPosition = position;

            var state = RoadBackState.Instance;
            bool show = !player.IsOnWreckBonnet && !player.IsInTube && (!kit || !kit.Climbing) &&
                (!state || (!state.IsInStartFlow && !state.IsTransitioning && !state.EndingPlayed));
            if (body.activeSelf != show) body.SetActive(show);
            if (!show || Time.deltaTime <= 0f)
            {
                if (kit) kit.OffsetHeldTools(Vector3.zero);
                return;
            }

            Vector2 planar = new Vector2(movement.x, movement.z);
            float speed = planar.magnitude / Time.deltaTime;
            bool moving = speed > 0.12f && movement.sqrMagnitude < 1f;
            idleTime = moving || !motor.isGrounded || player.IsCrouched ? 0f : idleTime + Time.deltaTime;
            Motion next = SelectMotion(planar, moving, movement.y);
            if (kit)
            {
                stridePhase += planar.magnitude * 6f;
                Vector3 target = moving && state && !state.ReduceCameraMotion && motor.isGrounded
                    ? new Vector3(Mathf.Sin(stridePhase) * 0.009f, Mathf.Cos(stridePhase * 2f) * 0.005f, 0f)
                    : Vector3.zero;
                toolOffset = Vector3.Lerp(toolOffset, target, 1f - Mathf.Exp(-15f * Time.deltaTime));
                kit.OffsetHeldTools(toolOffset);
            }
            float turn = 0f;
            if (next == Motion.CrouchLeft || next == Motion.CrouchRight)
            {
                float authoredDirection = next == Motion.CrouchLeft ? 90f : -90f;
                turn = Mathf.DeltaAngle(authoredDirection, Mathf.Atan2(planar.x, planar.y) * Mathf.Rad2Deg);
            }
            body.transform.localRotation = Quaternion.Slerp(body.transform.localRotation,
                Quaternion.Euler(0f, turn, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            var track = tracks[(int)next];
            if (next != current)
            {
                track.SetTime(0);
                current = next;
            }
            float clipLength = track.GetAnimationClip().length;
            if (next == Motion.Hop) track.SetSpeed(clipLength / 0.41f);
            else if (next == Motion.CrouchIdle) track.SetSpeed(0);
            else if (moving && next != Motion.Fall)
            {
                float pace = next == Motion.Run ? 4.2f :
                    next == Motion.CrouchLeft || next == Motion.CrouchRight ? 0.95f : 1.63f;
                bool backward = next == Motion.Walk && planar.y < 0f;
                if (backward && track.GetTime() <= 0) track.SetTime(clipLength);
                track.SetSpeed(Mathf.Clamp(speed / pace, 0.5f, 2.7f) * (backward ? -1 : 1));
            }
            else track.SetSpeed(1);
            if (next != Motion.Hop && track.GetTime() >= clipLength && clipLength > 0f)
                track.SetTime(track.GetTime() % clipLength);
            for (int i = 0; i < tracks.Length; i++)
            {
                float target = i == (int)next ? 1f : 0f;
                mixer.SetInputWeight(i, Mathf.Lerp(mixer.GetInputWeight(i), target, 1f - Mathf.Exp(-18f * Time.deltaTime)));
            }
        }

        private Motion SelectMotion(Vector2 planar, bool moving, float vertical)
        {
            if (motor.enabled && !motor.isGrounded)
            {
                if (!airborne) current = vertical > 0.002f ? Motion.Hop : Motion.Fall;
                if (!airborne && current == Motion.Hop) tracks[(int)Motion.Hop].SetTime(0);
                airborne = true;
                return current;
            }
            airborne = false;
            if (player.IsCrouched)
            {
                if (!moving) return Motion.CrouchIdle;
                return planar.x < 0 ? Motion.CrouchRight : Motion.CrouchLeft;
            }
            if (!moving) return idleTime % 30f >= 20f ? Motion.Look : Motion.Idle;
            if (Mathf.Abs(planar.x) > Mathf.Abs(planar.y)) return planar.x < 0 ? Motion.Left : Motion.Right;
            return player.IsSprinting && planar.y > 0f ? Motion.Run : Motion.Walk;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (material) Destroy(material);
        }
    }
}
