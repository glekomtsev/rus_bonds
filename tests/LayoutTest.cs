using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MosBondScreener;

internal static class LayoutTest
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();

        int chartFontHeight = TextRenderer.MeasureText("11 130", Theme.FontSmall).Height;
        Console.WriteLine("chartFontHeight=" + chartFontHeight + " (value rect = 24, month rect = 24)");
        Console.WriteLine("fontH2Height=" + TextRenderer.MeasureText("999 999 \u20bd", Theme.FontH2).Height +
                          " fontBodyBoldHeight=" + TextRenderer.MeasureText("5 536 \u20bd / 5 565 \u20bd", Theme.FontBodyBold).Height);
        if (chartFontHeight > 24)
        {
            Console.WriteLine("CHART LABEL HEIGHT INSUFFICIENT");
        }
        List<Bond> bonds = LoadCachedBonds();
        Console.WriteLine("cached bonds=" + (bonds == null ? 0 : bonds.Count));

        Size[] sizes = new Size[]
        {
            new Size(1560, 900),
            new Size(1000, 600)
        };

        for (int s = 0; s < sizes.Length; s++)
        {
            Console.WriteLine("===== CLIENT " + sizes[s].Width + "x" + sizes[s].Height + " =====");
            using (Form form = new Form())
            {
                form.ClientSize = sizes[s];
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(100, 60);

                CouponPlannerPanel panel = new CouponPlannerPanel();
                panel.Dock = DockStyle.Fill;
                if (bonds != null && bonds.Count > 0)
                {
                    panel.SetBonds(bonds);
                }
                form.Controls.Add(panel);
                form.CreateControl();
                form.Show();
                Application.DoEvents();

                Console.WriteLine("planItems=" + panel.SelectedCount);
                int clipped = 0;
                Walk(panel, ref clipped);
                Console.WriteLine("clippedLabels=" + clipped);

                form.Close();
            }
        }
    }

    private static List<Bond> LoadCachedBonds()
    {
        try
        {
            using (IssClient client = new IssClient())
            {
                BondCache cache = client.LoadCachedBoard("TQOB", BondSection.Ofz);
                return cache == null ? null : cache.Bonds;
            }
        }
        catch
        {
            return null;
        }
    }

    private static void Walk(Control parent, ref int clipped)
    {
        for (int i = 0; i < parent.Controls.Count; i++)
        {
            Control child = parent.Controls[i];
            if (!child.Visible)
            {
                continue;
            }
            Label label = child as Label;
            if (label != null && label.Text.Length > 0)
            {
                Size measured = TextRenderer.MeasureText(label.Text, label.Font);
                bool bad = measured.Height > label.Height + 1;
                if (bad)
                {
                    clipped++;
                    Console.WriteLine(
                        "CLIP h=" + label.Height +
                        " need=" + measured.Height +
                        " text=" + Escape(label.Text));
                }

                if (label.Margin.Top >= 8)
                {
                    int aboveBottom = -1;
                    for (int j = 0; j < parent.Controls.Count; j++)
                    {
                        Label other = parent.Controls[j] as Label;
                        if (other != null && other != label && other.Bottom <= label.Top &&
                            other.Bottom > aboveBottom)
                        {
                            aboveBottom = other.Bottom;
                        }
                    }
                    int gap = aboveBottom < 0 ? 99 : label.Top - aboveBottom;
                    if (gap < 6)
                    {
                        clipped++;
                        Console.WriteLine("NO GAP gap=" + gap + " text=" + Escape(label.Text));
                    }
                }
            }
            Walk(child, ref clipped);
        }
    }

    private static string Escape(string text)
    {
        string result = string.Empty;
        for (int i = 0; i < text.Length && i < 40; i++)
        {
            result += ((int)text[i]).ToString("X4") + " ";
        }
        return result;
    }
}
