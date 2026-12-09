using System;
using System.Collections.Generic;
using System.Globalization;
using MosBondScreener;

internal static class CouponTest
{
    private static void Main()
    {
        CultureInfo culture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        using (IssClient client = new IssClient())
        {
            BondCache cache = client.LoadCachedBoard("TQOB", BondSection.Ofz);
            if (cache == null || cache.Bonds == null || cache.Bonds.Count == 0)
            {
                Console.WriteLine("NO CACHE");
                return;
            }

            Console.WriteLine("OFZ bonds: " + cache.Bonds.Count);
            double[] budgets = new double[] { 50000, 100000, 500000, 1000000, 5000000 };
            for (int b = 0; b < budgets.Length; b++)
            {
                Console.WriteLine();
                Console.WriteLine("===== BUDGET " + budgets[b].ToString("N0", culture) + " =====");
                CouponPlan plan = CouponPlanner.BuildPlan(cache.Bonds, budgets[b]);
                Console.WriteLine("items=" + plan.Items.Count +
                                  " complete=" + plan.Complete +
                                  " spent=" + plan.Spent.ToString("N0", culture) +
                                  " left=" + plan.Leftover.ToString("N0", culture) +
                                  " annual=" + plan.AnnualIncome.ToString("N0", culture) +
                                  " avg=" + plan.AverageMonthly.ToString("N0", culture));
                Console.WriteLine("min=" + plan.MinMonthly.ToString("N0", culture) +
                                  " max=" + plan.MaxMonthly.ToString("N0", culture) +
                                  " minBudget=" + plan.MinBudget.ToString("N0", culture));
                if (!string.IsNullOrEmpty(plan.Warning))
                {
                    Console.WriteLine("warning: " + plan.Warning);
                }

                for (int i = 0; i < plan.Items.Count; i++)
                {
                    CouponPlanItem item = plan.Items[i];
                    Console.WriteLine(string.Format(
                        culture,
                        "{0,-16} {1,-12} yield={2,6:N2}% lot={3,8:N0} coupon={4,7:N2} qty={5,6:N0} cost={6,9:N0} annual={7,8:N0} share={8,5:N1}%\n    reason: {9}",
                        item.MonthsText,
                        item.Bond.ShortName,
                        item.Bond.Yield,
                        item.LotPrice,
                        item.CouponPerLot,
                        item.Quantity,
                        item.Cost,
                        item.AnnualCoupon,
                        item.SharePercent,
                        item.Reason));

                    for (int a = 0; a < item.Alternatives.Count; a++)
                    {
                        CouponAlternative alternative = item.Alternatives[a];
                        Console.WriteLine(string.Format(
                            culture,
                            "    \u21b3 {0,-14} {1,-12} yield={2,6:N2}% delta={3,6:N2} lot={4,8:N0}\n      reason: {5}",
                            alternative.MonthsText,
                            alternative.Bond.ShortName,
                            alternative.Yield,
                            alternative.YieldDelta,
                            alternative.LotPrice,
                            alternative.Reason));
                    }
                }

                Console.Write("monthly: ");
                for (int m = 0; m < 12; m++)
                {
                    if (m > 0)
                    {
                        Console.Write(" | ");
                    }
                    Console.Write(CouponPlanner.MonthNameShort(m + 1) + " " +
                                  plan.Monthly[m].ToString("N0", culture));
                }
                Console.WriteLine();
            }
        }
    }
}
