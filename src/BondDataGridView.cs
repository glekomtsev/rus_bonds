using System;
using System.Windows.Forms;

namespace MosBondScreener
{
    // DataGridView без системного вертикального скролла: колесо мыши
    // прокручивает строки программно и синхронизирует DarkScrollBar.
    internal sealed class BondDataGridView : DataGridView
    {
        private void ScrollHorizontally(int delta)
        {
            int steps = delta / 120;
            if (steps == 0 || Columns.Count == 0)
            {
                return;
            }

            int total = 0;
            for (int i = 0; i < Columns.Count; i++)
            {
                if (Columns[i].Visible)
                {
                    total += Columns[i].Width;
                }
            }

            int max = Math.Max(0, total - Math.Max(1, ClientSize.Width));
            int next = HorizontalScrollingOffset - steps * 60;
            if (next < 0)
            {
                next = 0;
            }
            if (next > max)
            {
                next = max;
            }

            if (next != HorizontalScrollingOffset)
            {
                try
                {
                    HorizontalScrollingOffset = next;
                }
                catch
                {
                }
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Shift) != 0)
            {
                ScrollHorizontally(e.Delta);
                return;
            }

            int steps = e.Delta / 120;
            if (steps == 0 || RowCount <= 0)
            {
                base.OnMouseWheel(e);
                return;
            }

            int visible = DisplayedRowCount(false);
            if (visible <= 0)
            {
                visible = 1;
            }

            int max = Math.Max(0, RowCount - visible);
            int first = FirstDisplayedScrollingRowIndex;
            if (first < 0)
            {
                first = 0;
            }

            int next = first - steps * Math.Max(1, visible / 3);
            if (next < 0)
            {
                next = 0;
            }
            if (next > max)
            {
                next = max;
            }

            if (next != first)
            {
                try
                {
                    FirstDisplayedScrollingRowIndex = next;
                }
                catch
                {
                }
            }
        }
    }
}
