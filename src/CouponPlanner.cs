using System;
using System.Collections.Generic;
using System.Globalization;

namespace MosBondScreener
{
    internal sealed class CouponAlternative
    {
        public Bond Bond { get; set; }
        public double Yield { get; set; }
        public double Price { get; set; }
        public double LotPrice { get; set; }
        public double CouponPerLot { get; set; }
        public string MonthsText { get; set; }
        public double YieldDelta { get; set; }
        public int MonthsCovered { get; set; }
        public string Reason { get; set; }

        public CouponAlternative()
        {
            MonthsText = string.Empty;
            Reason = string.Empty;
        }
    }

    internal sealed class CouponPlanItem
    {
        public Bond Bond { get; set; }
        public string MonthsText { get; set; }
        public double LotPrice { get; set; }
        public double CouponPerLot { get; set; }
        public int PaymentsPerYear { get; set; }
        public int Quantity { get; set; }
        public double Cost { get; set; }
        public double AnnualCoupon { get; set; }
        public double SharePercent { get; set; }
        public double Yield { get; set; }
        public string Reason { get; set; }
        public List<CouponAlternative> Alternatives { get; set; }

        public CouponPlanItem()
        {
            MonthsText = string.Empty;
            PaymentsPerYear = 0;
            Reason = string.Empty;
            Alternatives = new List<CouponAlternative>();
        }
    }

    internal sealed class CouponPlan
    {
        public List<CouponPlanItem> Items { get; set; }
        public double[] Monthly { get; set; }
        public bool Complete { get; set; }
        public double Spent { get; set; }
        public double Leftover { get; set; }
        public double AnnualIncome { get; set; }
        public double AverageMonthly { get; set; }
        public double MinMonthly { get; set; }
        public double MaxMonthly { get; set; }
        public double MinBudget { get; set; }
        public string Warning { get; set; }

        public CouponPlan()
        {
            Items = new List<CouponPlanItem>();
            Monthly = new double[12];
            Warning = string.Empty;
        }
    }

    internal static class CouponPlanner
    {
        private sealed class Candidate
        {
            public Bond Bond;
            public double[] Coupons;
            public double[] UnitCoupons;
            public double UnitCost;
            public int BondsPerUnit;
            public int Units;
            public double CouponPerBond;
            public double YieldScore;
            public double Yield;
            public double ReturnAnnual;
            public DateTime FirstCoupon;
            public int MonthsCovered;
            public int[] MonthSet;
        }

        private const int MaxSelected = 6;
        private const int ShortlistSize = 40;
        private const int MaxAllocationSteps = 240;
        private const int HorizonMonths = 12;
        private const int MaxAlternatives = 4;

        private static readonly string[] MonthTitles = new string[]
        {
            "Янв", "Фев", "Мар", "Апр", "Май", "Июн",
            "Июл", "Авг", "Сен", "Окт", "Ноя", "Дек"
        };

        private static readonly string[] MonthShorts = new string[]
        {
            "янв", "фев", "мар", "апр", "май", "июн",
            "июл", "авг", "сен", "окт", "ноя", "дек"
        };

        public static string MonthNameTitle(int month)
        {
            int index = ((month - 1) % 12 + 12) % 12;
            return MonthTitles[index];
        }

        public static string MonthNameShort(int month)
        {
            int index = ((month - 1) % 12 + 12) % 12;
            return MonthShorts[index];
        }

        public static CouponPlan BuildPlan(List<Bond> bonds, double budget)
        {
            CouponPlan plan = new CouponPlan();

            if (bonds == null || bonds.Count == 0)
            {
                plan.Warning = "Данные ОФЗ ещё не загружены.";
                return plan;
            }
            if (budget <= 0)
            {
                plan.Warning = "Введите сумму инвестиций.";
                return plan;
            }

            DateTime today = DateTime.Today;
            DateTime start = new DateTime(today.Year, today.Month, 1);
            DateTime horizonEnd = start.AddMonths(HorizonMonths);

            List<Candidate> pool = BuildCandidates(bonds, start, horizonEnd);
            if (pool.Count == 0)
            {
                plan.Warning = "РќРµС‚ РїРѕРґС…РѕРґСЏС‰РёС… РћР¤Р— СЃ РёР·РІРµСЃС‚РЅС‹РјРё РєСѓРїРѕРЅР°РјРё Рё С†РµРЅРѕР№ РїРѕРіР°С€РµРЅРёСЏ.";
                return plan;
            }

            NormalizeScores(pool);

            // Для ежемесячных выплат лучше всего 6 полугодовых ОФЗ (2 выплаты за 12 мес.).
            List<Candidate> semiAnnual = new List<Candidate>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].MonthsCovered == 2)
                {
                    semiAnnual.Add(pool[i]);
                }
            }

            List<Candidate> selected = null;
            if (semiAnnual.Count >= 6)
            {
                List<Candidate> shortlistSemi = Shortlist(semiAnnual);
                selected = Select(shortlistSemi);
            }

            if (selected == null || selected.Count < 6 || !CoversAllMonths(selected))
            {
                List<Candidate> shortlist = Shortlist(pool);
                List<Candidate> fallback = Select(shortlist);
                if (selected == null || !CoversAllMonths(selected))
                {
                    selected = fallback;
                }
            }

            if (selected.Count == 0)
            {
                plan.Warning = "Не удалось подобрать ОФЗ по текущим данным.";
                return plan;
            }

            Allocate(selected, budget);
            FillPlan(plan, selected, pool, start, budget);
            return plan;
        }

        private static List<Candidate> BuildCandidates(List<Bond> bonds, DateTime start, DateTime horizonEnd)
        {
            List<Candidate> result = new List<Candidate>();
            DateTime today = DateTime.Today;

            for (int i = 0; i < bonds.Count; i++)
            {
                Bond bond = bonds[i];
                if (bond == null || bond.Section != BondSection.Ofz)
                {
                    continue;
                }
                if (bond.IsAmortizing || bond.Price <= 0 || bond.FaceValue <= 0)
                {
                    continue;
                }
                if (bond.MatDate.HasValue && bond.MatDate.Value.Date <= horizonEnd.Date)
                {
                    continue;
                }
                if (bond.Yield <= 0 && bond.TotalReturnAnnual <= 0)
                {
                    continue;
                }

                string type = Theme.ShortBondType(bond.BondTypeFull);
                if (string.Equals(type, "Флоатер", StringComparison.Ordinal) ||
                    string.Equals(type, "Линкер", StringComparison.Ordinal) ||
                    string.Equals(type, "Дисконт", StringComparison.Ordinal))
                {
                    continue;
                }

                double coupon = bond.CouponValue;
                if (coupon <= 0 && bond.CouponPercent > 0)
                {
                    int period = bond.CouponPeriod > 10 ? bond.CouponPeriod : 365;
                    coupon = bond.CouponPercent / 100.0 * bond.FaceValue * period / 365.25;
                }
                if (coupon <= 0)
                {
                    continue;
                }

                DateTime firstCoupon;
                double[] coupons = BuildCouponVector(bond, coupon, today, horizonEnd, out firstCoupon);
                if (Sum(coupons) <= 0 || firstCoupon == DateTime.MinValue)
                {
                    continue;
                }

                int bondsPerUnit = Math.Max(1, bond.LotSize);
                double costPerBond = bond.Price / 100.0 * bond.FaceValue + Math.Max(0.0, bond.AccruedInt);
                if (costPerBond <= 0)
                {
                    continue;
                }

                Candidate candidate = new Candidate();
                candidate.Bond = bond;
                candidate.Coupons = coupons;
                candidate.UnitCoupons = new double[HorizonMonths];
                for (int m = 0; m < HorizonMonths; m++)
                {
                    candidate.UnitCoupons[m] = coupons[m] * bondsPerUnit;
                }
                candidate.UnitCost = costPerBond * bondsPerUnit;
                candidate.BondsPerUnit = bondsPerUnit;
                candidate.CouponPerBond = coupon;
                candidate.Yield = bond.Yield > 0 ? bond.Yield : Math.Max(0.0, bond.TotalReturnAnnual);
                candidate.ReturnAnnual = bond.TotalReturnAnnual > 0 ? bond.TotalReturnAnnual : candidate.Yield;
                candidate.FirstCoupon = firstCoupon;
                candidate.MonthSet = BuildMonthSet(coupons);
                candidate.MonthsCovered = candidate.MonthSet.Length;
                result.Add(candidate);
            }

            return result;
        }

        private static double[] BuildCouponVector(
            Bond bond,
            double coupon,
            DateTime today,
            DateTime horizonEnd,
            out DateTime firstCoupon)
        {
            double[] vector = new double[HorizonMonths];
            firstCoupon = DateTime.MinValue;

            int period = bond.CouponPeriod > 10 ? bond.CouponPeriod : 365;
            DateTime date = bond.NextCoupon.HasValue && bond.NextCoupon.Value.Date > today.Date
                ? bond.NextCoupon.Value.Date
                : today.Date.AddDays(period);

            if (bond.MatDate.HasValue && date > bond.MatDate.Value.Date)
            {
                return vector;
            }

            int guard = 0;
            while (date < horizonEnd && guard++ < 240)
            {
                if (bond.MatDate.HasValue && date > bond.MatDate.Value.Date)
                {
                    break;
                }

                int month = MonthOffset(date, today);
                if (month >= 0 && month < HorizonMonths)
                {
                    if (firstCoupon == DateTime.MinValue)
                    {
                        firstCoupon = date;
                    }
                    vector[month] += coupon;
                }

                date = date.AddDays(period);
            }

            return vector;
        }

        private static int[] BuildMonthSet(double[] coupons)
        {
            List<int> months = new List<int>();
            for (int i = 0; i < coupons.Length; i++)
            {
                if (coupons[i] > 0)
                {
                    months.Add(i);
                }
            }
            return months.ToArray();
        }

        private static void NormalizeScores(List<Candidate> pool)
        {
            double minYield = double.MaxValue;
            double maxYield = double.MinValue;

            for (int i = 0; i < pool.Count; i++)
            {
                Candidate c = pool[i];
                if (c.Yield < minYield) minYield = c.Yield;
                if (c.Yield > maxYield) maxYield = c.Yield;
            }

            for (int i = 0; i < pool.Count; i++)
            {
                Candidate c = pool[i];
                // Во время подбора важна только доходность. Никакой
                // сводный "балл" здесь не считается, чтобы он не влиял на выбор.
                c.YieldScore = RangeScore(c.Yield, minYield, maxYield);
            }
        }

        private static double RangeScore(double value, double min, double max)
        {
            if (max <= min)
            {
                return 0.5;
            }
            double score = (value - min) / (max - min);
            if (score < 0) score = 0;
            if (score > 1) score = 1;
            return score;
        }

        private static List<Candidate> Shortlist(List<Candidate> pool)
        {
            List<Candidate> sorted = new List<Candidate>(pool);
            sorted.Sort(delegate(Candidate a, Candidate b)
            {
                int byYield = b.Yield.CompareTo(a.Yield);
                if (byYield != 0) return byYield;
                int byReturn = b.ReturnAnnual.CompareTo(a.ReturnAnnual);
                if (byReturn != 0) return byReturn;
                return b.MonthsCovered.CompareTo(a.MonthsCovered);
            });

            int take = Math.Min(ShortlistSize, sorted.Count);
            List<Candidate> result = new List<Candidate>();
            for (int i = 0; i < take; i++)
            {
                result.Add(sorted[i]);
            }
            return result;
        }
        private static List<Candidate> Select(List<Candidate> shortlist)
        {
            List<Candidate> selected = new List<Candidate>();
            int[] counts = new int[HorizonMonths];

            while (selected.Count < MaxSelected)
            {
                Candidate best = null;
                double bestScore = double.NegativeInfinity;

                for (int i = 0; i < shortlist.Count; i++)
                {
                    Candidate c = shortlist[i];
                    if (IsSelected(selected, c))
                    {
                        continue;
                    }

                    int coveredAfter = CoveredAfterAdd(counts, c.MonthSet);
                    double spreadAfter = SpreadAfterAdd(counts, c.MonthSet);
                    double balance = 1.0 / (1.0 + spreadAfter / HorizonMonths);

                                                            // Главное - покрыть 12 месяцев; при равном покрытии берём самый доходный ОФЗ.
                    // Предпочитаем полугодовые (2 выплаты за 12 мес.) - 6 бумаг дают ровно 12 месяцев.
                    double cadenceBonus = (c.MonthsCovered == 2) ? 1.0 : 0.0;
                    // Балл бумаги (вкладка ОФЗ) намеренно НЕ участвует в выборе:
                    // решают покрытие месяцев, частота выплат и доходность.
                    double score = 100.0 * coveredAfter +
                                   20.0 * cadenceBonus +
                                   10.0 * c.YieldScore +
                                   0.5 * balance;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }

                if (best == null)
                {
                    break;
                }

                selected.Add(best);
                for (int i = 0; i < best.MonthSet.Length; i++)
                {
                    counts[best.MonthSet[i]]++;
                }
            }

            return selected;
        }

        private static bool CoversAllMonths(List<Candidate> selected)
        {
            if (selected == null)
            {
                return false;
            }
            bool[] covered = new bool[HorizonMonths];
            for (int i = 0; i < selected.Count; i++)
            {
                Candidate c = selected[i];
                if (c == null || c.MonthSet == null)
                {
                    continue;
                }
                for (int m = 0; m < c.MonthSet.Length; m++)
                {
                    int month = c.MonthSet[m];
                    if (month >= 0 && month < HorizonMonths)
                    {
                        covered[month] = true;
                    }
                }
            }
            for (int i = 0; i < covered.Length; i++)
            {
                if (!covered[i])
                {
                    return false;
                }
            }
            return true;
        }
        private static bool IsSelected(List<Candidate> selected, Candidate candidate)
        {
            for (int i = 0; i < selected.Count; i++)
            {
                if (ReferenceEquals(selected[i], candidate))
                {
                    return true;
                }
            }
            return false;
        }

        private static int CoveredAfterAdd(int[] counts, int[] months)
        {
            bool[] covered = new bool[counts.Length];
            int result = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    covered[i] = true;
                    result++;
                }
            }
            for (int i = 0; i < months.Length; i++)
            {
                int m = months[i];
                if (m >= 0 && m < covered.Length && !covered[m])
                {
                    covered[m] = true;
                    result++;
                }
            }
            return result;
        }

        private static double SpreadAfterAdd(int[] counts, int[] months)
        {
            int sum = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                sum += counts[i];
            }
            for (int i = 0; i < months.Length; i++)
            {
                sum++;
            }
            double mean = (double)sum / counts.Length;
            double result = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                int value = counts[i];
                for (int m = 0; m < months.Length; m++)
                {
                    if (months[m] == i)
                    {
                        value++;
                    }
                }
                double diff = value - mean;
                result += diff * diff;
            }
            return result;
        }

        private static void Allocate(List<Candidate> selected, double budget)
        {
            int count = selected.Count;
            double[] monthly = new double[HorizonMonths];
            bool[] payable = new bool[HorizonMonths];
            double remaining = budget;

            for (int i = 0; i < count; i++)
            {
                selected[i].Units = 0;
                for (int m = 0; m < HorizonMonths; m++)
                {
                    if (selected[i].UnitCoupons[m] > 1e-9)
                    {
                        payable[m] = true;
                    }
                }
            }

            // Сначала покупаем по одному лоту каждой бумаги, чтобы в плане
            // были все 6 ОФЗ, затем выравниваем месяцы выплат.
            for (int i = 0; i < count; i++)
            {
                Candidate c = selected[i];
                if (remaining + 1e-6 >= c.UnitCost)
                {
                    c.Units = 1;
                    remaining -= c.UnitCost;
                    AddUnits(monthly, c.UnitCoupons, 1);
                }
            }

            int guard = 0;
            while (remaining > 1e-6 && guard++ < 20000)
            {
                int monthIndex = LowestPayableMonth(selected, monthly, payable, remaining);
                if (monthIndex < 0)
                {
                    break;
                }

                double minValue = monthly[monthIndex];
                double maxPayable = 0;
                for (int m = 0; m < HorizonMonths; m++)
                {
                    if (payable[m] && monthly[m] > maxPayable)
                    {
                        maxPayable = monthly[m];
                    }
                }

                bool balanced = (maxPayable - minValue) <= Math.Max(1.0, maxPayable * 1e-6);
                if (balanced && maxPayable > 1e-6)
                {
                    break;
                }

                int bestIndex = BestPayer(selected, monthIndex, remaining);
                if (bestIndex < 0)
                {
                    break;
                }

                Candidate chosen = selected[bestIndex];
                double perLot = chosen.UnitCoupons[monthIndex];
                if (perLot <= 1e-9)
                {
                    break;
                }

                double nextValue = double.MaxValue;
                for (int m = 0; m < HorizonMonths; m++)
                {
                    if (!payable[m])
                    {
                        continue;
                    }
                    if (monthly[m] > minValue + 1e-9 && monthly[m] < nextValue)
                    {
                        nextValue = monthly[m];
                    }
                }

                double raise = nextValue == double.MaxValue ? 0 : nextValue - minValue;
                int lots = raise > 1e-9
                    ? (int)Math.Ceiling(raise / perLot)
                    : 1;
                if (lots < 1)
                {
                    lots = 1;
                }

                int affordable = (int)Math.Floor((remaining + 1e-6) / chosen.UnitCost);
                int block = Math.Min(lots, affordable);
                if (block <= 0)
                {
                    break;
                }

                chosen.Units += block;
                remaining -= block * chosen.UnitCost;
                AddUnits(monthly, chosen.UnitCoupons, block);
            }

            // Остаток бюджета распределяем пропорционально: все месяцы
            // растут в одинаковой пропорции, поэтому баланс сохраняется.
            for (int pass = 0; pass < 4 && remaining > 1e-6; pass++)
            {
                double funded = 0;
                for (int i = 0; i < count; i++)
                {
                    funded += selected[i].Units * selected[i].UnitCost;
                }
                if (funded <= 1e-6)
                {
                    break;
                }

                double scale = (funded + remaining) / funded;
                bool added = false;
                for (int i = 0; i < count; i++)
                {
                    Candidate c = selected[i];
                    if (c.Units <= 0)
                    {
                        continue;
                    }

                    int extra = (int)Math.Floor(c.Units * (scale - 1.0) + 1e-9);
                    if (extra <= 0)
                    {
                        continue;
                    }

                    int affordable = (int)Math.Floor((remaining + 1e-6) / c.UnitCost);
                    if (extra > affordable)
                    {
                        extra = affordable;
                    }
                    if (extra <= 0)
                    {
                        continue;
                    }

                    c.Units += extra;
                    remaining -= extra * c.UnitCost;
                    added = true;
                }

                if (!added)
                {
                    break;
                }
            }

            // Небольшой остаток вкладываем в бумаги с лучшим купоном на рубль.
            for (int step = 0; step < MaxAllocationSteps && remaining > 1e-6; step++)
            {
                int bestIndex = -1;
                double bestRate = -1;
                for (int i = 0; i < count; i++)
                {
                    Candidate c = selected[i];
                    if (c.UnitCost > remaining + 1e-6)
                    {
                        continue;
                    }
                    double rate = Sum(c.UnitCoupons) / c.UnitCost;
                    if (rate > bestRate)
                    {
                        bestRate = rate;
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                {
                    break;
                }

                Candidate best = selected[bestIndex];
                best.Units += 1;
                remaining -= best.UnitCost;
            }
        }

        private static int LowestPayableMonth(
            List<Candidate> selected,
            double[] monthly,
            bool[] payable,
            double remaining)
        {
            int result = -1;
            double best = double.MaxValue;
            for (int m = 0; m < HorizonMonths; m++)
            {
                if (!payable[m] || monthly[m] >= best - 1e-9)
                {
                    continue;
                }
                if (!HasAffordablePayer(selected, m, remaining))
                {
                    continue;
                }
                best = monthly[m];
                result = m;
            }
            return result;
        }

        private static bool HasAffordablePayer(List<Candidate> selected, int month, double remaining)
        {
            for (int i = 0; i < selected.Count; i++)
            {
                if (selected[i].UnitCoupons[month] > 1e-9 &&
                    selected[i].UnitCost <= remaining + 1e-6)
                {
                    return true;
                }
            }
            return false;
        }

        private static int BestPayer(List<Candidate> selected, int month, double remaining)
        {
            int best = -1;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < selected.Count; i++)
            {
                Candidate c = selected[i];
                double add = c.UnitCoupons[month];
                if (add <= 1e-9 || c.UnitCost > remaining + 1e-6)
                {
                    continue;
                }

                // Распределение лотов тоже не зависит от балла бумаги.
                double score = add / c.UnitCost;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            return best;
        }

        private static void AddUnits(double[] target, double[] unit, int units)
        {
            for (int i = 0; i < target.Length; i++)
            {
                target[i] += unit[i] * units;
            }
        }

        private static double Sum(double[] values)
        {
            double result = 0;
            for (int i = 0; i < values.Length; i++)
            {
                result += values[i];
            }
            return result;
        }

        private static void FillPlan(
            CouponPlan plan,
            List<Candidate> selected,
            List<Candidate> pool,
            DateTime start,
            double budget)
        {
            int candidateCount = pool == null ? 0 : pool.Count;
            double[] rolling = new double[HorizonMonths];
            double spent = 0;
            double minBudget = 0;

            for (int i = 0; i < selected.Count; i++)
            {
                Candidate c = selected[i];
                CouponPlanItem item = new CouponPlanItem();
                item.Bond = c.Bond;
                item.Quantity = c.Units;
                item.LotPrice = c.UnitCost;
                item.CouponPerLot = c.CouponPerBond * c.BondsPerUnit;
                item.PaymentsPerYear = c.Bond.CouponPeriod > 10
                    ? Math.Max(1, (int)Math.Round(365.25 / c.Bond.CouponPeriod))
                    : 2;
                item.Cost = c.Units * c.UnitCost;
                item.AnnualCoupon = Sum(c.UnitCoupons) * c.Units;
                item.MonthsText = MonthsText(c.MonthSet, start);
                item.Yield = c.Yield;
                item.Alternatives = BuildAlternatives(c, selected, pool, start);
                item.Reason = BuildSelectionReason(c, item.Alternatives);

                for (int m = 0; m < HorizonMonths; m++)
                {
                    rolling[m] += c.UnitCoupons[m] * c.Units;
                }

                spent += item.Cost;
                minBudget += c.UnitCost;
                if (item.Quantity > 0)
                {
                    plan.Items.Add(item);
                }
            }

            double total = Sum(rolling);
            for (int m = 0; m < HorizonMonths; m++)
            {
                int calendarMonth = ((start.Month - 1) + m) % 12;
                plan.Monthly[calendarMonth] += rolling[m];
            }

            double min = double.MaxValue;
            double max = double.MinValue;
            int covered = 0;
            for (int m = 0; m < 12; m++)
            {
                if (plan.Monthly[m] > 0.0001)
                {
                    covered++;
                }
                if (plan.Monthly[m] < min) min = plan.Monthly[m];
                if (plan.Monthly[m] > max) max = plan.Monthly[m];
            }

            plan.Complete = covered == 12;
            plan.Spent = spent;
            plan.Leftover = Math.Max(0.0, budget - spent);
            plan.AnnualIncome = total;
            plan.AverageMonthly = total / 12.0;
            plan.MinMonthly = min == double.MaxValue ? 0 : min;
            plan.MaxMonthly = max == double.MinValue ? 0 : max;
            plan.MinBudget = minBudget;

            for (int i = 0; i < plan.Items.Count; i++)
            {
                plan.Items[i].SharePercent = spent > 0 ? plan.Items[i].Cost / spent * 100.0 : 0;
            }

            if (plan.Items.Count == 0)
            {
                plan.Warning = "На введённую сумму не удаётся купить ни одного лота ОФЗ.";
            }
            else if (plan.Items.Count < MaxSelected)
            {
                if (selected.Count < MaxSelected)
                {
                    plan.Warning = "Подобрано " + plan.Items.Count.ToString(CultureInfo.InvariantCulture) +
                                   " из 6 ОФЗ: не хватает подходящих бумаг.";
                }
                else
                {
                    plan.Warning = "На сумму хватает только на " +
                                   plan.Items.Count.ToString(CultureInfo.InvariantCulture) +
                                   " из 6 ОФЗ. Для всех шести нужно минимум " +
                                   Theme.FormatMoney(minBudget, "RUB") + ".";
                }
            }
            else if (!plan.Complete)
            {
                plan.Warning = "Не все 12 месяцев покрыты купонами: у доступных ОФЗ совпадают месяцы выплат.";
            }
            else
            {
                plan.Warning = string.Empty;
            }

            if (candidateCount < MaxSelected && plan.Warning.Length == 0)
            {
                plan.Warning = "Доступно только " + candidateCount.ToString(CultureInfo.InvariantCulture) + " подходящих ОФЗ.";
            }
        }

        private static string MonthsText(int[] months, DateTime start)
        {
            if (months == null || months.Length == 0)
            {
                return "—";
            }

            List<string> result = new List<string>();
            for (int i = 0; i < months.Length; i++)
            {
                int calendarMonth = ((start.Month - 1) + months[i]) % 12 + 1;
                result.Add(MonthNameShort(calendarMonth));
            }
            return string.Join(", ", result.ToArray());
        }

        /// <summary>
        /// Подбирает альтернативы к выбранной бумаге: другие ОФЗ, которые дают
        /// выплаты в те же месяцы. Сортировка — по убыванию доходности, поэтому
        /// сверху оказываются бумаги, которые могут заменить выбранную с выгодой.
        /// </summary>
        private static List<CouponAlternative> BuildAlternatives(
            Candidate current,
            List<Candidate> selected,
            List<Candidate> pool,
            DateTime start)
        {
            List<CouponAlternative> result = new List<CouponAlternative>();
            if (current == null || pool == null || current.MonthSet == null)
            {
                return result;
            }

            List<Candidate> matches = new List<Candidate>();
            for (int i = 0; i < pool.Count; i++)
            {
                Candidate c = pool[i];
                if (c == null || ReferenceEquals(c, current))
                {
                    continue;
                }
                // Не предлагаем в качестве альтернативы бумагу, которая уже
                // вошла в план на другой месяц.
                if (IsSelected(selected, c))
                {
                    continue;
                }
                if (CoversAllMonths(c, current.MonthSet))
                {
                    matches.Add(c);
                }
            }

            matches.Sort(delegate(Candidate a, Candidate b)
            {
                int byYield = b.Yield.CompareTo(a.Yield);
                if (byYield != 0)
                {
                    return byYield;
                }
                return b.ReturnAnnual.CompareTo(a.ReturnAnnual);
            });

            int take = Math.Min(MaxAlternatives, matches.Count);
            for (int i = 0; i < take; i++)
            {
                Candidate c = matches[i];
                CouponAlternative alternative = new CouponAlternative();
                alternative.Bond = c.Bond;
                alternative.Yield = c.Yield;
                alternative.Price = c.Bond.Price;
                alternative.LotPrice = c.UnitCost;
                alternative.CouponPerLot = c.CouponPerBond * c.BondsPerUnit;
                alternative.MonthsText = MonthsText(c.MonthSet, start);
                alternative.MonthsCovered = c.MonthsCovered;
                alternative.YieldDelta = c.Yield - current.Yield;
                alternative.Reason = BuildAlternativeReason(current, c, alternative.YieldDelta);
                result.Add(alternative);
            }

            return result;
        }

        private static string BuildSelectionReason(Candidate selected, List<CouponAlternative> alternatives)
        {
            if (selected == null)
            {
                return string.Empty;
            }

            string months = selected.MonthSet == null
                ? string.Empty
                : MonthsText(selected.MonthSet, new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));

            CouponAlternative bestAlt = null;
            for (int i = 0; alternatives != null && i < alternatives.Count; i++)
            {
                CouponAlternative alt = alternatives[i];
                if (alt == null)
                {
                    continue;
                }
                if (bestAlt == null || alt.Yield > bestAlt.Yield)
                {
                    bestAlt = alt;
                }
            }

            bool hasHigherYieldAlt = bestAlt != null && bestAlt.Yield > selected.Yield + 0.005;
            string payouts = selected.MonthsCovered.ToString(CultureInfo.InvariantCulture);

            if (!hasHigherYieldAlt)
            {
                return "Выбрана: лучшая доходность среди ОФЗ с выплатами в эти месяцы (" + months +
                       ") и ровное покрытие года (" + payouts +
                       " выплаты в год). Балл бумаги (2-я колонка на вкладке ОФЗ) — справочный, на выбор не влияет.";
            }

            double diff = bestAlt.Yield - selected.Yield;
            string why = bestAlt.MonthsCovered > selected.MonthsCovered
                ? "у альтернативы " + bestAlt.MonthsCovered.ToString(CultureInfo.InvariantCulture) +
                  " выплат в год вместо " + payouts + ", из-за чего купоны ложились бы неравномерно"
                : "у выбранной удачнее сочетание месяцев и частоты выплат";

            return "Выбрана: покрывает " + months + " ровно " + payouts +
                   " выплатами в год — это даёт равные купоны. Есть доходнее на " +
                   diff.ToString("N2", Theme.Ru) + " п.п., но " + why +
                   ". Балл бумаги (2-я колонка на вкладке ОФЗ) не учитывается.";
        }

        private static string BuildAlternativeReason(Candidate selected, Candidate alternative, double yieldDelta)
        {
            if (selected == null || alternative == null)
            {
                return string.Empty;
            }

            if (yieldDelta > 0.005)
            {
                string why = alternative.MonthsCovered > selected.MonthsCovered
                    ? "но у неё " + alternative.MonthsCovered.ToString(CultureInfo.InvariantCulture) +
                      " выплат в год вместо " + selected.MonthsCovered.ToString(CultureInfo.InvariantCulture) +
                      ", поэтому купоны распределялись бы менее равномерно"
                    : "но выбранная даёт более ровное покрытие года";
                return "Не выбрана: доходность выше на " +
                       yieldDelta.ToString("N2", Theme.Ru) + " п.п., " + why + ". Балл не учитывается.";
            }

            if (yieldDelta < -0.005)
            {
                return "Не выбрана: доходность ниже на " +
                       Math.Abs(yieldDelta).ToString("N2", Theme.Ru) +
                       " п.п. при тех же месяцах выплат.";
            }

            return "Не выбрана: доходность примерно такая же; выбрана бумага с более ровным покрытием года.";
        }

        private static bool CoversAllMonths(Candidate candidate, int[] months)
        {
            if (candidate == null || candidate.MonthSet == null || months == null || months.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < months.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < candidate.MonthSet.Length; j++)
                {
                    if (candidate.MonthSet[j] == months[i])
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }
            return true;
        }

        private static int MonthOffset(DateTime date, DateTime today)
        {
            return (date.Year - today.Year) * 12 + (date.Month - today.Month);
        }
    }
}
