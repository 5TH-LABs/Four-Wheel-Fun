namespace FWF.RoadBack
{
    /// <summary>Every voice on the air. Edit the words and numbers here.</summary>
    public static class RadioStations
    {
        public const float RescueFrequency = 151.625f;
        public const float MimicRescueFrequency = 151.265f; // the rescue figures, swapped round

        public static RadioBand Walkie() => new RadioBand(146f, 158f, 0.03f, 0.2f, new[]
        {
            new RadioStation
            {
                Id = "camp-truth", Frequency = 147.3f, Kind = StationKind.Clue, Drift = 0.045f,
                OnAir = p => !p.FuseCollected,
                Lines = new[] { "...camp, if you can hear this... the spare fuse...", "...it is under a blue strap. Blue.", "...read the tag too. Do not force the wrong lid, they are rotten." }
            },
            new RadioStation
            {
                Id = "camp-mimic", Frequency = 148.85f, Kind = StationKind.Mimic,
                OnAir = p => !p.FuseCollected,
                Lines = new[] { "It's me. The fuse is under the red strap.", "The tag is right. Ring broken at the top, red strap.", "Why are you waiting? Open it." }
            },
            new RadioStation
            {
                Id = "intercept", Frequency = 149.7f, Kind = StationKind.Intercept,
                Lines = new[] { "...the Butcher walks to the loudest thing...", "...a radio left on a clean voice will scream for it...", "...crouch, and let the rain cover your steps..." }
            },
            new RadioStation
            {
                Id = "figures", Frequency = 154.25f, Kind = StationKind.Clue, Drift = 0.055f,
                OnAir = p => p.CableCollected && !p.SosAcknowledged,
                Lines = new[] { "...dispatch, last two figures of the rescue band...", "...two... five. I say again: two, five...", "...the front figures are in the station log..." }
            },
            new RadioStation
            {
                Id = "lure", Frequency = 156.6f, Kind = StationKind.Lure,
                OnAir = p => p.FuseCollected,
                Lines = new[] { "Help me. I'm right here.", "Please. Turn it up. I can almost hear you.", "Come back for me." }
            }
        });

        public static RadioBand Desk() => new RadioBand(150f, 153f, 0.004f, 0.08f, new[]
        {
            new RadioStation
            {
                Id = "wreck-song", Frequency = 150.45f, Kind = StationKind.Intercept,
                Lines = new[] { "Three notes, over and over. The song from the wreck." }
            },
            new RadioStation
            {
                Id = "desk-mimic", Frequency = MimicRescueFrequency, Kind = StationKind.Mimic,
                Lines = new[] { "Station Three, we hear you perfectly.", "Send now. We are very close." }
            },
            new RadioStation
            {
                Id = "rescue", Frequency = RescueFrequency, Kind = StationKind.Rescue, Drift = 0.045f,
                Lines = new[] { "...any station... this is rescue control... say again your...", "...weather is breaking us up... hold your carrier steady..." }
            }
        });
    }
}
