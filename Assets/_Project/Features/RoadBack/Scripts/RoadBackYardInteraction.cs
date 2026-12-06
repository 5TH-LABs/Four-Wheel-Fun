using System.Collections;
using UnityEngine;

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
        public YardAction Action => action;
        public void Configure(YardAction type, Transform part = null, Vector3 bottom = default, Vector3 upper = default, Vector3 top = default)
        {
            action = type; hardware = part; mount = bottom; crest = upper; landing = top;
        }
        Renderer shelfLed;
        void Start()
        {
            kit = FindAnyObjectByType<RoadBackFieldKit>();
            if(action == YardAction.Handset)
                foreach(var face in GetComponentsInChildren<Renderer>())
                    if(face.name == "Walkie_Receive_LED") shelfLed = face;
        }
        void Update()
        {
            if(shelfLed) shelfLed.enabled = RoadBackState.Instance.ReduceCameraMotion || Mathf.Repeat(Time.time,1.5f)<.65f;
        }
        public override bool CanInteract => base.CanInteract && kit && action switch {
            YardAction.Ladder => kit.GateChecked && !kit.Entered && !kit.Climbing,
            YardAction.Handset => kit.Entered && !kit.HasHandset,
            YardAction.Exit => kit.Entered && kit.HasHandset && RoadBackState.Instance.FuseCollected,
            _ => true };
        public override string Prompt => action switch {
            YardAction.Ignition => "Try the starter",
            YardAction.Gate => "Check the forestry gate",
            YardAction.Ladder => "Climb maintenance ladder",
            YardAction.Handset => "Take the flashing handset",
            _ => "Lift the service latch" };
        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            var state = RoadBackState.Instance;
            switch (action)
            {
                case YardAction.Ignition:
                    if (RoadBackAudio.Instance) RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.HazardClickClip,transform.position,.65f,8,.55f);
                    state.AddCaption("[A weak starter click. The engine stays silent.]");
                    if (!state.RoadReturned) state.SetObjective("Find a starter battery. Follow the road towards the forestry yard.");
                    break;
                case YardAction.Gate:
                    if (RoadBackAudio.Instance)
                        RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip,transform.position,.4f,10,.7f);
                    if (hardware && rattle == null) rattle = StartCoroutine(Rattle());
                    kit.InspectGate(); break;
                case YardAction.Ladder: kit.StartClimb(mount, crest, landing); break;
                case YardAction.Handset:
                    if (kit.TakeHandset()) gameObject.SetActive(false);
                    break;
                case YardAction.Exit:
                    // Slide the service panel into the adjacent wall and leave the opening clear for backtracking.
                    transform.position += Vector3.forward * 4f;
                    enabled = false;
                    break;
            }
        }
        IEnumerator Rattle()
        {
            Quaternion rest = hardware.localRotation;
            for (float t = 0; t < .4f; t += Time.deltaTime) {
                hardware.localRotation = rest * Quaternion.Euler(0,0,Mathf.Sin(t*55)*8*(1-t/.4f));
                yield return null;
            }
            hardware.localRotation = rest;
            rattle = null;
        }
    }
}
