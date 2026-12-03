using System;

namespace FWF.Cipher
{
    public sealed class CipherPuzzle
    {
        public const int DialCount = 3;
        public const int GlyphCount = 6;

        private readonly int[] plates;
        private readonly int[] dials = new int[DialCount];
        private readonly bool[] collected = new bool[DialCount];
        private int collectedCount;

        public CipherPuzzle(int first, int second, int third, int shift)
        {
            plates = new[] { first, second, third };
            foreach (int glyph in plates)
                if (glyph < 0 || glyph >= GlyphCount) throw new ArgumentOutOfRangeException(nameof(first));
            if (shift < 1 || shift >= GlyphCount) throw new ArgumentOutOfRangeException(nameof(shift));
            Shift = shift;
        }

        public int Shift { get; }
        public bool HasAllClues => collectedCount == DialCount;
        public bool IsSolved { get; private set; }
        public int Dial(int index) => dials[index];
        public int? KnownGlyph(int index) => collected[index] ? plates[index] : null;

        public void Collect(int index)
        {
            if (collected[index]) return;
            collected[index] = true;
            collectedCount++;
        }

        public void Turn(int index)
        {
            if (!IsSolved) dials[index] = (dials[index] + 1) % GlyphCount;
        }

        public bool Submit()
        {
            if (!HasAllClues) return false;
            for (int i = 0; i < DialCount; i++)
                if (dials[i] != (plates[i] + Shift) % GlyphCount) return false;
            IsSolved = true;
            return true;
        }
    }
}
