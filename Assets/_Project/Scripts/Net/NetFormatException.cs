using System;

namespace LabyrinthOfEndless.Net
{
    /// <summary>A message was cut short or holds a value no honest game would send.</summary>
    public sealed class NetFormatException : Exception
    {
        public NetFormatException(string message) : base(message)
        {
        }
    }
}
