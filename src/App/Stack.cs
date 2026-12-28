using System;
using System.Linq;
using Eto.Forms;

namespace Gk64Rgb.App
{
    /// Controls one above the other, leaving out hidden ones entirely: Eto's own stack keeps their room and spacing.
    sealed class Stack : Panel
    {
        readonly Control[] items;
        readonly int spacing;
        string shown;

        public Stack(int spacing, params Control[] items)
        {
            this.spacing = spacing;
            this.items = items;
            Refresh();
        }

        /// Lays the controls out again if which of them are visible has changed.
        public void Refresh()
        {
            Control[] visible = items.Where(c => c.Visible).ToArray();
            string key = string.Join(",", visible.Select(c => Array.IndexOf(items, c)));
            if (key == shown) return;
            shown = key;
            StackLayout old = Content as StackLayout;
            if (old != null) old.Items.Clear();
            StackLayout s = new StackLayout { Spacing = spacing, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            foreach (Control c in visible) s.Items.Add(c);
            Content = s;
        }
    }
}
