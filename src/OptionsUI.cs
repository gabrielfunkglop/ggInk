using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// Tiny tween engine for the options UI: one UI-thread timer drives every running animation.
    /// Honours the Windows "Show animations" setting (everything snaps to its end state when off).
    /// </summary>
    public static class Anim
    {
        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(int uiAction, int uiParam, ref bool pvParam, int fWinIni);
        private const int SPI_GETCLIENTAREAANIMATION = 0x1042;

        public static bool Enabled
        {
            get
            {
                bool on = true;
                try { if (!SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0)) on = true; } catch { on = true; }
                return on;
            }
        }

        private class Tween
        {
            public Control Owner; public object Key; public DateTime Start; public int Ms;
            public Action<float> Step; public Action Done;
        }
        private static readonly List<Tween> running = new List<Tween>();
        private static Timer timer;

        public static float EaseOut(float t) { t = 1 - t; return 1 - t * t * t; }

        /// <summary>Calls step with an eased 0..1 over ms. A new tween with the same key replaces the running one.</summary>
        public static void Run(Control owner, object key, int ms, Action<float> step, Action done = null)
        {
            if (key != null)
                running.RemoveAll(t => Equals(t.Key, key));
            if (!Enabled || ms <= 0 || owner == null || owner.IsDisposed)
            {
                step(1f);
                if (done != null) done();
                return;
            }
            running.Add(new Tween { Owner = owner, Key = key, Start = DateTime.UtcNow, Ms = ms, Step = step, Done = done });
            step(0f);
            if (timer == null)
            {
                timer = new Timer();
                timer.Interval = 15;
                timer.Tick += Tick;
            }
            timer.Start();
        }

        private static void Tick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            foreach (Tween t in running.ToArray())
            {
                if (!running.Contains(t)) continue;
                if (t.Owner.IsDisposed) { running.Remove(t); continue; }
                float p = (float)((now - t.Start).TotalMilliseconds / t.Ms);
                if (p >= 1f)
                {
                    running.Remove(t);
                    t.Step(1f);
                    if (t.Done != null) t.Done();
                }
                else
                    t.Step(EaseOut(p));
            }
            if (running.Count == 0) timer.Stop();
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                                  (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>Icon font: Segoe Fluent Icons (Windows 11), else Segoe MDL2 Assets (Windows 10).</summary>
        public static FontFamily IconFamily
        {
            get
            {
                if (iconFamily == null)
                {
                    foreach (string n in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                    {
                        try { iconFamily = new FontFamily(n); break; } catch { }
                    }
                    if (iconFamily == null) iconFamily = FontFamily.GenericSansSerif;
                }
                return iconFamily;
            }
        }
        private static FontFamily iconFamily;

        public static void DrawGlyph(Graphics g, string glyph, float emPx, PointF centre, Color color)
        {
            if (string.IsNullOrEmpty(glyph)) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddString(glyph, IconFamily, 0, emPx, PointF.Empty, StringFormat.GenericTypographic);
                RectangleF b = p.GetBounds();
                using (Matrix m = new Matrix())
                {
                    m.Translate(centre.X - (b.X + b.Width / 2), centre.Y - (b.Y + b.Height / 2));
                    p.Transform(m);
                }
                using (SolidBrush br = new SolidBrush(color))
                    g.FillPath(br, p);
            }
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>
    /// A toggle tile for one toolbar button: icon, caption and a check badge. Switching it eases the
    /// colours over and gives the icon a small "pop"; hovering lifts the tile slightly.
    /// </summary>
    public class ToolTile : Control
    {
        public string Glyph;
        /// <summary>Draws the icon instead of Glyph (for icons the font does not have).</summary>
        public Action<Graphics, PointF, float, Color> DrawIcon;
        /// <summary>Space kept free at the bottom for a child control (the zoom mode list).</summary>
        public int BottomInset;

        private bool chk;
        private float on, hover, pop;
        public event EventHandler CheckedChanged;

        public ToolTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return chk; }
            set { SetChecked(value, false, false); }
        }

        public void SetChecked(bool value, bool animate, bool bounce)
        {
            if (value == chk) return;
            chk = value;
            float from = on, to = chk ? 1f : 0f;
            Anim.Run(this, Tuple.Create(this, "on"), animate ? 200 : 0, t => { on = from + (to - from) * t; Invalidate(); });
            if (bounce)
                Anim.Run(this, Tuple.Create(this, "pop"), 280, t => { pop = (float)Math.Sin(Math.PI * t); Invalidate(); });
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        public void Toggle() { SetChecked(!chk, true, true); }

        private void Hover(bool inside)
        {
            float from = hover, to = inside ? 1f : 0f;
            Anim.Run(this, Tuple.Create(this, "hover"), 140, t => { hover = from + (to - from) * t; Invalidate(); });
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover(true); }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!ClientRectangle.Contains(PointToClient(MousePosition))) Hover(false);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) { Focus(); Toggle(); }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { Toggle(); e.Handled = true; }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color offBg = Color.FromArgb(38, 38, 42);
            Color bg = Anim.Mix(Anim.Mix(offBg, Theme.Surface, on), Theme.Hover, hover * 0.55f);
            Color border = Anim.Mix(Anim.Mix(Theme.Border, Color.FromArgb(150, 125, 45), on), Theme.Accent, Focused && ShowFocusCues ? 1f : hover * 0.35f);
            Color icon = Anim.Mix(Theme.Muted, Theme.Accent, on);
            Color text = Anim.Mix(Theme.Muted, Theme.Text, on);

            // the tile lifts 1.5px while hovered
            RectangleF r = new RectangleF(0.5f, 2f - hover * 1.5f, Width - 1.5f, Height - 3f);
            using (GraphicsPath p = Anim.Round(r, 7))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
                using (Pen pen = new Pen(border, Focused && ShowFocusCues ? 1.6f : 1f)) g.DrawPath(pen, p);
            }

            // check badge, top-right: an outline when off, a gold disc with a tick when on
            float bs = 15f;
            RectangleF badge = new RectangleF(r.Right - bs - 7, r.Top + 7, bs, bs);
            using (Pen pen = new Pen(Anim.Mix(Theme.Muted, Theme.Accent, on), 1.2f)) g.DrawEllipse(pen, badge);
            if (on > 0.01f)
            {
                RectangleF fill = badge;
                fill.Inflate(-(1 - on) * bs / 2, -(1 - on) * bs / 2);
                using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, fill);
                using (Pen pen = new Pen(Color.FromArgb((int)(255 * on), Theme.AccentInk), 1.8f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[] { new PointF(badge.X + 4f, badge.Y + 7.8f), new PointF(badge.X + 6.6f, badge.Y + 10.3f), new PointF(badge.X + 11.2f, badge.Y + 5f) });
                }
            }

            float captionH = 34;
            float iconArea = r.Height - captionH - BottomInset;
            PointF c = new PointF(r.X + r.Width / 2, r.Top + 8 + iconArea / 2);
            float size = 30f * (1 + 0.14f * pop);
            if (DrawIcon != null) DrawIcon(g, c, size, icon);
            else Anim.DrawGlyph(g, Glyph, size, c, icon);

            Rectangle tr = Rectangle.Round(new RectangleF(r.X + 4, r.Bottom - captionH - BottomInset, r.Width - 8, captionH - 4));
            TextRenderer.DrawText(g, Text, Font, tr, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>A small icon button that can be "selected" (one of a group, like the orientation arrows).</summary>
    public class GlyphButton : Control
    {
        public string Glyph;
        private bool sel;
        private float on, hover;

        public GlyphButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public bool Selected
        {
            get { return sel; }
            set
            {
                if (value == sel) return;
                sel = value;
                float from = on, to = sel ? 1f : 0f;
                Anim.Run(this, Tuple.Create(this, "sel"), 180, t => { on = from + (to - from) * t; Invalidate(); });
            }
        }

        private void Hover(bool inside)
        {
            float from = hover, to = inside ? 1f : 0f;
            Anim.Run(this, Tuple.Create(this, "hover"), 130, t => { hover = from + (to - from) * t; Invalidate(); });
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover(true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(false); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color bg = Anim.Mix(Anim.Mix(Theme.Surface, Color.FromArgb(70, 60, 28), on), Theme.Hover, hover * 0.5f * (1 - on));
            Color border = Anim.Mix(Anim.Mix(Theme.Border, Theme.Accent, on), Theme.Accent, Focused && ShowFocusCues ? 0.8f : 0f);
            using (GraphicsPath p = Anim.Round(r, 5))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
                using (Pen pen = new Pen(border)) g.DrawPath(pen, p);
            }
            Anim.DrawGlyph(g, Glyph, Math.Min(Width, Height) * 0.5f, new PointF(r.X + r.Width / 2, r.Y + r.Height / 2),
                           Anim.Mix(Anim.Mix(Theme.Muted, Theme.Text, hover), Theme.Accent, on));
        }
    }

    /// <summary>
    /// Cross-fades a tab control's pages: the outgoing page is captured from the screen just before the
    /// switch and shown in a click-through layered window that fades out over the incoming page.
    /// </summary>
    public static class TabFade
    {
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);

        public static void Attach(TabControl tc, int ms = 160)
        {
            Bitmap snap = null;
            Rectangle area = Rectangle.Empty;
            tc.Selecting += (s, e) =>
            {
                if (snap != null) { snap.Dispose(); snap = null; }
                Form f = tc.FindForm();
                if (!Anim.Enabled || f == null || !f.Visible || !f.IsHandleCreated || !IsWindowVisible(f.Handle)
                    || f.WindowState == FormWindowState.Minimized || tc.SelectedTab == null)
                    return;
                area = tc.RectangleToScreen(tc.DisplayRectangle);
                if (area.Width <= 0 || area.Height <= 0) return;
                try
                {
                    snap = new Bitmap(area.Width, area.Height);
                    using (Graphics g = Graphics.FromImage(snap))
                        g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                }
                catch { if (snap != null) snap.Dispose(); snap = null; }
            };
            tc.SelectedIndexChanged += (s, e) =>
            {
                if (snap == null) return;
                Bitmap img = snap;
                snap = null;
                Overlay ov = new Overlay(img, area);
                ov.ShowOver(tc.FindForm());
                tc.SelectedTab.Update();     // paint the new page under the overlay before fading
                Anim.Run(ov, ov, ms, t => ov.SetAlpha((byte)Math.Round(255 * (1 - t))),
                         () => { ov.Close(); ov.Dispose(); });
            };
        }

        /// <summary>
        /// Click-through layered window showing the captured page. Its pixels are handed to Windows with
        /// UpdateLayeredWindow before it is shown, so it never flashes an unpainted (light) frame.
        /// </summary>
        private class Overlay : Form
        {
            [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
            [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int W, H; }
            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }
            [DllImport("user32.dll", SetLastError = true)]
            private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT dst, ref SIZE size, IntPtr hdcSrc,
                                                           ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
            [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
            [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
            [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
            [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
            [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
            [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
            [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);

            private readonly Rectangle area;
            private IntPtr memDc, hBmp, oldBmp;

            public Overlay(Bitmap img, Rectangle screenArea)
            {
                area = screenArea;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Theme.Bg;
                Bounds = area;
                IntPtr screen = GetDC(IntPtr.Zero);
                memDc = CreateCompatibleDC(screen);
                ReleaseDC(IntPtr.Zero, screen);
                hBmp = img.GetHbitmap(Color.FromArgb(0));
                oldBmp = SelectObject(memDc, hBmp);
                img.Dispose();
            }

            public void SetAlpha(byte alpha)
            {
                if (IsDisposed || !IsHandleCreated || memDc == IntPtr.Zero) return;
                POINT dst = new POINT { X = area.X, Y = area.Y }, src = new POINT();
                SIZE size = new SIZE { W = area.Width, H = area.Height };
                BLENDFUNCTION blend = new BLENDFUNCTION { Op = 0, Flags = 0, Alpha = alpha, Format = 0 };
                UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref size, memDc, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
            }

            public void ShowOver(Form owner)
            {
                Owner = owner;
                CreateControl();
                IntPtr h = Handle;
                SetAlpha(255);
                ShowWindow(h, 4 /*SW_SHOWNOACTIVATE*/);
            }

            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x00080000 /*LAYERED*/ | 0x08000000 /*NOACTIVATE*/ | 0x20 /*TRANSPARENT*/ | 0x80 /*TOOLWINDOW*/;
                    return cp;
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (memDc != IntPtr.Zero)
                {
                    SelectObject(memDc, oldBmp);
                    DeleteDC(memDc);
                    DeleteObject(hBmp);
                    memDc = IntPtr.Zero;
                }
                base.Dispose(disposing);
            }
        }
    }
}
