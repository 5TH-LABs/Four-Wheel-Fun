namespace FWF.RoadBack
{
    /// <summary>
    /// Handset lines for the tower, the beacon and the last-signal loop, after the field kit's own four calls.
    /// Edit the text freely. The key is the RoadBackState change that triggers the lines.
    /// Story: the beacon you light is what the boat (you, one loop earlier) steers for, onto the reef.
    /// </summary>
    public static class VoiceLines
    {
        public static string Speaker(string key, int loop, bool lastSignal = false)
        {
            if (key == "BeaconActivated") return "MAYDAY · SMALL BOAT";
            if (key == "SignalReceived") return "COAST GUARD";
            if (loop > 0 || lastSignal) return "YOUR OWN VOICE";
            return "VOICE";
        }

        public static string[] For(string key, int loop, bool lastSignal = false)
        {
            if (lastSignal)
            {
                switch (key)
                {
                    case "LastSignalLoop":
                        return new[] { "You know how this ends. The beacon pulls the boat onto the reef.", "No beacon. No truck. Send it past the island." };
                    case "SosAcknowledged":
                        return new[] { "Up the tower. Leave the beacon dark.", "Route the relays to the mainland. Tell them about the boat." };
                    case "SignalReceived":
                        return new[] { "Station Three, we read you. We have the small boat. It's turning back from the reef.", "Hold at the station. Helicopter at first light." };
                    default:
                        return null;
                }
            }

            bool again = loop > 0;
            switch (key)
            {
                case "SosAcknowledged":
                    return again
                        ? new[] { "You're back. So it didn't work.", "The tower has power again. Climb it. Light the beacon. I always do." }
                        : new[] { "The tower has power. Climb it and light the beacon." };
                case "BeaconActivated":
                    return new[] { "Mayday, mayday. Small boat, engine's gone. I see a light on the cliffs. Steering for it." };
                default:
                    return null;
            }
        }
    }
}
