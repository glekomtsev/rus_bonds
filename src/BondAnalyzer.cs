using System;
using System.Collections.Generic;
using System.Globalization;

namespace MosBondScreener
{
    internal static class BondAnalyzer
    {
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
                bond.ScoreDetails = "ТОП выбирается по доходности среди бумаг, прошедших фильтры.";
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
        /// TOP is chosen by yield (highest first). Score is not used.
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

            // Верхняя граница отсекает явно ошибочные котировки (доходность
            // в сотни/тысячи процентов), которые иначе засоряли бы ТОП.
            const double MaxTopYield = 100.0;

            List<Bond> pool = new List<Bond>();
            for (int i = 0; i < visible.Count; i++)
            {
                Bond bond = visible[i];
                if (bond.Yield > 0 && bond.Yield <= MaxTopYield && bond.Price > 0)
                {
                    pool.Add(bond);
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

            for (int i = 0; i < pool.Count; i++)
            {
                Bond bond = pool[i];
                // "Балл" показываем как позицию по доходности (0..100), без составного рейтинга.
                double rank = GetRank(yieldRank, bond, 0.5);
                bond.Score = Clamp(100.0 * rank, 0, 100);
                bond.TopReason = BuildTopReason(bond);
                bond.ScoreDetails = BuildTopDetails(bond);
            }

            // Оставляем прежнее деление по кредитному качеству (это не балл),
            // но внутри выбранного уровня сортируем уже по доходности.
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
                ? "ОФЗ · отбор по доходности (без балла)"
                : (investmentGrade.Count > 0
                    ? "Инвестиционный уровень и выше (BB- и выше) · отбор по доходности"
                    : (speculative.Count > 0
                        ? "Спекулятивный уровень (B- и выше) · отбор по доходности"
                        : "Все бумаги из фильтра · отбор по доходности"));

            SortByYield(candidates);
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
            // Именно доходность (пул уже ограничен сверху в SelectTop).
            return Math.Max(bond.Yield, 0);
        }

        private static double ReturnMetric(Bond bond)
        {
            return Math.Min(Math.Max(bond.TotalReturnAnnual, 0), 40.0);
        }

        internal static void SortTopForDisplay(List<Bond> bonds)
        {
            SortByYield(bonds);
        }

        private static void SortByYield(List<Bond> bonds)
        {
            bonds.Sort(delegate(Bond a, Bond b)
            {
                int byYield = b.Yield.CompareTo(a.Yield);
                if (byYield != 0)
                {
                    return byYield;
                }
                int byReturn = b.TotalReturnAnnual.CompareTo(a.TotalReturnAnnual);
                if (byReturn != 0)
                {
                    return byReturn;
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

        private static string BuildTopReason(Bond bond)
        {
            List<string> reasons = new List<string>();

            if (bond.Yield > 0)
            {
                reasons.Add("доходность " + Pct(bond.Yield));
            }
            if (bond.TotalReturnAnnual > 0)
            {
                reasons.Add("полная доходность " + Pct(bond.TotalReturnAnnual) + " годовых");
            }
            if (!string.IsNullOrEmpty(bond.Rating))
            {
                reasons.Add((bond.RatingIsEstimated ? "≈" : string.Empty) + "рейтинг " + bond.Rating);
            }

            if (reasons.Count == 0)
            {
                reasons.Add("подходит под фильтры");
            }
            if (reasons.Count > 3)
            {
                reasons.RemoveRange(3, reasons.Count - 3);
            }
            return string.Join(", ", reasons.ToArray());
        }

        private static string BuildTopDetails(Bond bond)
        {
            string result = "ТОП выбирается по доходности. Балл не используется.\n" +
                            "Текущая доходность: " + Pct(bond.Yield);

            if (bond.TotalReturnAnnual > 0)
            {
                result += "\nПолная доходность: " +
                          Pct(bond.TotalReturnAnnual) + " годовых (" +
                          Pct(bond.TotalReturnPercent) + " за срок)";
            }
            if (bond.Trades > 0)
            {
                result += "\nСделок за день: " + bond.Trades.ToString("N0", Theme.Ru);
            }
            if (bond.VolumeRub > 0)
            {
                result += "\nОбъём: " + bond.VolumeRub.ToString("N0", Theme.Ru) + " ₽";
            }
            result += "\nБалл (позиция по доходности): " + bond.Score.ToString("N1", Theme.Ru) + "/100";
            return result;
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
