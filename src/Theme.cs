using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// ggInk's dark look: one palette plus helpers that restyle standard WinForms controls,
    /// so the designer files can stay as they are.
    /// </summary>
    /// <summary>
    /// A toolbar button that can draw its icon smaller than the button. The full-size toolbar buttons
    /// (eraser, pointer, undo, ...) are twice as tall as the paired small ones, so their stretched icons
    /// looked twice as heavy; with IconScale below 1 the icon is centred at that fraction of the button,
    /// while the button (and its hit area) keeps its size.
    /// </summary>
    public class ToolbarButton : Button
    {
        float iconScale = 1f;
        public float IconScale
        {
            get { return iconScale; }
            set { if (value != iconScale) { iconScale = value; Invalidate(); } }
        }

        /// <summary>Draw the icon as a square on a button that is not square (the full-height ones).</summary>
        public bool SquareIcon { get; set; }

        // the bar is driven by pen and mouse; a keyboard focus frame on whichever button last had focus
        // only looked like a stray outline
        protected override bool ShowFocusCues { get { return false; } }
        // a flat button that becomes the form's default button (when it takes focus) gets a frame even
        // with no border: toolbar buttons are never the default
        public override void NotifyDefault(bool value) { base.NotifyDefault(false); }

        // ---- hover and press ----------------------------------------------------------------------
        // The toolbar on screen is a captured picture of these buttons (FormDisplay), so a hover look shows
        // only when the button paints it and the picture is captured again: HotChanged asks for that.
        public static event Action<ToolbarButton> HotChanged;
        bool hover, pressed;

        void SetHot(bool h, bool p)
        {
            if (h == hover && p == pressed) return;
            hover = h; pressed = p;
            Invalidate();
            if (HotChanged != null) HotChanged(this);
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHot(true, pressed); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); SetHot(false, false); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) SetHot(hover, true); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); SetHot(ClientRectangle.Contains(e.Location), false); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) { hover = pressed = false; } }

        bool OwnPaint
        {
            get { return (iconScale < 0.999f || SquareIcon || hover || pressed) && BackgroundImage != null && string.IsNullOrEmpty(Text); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!OwnPaint) base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!OwnPaint) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            if (BackColor.A < 255 && Parent != null)
            {
                // what a transparent control does: let the parent paint the area behind it
                GraphicsState st = g.Save();
                g.TranslateTransform(-Left, -Top);
                using (PaintEventArgs pe = new PaintEventArgs(g, new Rectangle(Left, Top, Width, Height)))
                {
                    InvokePaintBackground(Parent, pe);
                    InvokePaint(Parent, pe);
                }
                g.Restore(st);
            }
            if (BackColor.A > 0)
                using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            // a square icon (also on a tall button), or the whole button for a stretched image such as the fold tab
            bool square = SquareIcon || iconScale < 0.999f;
            float side = Math.Min(Width, Height);
            RectangleF icon = square
                ? new RectangleF((Width - side * iconScale) / 2f, (Height - side * iconScale) / 2f, side * iconScale, side * iconScale)
                : new RectangleF(0, 0, Width, Height);
            if (hover || pressed)
            {
                // a soft rounded square behind the icon, a little stronger while pressed
                RectangleF tile = square ? new RectangleF((Width - side) / 2f + 1, (Height - side) / 2f + 1, side - 2, side - 2)
                                         : new RectangleF(1, 1, Width - 2, Height - 2);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(pressed ? 48 : 26, 255, 255, 255)))
                using (GraphicsPath path = Theme.RoundRect(tile, Math.Min(tile.Width, tile.Height) / 5f))
                    g.FillPath(b, path);
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(BackgroundImage, icon);
            int border = FlatAppearance.BorderSize;
            if (border > 0)   // the stamp buttons show the selected stamp with a border: a rounded accent ring
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float bw = Math.Max(1.5f, Width / 22f);
                using (Pen p = new Pen(Accent(FlatAppearance.BorderColor), bw))
                using (GraphicsPath path = Theme.RoundRect(new RectangleF(bw / 2, bw / 2, Width - bw, Height - bw), Width / 5f))
                    g.DrawPath(p, path);
            }
        }

        static Color Accent(Color c) { return c.IsEmpty || c.A == 0 ? Theme.Accent : c; }
    }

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

        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        private static extern int SetPreferredAppMode(int mode);          // Windows 10 1903+
        [DllImport("uxtheme.dll", EntryPoint = "#133")]
        private static extern bool AllowDarkModeForWindow(IntPtr hwnd, bool allow);
        [DllImport("uxtheme.dll", EntryPoint = "#136")]
        private static extern void FlushMenuThemes();

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OSVERSIONINFOEX
        {
            public int Size, Major, Minor, Build, Platform;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string CSD;
            public ushort SpMajor, SpMinor, Suite; public byte Type, Reserved;
        }
        [DllImport("ntdll.dll")] private static extern int RtlGetVersion(ref OSVERSIONINFOEX v);

        private static int build = -1;
        /// <summary>The real Windows build (Environment.OSVersion reports 6.2 to unmanifested .NET Framework apps).</summary>
        private static int WindowsBuild
        {
            get
            {
                if (build < 0)
                {
                    build = 0;
                    try
                    {
                        OSVERSIONINFOEX v = new OSVERSIONINFOEX();
                        v.Size = Marshal.SizeOf(typeof(OSVERSIONINFOEX));
                        if (RtlGetVersion(ref v) == 0 && v.Major >= 10) build = v.Build;
                    }
                    catch { }
                }
                return build;
            }
        }
        /// <summary>Windows 10 1809+, where the undocumented dark-mode entry points used here exist.</summary>
        private static bool NativeDarkSupported { get { return WindowsBuild >= 17763; } }

        private static bool darkModeAsked;

        /// <summary>Lets native parts (scrollbars, combo boxes) use their dark theme even when Windows is in light mode.</summary>
        private static void EnableDarkMode()
        {
            if (darkModeAsked) return;
            darkModeAsked = true;
            try
            {
                if (WindowsBuild >= 18362)   // SetPreferredAppMode replaced AllowDarkModeForApp in 1903
                {
                    SetPreferredAppMode(2);   // ForceDark
                    FlushMenuThemes();
                }
            }
            catch { }
        }

        /// <summary>Applies a dark native theme ("DarkMode_Explorer", "DarkMode_CFD") to a control's window.</summary>
        private static void NativeDark(Control c, string theme)
        {
            if (!NativeDarkSupported) return;
            Action set = () =>
            {
                try { AllowDarkModeForWindow(c.Handle, true); } catch { }
                try { SetWindowTheme(c.Handle, theme, null); } catch { }
            };
            if (c.IsHandleCreated) set(); else c.HandleCreated += (s, e) => set();
        }

        private static void DarkScrollbars(Control c)
        {
            NativeDark(c, "DarkMode_Explorer");
        }

        /// <summary>The colour actually showing behind a control with a transparent background.</summary>
        public static Color EffectiveBack(Control c)
        {
            for (Control p = c; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return Bg;
        }

        // ------------------------------------------------------------------ forms and controls
        public static void Apply(Form f, bool setIcon = true)
        {
            EnableDarkMode();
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
            {
                BorderPainter.Attach(c);   // single-line borders are drawn dark, even on "notheme" swatches
                return;
            }

            if (c is Button)
            {
                Button b = (Button)c;
                bool picture = b.BackgroundImage != null || b.Image != null;
                // a button with no colour of its own reports its parent's (ambient) colour: that is a default too
                bool inherited = !System.ComponentModel.TypeDescriptor.GetProperties(b)["BackColor"].ShouldSerializeValue(b);
                if ((IsDefault(b.BackColor) || inherited) && !picture)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
                    b.BackColor = Surface;
                    b.ForeColor = Text;
                    b.FlatAppearance.BorderColor = Border;
                    b.FlatAppearance.MouseOverBackColor = Hover;
                    b.FlatAppearance.MouseDownBackColor = Border;
                }
                else if (picture && (IsDefault(b.BackColor) || inherited))
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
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
                    b.UseVisualStyleBackColor = false;
                    b.BackColor = Surface;
                    b.FlatAppearance.CheckedBackColor = Accent;
                    b.FlatAppearance.MouseOverBackColor = Hover;
                }
                else
                    CheckPainter.Attach(b);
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
                // the flat style paints a light drop-down button; the native dark theme draws the whole box dark
                ComboBox cb = (ComboBox)c;
                cb.FlatStyle = NativeDarkSupported ? FlatStyle.Standard : FlatStyle.Flat;
                if (IsDefault(cb.BackColor)) cb.BackColor = Input;
                if (IsDefault(cb.ForeColor)) cb.ForeColor = Text;
                NativeDark(cb, "DarkMode_CFD");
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
                DisabledLabel.Attach((Label)c);
            }
            else if (c is TabControl)
            {
                StyleTabs((TabControl)c);
            }
            else if (c is TabPage)
            {
                ((TabPage)c).UseVisualStyleBackColor = false;
                c.BackColor = Bg; c.ForeColor = Text;
                if (((TabPage)c).AutoScroll) DarkScrollbars(c);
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
            BorderPainter.Attach(c);   // after Fixed3D text boxes were switched to single borders above

            ApplyChildren(c);
        }

        /// <summary>Dark tab headers with a gold underline that slides to the active tab. The tab control is
        /// painted entirely here (double-buffered), so the native light frame never reaches the screen.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        /// <summary>
        /// When its tabs no longer fit, a tab control shows a native ◂▸ scroller, in the light theme
        /// whatever the window theme says. The scroller is created only then, so whenever the tab control
        /// resizes, a new scroller is found and painted dark by UpDownPainter.
        /// </summary>
        public static void DarkTabScroller(TabControl tc)
        {
            Action dark = () =>
            {
                if (!tc.IsHandleCreated) return;
                IntPtr ud = FindWindowEx(tc.Handle, IntPtr.Zero, "msctls_updown32", null);
                if (ud != IntPtr.Zero && !UpDownPainter.Painted.ContainsKey(ud))
                    UpDownPainter.Painted[ud] = new UpDownPainter(ud);
            };
            tc.HandleCreated += (s, e) => dark();
            tc.Resize += (s, e) => { if (tc.IsHandleCreated) tc.BeginInvoke(dark); };   // after it made its scroller
            if (tc.IsHandleCreated) dark();
        }

        /// <summary>Paints a tab control's ◂▸ scroller over the native one: dark buttons, light chevrons.</summary>
        private class UpDownPainter : NativeWindow
        {
            public static readonly System.Collections.Generic.Dictionary<IntPtr, UpDownPainter> Painted =
                new System.Collections.Generic.Dictionary<IntPtr, UpDownPainter>();

            public UpDownPainter(IntPtr hwnd) { AssignHandle(hwnd); Repaint(); }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                switch (m.Msg)
                {
                    case 0x0002:   // WM_DESTROY
                        Painted.Remove(Handle);
                        ReleaseHandle();
                        break;
                    case 0x000F:   // WM_PAINT
                    case 0x0200:   // WM_MOUSEMOVE
                    case 0x0201:   // WM_LBUTTONDOWN
                    case 0x0202:   // WM_LBUTTONUP
                    case 0x02A3:   // WM_MOUSELEAVE
                    case 0x000A:   // WM_ENABLE
                        Repaint();
                        break;
                }
            }

            void Repaint()
            {
                if (Handle == IntPtr.Zero) return;
                using (Graphics g = Graphics.FromHwnd(Handle))
                {
                    RectangleF r = g.VisibleClipBounds;
                    float half = r.Width / 2f;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (SolidBrush bg = new SolidBrush(Bg)) g.FillRectangle(bg, r);
                    using (SolidBrush b = new SolidBrush(Surface))
                    using (Pen line = new Pen(Border))
                    using (Pen chev = new Pen(Text, Math.Max(1.5f, r.Height / 12f)))
                        for (int i = 0; i < 2; i++)
                        {
                            RectangleF btn = new RectangleF(r.X + i * half + 1, r.Y + 1, half - 2, r.Height - 2);
                            using (GraphicsPath p = RoundRect(btn, 3)) { g.FillPath(b, p); g.DrawPath(line, p); }
                            float cx = btn.X + btn.Width / 2f, cy = btn.Y + btn.Height / 2f, a = Math.Min(btn.Width, btn.Height) * 0.18f;
                            float d = i == 0 ? a / 2f : -a / 2f;   // left button ‹, right button ›
                            g.DrawLines(chev, new[] { new PointF(cx + d, cy - a), new PointF(cx - d, cy), new PointF(cx + d, cy + a) });
                        }
                }
            }
        }

        public static void StyleTabs(TabControl tc)
        {
            tc.DrawMode = TabDrawMode.OwnerDrawFixed;
            tc.SizeMode = TabSizeMode.Fixed;
            tc.ItemSize = new Size(Math.Max(tc.ItemSize.Width, 110), Math.Max(tc.ItemSize.Height, 30));
            tc.Padding = new Point(14, 4);
            new TabPainter(tc);
            foreach (TabPage p in tc.TabPages)
            {
                p.UseVisualStyleBackColor = false;
                p.BackColor = Bg; p.ForeColor = Text;
            }
        }

        private class TabPainter : NativeWindow
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct PAINTSTRUCT
            {
                public IntPtr hdc; public bool fErase; public int left, top, right, bottom;
                public bool fRestore, fIncUpdate;
                [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
            }
            [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT ps);
            [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT ps);

            private static readonly Color TabIdle = Sidebar;
            private static readonly Color TabHot = Color.FromArgb(38, 38, 42);
            private static readonly Color Divider = Color.FromArgb(46, 46, 51);

            private readonly TabControl tc;
            private RectangleF line = RectangleF.Empty;   // current underline position (animated)
            private int hot = -1;
            private bool sliding;                          // the underline is animating to a new tab

            public TabPainter(TabControl t)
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
                if (i == hot) return;
                hot = i;
                InvalidateStrip();
            }

            private int StripBottom { get { return tc.TabCount > 0 ? tc.GetTabRect(0).Bottom : tc.ItemSize.Height; } }

            private void InvalidateStrip()
            {
                tc.Invalidate(new Rectangle(0, 0, tc.Width, StripBottom + 2), false);
            }

            private RectangleF Target(int i)
            {
                if (i < 0 || i >= tc.TabCount) return RectangleF.Empty;
                Rectangle r = tc.GetTabRect(i);
                return new RectangleF(r.Left + 12, r.Bottom - 3, r.Width - 24, 3);
            }

            [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);

            private void SlideTo(int i)
            {
                RectangleF to = Target(i);
                if (!tc.IsHandleCreated || !IsWindowVisible(tc.Handle))
                {
                    Anim.Run(tc, this, 0, t => { });   // cancels a running slide
                    sliding = false;
                    line = to;
                    return;
                }
                RectangleF from = line.IsEmpty ? to : line;
                sliding = true;
                Anim.Run(tc, this, 220, t =>
                {
                    line = new RectangleF(from.X + (to.X - from.X) * t, to.Y, from.Width + (to.Width - from.Width) * t, to.Height);
                    if (t >= 1f) sliding = false;
                    InvalidateStrip();
                });
            }

            private void Paint(Graphics g)
            {
                g.Clear(Bg);
                if (tc.TabCount == 0) return;
                int bottom = StripBottom;
                using (SolidBrush b = new SolidBrush(TabIdle))
                    g.FillRectangle(b, 0, 0, tc.Width, bottom);
                using (Pen p = new Pen(Divider))
                    g.DrawLine(p, 0, bottom - 1, tc.Width, bottom - 1);

                for (int i = 0; i < tc.TabCount; i++)
                {
                    Rectangle r = tc.GetTabRect(i);
                    bool sel = i == tc.SelectedIndex;
                    if (sel || i == hot)
                        using (SolidBrush b = new SolidBrush(sel ? Bg : TabHot))
                            g.FillRectangle(b, r.Left, r.Top, r.Width, bottom - r.Top);
                    else if (i + 1 < tc.TabCount && i + 1 != tc.SelectedIndex && i + 1 != hot)
                        using (Pen p = new Pen(Divider))
                            g.DrawLine(p, r.Right - 1, r.Top + 8, r.Right - 1, r.Bottom - 8);
                    TextRenderer.DrawText(g, tc.TabPages[i].Text, tc.Font, r, sel || i == hot ? Text : Muted, Color.Transparent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }

                // outside a slide the underline follows its tab, also when the tab strip scrolls
                if (line.IsEmpty || !sliding) line = Target(tc.SelectedIndex);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush a = new SolidBrush(Accent))
                using (GraphicsPath p = RoundRect(line, 1.5f))
                    g.FillPath(a, p);
            }

            protected override void WndProc(ref Message m)
            {
                switch (m.Msg)
                {
                    case 0x0014: // WM_ERASEBKGND: everything is painted in WM_PAINT
                        m.Result = (IntPtr)1;
                        return;
                    case 0x000F: // WM_PAINT
                        {
                            PAINTSTRUCT ps;
                            IntPtr hdc = BeginPaint(m.HWnd, out ps);
                            try
                            {
                                Rectangle all = new Rectangle(0, 0, Math.Max(1, tc.Width), Math.Max(1, tc.Height));
                                using (BufferedGraphics buf = BufferedGraphicsManager.Current.Allocate(hdc, all))
                                {
                                    Paint(buf.Graphics);
                                    buf.Render();
                                }
                            }
                            catch { }
                            finally { EndPaint(m.HWnd, ref ps); }
                            m.Result = IntPtr.Zero;
                            return;
                        }
                    case 0x0318: // WM_PRINTCLIENT (DrawToBitmap and parent-background requests)
                        try
                        {
                            using (Graphics g = Graphics.FromHdc(m.WParam)) Paint(g);
                        }
                        catch { }
                        m.Result = IntPtr.Zero;
                        return;
                }
                base.WndProc(ref m);
            }
        }

        /// <summary>
        /// Draws a 1px border in the theme colour over the light one Windows paints around single-border
        /// controls (text boxes, panels, colour swatches, lists). Text boxes turn gold while focused.
        /// </summary>
        private class BorderPainter : NativeWindow
        {
            [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hwnd);
            [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
            [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr rgn, int flags);

            private readonly Control c;
            private static readonly ConditionalWeakTable<Control, object> attached = new ConditionalWeakTable<Control, object>();

            public static void Attach(Control c)
            {
                object seen;
                if (HasSingleBorder(c) && !attached.TryGetValue(c, out seen))
                    attached.Add(c, new BorderPainter(c));
            }

            private static bool HasSingleBorder(Control c)
            {
                if (c is TextBoxBase) return ((TextBoxBase)c).BorderStyle == BorderStyle.FixedSingle;
                if (c is Panel) return ((Panel)c).BorderStyle == BorderStyle.FixedSingle;
                if (c is PictureBox) return ((PictureBox)c).BorderStyle == BorderStyle.FixedSingle;
                if (c is ListBox) return ((ListBox)c).BorderStyle == BorderStyle.FixedSingle;
                if (c is ListView) return ((ListView)c).BorderStyle == BorderStyle.FixedSingle;
                if (c is Label) return ((Label)c).BorderStyle == BorderStyle.FixedSingle;
                return false;
            }

            private BorderPainter(Control ctl)
            {
                c = ctl;
                if (c.IsHandleCreated) AssignHandle(c.Handle);
                c.HandleCreated += (s, e) => AssignHandle(c.Handle);
                c.HandleDestroyed += (s, e) => ReleaseHandle();
                if (c is TextBoxBase)
                {
                    c.GotFocus += (s, e) => Redraw();
                    c.LostFocus += (s, e) => Redraw();
                }
                c.EnabledChanged += (s, e) => Redraw();
            }

            private void Redraw()
            {
                if (Handle != IntPtr.Zero)
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, 0x0400 | 0x0001 | 0x0100); // FRAME | INVALIDATE | UPDATENOW
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == 0x0085 /*WM_NCPAINT*/ || (m.Msg == 0x0086 /*WM_NCACTIVATE*/))
                    DrawBorder();
            }

            private void DrawBorder()
            {
                IntPtr dc = GetWindowDC(Handle);
                if (dc == IntPtr.Zero) return;
                try
                {
                    using (Graphics g = Graphics.FromHdc(dc))
                    {
                        Color col = !c.Enabled ? Color.FromArgb(52, 52, 57)
                                  : (c is TextBoxBase && c.Focused) ? Accent : Border;
                        using (Pen p = new Pen(col))
                            g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
                    }
                }
                catch { }
                finally { ReleaseDC(Handle, dc); }
            }
        }

        /// <summary>
        /// A disabled label is drawn by WinForms in a colour derived from its background, which on dark is
        /// near-black. This repaints the caption in a readable dim grey instead.
        /// </summary>
        private static class DisabledLabel
        {
            private static readonly ConditionalWeakTable<Control, object> attached = new ConditionalWeakTable<Control, object>();

            public static void Attach(Label l)
            {
                object seen;
                if (attached.TryGetValue(l, out seen)) return;
                attached.Add(l, true);
                l.Paint += (s, e) =>
                {
                    if (l.Enabled || string.IsNullOrEmpty(l.Text)) return;
                    Rectangle all = l.ClientRectangle;
                    if (l.BackColor.A == 255)
                        using (SolidBrush br = new SolidBrush(l.BackColor)) e.Graphics.FillRectangle(br, all);
                    else
                        try { ButtonRenderer.DrawParentBackground(e.Graphics, all, l); }
                        catch { using (SolidBrush br = new SolidBrush(EffectiveBack(l))) e.Graphics.FillRectangle(br, all); }
                    Rectangle r = new Rectangle(all.X + l.Padding.Left, all.Y + l.Padding.Top,
                                                all.Width - l.Padding.Horizontal, all.Height - l.Padding.Vertical);
                    TextFormatFlags f = Align(l.TextAlign) | (l.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix);
                    if (!l.AutoSize) f |= TextFormatFlags.WordBreak;
                    TextRenderer.DrawText(e.Graphics, l.Text, l.Font, r, Color.FromArgb(112, 112, 120), f);
                };
            }

            private static TextFormatFlags Align(ContentAlignment a)
            {
                TextFormatFlags f = 0;
                switch (a)
                {
                    case ContentAlignment.TopCenter: case ContentAlignment.MiddleCenter: case ContentAlignment.BottomCenter:
                        f |= TextFormatFlags.HorizontalCenter; break;
                    case ContentAlignment.TopRight: case ContentAlignment.MiddleRight: case ContentAlignment.BottomRight:
                        f |= TextFormatFlags.Right; break;
                }
                switch (a)
                {
                    case ContentAlignment.MiddleLeft: case ContentAlignment.MiddleCenter: case ContentAlignment.MiddleRight:
                        f |= TextFormatFlags.VerticalCenter; break;
                    case ContentAlignment.BottomLeft: case ContentAlignment.BottomCenter: case ContentAlignment.BottomRight:
                        f |= TextFormatFlags.Bottom; break;
                }
                return f;
            }
        }

        /// <summary>
        /// Repaints check boxes and radio buttons dark (the flat style fills the box white): a rounded box
        /// or circle, a gold tick or dot, and the caption in the theme's text colours.
        /// </summary>
        private static class CheckPainter
        {
            private static readonly ConditionalWeakTable<Control, object> attached = new ConditionalWeakTable<Control, object>();

            public static void Attach(ButtonBase b)
            {
                object seen;
                if (attached.TryGetValue(b, out seen)) return;
                attached.Add(b, true);
                b.Paint += (s, e) => Paint(b, e.Graphics);
                b.MouseEnter += (s, e) => b.Invalidate();
                b.MouseLeave += (s, e) => b.Invalidate();
            }

            private static void Paint(ButtonBase b, Graphics g)
            {
                bool radio = b is RadioButton;
                bool on = radio ? ((RadioButton)b).Checked : ((CheckBox)b).CheckState != CheckState.Unchecked;
                bool indeterminate = !radio && ((CheckBox)b).CheckState == CheckState.Indeterminate;
                ContentAlignment align = radio ? ((RadioButton)b).CheckAlign : ((CheckBox)b).CheckAlign;
                bool hover = b.Enabled && b.ClientRectangle.Contains(b.PointToClient(Control.MousePosition));

                // wipe what the base painting drew
                Rectangle all = b.ClientRectangle;
                if (b.BackColor.A == 255)
                    using (SolidBrush br = new SolidBrush(b.BackColor)) g.FillRectangle(br, all);
                else
                    try { ButtonRenderer.DrawParentBackground(g, all, b); }
                    catch { using (SolidBrush br = new SolidBrush(EffectiveBack(b))) g.FillRectangle(br, all); }

                float k = g.DpiX / 96f;
                int size = (int)Math.Round(13 * k);
                int boxX = (align == ContentAlignment.MiddleRight || align == ContentAlignment.TopRight || align == ContentAlignment.BottomRight)
                           ? all.Width - size - 1 : 0;
                int boxY = (align == ContentAlignment.TopLeft || align == ContentAlignment.TopRight || align == ContentAlignment.TopCenter)
                           ? 2 : (all.Height - size) / 2;
                RectangleF box = new RectangleF(boxX + 0.5f, boxY + 0.5f, size - 1, size - 1);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color fill = !b.Enabled ? Color.FromArgb(40, 40, 44) : on ? Accent : (hover ? Hover : Input);
                Color edge = !b.Enabled ? Color.FromArgb(60, 60, 66) : on ? Accent : (hover || b.Focused ? Muted : Color.FromArgb(110, 110, 118));
                if (!b.Enabled && on) fill = Color.FromArgb(110, 95, 45);
                using (GraphicsPath p = radio ? Ellipse(box) : RoundRect(box, 3 * k))
                {
                    using (SolidBrush br = new SolidBrush(fill)) g.FillPath(br, p);
                    using (Pen pen = new Pen(edge)) g.DrawPath(pen, p);
                }
                if (on)
                {
                    Color ink = b.Enabled ? AccentInk : Color.FromArgb(40, 34, 16);
                    if (radio)
                    {
                        RectangleF dot = box; dot.Inflate(-size * 0.3f, -size * 0.3f);
                        using (SolidBrush br = new SolidBrush(ink)) g.FillEllipse(br, dot);
                    }
                    else using (Pen pen = new Pen(ink, 1.8f * k))
                    {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        float x = box.X, y = box.Y, w = box.Width;
                        if (indeterminate)
                            g.DrawLine(pen, x + w * 0.28f, y + w * 0.5f, x + w * 0.72f, y + w * 0.5f);
                        else
                            g.DrawLines(pen, new[] { new PointF(x + w * 0.24f, y + w * 0.52f), new PointF(x + w * 0.43f, y + w * 0.7f), new PointF(x + w * 0.77f, y + w * 0.3f) });
                    }
                }

                if (string.IsNullOrEmpty(b.Text)) return;
                int gap = (int)Math.Round(4 * k);
                Rectangle tr = boxX == 0 ? new Rectangle(size + gap, 0, all.Width - size - gap, all.Height)
                                         : new Rectangle(0, 0, all.Width - size - gap, all.Height);
                Color tc = b.Enabled ? (b.ForeColor.IsEmpty || IsDefault(b.ForeColor) ? Text : b.ForeColor) : Color.FromArgb(105, 105, 112);
                TextFormatFlags f = (b.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix) | TextFormatFlags.NoPadding |
                                    (boxX == 0 ? TextFormatFlags.Left : TextFormatFlags.Right);
                if (!b.AutoSize || b.Text.Contains("\n")) f |= TextFormatFlags.WordBreak;
                Size ts = TextRenderer.MeasureText(g, b.Text, b.Font, tr.Size, f);
                // multi-line captions are centred as a block (VerticalCenter only works on one line)
                Rectangle tb = new Rectangle(tr.X, tr.Y + Math.Max(0, (tr.Height - ts.Height) / 2), tr.Width, Math.Max(ts.Height, 1));
                TextRenderer.DrawText(g, b.Text, b.Font, tb, tc, f);
            }

            private static GraphicsPath Ellipse(RectangleF r)
            {
                GraphicsPath p = new GraphicsPath();
                p.AddEllipse(r);
                return p;
            }
        }

        /// <summary>The dialog's main action: a gold button.</summary>
        public static void Primary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.BackColor = Accent;
            b.ForeColor = AccentInk;
            b.FlatAppearance.BorderColor = Accent;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(247, 212, 98);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(214, 176, 52);
            Font bold = new Font(b.Font, FontStyle.Bold);
            b.Font = bold;
            b.Disposed += (s, e) => bold.Dispose();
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

    /// <summary>
    /// Group box drawn in the dark palette: a soft rounded frame and a gold title. The stock one draws a
    /// light frame and greys its title out on a dark background.
    /// </summary>
    public class DarkGroupBox : GroupBox
    {
        public DarkGroupBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Size ts = string.IsNullOrEmpty(Text) ? Size.Empty
                    : TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int top = Math.Max(ts.Height, Font.Height) / 2;
            RectangleF frame = new RectangleF(0.5f, top + 0.5f, Width - 1.5f, Height - top - 1.5f);

            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (ts.Width > 0)
                g.ExcludeClip(new Rectangle(6, 0, ts.Width + 4, ts.Height));
            using (GraphicsPath p = Theme.RoundRect(frame, 6))
            using (Pen pen = new Pen(Color.FromArgb(62, 62, 69)))
                g.DrawPath(pen, p);
            g.Restore(st);

            if (ts.Width > 0)
            {
                Color fc = !Enabled ? Theme.Muted : (ForeColor == Theme.Text || ForeColor.IsSystemColor ? Theme.Accent : ForeColor);
                TextRenderer.DrawText(g, Text, Font, new Point(8, 0), fc, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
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
