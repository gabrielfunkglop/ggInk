using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// The floating launcher button.
    ///   click            → open the drawing toolbar
    ///   drag (left/right) → move it; dropped near a screen edge it snaps to that edge; position saved at once
    ///   right-click      → menu (lock, snap, size, opacity, hide, options, exit)
    /// It is a per-pixel-alpha layered window, so the round edge is smooth over any background.
    /// </summary>
    public partial class CallForm : Form
    {
        public Root Root;
        public bool FirstActivation = true;
        private int AltTabPressed = 0;
        private Image logoImg = null;

        private bool hover = false;
        private MouseButtons downButton = MouseButtons.None;
        private Point downScreen, downLocation;
        private bool dragging = false;
        private const int DragThreshold = 4;

        private ContextMenuStrip menu;
        private ToolStripMenuItem miOpen, miLock, miSnap, miSize, miOpacity, miHide, miOptions, miAbout, miExit;

        private Timer snapTimer;
        private Point snapFrom, snapTo;
        private int snapStep;
        private const int SnapSteps = 8;

        private double opacity = 0.85;

        public CallForm(Root r)
        {
            InitializeComponent();
            Root = r;
            logoImg = FormCollection.getImgFromDiskOrRes("FloatingCall");
            Text = Theme.AppName;

            MouseDown += CallForm_MouseDown;
            MouseMove += CallForm_MouseMove;
            MouseUp += CallForm_MouseUp;
            MouseEnter += (s, e) => { hover = true; Redraw(); };
            MouseLeave += (s, e) => { hover = false; Redraw(); };
            Resize += (s, e) => Redraw();
            VisibleChanged += (s, e) => { if (Visible) Redraw(); };

            snapTimer = new Timer { Interval = 15 };
            snapTimer.Tick += SnapTimer_Tick;

            BuildMenu();
        }

        // ------------------------------------------------------------------ layered window plumbing
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                return cp;
            }
        }

        /// <summary>Opacity of the button at rest (0..1). Hides Form.Opacity, which would break per-pixel alpha.</summary>
        public new double Opacity
        {
            get { return opacity; }
            set { opacity = Math.Max(0.15, Math.Min(1.0, value)); Redraw(); }
        }

        [StructLayout(LayoutKind.Sequential)] struct PT { public int x, y; public PT(int X, int Y) { x = X; y = Y; } }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int cx, cy; public SZ(int X, int Y) { cx = X; cy = Y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PT pptDst, ref SZ psize, IntPtr hdcSrc,
                                               ref PT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);

        private void SetBitmap(Bitmap bmp, byte alpha)
        {
            if (!IsHandleCreated) return;
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memDc, hBmp);
                SZ size = new SZ(bmp.Width, bmp.Height);
                PT src = new PT(0, 0);
                PT dst = new PT(Left, Top);
                BLENDFUNCTION blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { SelectObject(memDc, old); DeleteObject(hBmp); }
                DeleteDC(memDc);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Redraw();
        }

        protected override void OnPaint(PaintEventArgs e) { /* drawn through UpdateLayeredWindow */ }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        // ------------------------------------------------------------------ drawing
        public void Redraw()
        {
            int S = Math.Max(24, Math.Min(Width, Height));
            if (!IsHandleCreated || S <= 0) return;
            using (Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    float pad = S * 0.09f;
                    RectangleF disc = new RectangleF(pad, pad, S - 2 * pad, S - 2 * pad);

                    // soft shadow
                    for (int i = 4; i >= 1; i--)
                    {
                        float grow = pad * i / 4f;
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(14, 0, 0, 0)))
                            g.FillEllipse(sb, disc.X - grow + 1, disc.Y - grow + pad * 0.35f, disc.Width + 2 * grow - 2, disc.Height + 2 * grow - 2);
                    }
                    // hover glow ring
                    if (hover || dragging)
                        using (Pen glow = new Pen(Color.FromArgb(70, Theme.Accent), pad * 0.9f))
                            g.DrawEllipse(glow, disc.X - pad * 0.35f, disc.Y - pad * 0.35f, disc.Width + pad * 0.7f, disc.Height + pad * 0.7f);
                    // disc
                    using (GraphicsPath gp = new GraphicsPath())
                    {
                        gp.AddEllipse(disc);
                        using (PathGradientBrush pb = new PathGradientBrush(gp))
                        {
                            pb.CenterPoint = new PointF(disc.X + disc.Width * 0.38f, disc.Y + disc.Height * 0.32f);
                            pb.CenterColor = Color.FromArgb(255, 50, 50, 55);
                            pb.SurroundColors = new Color[] { Color.FromArgb(255, 20, 20, 23) };
                            g.FillPath(pb, gp);
                        }
                    }
                    using (Pen border = new Pen(Color.FromArgb(hover ? 200 : 95, Theme.Accent), Math.Max(1f, S / 56f)))
                        g.DrawEllipse(border, disc);
                    // logo
                    if (logoImg != null)
                    {
                        float L = disc.Width * 0.74f;
                        g.DrawImage(logoImg, new RectangleF(disc.X + (disc.Width - L) / 2, disc.Y + (disc.Height - L) / 2, L, L));
                    }
                    // lock badge
                    if (Root != null && Root.FormLocked)
                    {
                        float b = S * 0.34f;
                        RectangleF br = new RectangleF(S - b - pad * 0.2f, S - b - pad * 0.2f, b, b);
                        using (SolidBrush ab = new SolidBrush(Theme.Accent)) g.FillEllipse(ab, br);
                        using (Pen ip = new Pen(Theme.AccentInk, Math.Max(1.2f, b / 11f)))
                        using (SolidBrush ib = new SolidBrush(Theme.AccentInk))
                        {
                            float cx = br.X + b / 2, cy = br.Y + b / 2;
                            float bw = b * 0.42f, bh = b * 0.30f;
                            g.FillRectangle(ib, cx - bw / 2, cy - bh * 0.15f, bw, bh);
                            g.DrawArc(ip, cx - bw * 0.32f, cy - bh * 1.15f, bw * 0.64f, bh * 1.6f, 180, 180);
                        }
                    }
                }
                double a = (hover || dragging) ? 1.0 : opacity;
                SetBitmap(bmp, (byte)Math.Round(255 * a));
            }
        }

        // ------------------------------------------------------------------ mouse: click, drag, snap
        private void CallForm_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
            snapTimer.Stop();
            downButton = e.Button;
            downScreen = Control.MousePosition;
            downLocation = Location;
            dragging = false;
        }

        private void CallForm_MouseMove(object sender, MouseEventArgs e)
        {
            if (downButton == MouseButtons.None) return;
            Point p = Control.MousePosition;
            int dx = p.X - downScreen.X, dy = p.Y - downScreen.Y;
            if (!dragging)
            {
                if (Math.Abs(dx) + Math.Abs(dy) < DragThreshold || Root.FormLocked) return;
                dragging = true;
                Cursor = Cursors.SizeAll;
                Redraw();
            }
            Location = new Point(downLocation.X + dx, downLocation.Y + dy);
        }

        private void CallForm_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != downButton) return;
            MouseButtons b = downButton;
            downButton = MouseButtons.None;
            if (dragging)
            {
                dragging = false;
                Cursor = Cursors.Default;
                Point target = ComputeRestingPlace(Location);
                if (target != Location) AnimateTo(target); else StorePosition();
                Redraw();
                return;
            }
            if (b == MouseButtons.Left)
                Root.callshortcut();
            else if (b == MouseButtons.Right)
                ShowMenu();
        }

        /// <summary>Keeps the button on screen and, if enabled, docks it to an edge it was dropped near.</summary>
        private Point ComputeRestingPlace(Point loc)
        {
            Rectangle wa = Screen.FromPoint(new Point(loc.X + Width / 2, loc.Y + Height / 2)).WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(wa.Right - Width, loc.X));
            int y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, loc.Y));
            if (Root.FormSnapToEdges)
            {
                int gap = 2;
                int threshold = Math.Max(48, Width);
                int dl = x - wa.Left, dr = wa.Right - (x + Width), dt = y - wa.Top, db = wa.Bottom - (y + Height);
                int m = Math.Min(Math.Min(dl, dr), Math.Min(dt, db));
                if (m <= threshold)
                {
                    if (m == dl) x = wa.Left + gap;
                    else if (m == dr) x = wa.Right - Width - gap;
                    else if (m == dt) y = wa.Top + gap;
                    else y = wa.Bottom - Height - gap;
                }
            }
            return new Point(x, y);
        }

        private void AnimateTo(Point target)
        {
            snapFrom = Location; snapTo = target; snapStep = 0;
            snapTimer.Start();
        }

        private void SnapTimer_Tick(object sender, EventArgs e)
        {
            snapStep++;
            double t = (double)snapStep / SnapSteps;
            double k = 1 - Math.Pow(1 - t, 3); // ease-out
            Location = new Point((int)Math.Round(snapFrom.X + (snapTo.X - snapFrom.X) * k),
                                 (int)Math.Round(snapFrom.Y + (snapTo.Y - snapFrom.Y) * k));
            if (snapStep >= SnapSteps)
            {
                snapTimer.Stop();
                Location = snapTo;
                StorePosition();
            }
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (IsHandleCreated) Redraw();   // UpdateLayeredWindow carries the position
        }

        private void StorePosition()
        {
            Root.FormLeft = Left;
            Root.FormTop = Top;
            Root.SaveFloatingWindow();
        }

        // ------------------------------------------------------------------ right-click menu
        private void BuildMenu()
        {
            menu = new ContextMenuStrip();
            Theme.Style(menu);

            // captions are set in LocalizeMenu each time the menu opens, as the language can change
            miOpen = new ToolStripMenuItem();
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miOpen.Click += (s, e) => Root.callshortcut();
            menu.Items.Add(miOpen);
            menu.Items.Add(new ToolStripSeparator());

            miLock = new ToolStripMenuItem();
            miLock.Click += (s, e) => { Root.FormLocked = !Root.FormLocked; Redraw(); Root.SaveFloatingWindow(); };
            menu.Items.Add(miLock);

            miSnap = new ToolStripMenuItem();
            miSnap.Click += (s, e) =>
            {
                Root.FormSnapToEdges = !Root.FormSnapToEdges;
                if (Root.FormSnapToEdges) { Point t = ComputeRestingPlace(Location); if (t != Location) AnimateTo(t); }
                Root.SaveFloatingWindow();
            };
            menu.Items.Add(miSnap);

            miSize = new ToolStripMenuItem();
            foreach (int sz in new[] { 44, 56, 72 })     // small, medium, large
            {
                int v = sz;
                ToolStripMenuItem it = new ToolStripMenuItem() { Tag = v };
                it.Click += (s, e) => SetButtonSize(v);
                miSize.DropDownItems.Add(it);
            }
            menu.Items.Add(miSize);

            miOpacity = new ToolStripMenuItem();
            foreach (int pc in new[] { 100, 85, 70, 50, 35 })
            {
                int v = pc;
                ToolStripMenuItem it = new ToolStripMenuItem(pc + " %") { Tag = v };
                it.Click += (s, e) => { Root.FormOpacity = v; Opacity = v / 100.0; Root.SaveFloatingWindow(); };
                miOpacity.DropDownItems.Add(it);
            }
            menu.Items.Add(miOpacity);

            miHide = new ToolStripMenuItem();
            miHide.Click += (s, e) => HideButton();
            menu.Items.Add(miHide);

            menu.Items.Add(new ToolStripSeparator());
            miOptions = new ToolStripMenuItem();
            miOptions.Click += (s, e) => Root.OnOptions(s, e);
            menu.Items.Add(miOptions);
            miAbout = new ToolStripMenuItem();
            miAbout.Click += (s, e) => Root.OnAbout(s, e);
            menu.Items.Add(miAbout);
            miExit = new ToolStripMenuItem();
            miExit.Click += (s, e) => Root.OnExit(s, e);
            menu.Items.Add(miExit);

            foreach (ToolStripItem it in menu.Items)
                if (it is ToolStripMenuItem && ((ToolStripMenuItem)it).DropDown != null)
                    ((ToolStripMenuItem)it).DropDown.Renderer = menu.Renderer;
        }

        private void LocalizeMenu()
        {
            Local l = Root.Local;
            miOpen.Text = string.Format(l.UiOpenApp, Theme.AppName);
            miLock.Text = l.UiLockPosition;
            miSnap.Text = l.UiSnapToEdges;
            miSize.Text = l.UiSize;
            string[] sizes = l.UiSizes.Split('\n');
            for (int i = 0; i < miSize.DropDownItems.Count && i < sizes.Length; i++)
                miSize.DropDownItems[i].Text = sizes[i].Trim();
            miOpacity.Text = l.UiOpacity;
            miHide.Text = l.UiHideButton;
            miOptions.Text = l.MenuEntryOptions + "…";
            miAbout.Text = l.MenuEntryAbout + "…";
            miExit.Text = l.MenuEntryExit;
        }

        private void ShowMenu()
        {
            LocalizeMenu();
            miLock.Checked = Root.FormLocked;
            miSnap.Checked = Root.FormSnapToEdges;
            foreach (ToolStripMenuItem it in miSize.DropDownItems) it.Checked = (int)it.Tag == Root.FormWidth;
            foreach (ToolStripMenuItem it in miOpacity.DropDownItems) it.Checked = (int)it.Tag == Math.Abs(Root.FormOpacity);
            string hk = "";
            try { hk = Root.Hotkeys[HotkeyId.Global].ToString(); } catch { }
            miOpen.ShortcutKeyDisplayString = hk;
            menu.Show(Control.MousePosition);
        }

        private void SetButtonSize(int v)
        {
            Point c = new Point(Left + Width / 2, Top + Height / 2);
            Root.FormWidth = v;
            Size = new Size(v, v);
            Location = ComputeRestingPlace(new Point(c.X - v / 2, c.Y - v / 2));
            StorePosition();
        }

        private void HideButton()
        {
            Root.FormOpacity = -Math.Abs(Root.FormOpacity);
            Root.SaveFloatingWindow();
            Hide();
            try
            {
                Root.trayIcon.ShowBalloonTip(4000, Theme.AppName,
                    string.Format(Root.Local.UiButtonHidden, Root.Local.OptionsGeneralShowFloatingWindow), ToolTipIcon.Info);
            }
            catch { }
        }

        // ------------------------------------------------------------------ keyboard / Alt-Tab (unchanged behaviour)
        private void timer1_Tick(object sender, EventArgs e)
        {
            if ((GetAsyncKeyState(0x12) & 0x8000) != 0)
            {
                if ((GetAsyncKeyState(0x9) & 0x8000) != 0)
                    AltTabPressed = 10;
            }
            else
                AltTabPressed = AltTabPressed > 0 ? AltTabPressed - 1 : 0;
        }

        private void CallForm_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == '\n' || e.KeyChar == '\r' || e.KeyChar == ' ')
                Root.callshortcut();
        }

        private void CallForm_Activated(object sender, EventArgs e)
        {
            if (FirstActivation)
            {
                FirstActivation = false;
                return;
            }
            if (AltTabPressed > 0 && (Root.AltTabStart || Root.FormCollection.Visible))
                Root.callshortcut();
        }

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);
    }
}
