using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// ggInk's dark look: one palette plus helpers that restyle standard WinForms controls,
    /// so the designer files can stay as they are.
    /// </summary>
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(32, 32, 35);
        public static readonly Color Sidebar = Color.FromArgb(25, 25, 28);
        public static readonly Color Surface = Color.FromArgb(44, 44, 48);
        public static readonly Color Input = Color.FromArgb(24, 24, 27);
        public static readonly Color Hover = Color.FromArgb(58, 58, 64);
        public static readonly Color Border = Color.FromArgb(70, 70, 77);
        public static readonly Color Text = Color.FromArgb(236, 236, 238);
        public static readonly Color Muted = Color.FromArgb(160, 160, 166);
        public static readonly Color Accent = Color.FromArgb(239, 198, 66);
        public static readonly Color AccentInk = Color.FromArgb(28, 22, 4);
        public static readonly Color Danger = Color.FromArgb(196, 43, 28);
        public static readonly Color Invalid = Color.FromArgb(122, 48, 26);   // input field with a bad value
        public static readonly Color Warning = Color.FromArgb(255, 128, 112);

        public const string AppName = "ggInk";

        // ------------------------------------------------------------------ native helpers
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Dark title bar (Windows 10 2004+ / 11) and rounded corners on Windows 11.</summary>
        public static void DarkTitleBar(Form f)
        {
            Action set = () =>
            {
                try
                {
                    int on = 1;
                    if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0)   // DWMWA_USE_IMMERSIVE_DARK_MODE
                        DwmSetWindowAttribute(f.Handle, 19, ref on, 4);        // pre-20H1 value
                    int caption = ColorTranslator.ToWin32(Bg);
                    DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);       // DWMWA_CAPTION_COLOR (Win 11)
                }
                catch { }
            };
            if (f.IsHandleCreated) set(); else f.HandleCreated += (s, e) => set();
        }

        public static void RoundCorners(Form f)
        {
            Action set = () =>
            {
                try { int round = 2; DwmSetWindowAttribute(f.Handle, 33, ref round, 4); } catch { } // DWMWA_WINDOW_CORNER_PREFERENCE
            };
            if (f.IsHandleCreated) set(); else f.HandleCreated += (s, e) => set();
        }

        private static void DarkScrollbars(Control c)
        {
            Action set = () => { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
            if (c.IsHandleCreated) set(); else c.HandleCreated += (s, e) => set();
        }

        // ------------------------------------------------------------------ forms and controls
        public static void Apply(Form f, bool setIcon = true)
        {
            DarkTitleBar(f);
            f.BackColor = Bg;
            f.ForeColor = Text;
            if (setIcon)
                try { f.Icon = Properties.Resources.icon_red; } catch { }
            if (f.Text != null)
                f.Text = Brand(f.Text);
            ApplyChildren(f);
        }

        public static void ApplyChildren(Control parent)
        {
            foreach (Control c in parent.Controls)
                ApplyControl(c);
        }

        /// <summary>"ppInk" → "ggInk" in visible captions (file names, settings and the API keep their names).</summary>
        public static string Brand(string s)
        {
            return s == null ? null : s.Replace("ppInk", AppName);
        }

        // colours set explicitly in the designer (pen swatches, previews…) are left alone
        private static bool IsDefault(Color c)
        {
            return c.IsSystemColor || c == Color.White || c == Color.WhiteSmoke || c == Color.Gainsboro || c == Color.Empty;
        }

        public static void ApplyControl(Control c)
        {
            if (c.Tag as string == "notheme")
                return;

            if (c is Button)
            {
                Button b = (Button)c;
                bool picture = b.BackgroundImage != null || b.Image != null;
                if (IsDefault(b.BackColor) && !picture)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = Surface;
                    b.ForeColor = Text;
                    b.FlatAppearance.BorderColor = Border;
                    b.FlatAppearance.MouseOverBackColor = Hover;
                    b.FlatAppearance.MouseDownBackColor = Border;
                }
                else if (picture && IsDefault(b.BackColor))
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = Color.Transparent;
                    b.FlatAppearance.BorderSize = 0;
                    b.FlatAppearance.MouseOverBackColor = Hover;
                }
            }
            else if (c is CheckBox || c is RadioButton)
            {
                ButtonBase b = (ButtonBase)c;
                if (IsDefault(b.ForeColor)) b.ForeColor = Text;
                if (IsDefault(b.BackColor)) b.BackColor = Color.Transparent;
                Appearance ap = (c is CheckBox) ? ((CheckBox)c).Appearance : ((RadioButton)c).Appearance;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Muted;
                if (ap == Appearance.Button)
                {
                    b.BackColor = Surface;
                    b.FlatAppearance.CheckedBackColor = Accent;
                    b.FlatAppearance.MouseOverBackColor = Hover;
                }
            }
            else if (c is TextBoxBase || c is ListBox || c is ListView || c is TreeView || c is NumericUpDown || c is DomainUpDown)
            {
                if (IsDefault(c.BackColor) || c.BackColor == SystemColors.Window) c.BackColor = Input;
                if (IsDefault(c.ForeColor)) c.ForeColor = Text;
                if (c is TextBox && ((TextBox)c).BorderStyle == BorderStyle.Fixed3D) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
                if (c is ListView) ((ListView)c).BorderStyle = BorderStyle.FixedSingle;
                DarkScrollbars(c);
            }
            else if (c is ComboBox)
            {
                ComboBox cb = (ComboBox)c;
                cb.FlatStyle = FlatStyle.Flat;
                if (IsDefault(cb.BackColor)) cb.BackColor = Input;
                if (IsDefault(cb.ForeColor)) cb.ForeColor = Text;
                Action set = () => { try { SetWindowTheme(cb.Handle, "DarkMode_CFD", null); } catch { } };
                if (cb.IsHandleCreated) set(); else cb.HandleCreated += (s, e) => set();
            }
            else if (c is GroupBox)
            {
                if (IsDefault(c.ForeColor)) c.ForeColor = Accent;
                if (IsDefault(c.BackColor)) c.BackColor = Color.Transparent;
            }
            else if (c is LinkLabel)
            {
                LinkLabel l = (LinkLabel)c;
                l.LinkColor = Accent; l.ActiveLinkColor = Color.White; l.VisitedLinkColor = Accent;
                if (IsDefault(l.BackColor)) l.BackColor = Color.Transparent;
            }
            else if (c is Label)
            {
                if (IsDefault(c.ForeColor)) c.ForeColor = Text;
                if (IsDefault(c.BackColor)) c.BackColor = Color.Transparent;
            }
            else if (c is TabControl)
            {
                StyleTabs((TabControl)c);
            }
            else if (c is TabPage)
            {
                c.BackColor = Bg; c.ForeColor = Text;
                ((TabPage)c).UseVisualStyleBackColor = false;
            }
            else if (c is ToolStrip)
            {
                ((ToolStrip)c).Renderer = new DarkMenuRenderer();
                c.BackColor = Bg; c.ForeColor = Text;
            }
            else if (c is TrackBar)
            {
                c.BackColor = Bg;
            }
            else
            {
                if (IsDefault(c.BackColor)) c.BackColor = (c.Parent != null ? c.Parent.BackColor : Bg);
                if (IsDefault(c.ForeColor)) c.ForeColor = Text;
                if (c is ScrollableControl && ((ScrollableControl)c).AutoScroll) DarkScrollbars(c);
            }

            if (c.ContextMenuStrip != null)
                c.ContextMenuStrip.Renderer = new DarkMenuRenderer();

            ApplyChildren(c);
        }

        /// <summary>Owner-drawn tab headers in the dark palette; a gold underline slides to the active tab.</summary>
        public static void StyleTabs(TabControl tc)
        {
            tc.DrawMode = TabDrawMode.OwnerDrawFixed;
            tc.SizeMode = TabSizeMode.Fixed;
            tc.ItemSize = new Size(Math.Max(tc.ItemSize.Width, 110), Math.Max(tc.ItemSize.Height, 30));
            tc.Padding = new Point(14, 4);
            TabFramePainter painter = new TabFramePainter(tc);
            tc.DrawItem += (s, e) =>
            {
                TabControl t = (TabControl)s;
                Rectangle r = t.GetTabRect(e.Index);
                bool sel = e.Index == t.SelectedIndex;
                bool hot = e.Index == painter.HotIndex;
                using (SolidBrush b = new SolidBrush(sel ? Bg : (hot ? Color.FromArgb(36, 36, 40) : Sidebar)))
                    e.Graphics.FillRectangle(b, r);
                TextRenderer.DrawText(e.Graphics, t.TabPages[e.Index].Text, t.Font, r, sel || hot ? Text : Muted,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                // (the underline and the strip right of the last tab are painted by TabFramePainter)
            };
            foreach (TabPage p in tc.TabPages)
            {
                p.BackColor = Bg; p.ForeColor = Text; p.UseVisualStyleBackColor = false;
            }
        }

        /// <summary>
        /// Paints over the light 3D frame the native tab control draws around its pages, fills the strip
        /// right of the last tab, and draws the active-tab underline, which eases between tabs.
        /// </summary>
        private class TabFramePainter : NativeWindow
        {
            private readonly TabControl tc;
            private RectangleF line = RectangleF.Empty;   // current underline position (animated)
            public int HotIndex = -1;

            public TabFramePainter(TabControl t)
            {
                tc = t;
                if (t.IsHandleCreated) AssignHandle(t.Handle);
                t.HandleCreated += (s, e) => AssignHandle(tc.Handle);
                t.HandleDestroyed += (s, e) => ReleaseHandle();
                t.SelectedIndexChanged += (s, e) => SlideTo(tc.SelectedIndex);
                t.MouseMove += (s, e) => SetHot(HitTab(e.Location));
                t.MouseLeave += (s, e) => SetHot(-1);
            }

            private int HitTab(Point p)
            {
                for (int i = 0; i < tc.TabCount; i++)
                    if (tc.GetTabRect(i).Contains(p)) return i;
                return -1;
            }

            private void SetHot(int i)
            {
                if (i == HotIndex) return;
                int old = HotIndex;
                HotIndex = i;
                if (old >= 0 && old < tc.TabCount) tc.Invalidate(tc.GetTabRect(old));
                if (i >= 0) tc.Invalidate(tc.GetTabRect(i));
            }

            private RectangleF Target(int i)
            {
                if (i < 0 || i >= tc.TabCount) return RectangleF.Empty;
                Rectangle r = tc.GetTabRect(i);
                return new RectangleF(r.Left + 10, r.Bottom - 3, r.Width - 20, 3);
            }

            private void SlideTo(int i)
            {
                RectangleF to = Target(i);
                RectangleF from = line.IsEmpty ? to : line;
                Anim.Run(tc, this, 240, t =>
                {
                    line = new RectangleF(from.X + (to.X - from.X) * t, to.Y, from.Width + (to.Width - from.Width) * t, to.Height);
                    if (tc.TabCount > 0)
                        tc.Invalidate(new Rectangle(0, 0, tc.Width, tc.GetTabRect(0).Bottom + 2));
                });
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == 0x000F) // WM_PAINT
                {
                    using (Graphics g = Graphics.FromHwnd(tc.Handle))
                    using (Pen p = new Pen(Bg, 8))
                    {
                        Rectangle r = tc.DisplayRectangle;
                        r.Inflate(4, 4);
                        g.DrawRectangle(p, r);
                        if (tc.TabCount > 0)
                        {
                            Rectangle last = tc.GetTabRect(tc.TabCount - 1);
                            using (SolidBrush sb = new SolidBrush(Sidebar))
                                g.FillRectangle(sb, last.Right, 0, tc.Width - last.Right, last.Bottom + 1);
                            if (line.IsEmpty) line = Target(tc.SelectedIndex);
                            using (SolidBrush a = new SolidBrush(Accent))
                                g.FillRectangle(a, line);
                        }
                    }
                }
            }
        }

        /// <summary>Flat themed buttons fade into their hover colour instead of switching instantly.</summary>
        public static void AnimateHover(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                Button b = c as Button;
                if (b != null && b.FlatStyle == FlatStyle.Flat && b.BackColor == Surface)
                {
                    b.FlatAppearance.MouseOverBackColor = Surface;   // the fade below replaces the instant swap
                    b.MouseEnter += (s, e) => { Color from = b.BackColor; Anim.Run(b, b, 140, t => b.BackColor = Anim.Mix(from, Hover, t)); };
                    b.MouseLeave += (s, e) => { Color from = b.BackColor; Anim.Run(b, b, 180, t => b.BackColor = Anim.Mix(from, Surface, t)); };
                }
                AnimateHover(c);
            }
        }

        public static void Style(ContextMenuStrip m)
        {
            m.Renderer = new DarkMenuRenderer();
            m.BackColor = Surface;
            m.ForeColor = Text;
            m.ShowImageMargin = true;
            m.Padding = new Padding(4);
        }

        /// <summary>Tooltips drawn dark to match the toolbar.</summary>
        public static void Style(ToolTip tt)
        {
            tt.OwnerDraw = true;
            tt.BackColor = Color.FromArgb(14, 14, 16);
            tt.ForeColor = Text;
            tt.Draw += (s, e) =>
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 14, 16)))
                    e.Graphics.FillRectangle(b, e.Bounds);
                using (Pen p = new Pen(Border))
                    e.Graphics.DrawRectangle(p, new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1));
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, e.Bounds, Text,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        /// <summary>Copy of an image whose near-black grey pixels become the light text colour (for black-ink pictures on dark).</summary>
        public static Bitmap Lighten(Image src)
        {
            Bitmap b = new Bitmap(src);
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                {
                    Color c = b.GetPixel(x, y);
                    int mx = Math.Max(c.R, Math.Max(c.G, c.B)), mn = Math.Min(c.R, Math.Min(c.G, c.B));
                    if (c.A > 0 && mx < 110 && mx - mn < 40)
                        b.SetPixel(x, y, Color.FromArgb(c.A, Text));
                }
            return b;
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ---------------------------------------------------------------------- menus
    public class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.Hover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
        public override Color MenuStripGradientBegin { get { return Theme.Bg; } }
        public override Color MenuStripGradientEnd { get { return Theme.Bg; } }
        public override Color ToolStripBorder { get { return Theme.Bg; } }
        public override Color CheckBackground { get { return Theme.Hover; } }
        public override Color CheckSelectedBackground { get { return Theme.Hover; } }
        public override Color CheckPressedBackground { get { return Theme.Hover; } }
        public override Color ButtonSelectedBorder { get { return Theme.Hover; } }
    }

    public class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? (e.Item.Tag as string == "muted" ? Theme.Muted : Theme.Text) : Color.FromArgb(110, 110, 116);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Muted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Accent, 2f))
            {
                float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
                g.DrawLines(p, new PointF[] { new PointF(cx - 5, cy), new PointF(cx - 1.5f, cy + 3.5f), new PointF(cx + 5, cy - 4) });
            }
        }
    }
}
