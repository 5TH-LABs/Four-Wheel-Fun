namespace FWF.RoadBack
{
    /// <summary>
    /// Handset lines for the last-signal loop, after the field kit's own four calls.
    /// Edit the text freely. The key is the RoadBackState change that triggers the lines.
    /// </summary>
    public static class VoiceLines
    {
        public static string Speaker(string key, int loop, bool lastSignal = false)
        {
            if (key == "SignalReceived") return "COAST GUARD";
            if (loop > 0 || lastSignal) return "YOUR OWN VOICE";
            return "VOICE";
        }

        public static string[] ClipIdsFor(string key, int loop, bool lastSignal = false)
        {
            if (!lastSignal) return null;
            switch (key)
            {
                case "SosAcknowledged":
                    return new[] { "vo_l2_tower_01", "vo_l2_tower_02" };
                case "SignalReceived":
                    return new[] { "vo_cg_rescue_01", "vo_cg_rescue_02" };
                default:
                    return null;
            }
        }

        public static string[] For(string key, int loop, bool lastSignal = false)
        {
            if (lastSignal)
            {
                switch (key)
                {
                    case "SosAcknowledged":
                        return new[] { "Up the tower. They need your coordinates.", "Route the relays first, then light the beacon." };
                    case "SignalReceived":
                        return new[] { "Station Three, we read you. We have the small boat. It's turning back from the reef.", "Hold at the station. Helicopter at first light." };
                    default:
                        return null;
                }
            }

            // Loop one: the desk reply caption says everything; no extra voice.
            return null;
        }
    }
}
