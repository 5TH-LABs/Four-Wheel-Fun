using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    public enum YardAction { Ignition, Gate, Ladder, Handset, Exit }
    public sealed class RoadBackYardInteraction : RoadBackInteractable
    {
        [SerializeField] YardAction action;
        [SerializeField] Vector3 mount, crest, landing;
        [SerializeField] Transform hardware;
        RoadBackFieldKit kit;
        Coroutine rattle;
        bool exitOpened;
        Renderer shelfLed;
        Light shelfLedGlow;

        public YardAction Action => action;
        public bool IsExitOpened => exitOpened;

        public void Configure(YardAction type, Transform part = null, Vector3 bottom = default, Vector3 upper = default, Vector3 top = default)
        {
            action = type;
            hardware = part;
            mount = bottom;
            crest = upper;
            landing = top;
        }

        void Start()
        {
            kit = FindAnyObjectByType<RoadBackFieldKit>();
            if (action == YardAction.Handset)
            {
                foreach (var face in GetComponentsInChildren<Renderer>(true))
                    if (face.name == "Walkie_Receive_LED") shelfLed = face;
                shelfLedGlow = GetComponentInChildren<Light>(true);
            }
        }

        void Update()
        {
            var state = RoadBackState.Instance;
            if ((shelfLed || shelfLedGlow) && state)
            {
                bool on = state.ReduceCameraMotion || Mathf.Repeat(Time.time, 1.5f) < 0.65f;
                if (shelfLed) shelfLed.enabled = on;
                if (shelfLedGlow) shelfLedGlow.enabled = on;
            }
        }

        public override bool CanInteract
        {
            get
            {
                var state = RoadBackState.Instance;
                if (!base.CanInteract || !kit || !state) return false;
                return action switch
                {
                    YardAction.Gate => !kit.Entered,
                    YardAction.Ladder => !RoadBackState.IsLastSignalLoop && kit.GateChecked && !kit.Entered && !kit.Climbing && !kit.AwaitingDescent,
                    YardAction.Handset => kit.Entered && !kit.HasHandset && !RoadBackState.IsLastSignalLoop,
                    YardAction.Exit => !exitOpened && kit.Entered,
                    _ => true
                };
            }
        }

        public override string Prompt => action switch
        {
            YardAction.Ignition => RoadBackState.Instance != null && RoadBackState.Instance.CanDriveJeep(JeepLeg.Up) ? "Drive up to the station" : "Try the starter",
            YardAction.Gate => "Check the forestry gate",
            YardAction.Ladder => "Climb ladder",
            YardAction.Handset => "Take the flashing handset",
            YardAction.Exit => (RoadBackState.Instance && RoadBackState.Instance.FuseCollected && kit && kit.HasHandset)
                ? "Lift the service latch"
                : "Inspect the service door",
            _ => "Inspect"
        };

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            var state = RoadBackState.Instance;
            if (!state) return;

            switch (action)
            {
                case YardAction.Ignition:
                    if (RoadBackAudio.Instance)
                        RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.HazardClickClip, transform.position, 0.65f, 8f, 0.55f);
                    if (state.CanDriveJeep(JeepLeg.Up) && state.RequestJeepDrive()) break;
                    state.AddCaption("[A weak starter click. The engine stays silent. Dead battery.]");
                    if (!state.RoadReturned && !state.WashoutReached && state.JeepParts == JeepPartsStage.NoBattery)
                        state.SetObjective("Find a starter battery. Follow the road to the forestry yard.");
                    break;

                case YardAction.Gate:
                    if (RoadBackAudio.Instance)
                        RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.4f, 10f, 0.7f);
                    if (hardware && rattle == null) rattle = StartCoroutine(Rattle());
                    if (RoadBackState.IsLastSignalLoop)
                    {
                        RoadBackVoicePlayer.Instance?.EnqueueDialogue("vo_l2_gate_skip", "YOU",
                            "No reason to go back into the camp. Grab the spare battery under the tarp by the wreck.",
                            DialogueAudioTone.PlayerThought, cooldownSeconds: 8f);
                    }
                    else if (!state.RoadReturned)
                    {
                        state.AddCaption("[Chained shut. Check the road past the wreck first.]");
                    }
                    else
                    {
                        kit.InspectGate();
                    }
                    break;

                case YardAction.Ladder:
                    kit.StartClimb(mount, crest, landing);
                    break;

                case YardAction.Handset:
                    if (kit.TakeHandset()) gameObject.SetActive(false);
                    break;

                case YardAction.Exit:
                    if (!kit.HasHandset)
                    {
                        if (RoadBackAudio.Instance)
                            RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.35f, 8f, 0.8f);
                        state.AddCaption("[Check the flashing handset on the maintenance bench before heading out.]");
                        return;
                    }
                    if (!state.FuseCollected)
                    {
                        if (RoadBackAudio.Instance)
                            RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.35f, 8f, 0.8f);
                        state.AddCaption("[Don't leave empty-handed. Recover the station fuse from the camp crates first.]");
                        return;
                    }
                    OpenServiceExit(state);
                    break;
            }
        }

        void OpenServiceExit(RoadBackState state)
        {
            exitOpened = true;
            if (RoadBackAudio.Instance)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.MetalDoorClip, transform.position, 0.72f, 22f);
            }
            state.AddCaption("[The heavy metal service gate screeches open toward the runoff.]", 4.2f);
            var col = GetComponent<Collider>();
            if (col) col.enabled = false;
            var nav = GetComponent<NavMeshObstacle>();
            if (nav) nav.enabled = false;

            // Stage the single Butcher visibly under the Lookout lantern right as the gate swings open
            var stalker = StalkerController.FindMain();
            if (stalker != null)
            {
                var playerCtrl = FindAnyObjectByType<RoadBackPlayerController>();
                stalker.TriggerBridgeReveal(playerCtrl != null ? playerCtrl.transform : null);
            }

            if (hardware)
            {
                StartCoroutine(SwingDoorOpen(hardware));
            }
            else
            {
                transform.position += Vector3.forward * 4f;
                enabled = false;
            }
        }

        IEnumerator SwingDoorOpen(Transform pivot)
        {
            Quaternion startRot = pivot.localRotation;
            Quaternion targetRot = startRot * Quaternion.Euler(0f, 102f, 0f);
            const float dur = 0.65f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                pivot.localRotation = Quaternion.Slerp(startRot, targetRot, k);
                yield return null;
            }
            pivot.localRotation = targetRot;
            enabled = false;
        }

        IEnumerator Rattle()
        {
            Quaternion rest = hardware.localRotation;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                hardware.localRotation = rest * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 55f) * 8f * (1f - t / 0.4f));
                yield return null;
            }
            hardware.localRotation = rest;
            rattle = null;
        }
    }
}
