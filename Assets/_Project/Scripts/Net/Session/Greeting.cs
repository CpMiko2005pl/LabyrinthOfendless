namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>First byte of the messages exchanged on a new line, before the two games know each other.</summary>
    internal enum Greeting : byte
    {
        /// <summary>Host: a random question; only the holder of the secret can answer.</summary>
        Question = 0x41,

        /// <summary>Newcomer: version, answer from the code's secret, name.</summary>
        Hello,

        /// <summary>Known player on a new line: number, answer from the key given at the welcome.</summary>
        Return,

        /// <summary>Host: your number and your key.</summary>
        Welcome,

        /// <summary>Host: no, and why.</summary>
        Refused
    }
}
