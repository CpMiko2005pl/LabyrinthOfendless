namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>What the player reads when something went wrong. Says what happened and what to do.</summary>
    public static class RefusalText
    {
        public static string Of(Refusal refusal, string detail = null)
        {
            switch (refusal)
            {
                case Refusal.BadCode: return "To nie jest kod gry. Skopiuj go od hosta w całości.";
                case Refusal.WrongSecret: return "Ten kod już nie działa. Poproś hosta o nowy.";
                case Refusal.WrongVersion: return "Macie różne wersje gry. " + detail;
                case Refusal.Full: return "Ta gra jest pełna. Grać mogą najwyżej 4 osoby.";
                case Refusal.NotFound: return "Nie ma gry pod tym kodem. Host mógł ją już zamknąć.";
                case Refusal.NoInternet: return "Brak połączenia z internetem.";
                case Refusal.ConnectionLost: return "Połączenie z hostem zostało zerwane.";
                case Refusal.HostLeft: return "Host zakończył grę.";
                case Refusal.Removed: return "Host przerwał połączenie z powodu błędu.";
                case Refusal.WorldDiffers: return "Labirynt u Ciebie różni się od labiryntu hosta. Macie różne wersje gry.";
                case Refusal.TunnelFailed: return "Nie udało się otworzyć gry przez internet.";
                default: return string.Empty;
            }
        }

        public static string Versions(GameVersion mine, GameVersion host) => $"Twoja: {mine}, hosta: {host}.";
    }
}
