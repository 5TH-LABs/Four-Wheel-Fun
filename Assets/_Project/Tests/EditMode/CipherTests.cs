using FWF.Cipher;
using NUnit.Framework;

namespace FWF.Tests.EditMode
{
    public sealed class CipherTests
    {
        [Test]
        public void EveryPlateAndShiftConfigurationHasExactlyOneAcceptedCode()
        {
            for (int shift = 1; shift < CipherPuzzle.GlyphCount; shift++)
            for (int plates = 0; plates < 216; plates++)
            {
                int matches = 0;
                int correctCode = Encode(j => (Glyph(plates, j) + shift) % CipherPuzzle.GlyphCount);
                for (int code = 0; code < 216; code++)
                {
                    var puzzle = new CipherPuzzle(Glyph(plates, 0), Glyph(plates, 1), Glyph(plates, 2), shift);
                    for (int j = 0; j < CipherPuzzle.DialCount; j++)
                    {
                        puzzle.Collect(j);
                        for (int turns = Glyph(code, j); turns > 0; turns--) puzzle.Turn(j);
                    }

                    if (!puzzle.Submit()) continue;
                    matches++;
                    Assert.That(code, Is.EqualTo(correctCode));
                }
                Assert.That(matches, Is.EqualTo(1));
            }
        }

        [Test]
        public void DuplicatePlateDoesNotUnlockAndWrongGuessAllowsRetry()
        {
            var puzzle = new CipherPuzzle(0, 0, 0, 1);
            puzzle.Collect(0);
            puzzle.Collect(0);
            puzzle.Collect(1);
            Assert.That(puzzle.HasAllClues, Is.False);
            Assert.That(puzzle.Submit(), Is.False);
            puzzle.Collect(2);
            Assert.That(puzzle.Submit(), Is.False);
            for (int i = 0; i < CipherPuzzle.DialCount; i++) puzzle.Turn(i);
            Assert.That(puzzle.Submit(), Is.True);
        }

        private static int Glyph(int combination, int index)
        {
            while (index-- > 0) combination /= CipherPuzzle.GlyphCount;
            return combination % CipherPuzzle.GlyphCount;
        }

        private static int Encode(System.Func<int, int> digit) => digit(0) + 6 * digit(1) + 36 * digit(2);
    }
}
