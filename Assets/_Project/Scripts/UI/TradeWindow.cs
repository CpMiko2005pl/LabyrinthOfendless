using System.Collections.Generic;
using System.Text;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Trade;
using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// The window of the trader behind the wall (package X), on the pause screen's panel: what
    /// the hand asks for and what it gives, one row per deal, what the player carries, and a
    /// line that says what just happened. The game stops while it is open, as for the pause.
    /// </summary>
    public static class TradeWindow
    {
        private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.84f);
        private static readonly Color Muted = new Color(0.62f, 0.59f, 0.53f);
        private static readonly Color Gold = new Color(0.91f, 0.76f, 0.49f);

        private static readonly List<(Text give, Text get, Button button, TradeOffer offer)> s_rows =
            new List<(Text, Text, Button, TradeOffer)>(4);

        private static TraderPost s_post;
        private static Text s_status;
        private static Text s_holding;
        private static Text s_left;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            TraderField.OpenRequested -= Open;
            TraderField.OpenRequested += Open;
        }

        private static void Open(TraderPost post)
        {
            RunMenu menu = Hud.Instance != null ? Hud.Instance.GetComponent<RunMenu>() : null;
            if (menu == null || post == null || menu.Panel != null)
            {
                return;
            }

            s_post = post;
            s_rows.Clear();
            menu.Open("Handlarz", false);
            RectTransform panel = menu.Panel;

            Text intro = RunMenu.Label(panel, "Z ciemności wysuwa się ręka i czeka.", 150, 26, TextAnchor.MiddleLeft);
            intro.font = menu.Display;
            intro.fontStyle = FontStyle.Italic;
            intro.color = Muted;

            IReadOnlyList<TradeOffer> offers = post.Offers;
            for (int i = 0; i < offers.Count; i++)
            {
                AddRow(panel, menu.Display, offers[i], 76 - i * 92);
            }

            s_holding = RunMenu.Label(panel, string.Empty, -196, 24, TextAnchor.MiddleLeft);
            s_holding.color = Muted;
            s_left = RunMenu.Label(panel, string.Empty, -196, 24, TextAnchor.MiddleRight);
            s_left.color = Muted;
            s_status = RunMenu.Label(panel, string.Empty, -246, 28, TextAnchor.MiddleLeft);
            s_status.font = menu.Display;
            s_status.fontStyle = FontStyle.Italic;
            s_status.color = Gold;

            menu.ActionButton("Odejdź", () => Close(menu));
            Refresh();
        }

        private static void AddRow(RectTransform panel, Font display, TradeOffer offer, int y)
        {
            Text give = RunMenu.Label(panel, TradeOffers.Describe(offer.Give, offer.GiveCount), y, 34, TextAnchor.MiddleLeft);
            give.font = display;
            give.raycastTarget = true;
            give.rectTransform.sizeDelta = new Vector2(560, 72);
            Text get = RunMenu.Label(panel, "»  " + TradeOffers.Describe(offer.Get, offer.GetCount), y, 34, TextAnchor.MiddleRight);
            get.font = display;
            get.color = Gold;

            BeaconMark.Stroke(panel, 0, y - 42, 560, 1, 0, new Color(Gold.r, Gold.g, Gold.b, 0.28f));

            var button = give.gameObject.AddComponent<Button>();
            button.targetGraphic = give;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.77f, 0.4f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            button.colors = colors;
            button.onClick.AddListener(() => Deal(offer));
            s_rows.Add((give, get, button, offer));
        }

        private static void Deal(TradeOffer offer)
        {
            if (s_post == null)
            {
                return;
            }

            TradeResult result = s_post.Execute(offer);
            switch (result)
            {
                case TradeResult.Done:
                    s_status.text = s_post.DealsLeft > 0
                        ? "Palce zaciskają się na zapłacie. Dostajesz " + TradeOffers.Describe(offer.Get, offer.GetCount) + "."
                        : "Ręka zabiera zapłatę i cofa się w ciemność. Więcej nie wróci.";
                    break;
                case TradeResult.CannotAfford:
                    s_status.text = "Nie masz tyle. Ręka czeka dalej.";
                    break;
                case TradeResult.NoRoom:
                    s_status.text = "Więcej nie uniesiesz.";
                    break;
                default:
                    s_status.text = "Za murem jest już cicho.";
                    break;
            }

            Refresh();
        }

        private static void Refresh()
        {
            if (s_post == null)
            {
                return;
            }

            var bag = s_post.Bag;
            int left = s_post.DealsLeft;
            foreach ((Text give, Text get, Button button, TradeOffer offer) in s_rows)
            {
                bool possible = left > 0 && TradeOffers.CanAfford(bag, offer) && TradeOffers.HasRoom(bag, s_post.Ammo, offer);
                button.interactable = possible;
                give.color = possible ? Ivory : Muted;
                get.color = possible ? Gold : Muted;
            }

            if (bag != null)
            {
                var text = new StringBuilder("Masz: ");
                text.Append(TradeOffers.Describe(TradeGood.Stones, bag.Stones)).Append(",  ");
                text.Append(TradeOffers.Describe(TradeGood.Flare, bag.Flares)).Append(",  ");
                text.Append(bag.Chalk).Append(" kredy");
                s_holding.text = text.ToString();
            }

            s_left.text = left > 0 ? "Wymian: " + left : string.Empty;
        }

        private static void Close(RunMenu menu)
        {
            s_post = null;
            s_rows.Clear();
            menu.Close();
            if (PlayerCharacter.Instance != null)
            {
                PlayerCharacter.Instance.Look.CaptureCursor();
            }
        }
    }
}
