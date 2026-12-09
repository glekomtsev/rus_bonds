using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace MosBondScreener
{
    internal static class SmokeTest
    {
        private static int Main()
        {
            CultureInfo culture = CultureInfo.GetCultureInfo("ru-RU");
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;

            try
            {
                using (IssClient client = new IssClient())
                {
                    List<Bond> ofz = Load(client, "TQOB", BondSection.Ofz);
                    Report("OFZ", ofz, BondSection.Ofz);

                    List<Bond> corporate = Load(client, "TQCB", BondSection.Corporate);
                    Report("CORP", corporate, BondSection.Corporate);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAILED: " + ex);
                return 1;
            }
        }

        private static List<Bond> Load(IssClient client, string board, BondSection section)
        {
            DateTime started = DateTime.Now;
            List<Bond> bonds = client.LoadBoardAsync(board, section, CancellationToken.None).GetAwaiter().GetResult();
            TimeSpan elapsed = DateTime.Now - started;
            Console.WriteLine(
                "{0}: {1} rows in {2:N1}s",
                board,
                bonds.Count,
                elapsed.TotalSeconds);
            return bonds;
        }

        private static void Report(string title, List<Bond> bonds, BondSection section)
        {
            BondAnalyzer.Score(bonds, section);
            BondAnalyzer.AssignRatings(bonds, section);
            TopSelectionInfo topInfo = BondAnalyzer.SelectTop(bonds, bonds, section);

            int traded = 0;
            int withYield = 0;
            int withDuration = 0;
            int top = 0;
            int officialRating = 0;
            int estimatedRating = 0;
            int noRating = 0;
            int maxTrades = 0;
            double maxVolume = 0;
            double minYield = double.MaxValue;
            double maxYield = 0;
            double sumYield = 0;

            for (int i = 0; i < bonds.Count; i++)
            {
                Bond bond = bonds[i];
                if (bond.IsTraded) traded++;
                if (bond.Yield > 0)
                {
                    withYield++;
                    sumYield += bond.Yield;
                    if (bond.Yield < minYield) minYield = bond.Yield;
                    if (bond.Yield > maxYield) maxYield = bond.Yield;
                }
                if (bond.DurationDays > 0) withDuration++;
                if (bond.IsTop) top++;
                if (string.IsNullOrEmpty(bond.Rating)) noRating++;
                else if (bond.RatingIsEstimated) estimatedRating++;
                else officialRating++;
                if (bond.Trades > maxTrades) maxTrades = bond.Trades;
                if (bond.VolumeRub > maxVolume) maxVolume = bond.VolumeRub;
            }

            Console.WriteLine(
                "{0}: traded={1} yield>0={2} duration>0={3} top={4}/{5} candidates, safety={6}",
                title,
                traded,
                withYield,
                withDuration,
                top,
                topInfo.CandidateCount,
                topInfo.SafetyLevel);
            Console.WriteLine(
                "{0}: rating official={1} estimated={2} none={3}",
                title,
                officialRating,
                estimatedRating,
                noRating);
            Console.WriteLine(
                "{0}: yield range {1:N2}..{2:N2}% avg {3:N2}% max trades {4:N0} max volume {5:N0} RUB",
                title,
                withYield == 0 ? 0 : minYield,
                maxYield,
                withYield == 0 ? 0 : sumYield / withYield,
                maxTrades,
                maxVolume);

            List<Bond> topBonds = new List<Bond>();
            for (int i = 0; i < bonds.Count; i++)
            {
                if (bonds[i].IsTop)
                {
                    topBonds.Add(bonds[i]);
                }
            }
            topBonds.Sort(delegate(Bond a, Bond b) { return b.Score.CompareTo(a.Score); });

            Console.WriteLine("{0} TOP:", title);
            int limit = Math.Min(10, topBonds.Count);
            for (int i = 0; i < limit; i++)
            {
                Bond bond = topBonds[i];
                Console.WriteLine(
                    "  {0,-14} {1,-26} yield={2,6:N2}% full={3,7:N2}% ({4,6:N2}% p.a.) score={5,5:N1} list={6} trades={7,6:N0} rating={8} {9}",
                    bond.SecId,
                    Shorten(bond.ShortName, 26),
                    bond.Yield,
                    bond.TotalReturnPercent,
                    bond.TotalReturnAnnual,
                    bond.Score,
                    bond.ListLevel,
                    bond.Trades,
                    string.IsNullOrEmpty(bond.Rating) ? "\u2014" : (bond.RatingIsEstimated ? "\u2248" + bond.Rating : bond.Rating),
                    bond.TopReason);
            }

            if (top > 6)
            {
                Console.Error.WriteLine("{0}: unexpected TOP count {1}", title, top);
            }
            if (section == BondSection.Corporate)
            {
                ReportFilteredRating(title, bonds, section, "B");
            }
            for (int i = 0; i < topBonds.Count; i++)
            {
                if (topBonds[i].Yield <= 0)
                {
                    Console.Error.WriteLine("{0}: TOP bond with zero yield: {1}", title, topBonds[i].SecId);
                }
            }
            Console.WriteLine();
        }

        private static void ReportFilteredRating(string title, List<Bond> bonds, BondSection section, string group)
        {
            List<Bond> filtered = new List<Bond>();
            for (int i = 0; i < bonds.Count; i++)
            {
                if (string.Equals(RatingScale.Group(bonds[i].Rating), group, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(bonds[i]);
                }
            }

            TopSelectionInfo info = BondAnalyzer.SelectTop(bonds, filtered, section);
            int selected = 0;
            for (int i = 0; i < bonds.Count; i++)
            {
                if (bonds[i].IsTop)
                {
                    selected++;
                }
            }
            Console.WriteLine(
                "{0} filtered by rating {1}: {2} rows, TOP {3}/{4}, median yield {5:N2}% median return {6:N2}%",
                title,
                group,
                filtered.Count,
                selected,
                info.CandidateCount,
                info.MedianYield,
                info.MedianReturn);
            if (selected > Math.Min(6, filtered.Count))
            {
                Console.Error.WriteLine("{0}: filtered TOP count {1} exceeds limit", title, selected);
            }
            Console.WriteLine();
        }

        private static string Shorten(string text, int max)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            if (text.Length <= max)
            {
                return text;
            }
            return text.Substring(0, max - 1) + "\u2026";
        }
    }
}
