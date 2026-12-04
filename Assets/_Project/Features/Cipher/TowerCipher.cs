using System;
using FWF.Core;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

namespace FWF.Cipher
{
    public sealed class TowerCipher : MonoBehaviour, IInteractable
    {
        [SerializeField] private string[] partIds = { "relay", "wreck", "jungle" };
        [SerializeField] private UnityEvent onAccepted = new UnityEvent();
        [SerializeField] private UnityEvent onRejected = new UnityEvent();

        private GameEvents events;
        private CipherPuzzle puzzle;
        private int selectedDial;
        private bool rejected;
        private static readonly string[] Glyphs = { "Circle", "Cross", "Diamond", "Square", "Triangle", "Star" };

        public string Prompt => "Turn cipher dial";
        public float HoldSeconds => 0f;
        public bool IsReady => puzzle != null;
        public bool CanInteract => puzzle != null && puzzle.HasAllClues && !puzzle.IsSolved;
        public bool IsSolved => puzzle.IsSolved;
        public bool HasAllClues => puzzle.HasAllClues;
        public int SelectedDial => selectedDial;
        public int Shift => puzzle.Shift;
        public bool LastAttemptRejected => rejected;
        public UnityEvent Accepted => onAccepted;
        public UnityEvent Rejected => onRejected;

        private void Awake()
        {
            puzzle = new CipherPuzzle(Random.Range(0, CipherPuzzle.GlyphCount), Random.Range(0, CipherPuzzle.GlyphCount),
                Random.Range(0, CipherPuzzle.GlyphCount), Random.Range(1, CipherPuzzle.GlyphCount));
        }

        private void OnEnable()
        {
            events = GameState.Instance?.Events;
            if (events != null) events.PartCollected += OnPartCollected;
        }

        private void OnDisable()
        {
            if (events != null) events.PartCollected -= OnPartCollected;
        }

        private void OnPartCollected(string id)
        {
            int index = Array.IndexOf(partIds, id);
            if (index < 0 || index >= CipherPuzzle.DialCount || puzzle.KnownGlyph(index).HasValue) return;
            puzzle.Collect(index);
            events?.RaiseMessageRequested(new MessageRequest(
                $"Plate {index + 1}: {PlateLabel(index)}.", MessageLevel.Clear));
            if (puzzle.HasAllClues)
                events?.RaiseMessageRequested(new MessageRequest(
                    $"The plates were written {Shift} steps early.", MessageLevel.Clear));
        }

        public string DialLabel(int index) => Glyphs[puzzle.Dial(index)];
        public string PlateLabel(int index) => puzzle.KnownGlyph(index) is int glyph ? Glyphs[glyph] : "Missing";

        public void SelectDial(int index)
        {
            if (index >= 0 && index < CipherPuzzle.DialCount) selectedDial = index;
        }

        public void Interact()
        {
            if (CanInteract) puzzle.Turn(selectedDial);
        }

        public void Submit()
        {
            if (!CanInteract) return;
            rejected = !puzzle.Submit();
            if (rejected) onRejected.Invoke();
            else onAccepted.Invoke();
        }
    }
}
