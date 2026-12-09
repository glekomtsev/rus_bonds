using System;
using System.Collections.Generic;
using System.Globalization;

namespace MosBondScreener
{
    internal static class BondAnalyzer
    {
        private sealed class TopParts
        {
            public double Safety;
            public double Return;
            public double Yield;
            public double Liquidity;
            public double List;
            public double Weighted;
            public double Penalty;
        }

        public static void Score(List<Bond> bonds, BondSection section)
        {
            if (bonds == null)
            {
                return;
            }

            for (int i = 0; i < bonds.Count; i++)
            {
                Bond bond = bonds[i];
                bond.IsTop = false;
                bond.TopReason = string.Empty;
                bond.Score = 0;
                bond.ScoreDetails = "Оценка рассчитывается по текущему набору фильтров.";
                ComputeHoldReturn(bond);
            }
        }

        /// <summary>
        /// Approximate cash-flow model: buy at the current market price, collect
        /// every remaining coupon and redeem the bond at par on the maturity date.
        /// </summary>
        public static void ComputeHoldReturn(Bond bond)
        {
            if (bond == null)
            {
                return;
            }

            bond.TotalReturnPercent = 0;
            bond.TotalReturnAnnual = 0;
            bond.CouponsLeft = 0;
            bond.MaturityYears = 0;

            if (!bond.MatDate.HasValue || bond.Price <= 0 || bond.FaceValue <= 0)
            {
                return;
            }

            DateTime today = DateTime.Today;
            DateTime maturity = bond.MatDate.Value;
            double days = (maturity - today).TotalDays;
            if (days <= 30)
            {
                return;
            }

            double years = days / 365.25;
            double purchase = bond.Price / 100.0 * bond.FaceValue + Math.Max(0.0, bond.AccruedInt);
            if (purchase <= 0)
            {
                return;
            }

            int period = bond.CouponPeriod > 10 ? bond.CouponPeriod : 365;
            DateTime firstCoupon = bond.NextCoupon.HasValue && bond.NextCoupon.Value > today
                ? bond.NextCoupon.Value
                : today.AddDays(period);

            double couponValue = bond.CouponValue;
            if (couponValue <= 0 && bond.CouponPercent > 0)
            {
                couponValue = bond.CouponPercent / 100.0 * bond.FaceValue * period / 365.25;
            }

            int coupons = 0;
            if (couponValue > 0 && firstCoupon <= maturity)
            {
                DateTime date = firstCoupon;
                while (date <= maturity && coupons < 240)
                {
                    coupons++;
                    date = date.AddDays(period);
                }
            }

            double received = coupons * couponValue + bond.FaceValue;
            double profit = received - purchase;
            bond.MaturityYears = years;
            bond.CouponsLeft = coupons;
            bond.TotalReturnPercent = profit / purchase * 100.0;

            double growth = 1.0 + profit / purchase;
            if (growth > 0)
            {
                bond.TotalReturnAnnual = (Math.Pow(growth, 1.0 / years) - 1.0) * 100.0;
            }
        }

        /// <summary>
        /// Selects at most six TOP bonds from the rows that currently pass the filters.
        /// </summary>
        public static TopSelectionInfo SelectTop(List<Bond> all, List<Bond> visible, BondSection section)
        {
            TopSelectionInfo info = new TopSelectionInfo();
            if (all == null)
            {
                return info;
            }

            for (int i = 0; i < all.Count; i++)
            {
                all[i].IsTop = false;
                all[i].TopReason = string.Empty;
            }

            if (visible == null || visible.Count == 0)
            {
                return info;
            }

            List<Bond> pool = new List<Bond>();
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].Yield > 0 && visible[i].Price > 0)
                {
                    pool.Add(visible[i]);
                }
            }
            if (pool.Count == 0)
            {
                return info;
            }

            info.CandidateCount = pool.Count;
            info.MedianYield = Median(pool, YieldMetric);
            List<Bond> withReturn = new List<Bond>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].TotalReturnAnnual > 0)
                {
                    withReturn.Add(pool[i]);
                }
            }
            info.MedianReturn = withReturn.Count > 0
                ? Median(withReturn, ReturnMetric)
                : info.MedianYield;

            Dictionary<Bond, double> yieldRank = Rank(pool, YieldMetric, true);
            Dictionary<Bond, double> returnRank = Rank(pool, ReturnMetric, true);
            Dictionary<Bond, double> liquidityRank = Rank(pool, LiquidityMetric, true);
            Dictionary<Bond, double> ratingRank = Rank(pool, RatingMetric, true);

            Dictionary<Bond, TopParts> parts = new Dictionary<Bond, TopParts>();
            for (int i = 0; i < pool.Count; i++)
            {
                Bond bond = pool[i];
                TopParts p = new TopParts();

                if (section == BondSection.Ofz)
                {
                    // У ОФЗ один и тот же государственный кредитный риск,
                    // поэтому качество не должно зависеть от рейтингового ранга.
                    p.Safety = 0.85;
                }
                else
                {
                    p.Safety = 0.65 * RatingQuality(bond) + 0.35 * GetRank(ratingRank, bond, 0.25);
                    p.Safety = 0.75 * p.Safety + 0.25 * SpreadQuality(bond, section);
                }
                p.Yield = 0.55 * GetRank(yieldRank, bond, 0.5) + 0.45 * Clamp(bond.Yield / 30.0, 0, 1);
                p.Return = bond.TotalReturnAnnual > 0
                    ? 0.55 * GetRank(returnRank, bond, 0.5) + 0.45 * Clamp(bond.TotalReturnAnnual / 25.0, 0, 1)
                    : 0.45 * p.Yield;
                p.Liquidity = 0.55 * GetRank(liquidityRank, bond, 0.2) +
                              0.45 * (bond.Trades > 0 ? 1.0 : 0.15);
                p.List = ListScore(bond.ListLevel);

                p.Weighted =
                    0.30 * p.Safety +
                    0.28 * p.Return +
                    0.24 * p.Yield +
                    0.12 * p.Liquidity +
                    0.06 * p.List;
                p.Penalty = TopPenalty(bond, section);

                bond.Score = Clamp(100.0 * p.Weighted * p.Penalty, 0, 100);
                bond.ScoreDetails = BuildTopDetails(bond, p);
                bond.TopReason = BuildTopReason(bond, p);
                parts[bond] = p;
            }

            List<Bond> investmentGrade = new List<Bond>();
            List<Bond> speculative = new List<Bond>();
            for (int i = 0; i < pool.Count; i++)
            {
                Bond bond = pool[i];
                bool hasReturn = bond.TotalReturnAnnual > 0;
                if (bond.Trades > 0 && hasReturn)
                {
                    if (bond.RatingRank >= 11)
                    {
                        investmentGrade.Add(bond);
                    }
                    else if (bond.RatingRank >= 8)
                    {
                        speculative.Add(bond);
                    }
                }
            }

            List<Bond> candidates = investmentGrade.Count > 0
                ? investmentGrade
                : (speculative.Count > 0 ? speculative : pool);
            info.SafetyLevel = section == BondSection.Ofz
                ? "\u041e\u0424\u0417 \u00b7 \u0433\u043e\u0441\u0443\u0434\u0430\u0440\u0441\u0442\u0432\u0435\u043d\u043d\u044b\u0439 \u043a\u0440\u0435\u0434\u0438\u0442\u043d\u044b\u0439 \u0440\u0438\u0441\u043a"
                : (investmentGrade.Count > 0
                    ? "\u0418\u043d\u0432\u0435\u0441\u0442\u0438\u0446\u0438\u043e\u043d\u043d\u044b\u0439 \u0443\u0440\u043e\u0432\u0435\u043d\u044c \u0438 \u0432\u044b\u0448\u0435 (BB-\u0438 \u0432\u044b\u0448\u0435)"
                    : (speculative.Count > 0
                        ? "\u0421\u043f\u0435\u043a\u0443\u043b\u0430\u0442\u0438\u0432\u043d\u044b\u0439 \u0443\u0440\u043e\u0432\u0435\u043d\u044c (B-\u0438 \u0432\u044b\u0448\u0435)"
                        : "\u0412\u0441\u0435 \u0431\u0443\u043c\u0430\u0433\u0438 \u0438\u0437 \u0444\u0438\u043b\u044c\u0442\u0440\u0430"));

            SortByScore(candidates);
            int take = Math.Min(6, candidates.Count);
            for (int i = 0; i < take; i++)
            {
                candidates[i].IsTop = true;
            }
            info.SelectedCount = take;
            return info;
        }

        private static double YieldMetric(Bond bond)
        {
            return Math.Min(Math.Max(bond.Yield, 0), 35.0);
        }

        private static double LiquidityMetric(Bond bond)
        {
            double volume = Math.Max(bond.VolumeRub, 0);
            double trades = Math.Max(bond.Trades, 0);
            return Math.Log(1.0 + volume) + 0.25 * Math.Log(1.0 + trades);
        }

        private static double RatingMetric(Bond bond)
        {
            return bond.RatingRank;
        }

        private static double ReturnMetric(Bond bond)
        {
            return Math.Min(Math.Max(bond.TotalReturnAnnual, 0), 40.0);
        }

        private static double RatingQuality(Bond bond)
        {
            if (bond.Section == BondSection.Ofz)
            {
                return 0.85;
            }
            if (bond.RatingRank <= 0)
            {
                return 0.12;
            }

            double quality = Clamp(bond.RatingRank / 18.0, 0.15, 1.0);
            if (bond.RatingIsEstimated)
            {
                quality *= 0.90;
            }
            return quality;
        }

        private static double SpreadQuality(Bond bond, BondSection section)
        {
            if (section == BondSection.Ofz)
            {
                return 0.85;
            }
            if (bond.ZSpread <= 0)
            {
                return 0.55;
            }
            return Clamp(1.0 - bond.ZSpread / 30.0, 0, 1);
        }

        private static double ListScore(int listLevel)
        {
            if (listLevel == 1)
            {
                return 1.0;
            }
            if (listLevel == 2)
            {
                return 0.62;
            }
            if (listLevel == 3)
            {
                return 0.32;
            }
            return 0.50;
        }

        private static double TopPenalty(Bond bond, BondSection section)
        {
            double penalty = 1.0;

            if (bond.Trades == 0)
            {
                penalty *= 0.75;
            }
            else if (bond.Trades < 5)
            {
                penalty *= 0.92;
            }
            if (bond.Yield > 35)
            {
                penalty *= 0.90;
            }
            if (bond.Yield > 60)
            {
                penalty *= 0.70;
            }
            if (section == BondSection.Corporate && bond.ZSpread > 0)
            {
                if (bond.ZSpread > 25)
                {
                    penalty *= 0.90;
                }
                if (bond.ZSpread > 50)
                {
                    penalty *= 0.75;
                }
            }
            if (bond.ListLevel == 3)
            {
                penalty *= 0.90;
            }
            if (bond.MaturityYears <= 0 || bond.MaturityYears > 15)
            {
                penalty *= 0.88;
            }
            if (bond.RatingRank > 0 && bond.RatingRank < 8)
            {
                penalty *= 0.90;
            }
            if (section == BondSection.Corporate && bond.RatingRank == 0)
            {
                penalty *= 0.85;
            }
            if (bond.RatingIsEstimated)
            {
                penalty *= 0.95;
            }

            return penalty;
        }

        internal static void SortTopForDisplay(List<Bond> bonds)
        {
            SortByScore(bonds);
        }

        private static void SortByScore(List<Bond> bonds)
        {
            bonds.Sort(delegate(Bond a, Bond b)
            {
                int byScore = b.Score.CompareTo(a.Score);
                if (byScore != 0)
                {
                    return byScore;
                }
                return string.Compare(a.SecId, b.SecId, StringComparison.Ordinal);
            });
        }

        private static double Median(List<Bond> bonds, Func<Bond, double> selector)
        {
            if (bonds.Count == 0)
            {
                return 0;
            }

            List<double> values = new List<double>();
            for (int i = 0; i < bonds.Count; i++)
            {
                values.Add(selector(bonds[i]));
            }
            values.Sort();

            int middle = values.Count / 2;
            return values.Count % 2 == 1
                ? values[middle]
                : (values[middle - 1] + values[middle]) / 2.0;
        }

        private static Dictionary<Bond, double> Rank(List<Bond> list, Func<Bond, double> selector, bool higherIsBetter)
        {
            Dictionary<Bond, double> result = new Dictionary<Bond, double>();
            List<KeyValuePair<Bond, double>> values = new List<KeyValuePair<Bond, double>>();

            for (int i = 0; i < list.Count; i++)
            {
                double value = selector(list[i]);
                if (!double.IsNaN(value) && !double.IsInfinity(value))
                {
                    values.Add(new KeyValuePair<Bond, double>(list[i], value));
                }
            }

            values.Sort(delegate(KeyValuePair<Bond, double> a, KeyValuePair<Bond, double> b)
            {
                return a.Value.CompareTo(b.Value);
            });

            int count = values.Count;
            int index = 0;
            while (index < count)
            {
                // Одинаковые значения должны получать одинаковый ранг,
                // иначе порядок бумаг в списке влияет на балл.
                int last = index;
                while (last + 1 < count && values[last + 1].Value.Equals(values[index].Value))
                {
                    last++;
                }

                double middle = (index + last) / 2.0;
                double percentile = count <= 1 ? 1.0 : middle / (double)(count - 1);
                double value = higherIsBetter ? percentile : 1.0 - percentile;
                for (int k = index; k <= last; k++)
                {
                    result[values[k].Key] = value;
                }
                index = last + 1;
            }

            return result;
        }

        private static double GetRank(Dictionary<Bond, double> ranks, Bond bond, double fallback)
        {
            double value;
            if (ranks.TryGetValue(bond, out value))
            {
                return value;
            }
            return fallback;
        }

        public static void AssignRatings(List<Bond> bonds, BondSection section)
        {
            if (bonds == null)
            {
                return;
            }

            for (int i = 0; i < bonds.Count; i++)
            {
                Bond bond = bonds[i];
                string official = bond.RatingIsEstimated
                    ? string.Empty
                    : RatingScale.Normalize(bond.Rating);
                if (official.Length > 0)
                {
                    bond.Rating = official;
                    bond.RatingIsEstimated = false;
                    bond.RatingRank = RatingScale.Rank(official);
                    if (string.IsNullOrEmpty(bond.RatingNote))
                    {
                        bond.RatingNote = "Рейтинг эмитента по данным MOEX ISS";
                    }
                    continue;
                }

                bond.Rating = string.Empty;
                bond.RatingRank = 0;
                bond.RatingIsEstimated = false;

                if (section != BondSection.Corporate)
                {
                    bond.RatingNote = string.Empty;
                    continue;
                }

                string estimated = RatingScale.Estimate(bond.ZSpread, bond.Yield);
                if (estimated.Length == 0)
                {
                    bond.RatingNote = "Нет данных для расчёта рейтинга";
                    continue;
                }

                bond.Rating = estimated;
                bond.RatingIsEstimated = true;
                bond.RatingRank = RatingScale.Rank(estimated);
                if (bond.ZSpread > 0)
                {
                    bond.RatingNote = "Расчётная оценка по Z-спреду " +
                                      bond.ZSpread.ToString("N2", Theme.Ru) + "%";
                }
                else
                {
                    bond.RatingNote = "Расчётная оценка по доходности " +
                                      bond.Yield.ToString("N2", Theme.Ru) + "%";
                }
            }
        }

        private static string BuildTopReason(Bond bond, TopParts p)
        {
            List<string> reasons = new List<string>();

            if (!string.IsNullOrEmpty(bond.Rating))
            {
                reasons.Add((bond.RatingIsEstimated ? "\u2248" : string.Empty) +
                            "\u0440\u0435\u0439\u0442\u0438\u043d\u0433 " + bond.Rating);
            }
            if (bond.TotalReturnAnnual > 0)
            {
                reasons.Add("\u043f\u043e\u043b\u043d\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c " +
                            Pct(bond.TotalReturnAnnual) + " \u0433\u043e\u0434\u043e\u0432\u044b\u0445");
            }
            if (bond.Yield > 0)
            {
                reasons.Add("\u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c " + Pct(bond.Yield));
            }
            if (p.Safety >= 0.65)
            {
                reasons.Add("\u043a\u0430\u0447\u0435\u0441\u0442\u0432\u043e \u0432\u044b\u0448\u0435 \u0441\u0440\u0435\u0434\u043d\u0435\u0433\u043e");
            }
            if (p.Liquidity >= 0.70)
            {
                reasons.Add("\u043b\u0438\u043a\u0432\u0438\u0434\u043d\u043e\u0441\u0442\u044c");
            }

            if (reasons.Count == 0)
            {
                reasons.Add("\u0441\u0431\u0430\u043b\u0430\u043d\u0441\u0438\u0440\u043e\u0432\u0430\u043d\u043d\u044b\u0439 \u043f\u0440\u043e\u0444\u0438\u043b\u044c");
            }
            if (reasons.Count > 3)
            {
                reasons.RemoveRange(3, reasons.Count - 3);
            }
            return string.Join(", ", reasons.ToArray());
        }

        private static string BuildTopDetails(Bond bond, TopParts p)
        {
            string result =
                "\u041a\u0430\u0447\u0435\u0441\u0442\u0432\u043e (\u0440\u0435\u0439\u0442\u0438\u043d\u0433/\u0441\u043f\u0440\u0435\u0434): " + Percent(p.Safety) + "\n" +
                "\u0414\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c \u0434\u043e \u043f\u043e\u0433\u0430\u0448\u0435\u043d\u0438\u044f: " + Percent(p.Return) + "\n" +
                "\u0422\u0435\u043a\u0443\u0449\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: " + Percent(p.Yield) + "\n" +
                "\u041b\u0438\u043a\u0432\u0438\u0434\u043d\u043e\u0441\u0442\u044c: " + Percent(p.Liquidity) + "\n" +
                "\u041b\u0438\u0441\u0442\u0438\u043d\u0433: " + Percent(p.List) + "\n" +
                "\u0418\u0442\u043e\u0433: " + bond.Score.ToString("N1", Theme.Ru) + "/100";

            if (p.Penalty < 0.999)
            {
                result += "\n\u041f\u043e\u043f\u0440\u0430\u0432\u043a\u0430 \u0437\u0430 \u0440\u0438\u0441\u043a: x" +
                          p.Penalty.ToString("N2", Theme.Ru);
            }
            if (bond.TotalReturnAnnual > 0)
            {
                result += "\n\u041f\u043e\u043b\u043d\u0430\u044f \u0434\u043e\u0445\u043e\u0434\u043d\u043e\u0441\u0442\u044c: " +
                          Pct(bond.TotalReturnAnnual) + " \u0433\u043e\u0434\u043e\u0432\u044b\u0445 (" +
                          Pct(bond.TotalReturnPercent) + " \u0437\u0430 \u0441\u0440\u043e\u043a)";
            }
            return result;
        }

        private static string Percent(double value)
        {
            return (value * 100.0).ToString("N0", Theme.Ru) + "/100";
        }

        internal static string Pct(double value)
        {
            return value.ToString("N2", Theme.Ru) + "%";
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }
    }
}
