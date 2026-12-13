using System.Collections.Generic;

namespace LabyrinthOfEndless.UI
{
    /// <summary>The first-time hints in the order they are offered when several are waiting. Keys come from <see cref="ControlsTable"/>.</summary>
    public static class HintCatalog
    {
        public const string Move = "move";
        public const string SprintCrouch = "sprint";
        public const string Pickup = "pickup";
        public const string Weapon = "weapon";
        public const string Dark = "dark";
        public const string Wound = "wound";
        public const string Hideout = "hideout";
        public const string Note = "note";
        public const string Journal = "journal";
        public const string Sketchbook = "sketchbook";
        public const string Stone = "stone";
        public const string Flare = "flare";
        public const string Chalk = "chalk";
        public const string Night = "night";
        public const string Goal = "goal";
        public const string Stranger = "stranger";

        private static string K(ControlId id) => ControlsTable.Keys(id);

        public static readonly IReadOnlyList<HintDef> All = new[]
        {
            new HintDef(Move, $"{K(ControlId.Move)}: ruch    {K(ControlId.Look)}: rozglądanie się", 2f),
            // A warning about somebody near goes before every lesson still waiting.
            new HintDef(Stranger, $"Ktoś tu jest. {K(ControlId.Crouch)}: idź w przysiadzie, ciszej i niżej"),
            new HintDef(Goal, "Idź ku Latarni, słupowi światła nad murami. Liczy się, jak daleko dojdziesz", 8f),
            new HintDef(SprintCrouch, $"{K(ControlId.Sprint)}: bieg    {K(ControlId.Crouch)}: kucanie", 14f),
            new HintDef(Pickup, $"{K(ControlId.Interact)}: podnieś przedmiot"),
            new HintDef(Weapon, $"{K(ControlId.Aim)}: celuj    {K(ControlId.Fire)}: strzał    {K(ControlId.Reload)}: przeładuj. Strzał słychać daleko", 30f),
            new HintDef(Dark, $"Ciemno. {K(ControlId.Flashlight)}: latarka"),
            new HintDef(Wound, $"Jesteś ranny. {K(ControlId.Bandage)}, by użyć bandaża"),
            new HintDef(Hideout, $"{K(ControlId.BarDoor)}, by zaryglować drzwi. Odpoczynek w schronie zapisuje grę"),
            new HintDef(Note, $"{K(ControlId.Interact)}: podnieś kartkę"),
            new HintDef(Journal, $"Przeczytane kartki zostają w Dzienniku: {K(ControlId.Journal)}"),
            new HintDef(Sketchbook, $"{K(ControlId.Sketchbook)}: szkicownik, {K(ControlId.PageTurn)} przewracają strony"),
            new HintDef(Stone, $"{K(ControlId.Stone)}: rzuć kamień, by narobić hałasu"),
            new HintDef(Flare, $"{K(ControlId.Flare)}: zapal flarę i rzuć ją przed siebie"),
            new HintDef(Chalk, $"{K(ControlId.Chalk)}: zostaw znak kredą na murze"),
            new HintDef(Night, "Noc. Ogień i schrony są bezpieczniejsze niż korytarze"),
        };
    }
}
