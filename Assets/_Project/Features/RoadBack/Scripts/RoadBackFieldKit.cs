using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    public sealed class RoadBackFieldKit : MonoBehaviour
    {
        [SerializeField] GameObject torch, handset;
        [SerializeField] Light beam;
        [SerializeField] Renderer receiveLed;
        static readonly string[] Titles = { "Empty tray", "The far bank", "Pump yard", "Double pulse" };
        static readonly string[] Messages = {
            "I know what you're looking for. The tray was empty when I got here, too.|Find the station fuse. Dispatch has a transmitter that can reach the road.",
            "When the rain hits the roof, watch the far bank.|He always comes back to the beam. Get to the lookout.",
            "Take the service gate. The pump yard has the generator.|Get the cable and fuse into their sockets.",
            "My log is on the desk. Match the double pulse, then send.|If someone else answers, listen to them." };
        RoadBackState State => RoadBackState.Instance;
        public bool HasHandset { get; private set; }
        public bool GateChecked { get; private set; }
        public bool Entered { get; private set; }
        public bool Climbing { get; private set; }
        public int Answered { get; private set; }
        public int Available => !HasHandset || !State ? 0 : !State.FuseCollected ? 1 : !State.CableCollected ? 2 : !State.RadioRoomLatched ? 3 : 4;
        public bool Pending => Answered < Available;
        bool inventory, radioEquipped, torchOn = true, speaking;
        int transcript = -1;
        string note;
        Vector2 scroll;
        Vector3 insideLanding;
        bool awaitingDescent;
        CharacterController motor;
        public bool ClearedCulvert { get; private set; }
        public void CompleteCrawl() { if (Entered && HasHandset) ClearedCulvert = true; }

        public void Configure(GameObject flashlight, GameObject walkie, Light lamp, Renderer led)
        {
            torch = flashlight; handset = walkie; beam = lamp; receiveLed = led;
        }

        void Start() { motor = GetComponent<CharacterController>(); RefreshHands(); }

        public void InspectGate()
        {
            if (!State.RoadReturned || Entered) return;
            GateChecked = true;
            State.AddCaption("[The chain draws tight. The padlock holds.]");
            State.SetObjective("Find another way into the maintenance yard.");
        }

        public void StartClimb(Vector3 mount, Vector3 crest, Vector3 top)
        {
            if (GateChecked && !Entered && !Climbing && !awaitingDescent)
                StartCoroutine(Climb(mount, crest, top));
        }

        IEnumerator Climb(Vector3 mount, Vector3 crest, Vector3 top)
        {
            Climbing = true;
            RefreshHands();
            var motor = GetComponent<CharacterController>();
            var driver = GetComponent<RoadBackPlayerController>();
            motor.enabled = false;
            Vector3 start = transform.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 2.6f)
            {
                if (t < .15f) transform.position = Vector3.Lerp(start, mount, t / .15f);
                else if (t < .8f) transform.position = Vector3.Lerp(mount, crest, (t-.15f)/.65f);
                else transform.position = Vector3.Lerp(crest, top, (t-.8f)/.2f);
                yield return null;
            }
            driver.TeleportTo(top, 0);
            Climbing = false;
            insideLanding = top;
            awaitingDescent = true;
            RefreshHands();
            State.SetObjective("Jump down into the yard. Check the maintenance bench for a battery.");
        }

        void Update()
        {
            if (!State) return;
            if (receiveLed) receiveLed.enabled = Pending && (State.ReduceCameraMotion || Mathf.Repeat(Time.unscaledTime, 1.5f) < .65f);
            if (awaitingDescent && transform.position.z > insideLanding.z + .4f &&
                transform.position.y < insideLanding.y - 1 && motor.isGrounded)
            {
                awaitingDescent = false;
                Entered = true;
                State.ReachCampCheckpoint();
                State.SetObjective("Search the empty battery bay on the maintenance bench.");
            }
            if (inventory && (State.IsTransitioning || State.ChaseActive || State.EndingPlayed)) Close();
        }

        public bool TakeHandset()
        {
            if (!Entered || HasHandset) return false;
            HasHandset = true;
            State.SetObjective("The handset is flashing. Open inventory with Tab and answer it.");
            return true;
        }

        public bool ProcessInput()
        {
            if (!State) return false;
            var kb = Keyboard.current;
            if (inventory)
            {
                if (kb != null && (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) Close();
                return true;
            }
            if (Climbing) return !State.IsPaused;
            if (State.IsPaused || State.IsInModalPanel || State.IsTransitioning || State.EndingPlayed) return false;
            if (!State.ChaseActive && kb != null && kb.tabKey.wasPressedThisFrame)
            {
                inventory = true;
                State.SetModalPanelOpen(true);
                return true;
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            {
                if (radioEquipped) Answer();
                else { torchOn = !torchOn; RefreshHands(); }
            }
            return false;
        }

        public bool Answer()
        {
            if (!Pending || speaking || Climbing || State.ChaseActive || State.IsTransitioning || State.EndingPlayed) return false;
            if (inventory) Close();
            int index = Answered++;
            StartCoroutine(PlayCall(index));
            return true;
        }

        IEnumerator PlayCall(int index)
        {
            bool previous = radioEquipped;
            speaking = radioEquipped = true;
            RefreshHands();
            foreach (var line in Messages[index].Split('|'))
            {
                while (State.IsTransitioning || State.IsInModalPanel || State.IsPaused || State.ChaseActive || Climbing) yield return null;
                State.AddCaption("Your voice (handset)  ·  " + line, 5);
                yield return new WaitForSeconds(4.4f);
            }
            if (index == 0 && !State.FuseCollected) State.SetObjective("Match the maintenance tag to a camp crate and recover the fuse.");
            if (index == 1 && !State.CableCollected) State.SetObjective("Observe the far bank from the lookout. Reach the cable store.");
            if (index == 2 && !State.GeneratorRunning && !State.CableInstalled) State.SetObjective("Pass the service gate and restore the station generator.");
            if (index == 3 && !State.SosAcknowledged) State.SetObjective("Read the dispatch log and transmit on the double pulse.");
            radioEquipped = previous;
            speaking = false;
            RefreshHands();
        }

        void RefreshHands()
        {
            if (torch) torch.SetActive(!Climbing && !radioEquipped);
            if (beam) beam.enabled = !Climbing && !radioEquipped && torchOn;
            if (handset) handset.SetActive(!Climbing && radioEquipped);
        }

        void Close()
        {
            inventory = false;
            transcript = -1;
            note = null;
            State.SetModalPanelOpen(false);
        }

        void OnGUI()
        {
            if (!State || State.IsTransitioning || State.EndingPlayed || State.IsPaused) return;
            if (!inventory)
            {
                if (State.IsInModalPanel || Climbing || State.ChaseActive) return;
                GUI.Box(new Rect(16, Screen.height-48, 235, 30), Pending && !speaking ? "●  Incoming transmission   [Tab]" : "[Tab]  Field kit");
                return;
            }
            GUI.depth = -8;
            float w = Mathf.Min(470, Screen.width-24), h = Mathf.Min(500, Screen.height-24);
            GUILayout.BeginArea(new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h), GUI.skin.window);
            GUILayout.Label("FIELD KIT     /     FORESTRY DISTRICT 3");
            scroll = GUILayout.BeginScrollView(scroll);
            if (GUILayout.Button("Inspection torch   ·   equip")) { radioEquipped = false; RefreshHands(); Close(); }
            if (HasHandset && GUILayout.Button("Handset   ·   equip")) { radioEquipped = true; RefreshHands(); Close(); }
            if (Pending && !speaking && GUILayout.Button("Answer flashing handset")) Answer();
            if (State.FuseCollected && !State.FuseInstalled) GUILayout.Label("Carried part    /    Station fuse");
            if (State.CableCollected && !State.CableInstalled) GUILayout.Label("Carried part    /    Power cable");
            for (int i = 0; i < Answered; i++)
                if (GUILayout.Button("Call log    /    " + Titles[i])) { transcript = i; note = null; }
            foreach (var clue in State.DiscoveredClues)
                if (GUILayout.Button("Field note    /    " + clue.Title)) { note = clue.Body; transcript = -1; }
            if (transcript >= 0) GUILayout.Label("Your voice   ·   " + Messages[transcript].Replace("|", "\n"));
            if (note != null) GUILayout.Label(note);
            if (State.SosAcknowledged) GUILayout.Label("Rescue operator   ·   Meet us at Checkpoint 3.");
            GUILayout.EndScrollView();
            if (GUILayout.Button("Close   [Tab]")) Close();
            GUILayout.EndArea();
        }
    }
}
