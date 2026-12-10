using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// The field kit screen (UI Toolkit, drawn inside the HUD's panel). The kit's rules live in
    /// RoadBackFieldKit.cs; this half only shows them. Layout: "kit" in RoadBackUI.uxml.
    /// </summary>
    public sealed partial class RoadBackFieldKit
    {
        enum Item { Torch, Handset, Axe, Medkit, Battery, Fuse, Cable }

        // Loop one keeps the camp handset; only in loop two does the Jeep radio stand in for it.
        bool JeepRadioIsHandset => State.HasJeepRadio && RoadBackState.IsLastSignalLoop;

        const int EmptySlots = 5;

        VisualElement panel, actions;
        ScrollView list;
        Label badge, detailTitle, detailText;
        int tab;
        Item pickedItem;
        int shownState = -1;

        bool BindView()
        {
            if (panel != null) return true;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud == null || hud.Root == null) return false;
            var root = hud.Root;
            panel = root.Q("kit");
            list = root.Q<ScrollView>("kit-list");
            actions = root.Q("kit-actions");
            badge = root.Q<Label>("kit-badge");
            detailTitle = root.Q<Label>("kit-title");
            detailText = root.Q<Label>("kit-text");
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                root.Q<Button>("kit-tab-" + i).clicked += () => ShowTab(index);
            }
            root.Q<Button>("kit-close").clicked += Close;
            panel.style.display = DisplayStyle.None;
            return true;
        }

        void LateUpdate()
        {
            UpdateCarryFraming();
            if (!BindView()) return;

            bool usable = State && !State.IsTransitioning && !State.EndingPlayed && !State.IsPaused && !State.IsInStartFlow
                && !RoadBackWakeUp.IsWaking;
            bool open = usable && inventory;
            panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

            bool showBadge = usable && !inventory && !State.IsInModalPanel && !Climbing && !IsThreatActive;
            badge.style.display = showBadge ? DisplayStyle.Flex : DisplayStyle.None;
            if (showBadge) UpdateBadge();

            if (!open)
            {
                shownState = -1;
                return;
            }
            // Rebuild only when something on screen changed.
            int now = HashCode.Combine((int)activeTool, torchOn, HasHandset, Pending, speaking, answeredMask,
                HashCode.Combine(State.FuseCollected, State.FuseInstalled, State.CableCollected, State.CableInstalled, State.JeepParts, Medkits),
                HashCode.Combine(State.SosAcknowledged, State.DiscoveredClues.Count, State.ObjectiveHistory.Count, State.Health));
            if (now == shownState) return;
            shownState = now;
            ShowTab(tab);
        }

        void UpdateBadge()
        {
            bool calling = Pending && !speaking;
            // RB-04: Large right-side Incoming Call card while a call is pending; pulses gently unless reduce-effects is on.
            bool blink = calling && (State.ReduceCameraMotion || Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.72f);
            badge.EnableInClassList("calling", calling);
            string text = calling
                ? (blink ? "●  INCOMING CALL  ·  PRESS [TAB] TO ANSWER" : "○  INCOMING CALL  ·  PRESS [TAB] TO ANSWER")
                : activeTool == HeldTool.Handset ? "[Tab]  Field kit  ·  " + (JeepRadioIsHandset ? "Jeep radio" : "Handset")
                : activeTool == HeldTool.Axe ? "[Tab]  Field kit  ·  Axe"
                : activeTool == HeldTool.Torch ? (torchOn ? "[Tab]  Field kit  ·  Torch ON" : "[Tab]  Field kit  ·  Torch OFF")
                : "[Tab]  Field kit  ·  Hands free";
            if (badge.text != text) badge.text = text;
        }

        void ShowTab(int index)
        {
            tab = index;
            for (int i = 0; i < 4; i++)
                panel.Q("kit-tab-" + i).EnableInClassList("selected", i == tab);
            list.Clear();
            actions.Clear();
            Detail("", "");
            if (tab == 0) ShowItems();
            else if (tab == 1) ShowCalls();
            else if (tab == 2) ShowNotes();
            else ShowObjectives();
        }

        void Detail(string title, string text)
        {
            detailTitle.text = title.ToUpperInvariant();
            detailText.text = text;
        }

        void Action(string text, Action run, bool primary = false)
        {
            var button = new Button(run) { text = text };
            button.AddToClassList("button");
            button.AddToClassList("small");
            if (primary) button.AddToClassList("primary");
            actions.Add(button);
        }

        void Entry(string text, Action run)
        {
            var button = new Button(run) { text = text };
            button.AddToClassList("button");
            button.AddToClassList("entry");
            list.Add(button);
        }

        // ---------- Items ----------

        bool Carries(Item item) => item switch
        {
            Item.Torch => true,
            Item.Handset => HasHandset,
            Item.Axe => HasAxe,
            Item.Medkit => Medkits > 0,
            Item.Battery => State.JeepParts == JeepPartsStage.BatteryCarried,
            Item.Fuse => State.FuseCollected && !State.FuseInstalled,
            _ => State.CableCollected && !State.CableInstalled
        };

        void ShowItems()
        {
            if (!Carries(pickedItem)) pickedItem = Item.Torch;
            int used = 0;
            foreach (Item item in new[] { Item.Torch, Item.Handset, Item.Axe, Item.Medkit, Item.Battery, Item.Fuse, Item.Cable })
            {
                if (!Carries(item)) continue;
                var it = item;
                var slot = new Button(() => { pickedItem = it; ShowTab(0); });
                slot.AddToClassList("slot");
                slot.EnableInClassList("picked", item == pickedItem);
                var icon = new VisualElement();
                icon.AddToClassList("slot-icon");
                icon.AddToClassList("icon-" + item.ToString().ToLowerInvariant());
                slot.Add(icon);
                bool held = (item == Item.Torch && activeTool == HeldTool.Torch) ||
                            (item == Item.Handset && activeTool == HeldTool.Handset) ||
                            (item == Item.Axe && activeTool == HeldTool.Axe);
                string itemName = item == Item.Handset && JeepRadioIsHandset ? "Jeep radio"
                               : item == Item.Medkit ? "Medic pack" + (Medkits > 1 ? " x" + Medkits : "")
                               : item == Item.Battery ? (RoadBackState.IsLastSignalLoop ? "Spare battery" : "Car battery")
                               : item.ToString();
                var label = new Label(itemName + (held ? " (held)" : item == Item.Handset && Pending ? " ●" : ""));
                label.AddToClassList("slot-name");
                slot.Add(label);
                list.Add(slot);
                used++;
            }
            for (int i = used; i < used + EmptySlots; i++)
            {
                var empty = new VisualElement();
                empty.AddToClassList("slot");
                empty.AddToClassList("empty");
                list.Add(empty);
            }

            // Tool changes close the kit, except selecting the handset so Answer is one click away.
            switch (pickedItem)
            {
                case Item.Torch:
                    Detail("Inspection torch", activeTool == HeldTool.Torch
                        ? $"In your hand, {(torchOn ? "on" : "off")}. Click in the world to switch it."
                        : "A forestry inspection torch.");
                    if (activeTool == HeldTool.Torch) Action("Stow", () => { StowTorch(); Close(); });
                    else Action("Equip", () => { EquipTorch(); Close(); }, true);
                    break;
                case Item.Handset:
                    Detail(JeepRadioIsHandset ? "Jeep radio" : "Forestry handset",
                        Pending ? "The receive light is flashing. Someone is calling." : "Quiet for now.");
                    if (Pending && !speaking) Action("Answer the call", () => Answer(), true);
                    if (activeTool == HeldTool.Handset) Action("Stow", () => { StowHandset(); Close(); });
                    else Action("Select", () => SelectHandset());
                    break;
                case Item.Axe:
                    Detail("Felling axe", "Heavy enough for an old chain. Click in the world to swing it.");
                    if (activeTool == HeldTool.Axe) Action("Stow", () => { EquipTorch(); Close(); });
                    else Action("Equip", () => { EquipAxe(); Close(); }, true);
                    break;
                case Item.Medkit:
                    bool hurt = State.Health < RoadBackState.MaxHealth;
                    Detail("Medic pack", hurt
                        ? $"Field dressings and a splint. Opening one puts you back to {RoadBackState.MaxHealth} of {RoadBackState.MaxHealth}."
                        : "Field dressings and a splint. Nothing to patch up yet. Keep it.");
                    if (hurt) Action("Use the medic pack", () => { UseMedkit(); ShowTab(0); }, true);
                    break;
                case Item.Battery:
                    Detail(RoadBackState.IsLastSignalLoop ? "Spare 12V battery" : "Station car battery",
                        "Heavy 12V starter battery. Take it to the front hood of the wrecked Jeep to restore cab power.");
                    break;
                case Item.Fuse:
                    Detail("Station fuse", "Fits the generator panel at the pump yard.");
                    break;
                default:
                    Detail("Power cable", "Heavy cable for the station generator.");
                    break;
            }
        }

        // ---------- Calls, notes, objectives ----------

        void ShowCalls()
        {
            for (int i = 0; i < Messages.Length; i++)
            {
                if (!IsCallAnswered(i)) continue;
                int call = i;
                Entry(Titles[i], () =>
                {
                    actions.Clear();
                    Detail("Your voice  ·  " + Titles[call], Messages[call].Replace("|", "\n"));
                    if (!speaking) Action("Replay", () => ReplayCall(call));
                });
            }
            if (State.SosAcknowledged)
                Entry("Rescue operator", () =>
                {
                    actions.Clear();
                    string directions = RoadBackState.IsLastSignalLoop ? RadioDeskInteractable.LastSignalDirections : RescueDirectionsText;
                    Detail("Rescue operator  ·  emergency channel", directions);
                    Action("Repeat", () =>
                    {
                        var vp = RoadBackVoicePlayer.Instance;
                        if (vp != null) vp.TriggerSosReply(RoadBackState.IsLastSignalLoop, "Rescue operator  ·  " + directions);
                        else State.AddCaption("Rescue operator  ·  " + directions, 4.8f);
                        Close();
                    });
                });
            if (list.childCount == 0) Detail("Calls", "No calls answered yet.");
        }

        void ShowNotes()
        {
            foreach (var clue in State.DiscoveredClues)
            {
                var note = clue;
                Entry(note.Title, () => Detail(note.Title,
                    string.IsNullOrEmpty(note.RightBody) ? note.Body : note.Body + "\n\n" + note.RightBody));
            }
            if (State.DiscoveredClues.Count == 0) Detail("Notes", "Nothing written down yet.");
        }

        void ShowObjectives()
        {
            var history = State.ObjectiveHistory;
            for (int i = history.Count - 1; i >= 0; i--)
                Entry((i == history.Count - 1 ? "▶ " : "✓ ") + history[i], ObjectiveDetail(history[i]));
            if (history.Count > 0) ObjectiveDetail(history[history.Count - 1])();
        }

        Action ObjectiveDetail(string objective) => () => Detail("Objective", objective);
    }
}
