namespace LabyrinthOfEndless.UI
{
    /// <summary>One first-time hint: remembered by <see cref="Id"/>, shown once its situation has occurred and <see cref="NotBefore"/> seconds have passed since spawning.</summary>
    public readonly struct HintDef
    {
        public HintDef(string id, string text, float notBefore = 0f)
        {
            Id = id;
            Text = text;
            NotBefore = notBefore;
        }

        public string Id { get; }

        /// <summary>One short Polish line.</summary>
        public string Text { get; }

        public float NotBefore { get; }

        public bool IsValid => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Text);
    }
}
