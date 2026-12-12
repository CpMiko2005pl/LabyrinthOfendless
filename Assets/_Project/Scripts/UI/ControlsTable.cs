using System.Collections.Generic;

namespace LabyrinthOfEndless.UI
{
    /// <summary>Every action the player can take. The controls page and the first-time hints both read <see cref="ControlsTable"/>.</summary>
    public enum ControlId
    {
        Move,
        Look,
        Sprint,
        Crouch,
        Jump,
        Interact,
        BarDoor,
        Rest,
        Flashlight,
        Bandage,
        Stone,
        Flare,
        Chalk,
        Sketchbook,
        Aim,
        Fire,
        Reload,
        Pause,
        Journal,
        PageTurn,
    }

    /// <summary>One line of the controls page: what it does and the key(s), both Polish.</summary>
    public readonly struct ControlEntry
    {
        public ControlEntry(ControlId id, string action, string keys)
        {
            Id = id;
            Action = action;
            Keys = keys;
        }

        public ControlId Id { get; }

        public string Action { get; }

        public string Keys { get; }
    }

    /// <summary>
    /// The one list of actions and keys. The keys are those the game reads: the Player map of
    /// InputSystem_Actions (move, look, sprint, crouch, jump, interact, attack, aim, reload),
    /// the keys read by the supplies, the sketchbook and the hideouts (F, H, G, Q, V, M, hold E),
    /// and the arrows (also A/D) that turn the pages of the journal and the reading view.
    /// </summary>
    public static class ControlsTable
    {
        private static readonly ControlEntry[] s_all =
        {
            new ControlEntry(ControlId.Move, "Ruch", "W A S D"),
            new ControlEntry(ControlId.Look, "Rozglądanie się", "Mysz"),
            new ControlEntry(ControlId.Sprint, "Bieg", "Shift"),
            new ControlEntry(ControlId.Crouch, "Kucanie", "C"),
            new ControlEntry(ControlId.Jump, "Skok", "Spacja"),
            new ControlEntry(ControlId.Interact, "Podnieś, użyj, przeczytaj", "E"),
            new ControlEntry(ControlId.BarDoor, "Zaryglowanie drzwi schronu", "Przytrzymaj E"),
            new ControlEntry(ControlId.Rest, "Odpoczynek i zapis gry", "Przytrzymaj E w środku"),
            new ControlEntry(ControlId.Flashlight, "Latarka", "F"),
            new ControlEntry(ControlId.Bandage, "Bandaż", "Przytrzymaj H"),
            new ControlEntry(ControlId.Stone, "Rzut kamieniem", "G"),
            new ControlEntry(ControlId.Flare, "Zapal i rzuć flarę", "Q"),
            new ControlEntry(ControlId.Chalk, "Znak kredą na murze", "V"),
            new ControlEntry(ControlId.Sketchbook, "Szkicownik", "M"),
            new ControlEntry(ControlId.Aim, "Celowanie", "Prawy przycisk myszy"),
            new ControlEntry(ControlId.Fire, "Strzał", "Lewy przycisk myszy"),
            new ControlEntry(ControlId.Reload, "Przeładowanie", "R"),
            new ControlEntry(ControlId.Pause, "Pauza i ustawienia", "Esc"),
            new ControlEntry(ControlId.Journal, "Dziennik", "Esc, potem Dziennik"),
            new ControlEntry(ControlId.PageTurn, "Przewracanie stron", "Strzałki"),
        };

        public static IReadOnlyList<ControlEntry> All => s_all;

        /// <summary>The key text of an action, for example "E" or "Przytrzymaj H".</summary>
        public static string Keys(ControlId id) => Find(id).Keys;

        private static ControlEntry Find(ControlId id)
        {
            for (int i = 0; i < s_all.Length; i++)
            {
                if (s_all[i].Id == id)
                {
                    return s_all[i];
                }
            }

            return default;
        }
    }
}
