namespace FWF.Core
{
    /// <summary>A request to show a message on screen.</summary>
    public readonly struct MessageRequest
    {
        public string Text { get; }
        public MessageLevel Level { get; }

        public MessageRequest(string text, MessageLevel level)
        {
            Text = text;
            Level = level;
        }
    }
}
