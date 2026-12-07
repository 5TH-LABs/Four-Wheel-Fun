namespace FWF.RoadBack
{
    /// <summary>
    /// Everything said over the walkie-talkie. Edit the text freely.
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
                case "HasWalkie":
                    return again
                        ? new[] { "You're back. So it didn't work.", "Yes, it's your voice. It's me. It's you. I've done this before.",
                            "Fuse first. Broken circle. Don't make my mistakes." }
                        : new[] { "Listen. You need to get out of here, fast.", "You can't go back the way you came in.",
                            "The flat tyre wasn't an accident. None of this was.",
                            "There's a signal tower past the station. Light the beacon. Start with the camp fuse." };
                case "FuseCollected":
                    return new[] { "Good. Cable next, across the ravine. Watch how he walks before you move." };
                case "CableCollected":
                    return new[] { "Now the station. The generator is loud. Be ready to run." };
                case "GeneratorRunning":
                    return new[] { "He heard that. Radio room. Latch the door. Go!" };
                case "RadioRoomLatched":
                    return new[] { "Breathe. Now tune the radio and wake the tower." };
                case "SosAcknowledged":
                    return new[] { "The tower has power. Climb it and light the beacon." };
                case "BeaconActivated":
                    return again
                        ? new[] { "I heard this last time too. Go down anyway.", "I'll leave the walkie where you'll find it." }
                        : new[] { "We see you. Come down and leave the compound. Quickly." };
                default:
                    return null;
            }
        }
    }
}
