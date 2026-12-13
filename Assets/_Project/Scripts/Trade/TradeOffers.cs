using System.Collections.Generic;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Trade
{
    public enum TradeGood
    {
        Stones,
        Flare,
        Chalk,
        Ammo,
        Bandage
    }

    /// <summary>Give <see cref="GiveCount"/> of one thing through the slot, get the other back.</summary>
    public readonly struct TradeOffer
    {
        public TradeOffer(TradeGood give, int giveCount, TradeGood get, int getCount)
        {
            Give = give;
            GiveCount = giveCount;
            Get = get;
            GetCount = getCount;
        }

        public TradeGood Give { get; }
        public int GiveCount { get; }
        public TradeGood Get { get; }
        public int GetCount { get; }
    }

    public enum TradeResult
    {
        Done,
        CannotAfford,
        NoRoom,
        SoldOut
    }

    /// <summary>
    /// What the hand behind the wall takes and gives. It wants what the player can spare
    /// (stones, flares, chalk) and gives what keeps them alive (rounds, bandages); the deeper the
    /// region, the more it asks. Every trader makes a few deals and then is gone.
    /// </summary>
    public static class TradeOffers
    {
        /// <summary>Deals one trader makes before the hand withdraws for good.</summary>
        public const int DealsPerTrader = 3;

        /// <summary>Rounds the trader gives for one deal (two loot packs; tuned 2026-12-13,
        /// docs/balans-2026-12-13.md, so a trader actually tops up a dry pistol).</summary>
        public const int RoundsPerDeal = 4;

        public static void Fill(int depth, List<TradeOffer> offers)
        {
            offers.Clear();
            depth = Mathf.Max(1, depth);
            offers.Add(new TradeOffer(TradeGood.Stones, Mathf.Min(Supplies.MaxStones, 2 + depth / 3), TradeGood.Ammo, RoundsPerDeal));
            offers.Add(new TradeOffer(TradeGood.Flare, depth >= 6 ? 2 : 1, TradeGood.Bandage, 1));
            offers.Add(new TradeOffer(TradeGood.Chalk, Mathf.Min(Supplies.MaxChalk, 10 + 2 * depth), TradeGood.Ammo, RoundsPerDeal));
        }

        public static bool CanAfford(Supplies bag, TradeOffer offer)
        {
            return bag != null && Held(bag, offer.Give) >= offer.GiveCount;
        }

        /// <summary>Whether what the deal gives still fits (the pockets take it as loot would).</summary>
        public static bool HasRoom(Supplies bag, PistolAmmo ammo, TradeOffer offer)
        {
            switch (offer.Get)
            {
                case TradeGood.Ammo:
                    return ammo != null && ammo.Reserve <= 14;
                case TradeGood.Bandage:
                    return bag != null && bag.Bandages < 3;
                default:
                    return false;
            }
        }

        /// <summary>Makes the deal if the player can pay and has room; takes nothing otherwise.</summary>
        public static TradeResult Execute(Supplies bag, PistolAmmo ammo, TradeOffer offer, int dealsLeft)
        {
            if (dealsLeft <= 0)
            {
                return TradeResult.SoldOut;
            }

            if (!CanAfford(bag, offer))
            {
                return TradeResult.CannotAfford;
            }

            if (!HasRoom(bag, ammo, offer))
            {
                return TradeResult.NoRoom;
            }

            for (int i = 0; i < offer.GiveCount; i++)
            {
                Spend(bag, offer.Give);
            }

            bag.Take(offer.Get == TradeGood.Ammo ? SupplyKind.Ammo : SupplyKind.Bandage, ammo);
            return TradeResult.Done;
        }

        public static int Held(Supplies bag, TradeGood good)
        {
            switch (good)
            {
                case TradeGood.Stones: return bag.Stones;
                case TradeGood.Flare: return bag.Flares;
                case TradeGood.Chalk: return bag.Chalk;
                case TradeGood.Bandage: return bag.Bandages;
                default: return 0;
            }
        }

        private static void Spend(Supplies bag, TradeGood good)
        {
            switch (good)
            {
                case TradeGood.Stones:
                    bag.UseStone();
                    break;
                case TradeGood.Flare:
                    bag.UseFlare();
                    break;
                case TradeGood.Chalk:
                    bag.UseChalk();
                    break;
            }
        }

        /// <summary>"2 kamienie", "1 flara", "16 kresek kredy", "2 naboje", "1 bandaż".</summary>
        public static string Describe(TradeGood good, int count)
        {
            switch (good)
            {
                case TradeGood.Stones: return count + " " + Plural(count, "kamień", "kamienie", "kamieni");
                case TradeGood.Flare: return count + " " + Plural(count, "flara", "flary", "flar");
                case TradeGood.Chalk: return count + " " + Plural(count, "kreska", "kreski", "kresek") + " kredy";
                case TradeGood.Ammo: return count + " " + Plural(count, "nabój", "naboje", "nabojów");
                default: return count + " " + Plural(count, "bandaż", "bandaże", "bandaży");
            }
        }

        /// <summary>The Polish plural for a count: one, few (2–4, not 12–14) or many.</summary>
        public static string Plural(int count, string one, string few, string many)
        {
            if (count == 1)
            {
                return one;
            }

            int lastDigit = count % 10;
            int lastTwo = count % 100;
            return lastDigit >= 2 && lastDigit <= 4 && (lastTwo < 12 || lastTwo > 14) ? few : many;
        }
    }

    /// <summary>Deals each trader has made this run, by <see cref="TraderSite.Id"/>.</summary>
    public static class TradeLedger
    {
        private static readonly Dictionary<long, int> s_deals = new Dictionary<long, int>();

        public static int DealsLeft(long trader)
        {
            return s_deals.TryGetValue(trader, out int made) ? Mathf.Max(0, TradeOffers.DealsPerTrader - made) : TradeOffers.DealsPerTrader;
        }

        public static void Record(long trader)
        {
            s_deals.TryGetValue(trader, out int made);
            s_deals[trader] = made + 1;
        }

        /// <summary>Copies the deals made so far, by trader id in ascending order, for the save.</summary>
        public static void CopyTo(List<KeyValuePair<long, int>> into)
        {
            into.Clear();
            foreach (KeyValuePair<long, int> pair in s_deals)
            {
                into.Add(pair);
            }

            into.Sort((a, b) => a.Key.CompareTo(b.Key));
        }

        /// <summary>"Kontynuuj": the traders remember the deals of the saved run, and only those.</summary>
        public static void Restore(IReadOnlyList<KeyValuePair<long, int>> deals)
        {
            s_deals.Clear();
            for (int i = 0; i < deals.Count; i++)
            {
                if (deals[i].Value > 0)
                {
                    s_deals[deals[i].Key] = deals[i].Value;
                }
            }
        }

        /// <summary>A new run: every trader has its full stock again.</summary>
        public static void Reset()
        {
            s_deals.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_deals.Clear();
        }
    }
}
