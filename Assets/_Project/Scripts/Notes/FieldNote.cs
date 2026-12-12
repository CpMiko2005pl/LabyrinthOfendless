using System;

namespace LabyrinthOfEndless.Notes
{
    [Serializable]
    public sealed class FieldNote
    {
        public string id;
        public string title;
        public string author;
        public string body;
        public int depth;
    }
}
