using NUnit.Framework;

namespace FWF.RoadBack.Tests.EditMode
{
    public class RadioBandTests
    {
        private static readonly RadioProgress Camp = new RadioProgress();

        [Test]
        public void Tune_IsClearOnTheCarrierAndGoneAwayFromIt()
        {
            var band = RadioStations.Walkie();
            var station = band.Tune(147.3f, 0f, Camp, out float clarity);
            Assert.AreEqual("camp-truth", station.Id);
            Assert.AreEqual(1f, clarity, 0.001f);

            band.Tune(147.4f, 0f, Camp, out float weaker);
            Assert.Less(weaker, 1f);
            Assert.Greater(weaker, 0f);
            Assert.IsNull(band.Tune(152f, 0f, Camp, out _));
        }

        [Test]
        public void Stations_ComeOnAndOffWithTheStory()
        {
            var band = RadioStations.Walkie();
            var later = new RadioProgress { FuseCollected = true, CableCollected = true };
            Assert.IsNull(band.Tune(147.3f, 0f, later, out _), "The camp clue stops once the fuse is found.");
            Assert.IsNull(band.Tune(154.25f, 0f, Camp, out _), "The rescue figures are not read before the cable.");
            Assert.AreEqual("figures", band.Tune(154.25f, 0f, later, out _).Id);
            Assert.AreEqual(StationKind.Lure, band.Tune(156.6f, 0f, later, out _).Kind);
        }

        [Test]
        public void OnlyMimicsComeThroughClean()
        {
            foreach (var band in new[] { RadioStations.Walkie(), RadioStations.Desk() })
                foreach (var station in band.Stations)
                    Assert.AreEqual(station.Kind == StationKind.Mimic || station.Kind == StationKind.Lure, station.Clean, station.Id);
        }

        [Test]
        public void Garble_LosesLettersAsTheSignalDropsAndIsRepeatable()
        {
            const string line = "the spare fuse is under a blue strap";
            Assert.AreEqual(line, RadioBand.Garble(line, 0.95f, 3));
            string faint = RadioBand.Garble(line, 0.3f, 3);
            Assert.AreNotEqual(line, faint);
            Assert.AreEqual(faint, RadioBand.Garble(line, 0.3f, 3));
            Assert.AreEqual(line.Length, faint.Length);
        }

        [Test]
        public void DeskCarrier_DriftsSoASetNeedleSlipsOffIt()
        {
            var band = RadioStations.Desk();
            band.Tune(RadioStations.RescueFrequency, 0f, Camp, out float onCarrier);
            band.Tune(RadioStations.RescueFrequency, RadioBand.DriftPeriod * 0.25f, Camp, out float drifted);
            Assert.AreEqual(1f, onCarrier, 0.001f);
            Assert.Less(drifted, 0.7f);
        }
    }
}
