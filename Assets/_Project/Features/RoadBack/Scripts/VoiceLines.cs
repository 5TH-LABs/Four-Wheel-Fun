namespace FWF.RoadBack
{
    /// <summary>
    /// Handset lines for the tower and beacon, after the field kit's own four calls. Edit the text freely.
    /// The key is the RoadBackState change that triggers the lines.
    /// </summary>
    public static class VoiceLines
    {
        public static string Speaker(string key, int loop)
        {
            if (loop > 0) return "YOUR OWN VOICE";
            return key == "BeaconActivated" ? "ANOTHER VOICE" : "VOICE";
        }

        public static string[] For(string key, int loop)
        {
            bool again = loop > 0;
            switch (key)
            {
                case "SosAcknowledged":
                    return again
                        ? new[] { "You're back. So it didn't work.", "The tower has power again. Climb it. Light the beacon. I always do." }
                        : new[] { "The tower has power. Climb it and light the beacon." };
                case "BeaconActivated":
                    return again
                        ? new[] { "I heard this last time too. Go down anyway.", "I'll leave the handset where you'll find it." }
                        : new[] { "We see you. Come down and leave the compound. Quickly." };
                default:
                    return null;
            }
        }
    }
}
