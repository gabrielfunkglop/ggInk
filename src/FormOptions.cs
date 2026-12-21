using System;
using System.Globalization;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.IO;

namespace gInk
{
	public partial class FormOptions : Form
	{
		public Root Root;

        
		Label[] lbPens = new Label[Root.MaxPenCount];
		CheckBox[] cbPens = new CheckBox[Root.MaxPenCount];
		PictureBox[] pboxPens = new PictureBox[Root.MaxPenCount];
		ComboBox[] comboPensAlpha = new ComboBox[Root.MaxPenCount];
		ComboBox[] comboPensWidth = new ComboBox[Root.MaxPenCount];
        Panel [] comboPensLineStyle = new Panel[Root.MaxPenCount];
        CheckBox[] comboPensFading = new CheckBox[Root.MaxPenCount];
        PictureBox pboxDefaultFontColor = new PictureBox();
        PictureBox pboxDefaultTagColor = new PictureBox();
        //Label lbcbPens, lbpboxPens, lbcomboPensAlpha, lbcomboPensWidth, lbcomboPensFading;

		Label[] lbHotkeyPens = new Label[Root.MaxPenCount];
		HotkeyInputBox[] hiPens = new HotkeyInputBox[Root.MaxPenCount];

        HotkeyInputBox HotkeyBox(string name)
        {
            Control[] found = Controls.Find(name, true);
            if (found.Length == 0 || !(found[0] is HotkeyInputBox))
                throw new InvalidOperationException("HotkeyMap names a missing Options control: " + name);
            return (HotkeyInputBox)found[0];
        }

        Bitmap[] ToolBarOrientationIcons = { gInk.Properties.Resources.toolbar2Left, gInk.Properties.Resources.toolbar2Right,
                                             gInk.Properties.Resources.toolbar2Up, gInk.Properties.Resources.toolbar2Down };

        public FormOptions(Root root)
		{
			Root = root;
			InitializeComponent();
            int i = PenPanel.Left;
            PenPanel.Left = 0;
            PenPanel.Width += i;
            for (int p = 0; p < Root.MaxPenCount; p++)
			{
				//int top = p * (int)(this.Height * 0.075) + (int)(this.Height * 0.09);
                //int top = lbPens0.Top + p * (lbPens1.Top-lbPens0.Top);
                /*lbPens[p] = new Label();
				lbPens[p].Left = (int)(this.Width / 500.0 * 60);
				lbPens[p].Width = 80;
				lbPens[p].Top = top;*/

                lbPens[p] = new Label();

				cbPens[p] = new CheckBox();
				cbPens[p].CheckedChanged += cbPens_CheckedChanged;

				pboxPens[p] = new PictureBox();
				pboxPens[p].Click += pboxPens_Click;

				comboPensAlpha[p] = new ComboBox();
				comboPensAlpha[p].TextChanged += comboPensAlpha_TextChanged;

				comboPensWidth[p] = new ComboBox();
				comboPensWidth[p].TextChanged += comboPensWidth_TextChanged;

                comboPensLineStyle[p] = new Panel();
                comboPensLineStyle[p].Click += comboPensLineStyle_Changed;

                comboPensFading[p] = new CheckBox();
                comboPensFading[p].CheckedChanged += comboPensFading_Changed;

                PenPanel.Controls.Add(lbPens[p]);
                PenPanel.Controls.Add(cbPens[p]);
                PenPanel.Controls.Add(pboxPens[p]);
                PenPanel.Controls.Add(comboPensAlpha[p]);
                PenPanel.Controls.Add(comboPensWidth[p]);
                PenPanel.Controls.Add(comboPensLineStyle[p]);
                PenPanel.Controls.Add(comboPensFading[p]);

                if (p >= Root.MaxDisplayedPens)
                    continue;

                lbHotkeyPens[p] = new Label();
                hiPens[p] = new HotkeyInputBox();
                hiPens[p].OnHotkeyChanged += hi_OnHotkeyChanged;

                tabPage3.Controls.Add(lbHotkeyPens[p]);
                tabPage3.Controls.Add(hiPens[p]);
            }
            tabPage1.Controls.Add(pboxDefaultFontColor);
            pboxDefaultFontColor.Name = "FontColor";
            pboxDefaultFontColor.Width = 15;
            pboxDefaultFontColor.Height = 15;
            pboxDefaultFontColor.BorderStyle = BorderStyle.FixedSingle;
            pboxDefaultFontColor.Left = DefaultFontColorCb.Right + 3;
            pboxDefaultFontColor.Top = DefaultFontColorCb.Top;
            pboxDefaultFontColor.Click += pboxFont_Click;

            tabPage1.Controls.Add(pboxDefaultTagColor);
            pboxDefaultTagColor.Name = "TagColor";
            pboxDefaultTagColor.Width = 15;
            pboxDefaultTagColor.Height = 15;
            pboxDefaultTagColor.BorderStyle = BorderStyle.FixedSingle;
            pboxDefaultTagColor.Left = DefaultTagColorCb.Right + 3;
            pboxDefaultTagColor.Top = DefaultTagColorCb.Top;
            pboxDefaultTagColor.Click += pboxFont_Click;

            LayoutGeneralTab();  // before the theme, so the new section boxes get styled too
            Theme.Apply(this);   // after the pen rows and colour boxes above are created
            Theme.Primary(SaveConfigBtn);   // before AnimateHover, which only takes the plain buttons
            Theme.AnimateHover(this);
            Load += (s, e) => CreatePages();
            Disposed += (s, e) => { if (monoFont != null) monoFont.Dispose(); };
            TabFade.Attach(VideoTabCtrl);
            if (ToolbarDwg.BackgroundImage != null)
                ToolbarDwg.BackgroundImage = Theme.Lighten(ToolbarDwg.BackgroundImage);
        }

        // Tab pages create their controls the first time they are shown, which made the first visit to
        // Pens or Hotkeys (100+ controls each) stall. Visiting every page once before the window appears
        // moves that cost to opening.
        private void CreatePages()
        {
            int sel = VideoTabCtrl.SelectedIndex;
            VideoTabCtrl.SuspendLayout();
            for (int i = 0; i < VideoTabCtrl.TabCount; i++)
                VideoTabCtrl.SelectedIndex = i;
            VideoTabCtrl.SelectedIndex = sel;
            VideoTabCtrl.ResumeLayout();
        }

        // the whole dialog is composed off-screen (WS_EX_COMPOSITED), so switching tabs or animating a
        // control never shows half-painted pages
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                return cp;
            }
        }

        // ---------------------------------------------------------------------------------------
        // Layout of the former "General" page. The designer still holds the controls (and their
        // events), but it put everything on one crowded page; here the settings are split over
        // separate tabs (General, Toolbar, Snapshot, Text and Arrows, Drawing Aids), each made of
        // titled sections, and the note + Save button move to a bar under the tabs so saving is
        // reachable from every tab. On the Toolbar tab, the old picture of the toolbar with tiny
        // checkboxes under it is replaced by one animated tile per button (OptionsUI.cs); the
        // designer's checkboxes stay, hidden, as the model, so the load/save code is unchanged.
        // ---------------------------------------------------------------------------------------
        GroupBox grpToolbar, grpToolbarLook, grpToolbarBehaviour, grpGeneral, grpSnapshot, grpText, grpMagnet;
        GroupBox grpRecording, grpObs, grpFfmpeg, grpPlaceholders, grpPens, grpPenOptions;
        Label lblHotkeyHint;
        float layoutScale = 1f;
        TabPage tpToolbar, tpSnapshot, tpText, tpTools;
        Panel ToolbarColorSwatch;
        GlyphButton[] OrientationBtns;

        // Captions of the controls created in code, applied again whenever the language changes.
        readonly List<Action> localizers = new List<Action>();

        void Localize(Control c, Func<string> text)
        {
            localizers.Add(() => c.Text = text());
        }

        static string Short(string s)
        {
            int i = s.IndexOf('(');
            return (i < 0 ? s : s.Substring(0, i)).Trim();
        }

        private void LayoutGeneralTab()
        {
            // designer coordinates have already been scaled by AutoScaleMode.Font; scale ours the same way
            float k = AutoScaleDimensions.Width > 0 ? CurrentAutoScaleDimensions.Width / AutoScaleDimensions.Width : 1f;
            Func<int, int> S = v => (int)Math.Round(v * k);

            Action<Control, Control, int, int> put = (parent, c, px, py) =>
            {
                if (c.Parent != parent)
                {
                    if (c.Parent != null) c.Parent.Controls.Remove(c);
                    parent.Controls.Add(c);
                }
                c.Location = new Point(S(px), S(py));
            };
            Func<TabPage, Func<string>, int, int, int, int, GroupBox> section = (page, title, px, py, w, h) =>
            {
                GroupBox g = new DarkGroupBox();
                Localize(g, title);
                g.Location = new Point(S(px), S(py));
                g.Size = new Size(S(w), S(h));
                page.Controls.Add(g);
                return g;
            };
            Action<TabPage, GroupBox, int, int, int, int> place = (page, g, px, py, w, h) =>
            {
                if (g.Parent != page) { if (g.Parent != null) g.Parent.Controls.Remove(g); page.Controls.Add(g); }
                g.Location = new Point(S(px), S(py));
                g.Size = new Size(S(w), S(h));
            };
            Func<Control, Func<string>, int, int, Label> label = (parent, text, px, py) =>
            {
                Label l = new Label();
                l.AutoSize = true;
                Localize(l, text);
                parent.Controls.Add(l);
                l.Location = new Point(S(px), S(py));
                return l;
            };
            Func<Func<string>, TabPage> newPage = title =>
            {
                TabPage p = new TabPage();
                Localize(p, title);
                p.Padding = tabPage1.Padding;
                p.Margin = tabPage1.Margin;
                p.BackColor = tabPage1.BackColor;
                return p;
            };

            Local T = Root.Local;       // one object for the whole run; changing language refills its fields
            tpToolbar = newPage(() => T.UiTabToolbar);
            tpSnapshot = newPage(() => Short(T.ButtonNameSnapshot));
            tpText = newPage(() => T.UiTabTextArrows);
            tpTools = newPage(() => T.UiTabDrawingAids);
            // TabPages.Insert is ignored until the tab control has a handle, so rebuild the list in order
            List<TabPage> pages = new List<TabPage>();
            foreach (TabPage tp in VideoTabCtrl.TabPages) pages.Add(tp);
            pages.InsertRange(pages.IndexOf(tabPage1) + 1, new[] { tpToolbar, tpSnapshot, tpText, tpTools });
            VideoTabCtrl.TabPages.Clear();
            VideoTabCtrl.TabPages.AddRange(pages.ToArray());
            VideoTabCtrl.SelectedIndex = 0;

            const int M = 14;           // page margin
            const int GAP = 14;         // between sections
            const int COLW = 478;       // column width (two columns per page)
            const int FULLW = 2 * COLW + GAP;
            const int L = 14;           // left padding inside a section
            const int TOP = 30;         // first row inside a section (below its title)
            const int ROW = 36;         // row pitch
            const int FIELD = 200;      // x of the input column inside a section
            int col1 = M, col2 = M + COLW + GAP;

            // ---- Toolbar: buttons ---------------------------------------------------------------
            // the old picture of the toolbar and the controls drawn against it are no longer shown
            foreach (Control c in new Control[] { ToolBarColorLbl, ToolbarDwg, ToolbarOrientationBtn, panel1 })
            {
                put(tpToolbar, c, 0, 0);
                c.Visible = false;
            }

            const int COLS = 7, TGAP = 10, TILEH = 100;
            int tileW = (FULLW - 2 * L - (COLS - 1) * TGAP) / COLS;
            Action<Graphics, PointF, float, Color> penWidthIcon = (g, c, size, col) =>
            {
                // three strokes of growing width (the icon font has no "line thickness" glyph)
                float w = size * 0.8f, x0 = c.X - w / 2;
                using (Pen p = new Pen(col))
                {
                    p.StartCap = p.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    float[] widths = { 1.2f, 3f, 5.5f };
                    for (int i = 0; i < 3; i++)
                    {
                        p.Width = widths[i] * size / 30f;
                        float yy = c.Y - size * 0.28f + i * size * 0.28f;
                        g.DrawLine(p, x0, yy, x0 + w, yy);
                    }
                }
            };
            var tiles = new[]
            {
                Tuple.Create((Control)cbToolsEnabled,    "\uEE56", (Func<string>)(() => T.UiDrawingTools)),
                Tuple.Create((Control)cbEraserEnabled,   "\uE75C", (Func<string>)(() => Short(T.ButtonNameErasor))),
                Tuple.Create((Control)cbPanEnabled,      "\uE7C2", (Func<string>)(() => T.UiPan)),
                Tuple.Create((Control)ZoomEnabledCb,     "\uE8A3", (Func<string>)(() => Short(T.ButtonNameZoom))),
                Tuple.Create((Control)cbPointerEnabled,  "\uE8B0", (Func<string>)(() => Short(T.ButtonNameMousePointer))),
                Tuple.Create((Control)cbWidthEnabled,    "",       (Func<string>)(() => Short(T.ButtonNamePenwidth))),
                Tuple.Create((Control)cbInkVisibleEnabled,"\uED1A",(Func<string>)(() => Short(T.ButtonNameInkVisible))),
                Tuple.Create((Control)cbSnapEnabled,     "\uE722", (Func<string>)(() => Short(T.ButtonNameSnapshot))),
                Tuple.Create((Control)cbUndoEnabled,     "\uE7A7", (Func<string>)(() => Short(T.ButtonNameUndo))),
                Tuple.Create((Control)cbClearEnabled,    "\uE74D", (Func<string>)(() => Short(T.ButtonNameClear))),
                Tuple.Create((Control)cbPagesEnabled,    "\uE8C8", (Func<string>)(() => T.UiPages)),
                Tuple.Create((Control)cbLoadSaveEnabled, "\uE74E", (Func<string>)(() => T.UiLoadSave)),
                Tuple.Create((Control)ColorPickerEnaCb,  "\uEF3C", (Func<string>)(() => T.OptionsHotkeysColorPicker)),
            };
            int rows = (tiles.Length + COLS - 1) / COLS;
            grpToolbar = section(tpToolbar, () => T.UiButtons, M, M, FULLW, TOP + rows * TILEH + (rows - 1) * TGAP + 16);
            int zoomLast = 3;
            for (int i = 0; i < tiles.Length; i++)
            {
                Control model = tiles[i].Item1;
                ToolTile tile = new ToolTile();
                tile.Glyph = tiles[i].Item2;
                Localize(tile, tiles[i].Item3);
                if (model == cbWidthEnabled) tile.DrawIcon = penWidthIcon;
                tile.Size = new Size(S(tileW), S(TILEH));
                put(grpToolbar, tile, L + (i % COLS) * (tileW + TGAP), TOP + (i / COLS) * (TILEH + TGAP));
                tile.TabIndex = i;

                CheckBox cb = model as CheckBox;
                if (cb != null)
                {
                    put(tpToolbar, cb, 0, 0);
                    cb.Visible = false;
                    tile.Checked = cb.Checked;
                    tile.CheckedChanged += (s, e) => { if (cb.Checked != tile.Checked) cb.Checked = tile.Checked; };
                    cb.CheckedChanged += (s, e) => tile.SetChecked(cb.Checked, true, false);
                }
                else // zoom: the tile switches zoom off/on, the list inside it picks the mode
                {
                    tile.BottomInset = S(30);
                    ComboBox zc = (ComboBox)model;
                    put(tile, zc, 8, TILEH - 32);
                    zc.Width = S(tileW - 16);
                    tile.Checked = zc.SelectedIndex > 0;
                    tile.CheckedChanged += (s, e) =>
                    {
                        if (tile.Checked && zc.SelectedIndex <= 0) zc.SelectedIndex = Math.Min(zoomLast, zc.Items.Count - 1);
                        else if (!tile.Checked && zc.SelectedIndex > 0) { zoomLast = zc.SelectedIndex; zc.SelectedIndex = 0; }
                    };
                    zc.SelectedIndexChanged += (s, e) => tile.SetChecked(zc.SelectedIndex > 0, true, false);
                }
            }
            // the cliparts button and the "secondary toolbar" / "two lines" options move to Appearance
            int y0 = M + (TOP + rows * TILEH + (rows - 1) * TGAP + 16) + GAP;

            // ---- Toolbar: appearance -------------------------------------------------------------
            grpToolbarLook = section(tpToolbar, () => T.UiAppearance, col1, y0, COLW, 0);
            const int LF = 130;         // input column in this narrower section
            int y = TOP;
            label(grpToolbarLook, () => T.UiBackground, L, y + 5);
            ToolbarColorSwatch = new Panel();
            ToolbarColorSwatch.BorderStyle = BorderStyle.FixedSingle;
            ToolbarColorSwatch.Size = new Size(S(56), S(24));
            ToolbarColorSwatch.Cursor = Cursors.Hand;
            ToolbarColorSwatch.Tag = "notheme";
            put(grpToolbarLook, ToolbarColorSwatch, LF, y + 1);
            Button pickColor = new Button();
            Localize(pickColor, () => T.UiChange);
            pickColor.Size = new Size(S(100), S(26));
            put(grpToolbarLook, pickColor, LF + 66, y);
            EventHandler pick = (s, e) => ToolbarDwg_Click(ToolbarDwg, EventArgs.Empty);
            pickColor.Click += pick;
            ToolbarColorSwatch.Click += pick;
            ToolbarColorSwatch.BackColor = Color.FromArgb(255, ToolbarDwg.BackColor);
            ToolbarDwg.BackColorChanged += (s, e) => ToolbarColorSwatch.BackColor = Color.FromArgb(255, ToolbarDwg.BackColor);
            y += ROW;

            label(grpToolbarLook, () => T.UiHeight, L, y + 5);
            put(grpToolbarLook, ToolBarHeight, LF, y + 2);
            ToolBarHeight.Width = S(56);
            put(grpToolbarLook, lblToolbarHeight, LF + 66, y - 1);
            lblToolbarHeight.ForeColor = Theme.Muted;
            y += ROW + 4;

            label(grpToolbarLook, () => T.UiOrientation, L, y + 6);
            string[] arrows = { "\uE72B", "\uE72A", "\uE74A", "\uE74B" };   // toLeft, toRight, toUp, toDown
            OrientationBtns = new GlyphButton[4];
            for (int i = 0; i < 4; i++)
            {
                int o = i;
                GlyphButton gb = new GlyphButton();
                gb.Glyph = arrows[i];
                gb.Size = new Size(S(40), S(30));
                put(grpToolbarLook, gb, LF + i * 46, y);
                localizers.Add(() =>
                {
                    string[] tips = T.UiUnfoldHints.Split('\n');     // left, right, up, down
                    if (o < tips.Length) toolTip.SetToolTip(gb, tips[o].Trim());
                });
                gb.Click += (s, e) =>
                {
                    Root.ToolbarOrientation = o;
                    ToolbarOrientationBtn.BackgroundImage = ToolBarOrientationIcons[o];
                };
                gb.Selected = (i == Root.ToolbarOrientation);
                OrientationBtns[i] = gb;
            }
            ToolbarOrientationBtn.BackgroundImageChanged += (s, e) =>
            {
                for (int i = 0; i < 4; i++) OrientationBtns[i].Selected = (i == Root.ToolbarOrientation);
            };
            y += ROW + 4;

            put(grpToolbarLook, SubToolsBar_cb, L, y);
            put(grpToolbarLook, PensOnTwoLinesCb, LF + 120, y);
            y += ROW - 4;

            label(grpToolbarLook, () => T.UiClipartSlots, L, y + 8);
            int cx = LF;
            foreach (Button cbtn in new[] { Clip1Btn, Clip2Btn, Clip3Btn })
            {
                cbtn.Size = new Size(S(32), S(32));
                put(grpToolbarLook, cbtn, cx, y);
                cx += 40;
            }
            ClipartsSelBtn.Size = new Size(S(100), S(28));
            put(grpToolbarLook, ClipartsSelBtn, cx + 8, y + 2);
            y += 32 + 16;
            grpToolbarLook.Height = S(y);

            // ---- Toolbar: behaviour --------------------------------------------------------------
            grpToolbarBehaviour = section(tpToolbar, () => T.UiBehaviour, col2, y0, COLW, 0);
            y = TOP;
            CheckBox moreMenuCb = new CheckBox();
            moreMenuCb.AutoSize = true;
            moreMenuCb.Checked = Root.ToolbarMoreMenu;
            moreMenuCb.CheckedChanged += (s, e) => Root.ToolbarMoreMenu = moreMenuCb.Checked;
            Localize(moreMenuCb, () => T.UiMoreMenuOption);
            foreach (CheckBox c in new[] { cbAllowDragging, StartFoldedCb, KeepUnfoldedPointerCb, AltTabActivateCb, moreMenuCb })
            {
                put(grpToolbarBehaviour, c, L, y);
                y += ROW - 4;
            }
            grpToolbarBehaviour.Height = S(y + 8);

            // ---- General: application settings + board ---------------------------------------------
            grpGeneral = section(tabPage1, () => T.UiApplication, col1, M, COLW, 0);
            y = TOP;
            put(grpGeneral, lbLanguage, L, y + 3); put(grpGeneral, comboLanguage, FIELD, y);
            comboLanguage.Width = S(COLW - FIELD - L);
            y += ROW;
            put(grpGeneral, lbCanvascursor, L, y + 3); put(grpGeneral, comboCanvasCursor, FIELD, y);
            comboCanvasCursor.Width = S(COLW - FIELD - L);
            y += ROW;
            put(grpGeneral, APIRestLbl, L, y + 3); put(grpGeneral, APIRestEd, FIELD, y);
            APIRestEd.Width = S(COLW - FIELD - L);
            y += ROW;
            label(grpGeneral, () => T.UiRedrawRate, L, y + 3);
            NumericUpDown numRedraw = new NumericUpDown();
            numRedraw.Minimum = FormDisplay.MinRedrawFps;
            numRedraw.Maximum = FormDisplay.MaxRedrawFps;
            numRedraw.Value = Math.Max(numRedraw.Minimum, Math.Min(numRedraw.Maximum, Root.RedrawFps));
            numRedraw.ValueChanged += (s, e) =>
            {
                Root.RedrawFps = (int)numRedraw.Value;
                if (Root.FormDisplay != null && !Root.FormDisplay.IsDisposed && Root.FormDisplay.Visible)
                    Root.FormDisplay.ApplyRedrawRate();
            };
            put(grpGeneral, numRedraw, FIELD, y);
            numRedraw.Width = S(70);
            Label redrawHint = label(grpGeneral, () => T.UiRedrawHint, FIELD + 78, y + 3);
            redrawHint.ForeColor = Theme.Muted;
            y += ROW + 4;
            put(grpGeneral, cbWhiteIcon, L, y);
            y += ROW - 4;
            put(grpGeneral, ShowFloatingWinCb, L, y + 4);
            SaveWindowPosBtn.Size = new Size(S(190), S(26));
            put(grpGeneral, SaveWindowPosBtn, FIELD, y);
            y += ROW + 4;
            ActivateDbgWinBtn.Font = SaveWindowPosBtn.Font;
            ActivateDbgWinBtn.Size = new Size(S(130), S(26));
            ActivateDbgWinBtn.Text = ActivateDbgWinBtn.Text.Replace("\r\n", " ").Replace("\n", " ");
            put(grpGeneral, ActivateDbgWinBtn, L, y);
            y += 26 + 16;
            grpGeneral.Height = S(y);

            place(tabPage1, BoardBx, col2, M, COLW, TOP + ROW + 26 + 16);
            put(BoardBx, BoardAtOpenLbl, L, TOP + 3);
            put(BoardBx, BoardAtOpenCombo, FIELD, TOP);
            BoardAtOpenCombo.Width = S(COLW - FIELD - L);
            put(BoardBx, BoardCustColorLbl, L, TOP + ROW + 4);
            put(BoardBx, panel2, FIELD, TOP + ROW);
            panel2.Size = new Size(S(COLW - FIELD - L), S(26));
            BoardCustColorPnl.Dock = DockStyle.Fill;

            // ---- Snapshot ------------------------------------------------------------------------
            grpSnapshot = section(tpSnapshot, () => Short(T.ButtonNameSnapshot), col1, M, COLW, 0);
            y = TOP;
            put(grpSnapshot, lbSnapshotsavepath, L, y);
            y += 24;
            const int TPL = 150;        // file-name template box
            put(grpSnapshot, btSnapPath, L, y - 1);
            btSnapPath.Size = new Size(S(26), S(23));
            put(grpSnapshot, tbSnapPath, L + 32, y);
            tbSnapPath.Width = S(COLW - L - 32 - 8 - TPL - L);
            put(grpSnapshot, tbSnapFileTemplate, COLW - L - TPL, y);
            tbSnapFileTemplate.Width = S(TPL);
            y += ROW + 8;
            put(grpSnapshot, OpenIntoSnapCb, L, y);
            y += ROW - 4;
            put(grpSnapshot, CaptStrokesOnlyCb, L, y);
            y += ROW - 4;
            put(grpSnapshot, SwapSnapsBehviorsCb, L, y);
            y += 32 + 16;
            grpSnapshot.Height = S(y);

            // ---- Text and Arrows ----------------------------------------------------------------
            grpText = section(tpText, () => Short(T.ButtonNameText), col1, M, COLW, 0);
            y = TOP;
            int btnW = 150;
            put(grpText, DefTxtLbl, L, y + 4);
            put(grpText, DefaultFontBtn, FIELD, y); DefaultFontBtn.Width = S(btnW);
            put(grpText, DefaultFontColorCb, FIELD + btnW + 12, y + 5);
            y += ROW;
            put(grpText, TextBackgroundLst, FIELD, y); TextBackgroundLst.Width = S(COLW - FIELD - L);
            y += ROW + 12;
            put(grpText, DefTagLbl, L, y + 4);
            put(grpText, TagFontBtn, FIELD, y); TagFontBtn.Width = S(btnW);
            put(grpText, DefaultTagColorCb, FIELD + btnW + 12, y + 5);
            y += 23 + 16;
            grpText.Height = S(y);
            foreach (var pair in new[] { Tuple.Create(pboxDefaultFontColor, DefaultFontColorCb), Tuple.Create(pboxDefaultTagColor, DefaultTagColorCb) })
            {
                if (pair.Item1.Parent != grpText) { if (pair.Item1.Parent != null) pair.Item1.Parent.Controls.Remove(pair.Item1); grpText.Controls.Add(pair.Item1); }
                pair.Item1.Left = pair.Item2.Right + S(4);
                pair.Item1.Top = pair.Item2.Top;
            }

            place(tpText, ArrwGrp, col2, M, COLW, TOP + 26 + 16);
            put(ArrwGrp, DefArrStartCb, L, TOP + 4);
            put(ArrwGrp, NewArrowEditBtn, COLW - L - 100, TOP);
            NewArrowEditBtn.Size = new Size(S(100), S(26));

            // ---- Drawing aids: magnet, measurement | zoom, spot -----------------------------------
            int hMag = TOP + 24 + 16;
            grpMagnet = section(tpTools, () => Short(T.ButtonNameMagn), col1, M, COLW, hMag);
            y = TOP;
            put(grpMagnet, MagnetLbl, L, y + 3);
            int mx = COLW - L - 112;
            put(grpMagnet, Magnet_TB, mx, y); Magnet_TB.Width = S(54);
            put(grpMagnet, label2, mx + 58, y + 3);
            put(grpMagnet, MagnetAngleEd, mx + 72, y); MagnetAngleEd.Width = S(30);
            put(grpMagnet, label4, mx + 104, y + 3);

            int hTwo = TOP + ROW + 20 + 16;    // sections with two rows
            place(tpTools, MeasurementBox, col1, M + hMag + GAP, COLW, hTwo);
            put(MeasurementBox, MeasureEnabledCb, COLW - 28, 0);  // enables the tool, sits on the frame like before
            y = TOP;
            // "1 pixel = [scale] [unit]    decimals [n]" (the old "( n )" squeezed the digit box into a bracket label)
            put(MeasurementBox, Measuse1Lbl, L, y + 3);
            put(MeasurementBox, Measure2ScaleEd, 84, y); Measure2ScaleEd.Width = S(60);
            put(MeasurementBox, Measure2UnitEd, 150, y); Measure2UnitEd.Width = S(60);
            Localize(label3, () => T.UiDecimals);
            label3.AutoSize = true;
            put(MeasurementBox, label3, FIELD + 30, y + 3);
            put(MeasurementBox, Measure2DigEd, FIELD + 100, y); Measure2DigEd.Width = S(30);
            y += ROW;
            put(MeasurementBox, MeasureAngleCb, L, y);
            put(MeasurementBox, MeasureWhileDrawing, FIELD, y);

            place(tpTools, ZoomBox, col2, M, COLW, hTwo);
            put(ZoomBox, ZoomDimLbl, L, TOP + 3);
            put(ZoomBox, ZoomWidthEd, 70, TOP); ZoomWidthEd.Width = S(60);
            put(ZoomBox, label1, 138, TOP + 3);
            put(ZoomBox, ZoomHeightEd, 156, TOP); ZoomHeightEd.Width = S(60);
            put(ZoomBox, ZoomScaleLbl, L, TOP + ROW + 3);
            put(ZoomBox, ZoomScaleEd, 70, TOP + ROW);
            put(ZoomBox, ZoomContinousCb, 156, TOP + ROW + 2);

            place(tpTools, SpotLightBox, col2, M + hTwo + GAP, COLW, hTwo);
            put(SpotLightBox, SpotColorPnl, L, TOP);
            put(SpotLightBox, SpotOnAltCb, L + 28, TOP);
            put(SpotLightBox, SpotRadLbl, L, TOP + ROW + 3);
            put(SpotLightBox, SpotRadTb, L + 86, TOP + ROW);

            // ---- Video: recorder choice + OBS + index file | FFmpeg + placeholders ---------------------
            // The designer page stacked every option in one column with the placeholder help as a
            // space-aligned block of text; it now follows the other tabs, and only the settings of the
            // selected recorder are enabled.
            const int VF = 130;         // input column in the video sections
            Font regular = this.Font;
            grpRecording = section(VideoTab, () => T.UiRecording, col1, M, COLW, 0);
            y = TOP;
            foreach (RadioButton rb in new[] { OptNoVideo, OptObsRecord, OptObsBcast, OptFfmpeg })
            {
                rb.Font = regular;
                rb.AutoSize = true;
                put(grpRecording, rb, L, y);
                y += 28;
            }
            grpRecording.Height = S(y + 6);
            int yv = M + y + 6 + GAP;

            grpObs = section(VideoTab, () => "OBS (WebSocket)", col1, yv, COLW, 0);
            y = TOP;
            put(grpObs, LblWsUrl, L, y + 3); put(grpObs, WsUrlTxt, VF, y); WsUrlTxt.Width = S(COLW - VF - L);
            y += ROW;
            put(grpObs, LblWsPwd, L, y + 3); put(grpObs, WsPwdTxt, VF, y); WsPwdTxt.Width = S(COLW - VF - L);
            y += ROW;
            LblObsNote.AutoSize = false;
            LblObsNote.ForeColor = Theme.Muted;
            put(grpObs, LblObsNote, L, y);
            LblObsNote.Size = new Size(S(COLW - 2 * L), S(34));
            y += 34 + 8;
            grpObs.Height = S(y);
            yv += y + GAP;

            // index file: the designer's untitled box becomes the section, its on/off check box is the title
            place(VideoTab, M3UOptions, col1, yv, COLW, 0);
            M3UOptions.Text = "";
            y = TOP;
            put(M3UOptions, LblIndexHotKey, L, y + 3); put(M3UOptions, hiCreateM3UIndex, VF + 60, y);
            hiCreateM3UIndex.Width = S(COLW - VF - 60 - L);
            y += ROW;
            put(M3UOptions, M3UIndexDefTextLbl, L, y + 3); put(M3UOptions, M3UIndexDefaultTxt, VF + 60, y);
            M3UIndexDefaultTxt.Width = S(COLW - VF - 60 - L);
            y += ROW + 2;
            put(M3UOptions, M3UIndexOnUndockCb, L, y);
            put(M3UOptions, UndockOnM3UIndexCb, L + 240, y);
            y += 28;
            put(M3UOptions, NoEditM3UIndexCb, L, y);
            y += 28 + 6;
            M3UOptions.Height = S(y);
            put(VideoTab, CreateM3u, col1 + 8, yv - 2);
            CreateM3u.BringToFront();

            grpFfmpeg = section(VideoTab, () => "FFmpeg", col2, M, COLW, 0);
            y = TOP;
            put(grpFfmpeg, LblFileName, L, y + 3); put(grpFfmpeg, FfmegFileNameTxt, VF, y);
            FfmegFileNameTxt.Width = S(COLW - VF - L);
            y += ROW;
            put(grpFfmpeg, LblFfmpegCmd, L, y);
            y += 22;
            FfmpegCmdTxt.Multiline = true;        // wraps for reading; Enter still cannot add a line break
            FfmpegCmdTxt.WordWrap = true;
            FfmpegCmdTxt.AcceptsReturn = false;
            FfmpegCmdTxt.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) e.SuppressKeyPress = true; };
            put(grpFfmpeg, FfmpegCmdTxt, L, y);
            FfmpegCmdTxt.Size = new Size(S(COLW - 2 * L), S(70));
            y += 70 + 14;
            grpFfmpeg.Height = S(y);

            grpPlaceholders = section(VideoTab, () => T.UiPlaceholders, col2, M + y + GAP, COLW, 60);
            LblFfmpegNote.Visible = false;    // its text is parsed into the table (BuildPlaceholders)
            layoutScale = k;

            // ---- Pens: the table in one section, the wheel / width / style options in another --------
            Control[] penOptions = { InverseWheelCb, WidthAtPenSelCb, Click4StrokeCb, FitToCurveEd };
            List<Control> penTable = new List<Control>();
            foreach (Control c in tabPage2.Controls)
                if (Array.IndexOf(penOptions, c) < 0) penTable.Add(c);
            int tableTop = penTable.Min(c => c.Top);
            grpPens = section(tabPage2, () => T.OptionsTabPens, M, M, FULLW, 0);
            int dyPens = S(TOP) - tableTop;
            foreach (Control c in penTable)
            {
                Point at = c.Location;
                tabPage2.Controls.Remove(c);
                grpPens.Controls.Add(c);
                c.Location = new Point(at.X, at.Y + dyPens);
            }
            // the pen rows are laid out from the column labels' x, with the panel at x = 0; a 2px inset keeps
            // the panel off the section frame
            PenPanel.Left = S(2);
            grpPens.Height = PenPanel.Bottom + S(10);
            int pensH = (int)Math.Round(grpPens.Height / k);
            grpPenOptions = section(tabPage2, () => T.MenuEntryOptions, M, M + pensH + GAP, FULLW, 0);
            put(grpPenOptions, InverseWheelCb, L, TOP);
            put(grpPenOptions, WidthAtPenSelCb, L + 330, TOP);
            put(grpPenOptions, Click4StrokeCb, L + 330, TOP + 40);
            put(grpPenOptions, FitToCurveEd, L + 690, TOP);
            grpPenOptions.Height = S(TOP + 64 + 10);

            // ---- Snapshot: an icon for the folder button ------------------------------------------
            btSnapPath.Text = "";
            btSnapPath.Font = new Font(Anim.IconFamily, 10f);
            btSnapPath.Size = new Size(S(30), tbSnapPath.Height);
            btSnapPath.Top = tbSnapPath.Top;
            localizers.Add(() => toolTip.SetToolTip(btSnapPath, T.UiChooseFolder));

            foreach (Action a in localizers) a();   // the layout below measures some of the captions

            // ---- Bar under the tabs: note + save (applies to every tab) ---------------------------
            int barTop = VideoTabCtrl.Bottom + S(8);
            this.ClientSize = new Size(this.ClientSize.Width, barTop + S(32) + S(10));
            SaveConfigBtn.Size = new Size(S(170), S(32));
            put(this, SaveConfigBtn, 0, 0);
            SaveConfigBtn.Location = new Point(VideoTabCtrl.Right - SaveConfigBtn.Width, barTop);
            put(this, lbNote, 0, 0);
            lbNote.Left = VideoTabCtrl.Left + S(4);
            PlaceNote();

            // The window can be resized, but everything above sits at fixed positions, so shrinking it
            // used to clip settings out of reach. The tabs now follow the window, each page scrolls when
            // it is smaller than its content, and the save bar stays pinned to the bottom.
            foreach (TabPage tp in VideoTabCtrl.TabPages) tp.AutoScroll = true;
            VideoTabCtrl.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            SaveConfigBtn.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            // the note keeps to the space left of the save button: it stretches with the window, ends in "…"
            // when it does not fit, and shows in full as a tooltip
            lbNote.AutoSize = false;
            lbNote.AutoEllipsis = true;
            lbNote.TextAlign = ContentAlignment.MiddleLeft;
            lbNote.Size = new Size(SaveConfigBtn.Left - lbNote.Left - S(12), lbNote.Font.Height * 2 + S(4));
            PlaceNote();
            lbNote.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            toolTip.SetToolTip(lbNote, lbNote.Text);
            lbNote.TextChanged += (s, e) => toolTip.SetToolTip(lbNote, lbNote.Text);
            Theme.DarkTabScroller(VideoTabCtrl);
            // small enough to fit beside other windows, large enough to keep the save bar usable
            this.MinimumSize = new Size(S(480), S(360));
        }

        // the note's translated text starts with blank lines that used to push it down; it is now
        // trimmed and vertically centred on the save button
        private void PlaceNote()
        {
            lbNote.Top = SaveConfigBtn.Top + (SaveConfigBtn.Height - lbNote.Height) / 2;
        }

        private void FormOptions_Load(object sender, EventArgs e)
		{
            //Root.UnsetHotkey();
            ToolbarDwg.BackColor = Color.FromArgb(Root.ToolbarBGColor[0], Root.ToolbarBGColor[1], Root.ToolbarBGColor[2], Root.ToolbarBGColor[3]);
            ToolbarOrientationBtn.BackgroundImage = ToolBarOrientationIcons[Root.ToolbarOrientation];
            if(Root.StampFileNames.Count != Root.FormCollection.ClipartsDlg.ImageListViewer.Items.Count 
                && MessageBox.Show(Root.Local.QuestionClipArtUpdate,Theme.AppName,MessageBoxButtons.YesNo)==DialogResult.Yes)
            {
                Root.StampFileNames.Clear();
                foreach (ListViewItem it in Root.FormCollection.ClipartsDlg.ImageListViewer.Items)
                    Root.StampFileNames.Add(it.ImageKey);// dlg.Images.Images.Keys[i]);
            }
            Clip1Btn.BackColor = ToolbarDwg.BackColor;
            try
            {
                if (Clip1Btn.BackgroundImage != null)
                    Clip1Btn.BackgroundImage.Dispose();
                Clip1Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes(Root.ImageStamp1.ImageStamp);
            }
            catch
            {
                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:{1} \n", "Stamp1", Root.ImageStamp1.ImageStamp));
                Clip1Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes("unknown");
            }
            Clip2Btn.BackColor = ToolbarDwg.BackColor;
            try
            {
                if (Clip2Btn.BackgroundImage != null)
                    Clip2Btn.BackgroundImage.Dispose();
                Clip2Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes(Root.ImageStamp2.ImageStamp);
            }
            catch
            {
                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:{1} \n", "Stamp2", Root.ImageStamp2.ImageStamp));
                Clip1Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes("unknown");
            }
            Clip3Btn.BackColor = ToolbarDwg.BackColor;
            try
            {
                if (Clip3Btn.BackgroundImage != null)
                    Clip3Btn.BackgroundImage.Dispose();
                Clip3Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes(Root.ImageStamp3.ImageStamp);
            }
            catch
            {
                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:{1} \n", "Stamp3", Root.ImageStamp3.ImageStamp));
                Clip1Btn.BackgroundImage = FormCollection.getImgFromDiskOrRes("unknown");
            }
            SubToolsBar_cb.Checked = Root.SubToolsEnabled;
            PensOnTwoLinesCb.Checked = Root.PensOnTwoLines;
            if (Root.EraserEnabled)
				cbEraserEnabled.Checked = true;
			if (Root.PointerEnabled)
				cbPointerEnabled.Checked = true;
			if (Root.SnapEnabled)
				cbSnapEnabled.Checked = true;
			if (Root.UndoEnabled)
				cbUndoEnabled.Checked = true;
			if (Root.ClearEnabled)
				cbClearEnabled.Checked = true;
            WidthAtPenSelCb.Checked = Root.WidthAtPenSel;
            cbWidthEnabled.Checked = Root.PenWidthEnabled;
            if (Root.PanEnabled)
				cbPanEnabled.Checked = true;
			if (Root.InkVisibleEnabled)
				cbInkVisibleEnabled.Checked = true;
            if (Root.ToolsEnabled)
                cbToolsEnabled.Checked = true;

            if (Root.WhiteTrayIcon)
				cbWhiteIcon.Checked = true;
			if (Root.AllowDraggingToolbar)
				cbAllowDragging.Checked = true;
			if (Root.AllowHotkeyInPointerMode)
				cbAllowHotkeyInPointer.Checked = true;
            cbPagesEnabled.Checked = Root.PagesEnabled;
            cbLoadSaveEnabled.Checked = Root.LoadSaveEnabled;
            ColorPickerEnaCb.Checked = Root.ColorPickerEnabled;
            SwapSnapsBehviorsCb.Checked = !Root.SwapSnapsBehaviors;

            pboxDefaultFontColor.BackColor = Color.FromArgb(255, Root.DefaultFontColor);
            pboxDefaultFontColor.AccessibleName = Root.DefaultFontColor.A.ToString();
            DefaultFontColorCb.Checked = Root.DefaultFontColor.A != 0;
            pboxDefaultFontColor.Visible = DefaultFontColorCb.Checked;

            pboxDefaultTagColor.BackColor = Color.FromArgb(255, Root.DefaultTagColor);
            pboxDefaultTagColor.AccessibleName = Root.DefaultTagColor.A.ToString();
            DefaultTagColorCb.Checked = Root.DefaultTagColor.A != 0;
            pboxDefaultTagColor.Visible = DefaultTagColorCb.Checked;

            AltTabActivateCb.Checked = Root.AltTabPointer;
            KeepUnfoldedPointerCb.Checked = Root.KeepUnDockedAtPointer;

            TextBackgroundLst.SelectedIndex = Root.TextBackground;

            MeasureEnabledCb.Checked = Root.MeasureEnabled;
            Measure2ScaleEd.Text = Root.Measure2Scale.ToString();
            Measure2DigEd.Text = Root.Measure2Digits.ToString();
            Measure2UnitEd.Text = Root.Measure2Unit;
            MeasureAngleCb.Checked = Root.MeasureAnglCounterClockwise;
            MeasureWhileDrawing.Checked = Root.MeasureWhileDrawing;

            APIRestEd.Text = Root.APIRestUrl;
            APIRestEd.BackColor = Root.APIRest.IsListening() ? Theme.Input : Theme.Invalid;

            ToolBarHeight.Text = string.Format("{0:F1}", Root.ToolbarHeight * 100);
            //MoveToolBarCb.Checked = Root.AllowDraggingToolbar;

			comboCanvasCursor.SelectedIndex = Root.CanvasCursor;

            BoardAtOpenCombo.SelectedIndex = Root.BoardAtOpening;
            BoardCustColorPnl.BackColor = Color.FromArgb(Root.Gray1[0], Root.Gray1[1], Root.Gray1[2], Root.Gray1[3]);


            tbSnapPath.Text = Root.SnapshotBasePath;
            tbSnapFileTemplate.Text = Root.SnapshotFileTemplate;
            OpenIntoSnapCb.Checked = Root.OpenIntoSnapMode;
            StartFoldedCb.Checked = Root.KeepDockedAtOpen;
            ShowFloatingWinCb.Checked = Root.FormOpacity > 0;
            ArrHdAperture.Text = (Root.ArrowAngle * 180.0 / Math.PI).ToString("#0",CultureInfo.InvariantCulture);
            ArrHdLength.Text = (Root.ArrowLen / System.Windows.SystemParameters.PrimaryScreenWidth *100.0).ToString("#0.0000",CultureInfo.InvariantCulture);
            Magnet_TB.Text = (Root.MagneticRadius / System.Windows.SystemParameters.PrimaryScreenWidth * 100.0).ToString("#0.0000", CultureInfo.InvariantCulture);
            MagnetAngleEd.Text= Root.MagneticAngle.ToString();
            DefArrStartCb.Checked = Root.DefaultArrow_start;

            ZoomEnabledCb.SelectedIndex = Root.ZoomEnabled;
            ZoomWidthEd.Text = Root.ZoomWidth.ToString();
            ZoomHeightEd.Text = Root.ZoomHeight.ToString();
            ZoomScaleEd.Text = Root.ZoomScale.ToString();
            ZoomContinousCb.Checked = Root.ZoomContinous;

            SpotColorPnl.BackColor = Root.SpotLightColor;
            SpotOnAltCb.Checked = Root.SpotOnAlt;
            SpotRadTb.Text = (Root.SpotLightRadius / System.Windows.SystemParameters.PrimaryScreenWidth * 100.0).ToString("#0.0", CultureInfo.InvariantCulture);

            CaptStrokesOnlyCb.Checked = Root.StrokesOnlySnapshot;

            lbNote.ForeColor = Theme.Muted;

            //lbPens[0] = lbPens0; lbPens[1] = lbPens1; lbPens[2] = lbPens2; lbPens[3] = lbPens3; lbPens[4] = lbPens4;
            //lbPens[5] = lbPens5; lbPens[6] = lbPens6; lbPens[7] = lbPens7; lbPens[8] = lbPens8; lbPens[9] = lbPens9;

            for (int p = 0; p < Root.MaxPenCount; p++)
			{
				//int top = p * (int)(this.Height * 0.075) + (int)(this.Height * 0.09);
                int top = lbPens0.Top - PenPanel.Top + p * (lbPens1.Top-lbPens0.Top);
                /*lbPens[p] = new Label();
				lbPens[p].Left = (int)(this.Width / 500.0 * 60);
				lbPens[p].Width = 80;
				lbPens[p].Top = top;*/

                lbPens[p].Left = lbPens0.Left;           
                lbPens[p].Top = top;

                cbPens[p].Left = lbcbPens.Left + 10;// (int)(this.Width / 500.0 * 30);
				cbPens[p].Width = 25;
				cbPens[p].Top = top - 5;
				cbPens[p].Text = "";
				cbPens[p].Checked = Root.PenEnabled[p];

                pboxPens[p].Left = lbpboxPens.Left + 10;// (int)(this.Width / 500.0 * 130);
				pboxPens[p].Top = top;
				pboxPens[p].Width = 15;
				pboxPens[p].Height = 15;
				pboxPens[p].BackColor = Root.PenAttr[p].Color;

                comboPensAlpha[p].Left = lbcomboPensAlpha.Left;// (int)(this.Width / 500.0 * 180);
				comboPensAlpha[p].Top = top - 2;
				comboPensAlpha[p].Width = 60;
				comboPensAlpha[p].Text = (255 - Root.PenAttr[p].Transparency).ToString();

                comboPensWidth[p].Left = lbcomboPensWidth.Left;// (int)(this.Width / 500.0 * 270);
				comboPensWidth[p].Top = top - 2;
				comboPensWidth[p].Width = 60;
				comboPensWidth[p].Text = ((int)Root.PenAttr[p].Width).ToString();

                comboPensLineStyle[p].Left = lbLineStyle.Left + 5;// (int)(this.Width / 500.0 * 270);
                comboPensLineStyle[p].Top = top - 2;
                comboPensLineStyle[p].Height = comboPensWidth[p].Height;
                comboPensLineStyle[p].Width = comboPensWidth[p].Height*2;
                comboPensLineStyle[p].BackgroundImageLayout = ImageLayout.Stretch;
                comboPensLineStyle[p].BackgroundImage = FormCollection.getImgFromDiskOrRes("DashStyle"+ Root.LineStyleToString(Root.PenAttr[p].ExtendedProperties));
                comboPensLineStyle[p].Tag = p;

                comboPensFading[p].Left = lbcomboPensFading.Left + 10;  // (int)(this.Width / 500.0 * 380);
                comboPensFading[p].Top = top - 2;
                comboPensFading[p].Width = 20;
                comboPensFading[p].Checked = Root.PenAttr[p].ExtendedProperties.Contains(Root.FADING_PEN);
            }

            FadingTimeEd.Text = Root.TimeBeforeFading.ToString();
            InverseWheelCb.Checked = Root.InverseMousewheel;
            FitToCurveEd.Checked = Root.FitToCurve;
            Click4StrokeCb.Checked = Root.ButtonClick_For_LineStyle;

            //cbAllowHotkeyInPointer.Top = (int)(this.Height * 0.18);
            ExtraPensCb.Checked = Root.PensExtraSet;
            for (int p = 0; p < Root.MaxDisplayedPens; p++)
			{
				//int top = p * (hiEraser.Top - hiLasso.Top) + hiLasso.Top;
				lbHotkeyPens[p].Left = lbHkColorEdit.Left;
				lbHotkeyPens[p].Width = 80;
				lbHotkeyPens[p].Top = p * (lbHkEraser.Top - lbHkLasso.Top) + lbHkLasso.Top;

				hiPens[p].Hotkey = Root.Hotkey_Pens[p];
				hiPens[p].Left = hiColorEdit.Left;
				hiPens[p].Width = hiColorEdit.Width;
				hiPens[p].Top = p * (hiEraser.Top - hiLasso.Top) + hiLasso.Top;
			}

            //AltAsOneCommandCb.Checked = Root.AltAsOneCommand;
            if (Root.AltAsOneCommand == 2)
                AltAsOneCommandCb.CheckState = CheckState.Checked;
            else if (Root.AltAsOneCommand == 1)
                AltAsOneCommandCb.CheckState = CheckState.Indeterminate;
            else
                AltAsOneCommandCb.CheckState = CheckState.Unchecked;
                       
            SnapInPointerHoldCb.SelectedIndex = (int)(Root.SnapInPointerHoldKey);
            SnapInPointerTwiceCb.SelectedIndex = (int)(Root.SnapInPointerPressTwiceKey);

            // every named hotkey with a box in this dialog edits Root's Hotkey object in place
            foreach (HotkeyDef def in HotkeyMap.All)
                if (def.OptionsBox != null)
                    HotkeyBox(def.OptionsBox).Hotkey = Root.Hotkeys[def.Id];

            CbHKRot_Stroke.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_Stroke.Tag)) != 0;
            CbHKRot_Solid.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_Solid.Tag)) != 0;
            CbHKRot_Dash.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_Dash.Tag)) != 0;
            CbHKRot_Dot.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_Dot.Tag)) != 0;
            CbHKRot_DashDot.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_DashDot.Tag)) != 0;
            CbHKRot_DashDotDot.Checked = (Root.LineStyleRotateEnabled & (int)(CbHKRot_DashDotDot.Tag)) != 0;

            WsUrlTxt.Text = Root.ObsUrl;
            WsPwdTxt.Text = Root.ObsPwd;
            FfmegFileNameTxt.Text = Root.FFMpegFileName;
            FfmpegCmdTxt.Text = Root.FFMpegCmd;

            CreateM3u.Checked = Root.CreateM3U;
            M3UIndexOnUndockCb.Checked = Root.CreateIndexOnUndock;
            M3UIndexDefaultTxt.Text = Root.IndexDefaultText;
            UndockOnM3UIndexCb.Checked = Root.UndockOnIndexCreate;
            NoEditM3UIndexCb.Checked = Root.NoEditM3UEntry;

            switch (Root.VideoRecordMode)
            {
                case VideoRecordMode.NoVideo :
                    OptNoVideo.Checked = true;
                    break;
                case VideoRecordMode.OBSRec:
                    OptObsRecord.Checked = true;
                    break;
                case VideoRecordMode.OBSBcst:
                    OptObsBcast.Checked = true;
                    break;
                case VideoRecordMode.FfmpegRec:
                    OptFfmpeg.Checked = true;
                    break;
                default:
                    throw new System.Exception(String.Format("unk video recording mode", Root.VideoRecordMode));
            }

            FormOptions_LocalReload();
		}

        private void FormOptions_Shown(object sender, EventArgs e)
        {
            FormOptions_Load(sender, e);
        }

        private void FormOptions_LocalReload()
		{   string shortTxt(string sin)
            {
                int i = sin.IndexOf("(");
                if (i < 0) i = sin.Length;
                return sin.Substring(0, i);
            }
			this.Text = Root.Local.MenuEntryOptions + " - " + Theme.AppName;
            foreach (Action a in localizers) a();
			tabPage1.Text = Root.Local.OptionsTabGeneral;
			tabPage2.Text = Root.Local.OptionsTabPens;
			tabPage3.Text = Root.Local.OptionsTabHotkeys;
            SubToolsBar_cb.Text = Root.Local.SubToolsBarCbText;
            PensOnTwoLinesCb.Text = Root.Local.OptionPensOnTwoLinesCb;
            this.ToolBarColorLbl.Text = Root.Local.OptionsGeneralToolBarColorText;
            this.ClipartsSelBtn.Text = shortTxt(Root.Local.ButtonNameClipArt);
            this.AltTabActivateCb.Text = Root.Local.OptionsGeneralAltTabActivateText;
            this.KeepUnfoldedPointerCb.Text = Root.Local.OptionsGeneralUnDockedInPointerText;
            // drop the blank lines the old layout used as spacing
            this.lblToolbarHeight.Text = string.Join("\n", Root.Local.OptionsGeneralToolbarHeight.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries));
			this.lbLanguage.Text = Root.Local.OptionsGeneralLanguage;
			this.lbCanvascursor.Text = Root.Local.OptionsGeneralCanvascursor;
			this.lbSnapshotsavepath.Text = Root.Local.OptionsGeneralSnapshotsavepath;
            this.OpenIntoSnapCb.Text = Root.Local.OptionsGeneralOpenIntoSnapMode;
            this.StartFoldedCb.Text = Root.Local.OptionGeneralStartFolded;
            this.cbWhiteIcon.Text = Root.Local.OptionsGeneralWhitetrayicon;
			this.cbAllowDragging.Text = Root.Local.OptionsGeneralAllowdragging;
            this.APIRestLbl.Text = Root.Local.OptionsGeneralAPIRest;
            this.ShowFloatingWinCb.Text = Root.Local.OptionsGeneralShowFloatingWindow;
            this.SaveWindowPosBtn.Text = Root.Local.OptionsGeneralSaveFloatingWindowPos;
            this.ArrwGrp.Text = Root.Local.OptionsGeneralArrowHead;
            this.ArrHdAptLbl.Text = Root.Local.OptionsGeneralArrowHeadApt;
            this.ArrHdLenLbl.Text = Root.Local.OptionsGeneralArrowHeadLen;
            this.NewArrowEditBtn.Text = shortTxt(Root.Local.ButtonNameArrow);
            this.DefTxtLbl.Text = shortTxt(Root.Local.ButtonNameText) + " - " + Root.Local.OptionsGeneralDefaultTextLbl;
            this.DefaultFontBtn.Text = Root.Local.OptionsGeneralDefaultTextBtn;
            this.DefTagLbl.Text = shortTxt(Root.Local.ButtonNameNumb)+" - "+Root.Local.OptionsGeneralDefaultTextLbl;
            this.TagFontBtn.Text = Root.Local.OptionsGeneralDefaultTextBtn;
            this.DefArrStartCb.Text = Root.Local.OptionsGeneralDefaultArrHdBtn;
            this.MagnetLbl.Text = Root.Local.OptionsGeneralMagnetLbl;
            this.SaveConfigBtn.Text = Root.Local.OptionsGeneralSaveConfigToFile;
            this.CaptStrokesOnlyCb.Text = Root.Local.OptionsCaptureStrokesOnly;
            this.ColorPickerEnaCb.Text = Root.Local.OptionsHotkeysColorPicker;
            this.SwapSnapsBehviorsCb.Text = Root.Local.OptionsSwapSnapshotBehavior;

            MeasurementBox.Text = Root.Local.OptionMeasureGroup;
            Measuse1Lbl.Text = Root.Local.OptionMeasureLenLabel;
            MeasureAngleCb.Text = Root.Local.OptionMeasureAngle;
            MeasureWhileDrawing.Text = Root.Local.OptionMeasureWhileDrawing;

            this.lbNote.Text = Root.Local.OptionsGeneralNotePenwidth.Trim('\n', '\r');
            PlaceNote();

            {
                int i = 0;
                foreach(string st in Root.Local.OptionsZoomEnabled.Split('\n'))
                    this.ZoomEnabledCb.Items[i++]=st;
            }
            {
                int i = 0;
                foreach (string st in Root.Local.TextFramingText.Split(';'))
                    this.TextBackgroundLst.Items[i++] = st;
            }
            this.ZoomBox.Text = Root.Local.ButtonNameZoom;
            this.ZoomDimLbl.Text = Root.Local.OptionsZoomDim;
            this.ZoomScaleLbl.Text = Root.Local.OptionsZoomScale;
            this.ZoomContinousCb.Text = Root.Local.OptionsZoomContinous;

            this.SpotLightBox.Text = Root.Local.OptionsSpotLightBox;
            this.SpotOnAltCb.Text = Root.Local.OptionsSpotOnAlt;
            this.SpotRadLbl.Text = Root.Local.OptionsSpotLightRadius;

            this.ActivateDbgWinBtn.Text = Root.Local.ButtonActivateDebug;

            this.SnapInPointerGrp.Text = Root.Local.OptionsHotKeySnapInPointerGrp;
            this.SnapInPointerLbl.Text = Root.Local.OptionsHotKeySnapInPointerLbl;

            {
                int i = 0;
                foreach(string st in Root.Local.OptionsHotKeySnapInPointerKeys.Split('\n'))
                {
                    this.SnapInPointerHoldCb.Items[i] = st;
                    this.SnapInPointerTwiceCb.Items[i++] = st;
                }
            }
            this.ExtraPensCb.Text = Root.Local.OptionHotkeysExtraPens;
            this.AltAsOneCommandCb.Text = Root.Local.OptionsHotKeyAltAsOneCommand;
            this.lbHkFadingToggle.Text = Root.Local.ButtonNameToogle;
			this.lbHkClear.Text = shortTxt(Root.Local.ButtonNameClear);
            this.lbHkVideo.Text = shortTxt(Root.Local.ButtonNameVideo);
			this.lbHkEraser.Text = shortTxt(Root.Local.ButtonNameErasor);
			this.lbHkInkVisible.Text = shortTxt(Root.Local.ButtonNameInkVisible);
			this.lbHkPan.Text = shortTxt(Root.Local.ButtonNamePan);
            this.lbHkScaleRotate.Text = shortTxt(Root.Local.ButtonNameScaleRotate);
			this.lbHkRedo.Text = shortTxt(Root.Local.ButtonNameRedo);
			this.lbHkSnapshot.Text = shortTxt(Root.Local.ButtonNameSnapshot);
            this.lbHkUndo.Text = shortTxt(Root.Local.ButtonNameUndo);
            this.lbHkDockUndock.Text = shortTxt(Root.Local.ButtonNameDock);
            this.lbHkClose.Text = Root.Local.ButtonNameClose;
            this.lbHkUndo.Text = shortTxt(Root.Local.ButtonNameUndo);

            this.lbHkHand.Text = shortTxt(Root.Local.ButtonNameHand);
            this.lbHkLine.Text = shortTxt(Root.Local.ButtonNameLine);
            this.lbHkRect.Text = shortTxt(Root.Local.ButtonNameRect);
            this.lbHkOval.Text = shortTxt(Root.Local.ButtonNameOval);
            this.lbHkArrow.Text = shortTxt(Root.Local.ButtonNameArrow);
            this.lbHkNumb.Text = shortTxt(Root.Local.ButtonNameNumb);
            this.lbHkText.Text = shortTxt(Root.Local.ButtonNameText);
            this.lbHkEdit.Text = shortTxt(Root.Local.ButtonNameEdit);
            this.lbHkMagn.Text = shortTxt(Root.Local.ButtonNameMagn);
            this.lbHkClipart.Text = shortTxt(Root.Local.ButtonNameClipArt);
            this.lbHkClipart1.Text = shortTxt(Root.Local.ButtonNameClipArt) + " 1";
            this.lbHkClipart2.Text = shortTxt(Root.Local.ButtonNameClipArt) + " 2";
            this.lbHkClipart3.Text = shortTxt(Root.Local.ButtonNameClipArt) + " 3";
            this.lbHkZoom.Text = shortTxt(Root.Local.ButtonNameZoom);
            this.lbHkPrevPage.Text = shortTxt(Root.Local.PagePrevHK);
            this.lbHkNextPage.Text = shortTxt(Root.Local.PageNextHK);
            this.lbHkLoadStrokes.Text = shortTxt(Root.Local.LoadStroke);
            this.lbHkSaveStrokes.Text = shortTxt(Root.Local.SaveStroke);

            this.lbHkLineStyle.Text = Root.Local.OptionsLineStyle;
            this.lbHkPenWidthPlus.Text = Root.Local.OptionsHotkeysPenWidthPlus;
            this.lbHkPenWidthMinus.Text = Root.Local.OptionsHotkeysPenWidthMinus;

            this.lbHkColorPickup.Text = Root.Local.OptionsHotkeysColorPicker;
            this.lbHkColorEdit.Text = Root.Local.OptionsHotkeysColorEdit;
            this.lbHkLasso.Text = shortTxt(Root.Local.ButtonNameLasso);

            this.lbGlobalHotkey.Text = Root.Local.OptionsHotkeysglobal;
            this.cbAllowHotkeyInPointer.Text = Root.Local.OptionsHotkeysEnableinpointer;

            foreach(Control ct in this.tabPage3.Controls)
            {
                if (ct.GetType() == typeof(HotkeyInputBox))
                    ((HotkeyInputBox)ct).UpdateText();
            }

			this.comboCanvasCursor.Items[0] = Root.Local.OptionsGeneralCanvascursorArrow;
			this.comboCanvasCursor.Items[1] = Root.Local.OptionsGeneralCanvascursorPentip;

            this.BoardBx.Text = Root.Local.OptionsGeneralBoardBox;
            this.BoardAtOpenLbl.Text = Root.Local.OptionsGeneralBoardAtOpenLbl;
            this.BoardCustColorLbl.Text = Root.Local.OptionsGeneralBoardCustColorLbl;
            this.BoardAtOpenCombo.Items[0] = Root.Local.BoardTransparent;
            this.BoardAtOpenCombo.Items[1] = Root.Local.BoardWhite;
            this.BoardAtOpenCombo.Items[2] = Root.Local.BoardGray;
            this.BoardAtOpenCombo.Items[3] = Root.Local.BoardBlack;
            this.BoardAtOpenCombo.Items[4] = Root.Local.BoardLast;

            // Video Tab
            this.VideoTab.Text = Root.Local.VideoTab;
            this.OptNoVideo.Text = Root.Local.OptNoVideo;
            this.OptObsRecord.Text = Root.Local.OptObsRecord;
            this.OptObsBcast.Text = Root.Local.OptObsBcast;
            this.LblWsUrl.Text = Root.Local.LblWsUrl;
            this.LblWsPwd.Text = Root.Local.LblWsPwd;
            this.LblObsNote.Text = Root.Local.LblObsNote;
            this.OptFfmpeg.Text = Root.Local.OptFfmpeg;
            this.LblFfmpegCmd.Text = Root.Local.LblFfmpegCmd;
            this.LblFfmpegNote.Text = Root.Local.LblFfmpegNote;

            CreateM3u.Text = Root.Local.CreateM3UGroup;
            M3UIndexOnUndockCb.Text = Root.Local.CreateIndexOnUndock;
            LblIndexHotKey.Text = Root.Local.LblM3UIndexHotKey;
            M3UIndexDefTextLbl.Text = Root.Local.M3UIndexDefaultText;
            UndockOnM3UIndexCb.Text = Root.Local.UndockOnM3UIndexCreate;
            NoEditM3UIndexCb.Text = Root.Local.NoEditM3UIndex;

            for (int p = 0; p < Root.MaxPenCount; p++)
			{
				comboPensAlpha[p].Items.Clear();
				comboPensWidth[p].Items.Clear();
				comboPensAlpha[p].Items.AddRange(new object[] { Root.Local.OptionsPensPencil, Root.Local.OptionsPensHighlighter });
				comboPensWidth[p].Items.AddRange(new object[] { Root.Local.OptionsPensThin, Root.Local.OptionsPensNormal, Root.Local.OptionsPensThick });
                lbPens[p].Text = Root.Local.ButtonNamePen[p];
                if (p >= Root.MaxDisplayedPens)
                    continue;
				lbHotkeyPens[p].Text = Root.Local.ButtonNamePen[p];

			}
            lbcbPens.Text = Root.Local.OptionsPensShow;
            lbpboxPens.Text = Root.Local.OptionsPensColor;
            lbcomboPensAlpha.Text = Root.Local.OptionsPensAlpha;
            lbcomboPensWidth.Text = Root.Local.OptionsPensWidth;
            lbcomboPensFading.Text = Root.Local.OptionsPensFading;
            WidthAtPenSelCb.Text = Root.Local.OptionsPensWidthAtSelection;
            InverseWheelCb.Text = Root.InverseMousewheel ? Root.Local.OptionsInverseMouseWheelChecked : Root.Local.OptionsInverseMouseWheel;
            FitToCurveEd.Text = Root.Local.OptionsFitToCurve;
            lbLineStyle.Text = Root.Local.OptionsLineStyle;
            Click4StrokeCb.Text = Root.Local.OptionsClick4Stroke;
            //CreateM3u.Text = Root.Local.CreateM3uText;
            //LblIndexHotKey.Text = Root.Local.LblIndexHotKey;

            comboLanguage.Items.Clear();
			List<string> langs = Root.Local.GetLanguagenames();
			foreach (string languagename in langs)
			{
				comboLanguage.Items.Add(languagename);
			}

			string ln = Root.Local.GetLanguagenameByFilename(Root.Local.CurrentLanguageFile);
			if (comboLanguage.Items.Contains(ln))
				comboLanguage.SelectedIndex = comboLanguage.Items.IndexOf(ln);
            AfterLocalReload();
		}

        // Fix-ups that depend on the translated texts, which only arrive after the layout above.
        private void AfterLocalReload()
        {
            Func<int, int> S = v => (int)Math.Round(v * layoutScale);

            // the hotkey-delete hint was glued to a check box caption with a run of spaces, so it ran
            // under the "Snapshot in pointer mode" box; it gets its own line under that box
            string t = cbAllowHotkeyInPointer.Text ?? "";
            int cut = t.IndexOf("     ", StringComparison.Ordinal);
            string hint = "";
            if (cut > 0)
            {
                hint = t.Substring(cut).Trim();
                cbAllowHotkeyInPointer.Text = t.Substring(0, cut).TrimEnd();
            }
            if (lblHotkeyHint == null)
            {
                lblHotkeyHint = new Label();
                lblHotkeyHint.AutoSize = true;
                lblHotkeyHint.BackColor = Color.Transparent;
                lblHotkeyHint.ForeColor = Theme.Muted;
                lblHotkeyHint.MaximumSize = new Size(tabPage3.Width - SnapInPointerGrp.Left - S(14), 0);
                tabPage3.Controls.Add(lblHotkeyHint);
            }
            lblHotkeyHint.Text = hint;
            lblHotkeyHint.Visible = hint.Length > 0;
            lblHotkeyHint.Location = new Point(SnapInPointerGrp.Left + S(2), SnapInPointerGrp.Bottom + S(6));

            // the colour check boxes next to the font buttons had no caption
            foreach (var pair in new[] { Tuple.Create(DefaultFontColorCb, pboxDefaultFontColor), Tuple.Create(DefaultTagColorCb, pboxDefaultTagColor) })
            {
                pair.Item1.Text = Root.Local.UiColour;
                pair.Item2.Left = pair.Item1.Right + S(4);
                pair.Item2.Top = pair.Item1.Top + (pair.Item1.Height - pair.Item2.Height) / 2;
            }

            if (grpPlaceholders != null) BuildPlaceholders();
            UpdateVideoSections();
        }

        /// <summary>
        /// The FFmpeg placeholder help (a translated, space-aligned text) as a two-column table:
        /// the token in gold monospace, its meaning beside it.
        /// </summary>
        private void BuildPlaceholders()
        {
            Func<int, int> S = v => (int)Math.Round(v * layoutScale);
            const int L = 14, TOP = 30, TOKW = 176;
            string[] lines = (LblFfmpegNote.Text ?? "").Replace("\r", "").Split('\n');

            grpPlaceholders.SuspendLayout();
            foreach (Control c in grpPlaceholders.Controls.Cast<Control>().ToArray())
            {
                grpPlaceholders.Controls.Remove(c);
                c.Dispose();
            }
            if (lines.Length > 0)
            {
                string head = lines[0].Trim();
                int colon = head.IndexOfAny(new[] { ':', '\uFF1A' });
                if (colon >= 0) head = head.Substring(colon + 1).Trim();
                if (head.Length > 0) grpPlaceholders.Text = char.ToUpper(head[0]) + head.Substring(1);
            }
            if (monoFont == null) monoFont = new Font("Consolas", this.Font.SizeInPoints + 0.5f);
            int y = S(TOP);
            int descW = grpPlaceholders.Width - S(L + TOKW + L);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int sep = line.IndexOf(" :", StringComparison.Ordinal);
                if (sep < 0) sep = line.IndexOfAny(new[] { ':', '\uFF1A' });   // also a full-width colon
                if (sep <= 0) continue;
                string token = line.Substring(0, sep).Trim();
                string desc = line.Substring(sep + 1).Trim().TrimStart(':', '\uFF1A').Trim();

                Label tok = new Label();
                tok.AutoSize = true;
                tok.Font = monoFont;
                tok.ForeColor = Theme.Accent;
                tok.BackColor = Color.Transparent;
                tok.Text = token;
                tok.UseMnemonic = false;
                tok.Location = new Point(S(L), y);
                grpPlaceholders.Controls.Add(tok);

                Label d = new Label();
                d.AutoSize = false;
                d.ForeColor = Theme.Muted;
                d.BackColor = Color.Transparent;
                d.UseMnemonic = false;
                d.Text = desc;
                int h = TextRenderer.MeasureText(desc, this.Font, new Size(descW, 0), TextFormatFlags.WordBreak).Height;
                d.Size = new Size(descW, h);
                d.Location = new Point(S(L + TOKW), y + 1);
                grpPlaceholders.Controls.Add(d);

                y += Math.Max(h, tok.PreferredHeight) + S(7);
            }
            grpPlaceholders.Height = y + S(6);
            grpPlaceholders.ResumeLayout();
            Theme.ApplyChildren(grpPlaceholders);
        }
        Font monoFont;

        /// <summary>Only the selected recorder's settings are editable.</summary>
        private void UpdateVideoSections()
        {
            if (grpObs == null) return;
            VideoRecordMode m = Root.VideoRecordMode;
            grpObs.Enabled = m == VideoRecordMode.OBSRec || m == VideoRecordMode.OBSBcst;
            grpFfmpeg.Enabled = m == VideoRecordMode.FfmpegRec;   // the placeholder help stays readable
            CreateM3u.Enabled = m != VideoRecordMode.NoVideo;
        }

		private void comboPensAlpha_TextChanged(object sender, EventArgs e)
		{
			for (int p = 0; p < Root.MaxPenCount; p++)
				if ((ComboBox)sender == comboPensAlpha[p])
				{
					byte o;
					if (byte.TryParse(comboPensAlpha[p].Text, out o) && o >= 0 && o <= 255)
					{
						Root.PenAttr[p].Transparency = (byte)(255 - o);
						comboPensAlpha[p].BackColor = Theme.Input;
					}
					else
					{
						comboPensAlpha[p].BackColor = Theme.Invalid;
					}
				}
		}

		private void comboPensWidth_TextChanged(object sender, EventArgs e)
		{
			for (int p = 0; p < Root.MaxPenCount; p++)
				if ((ComboBox)sender == comboPensWidth[p])
				{
					float o;
                    			if (float.TryParse(comboPensWidth[p].Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint , CultureInfo.InvariantCulture, out o) && o > 0 && o <= 3000)
					{
						Root.PenAttr[p].Width = o;
						comboPensWidth[p].BackColor = Theme.Input;
					}
					else
					{
						comboPensWidth[p].BackColor = Theme.Invalid;
					}
				}
		}

        private void comboPensFading_Changed(object sender, EventArgs e)
        {
            for (int p = 0; p < Root.MaxPenCount; p++)
                if ((CheckBox)sender == comboPensFading[p])
                {
                    if (((CheckBox)sender).Checked)
                    {
                        Root.PenAttr[p].ExtendedProperties.Add(Root.FADING_PEN, Root.TimeBeforeFading);
                    }
                    else
                    {
                        Root.PenAttr[p].ExtendedProperties.Unset(Root.FADING_PEN);;
                    }
                }
        }

        private void pboxFont_Click(object sender, EventArgs e)
        {
            PictureBox pb = ((PictureBox)sender);
            PenModifyDlg dlg = new PenModifyDlg(Root);
            Microsoft.Ink.DrawingAttributes da = new Microsoft.Ink.DrawingAttributes();
            da.Color = pb.BackColor;
            da.Transparency = (byte)(255 - byte.Parse(pb.AccessibleName));
            if (dlg.ModifyPen(ref da))
            {
                pb.BackColor = da.Color;
                pb.AccessibleName = (255 - da.Transparency).ToString();
                if (pb.Name.Contains("Font"))
                    Root.DefaultFontColor = Color.FromArgb(255 - da.Transparency, da.Color);
                else
                    Root.DefaultTagColor = Color.FromArgb(255 - da.Transparency, da.Color);
            }
        }

        private void pboxPens_Click(object sender, EventArgs e)
		{
			for (int p = 0; p < Root.MaxPenCount; p++)
				if ((PictureBox)sender == pboxPens[p])
				{
                    PenModifyDlg dlg = new PenModifyDlg(Root);
                    if (dlg.ModifyPen(ref Root.PenAttr[p]))
                    {
                        (sender as PictureBox).BackColor = Color.FromArgb(255, Root.PenAttr[p].Color);
                        comboPensAlpha[p].Text = string.Format("{0}", 255-Root.PenAttr[p].Transparency);
                        comboPensWidth[p].Text = string.Format("{0:N0}", Root.PenAttr[p].Width);
                        comboPensFading[p].Checked = Root.PenAttr[p].ExtendedProperties.Contains(Root.FADING_PEN);
                        comboPensLineStyle[p].BackgroundImage = FormCollection.getImgFromDiskOrRes("DashStyle" + Root.LineStyleToString(Root.PenAttr[p].ExtendedProperties));
                    }
				}
		}

		private void cbPens_CheckedChanged(object sender, EventArgs e)
		{
			for (int p = 0; p < Root.MaxPenCount; p++)
				if ((CheckBox)sender == cbPens[p])
					Root.PenEnabled[p] = cbPens[p].Checked;
		}

		private void FormOptions_FormClosing(object sender, FormClosingEventArgs e)
		{
            try
            {
                ActiveControl.SelectNextControl(ActiveControl, true, true, false, true);
                ActiveControl.SelectNextControl(ActiveControl, false, true, false, true);
            }
            catch { }
            try
            {
                Root.SetHotkey();
            }
            catch { }
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            GC.Collect();
        }

        private void cbWidthEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.PenWidthEnabled = cbWidthEnabled.Checked;
			lbNote.ForeColor = Theme.Warning;
		}

		private void cbEraserEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.EraserEnabled = cbEraserEnabled.Checked;
		}

		private void cbPointerEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.PointerEnabled = cbPointerEnabled.Checked;
		}

		private void cbSnapEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.SnapEnabled = cbSnapEnabled.Checked;
		}

		private void cbUndoEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.UndoEnabled = cbUndoEnabled.Checked;
		}

		private void cbClearEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.ClearEnabled = cbClearEnabled.Checked;
		}

		private void cbPanEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.PanEnabled = cbPanEnabled.Checked;
		}

		private void cbInkVisibleEnabled_CheckedChanged(object sender, EventArgs e)
		{
			Root.InkVisibleEnabled = cbInkVisibleEnabled.Checked;
		}

		private void cbWhiteIcon_CheckedChanged(object sender, EventArgs e)
		{
			Root.WhiteTrayIcon = cbWhiteIcon.Checked;
			Root.SetTrayIconColor();
		}

		private void btSnapPath_Click(object sender, EventArgs e)
		{
			folderBrowserDialog1 = new FolderBrowserDialog();
			folderBrowserDialog1.SelectedPath = Root.SnapshotBasePath;

			DialogResult result = folderBrowserDialog1.ShowDialog();

			if (result == DialogResult.OK && !string.IsNullOrEmpty(folderBrowserDialog1.SelectedPath))
			{
				tbSnapPath.Text = folderBrowserDialog1.SelectedPath.Replace('\\','/');
                if (!tbSnapPath.Text.EndsWith("/"))
                    tbSnapPath.Text += '/';
                Root.SnapshotBasePath = tbSnapPath.Text;
			}
		}

		private void tbSnapPath_ModifiedChanged(object sender, EventArgs e)
		{
            tbSnapPath.Text = folderBrowserDialog1.SelectedPath.Replace('\\', '/');
            if (!tbSnapPath.Text.EndsWith("/"))
                tbSnapPath.Text += '/';
            Root.SnapshotBasePath = tbSnapPath.Text;
		}

		private void timer1_Tick(object sender, EventArgs e)
		{
			for (int p = 0; p < Root.MaxPenCount; p++)
			{
				if (comboPensWidth[p].Text == Root.Local.OptionsPensThin)
				{
					comboPensWidth[p].Text = Root.PenWidthThin.ToString();
				}
				else if (comboPensWidth[p].Text == Root.Local.OptionsPensNormal)
				{
					comboPensWidth[p].Text = Root.PenWidthNormal.ToString();
				}
				else if (comboPensWidth[p].Text == Root.Local.OptionsPensThick)
				{
					comboPensWidth[p].Text = Root.PenWidthThick.ToString();
				}

				if (comboPensAlpha[p].Text == Root.Local.OptionsPensPencil)
				{
					comboPensAlpha[p].Text = "255";
				}
				else if (comboPensAlpha[p].Text == Root.Local.OptionsPensHighlighter)
				{
					comboPensAlpha[p].Text = "80";
				}
			}
		}

		private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
		{
			Root.CanvasCursor = comboCanvasCursor.SelectedIndex;
		}

		private void cbAllowDragging_CheckedChanged(object sender, EventArgs e)
		{
			Root.AllowDraggingToolbar = cbAllowDragging.Checked;
		}

        private void cbToolsEnabled_CheckedChanged(object sender, EventArgs e)
        {
            Root.ToolsEnabled = cbToolsEnabled.Checked;
        }

        private void SaveWindowPosBtn_Click(object sender, EventArgs e)
        {
            Root.FormTop = Root.callForm.Top;
            Root.FormLeft = Root.callForm.Left;
        }

        private void SaveConfigBtn_Click(object sender, EventArgs e)
        {
            String config_ini,st;
            using (var f = new StreamReader(Program.RunningFolder + "config.ini"))
                config_ini = f.ReadToEnd();
            using (var f = new StreamReader(Program.RunningFolder + "defaults.ini"))
                st=Root.CompleteConfig(f.ReadToEnd(), config_ini);
            if (st != "")
                using(var f = new StreamWriter(Program.RunningFolder + "config.ini"))
                    f.Write(config_ini + "\n" + st);

            using (var f = new StreamReader(Program.RunningFolder + "pens.ini"))
                config_ini = f.ReadToEnd();
            using (var f = new StreamReader(Program.RunningFolder + "pensdef.ini"))
                st = Root.CompleteConfig(f.ReadToEnd(), config_ini);
            if (st != "")
                using (var f = new StreamWriter(Program.RunningFolder + "pens.ini"))
                    f.Write(config_ini + "\n" + st);

            Root.SaveOptions(Program.RunningFolder + "pens.ini");
            Root.SaveOptions(Program.RunningFolder + "config.ini");
            Root.SaveOptions(Program.RunningFolder + "hotkeys.ini");
        }

        private void Float_Validating(object sender, CancelEventArgs e)
        {
            float tempf;
            if (float.TryParse(((TextBox)sender).Text.Replace(",","."), NumberStyles.AllowDecimalPoint| NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out tempf))
                ((TextBox)sender).BackColor = Theme.Input;
            else
            {
                e.Cancel = true;
                ((TextBox)sender).BackColor = Theme.Invalid;
                ((TextBox)sender).Select();
            }
        }

        private void DefaultFontBtn_Click(object sender, EventArgs e)
        {
            FontDlg.Font = new Font(Root.TextFont, (float)Root.TextSize,
                                        (Root.TextItalic ? FontStyle.Italic : FontStyle.Regular) | (Root.TextBold ? FontStyle.Bold : FontStyle.Regular));
            if (FontDlg.ShowDialog() == DialogResult.OK)
            {
                Root.TextFont = FontDlg.Font.Name;
                Root.TextItalic = (FontDlg.Font.Style & FontStyle.Italic) != 0;
                Root.TextBold = (FontDlg.Font.Style & FontStyle.Bold) != 0;
                Root.TextSize = (int)FontDlg.Font.Size;
            }
        }

        private void TagFontBtn_Click(object sender, EventArgs e)
        {
            FontDlg.Font = new Font(Root.TagFont, (float)Root.TagSize,
                                        (Root.TagItalic ? FontStyle.Italic : FontStyle.Regular) | (Root.TagBold ? FontStyle.Bold : FontStyle.Regular));
            if (FontDlg.ShowDialog() == DialogResult.OK)
            {
                Root.TagFont = FontDlg.Font.Name;
                Root.TagItalic = (FontDlg.Font.Style & FontStyle.Italic) != 0;
                Root.TagBold = (FontDlg.Font.Style & FontStyle.Bold) != 0;
                Root.TagSize = (int)FontDlg.Font.Size;
            }
        }


        private void ArrHdAperture_Validated(object sender, EventArgs e)
        {
            Root.ArrowAngle = float.Parse(ArrHdAperture.Text.Replace(",","."), CultureInfo.InvariantCulture) /180.0*Math.PI;
        }

        private void ArrHdLength_Validated(object sender, EventArgs e)
        {
            Root.ArrowLen = float.Parse(ArrHdLength.Text.Replace(",", "."), CultureInfo.InvariantCulture) / 100.0 * System.Windows.SystemParameters.PrimaryScreenWidth;
        }

        private void ShowFloatingWinCb_Click(object sender, EventArgs e)
        {
            Root.FormOpacity = ((((CheckBox)sender).Checked)?1:-1) * Math.Abs(Root.FormOpacity);
            if (((CheckBox)sender).Checked && (Root.FormTop <= Screen.PrimaryScreen.WorkingArea.Top || Root.FormTop >= Screen.PrimaryScreen.WorkingArea.Bottom || 
                                               Root.FormLeft <= Screen.PrimaryScreen.WorkingArea.Left || Root.FormLeft >= Screen.PrimaryScreen.WorkingArea.Right))
            {
                Root.FormTop = Screen.PrimaryScreen.WorkingArea.Top + 100;
                Root.FormLeft = Screen.PrimaryScreen.WorkingArea.Left + 100;
            }
            if (Root.FormOpacity > 0)
            {
                if(Root.callForm == null)
                    Root.callForm = new CallForm(Root);
                Root.callForm.Show();
                Root.callForm.Top = Root.FormTop;
                Root.callForm.Left = Root.FormLeft;
                Root.callForm.Width = Root.FormWidth;
                Root.callForm.Height = Root.FormWidth;
                Root.callForm.Opacity = Root.FormOpacity / 100.0;
            }
            else
            {
                Root.callForm.Hide();
            }
        }

        private void Magnet_TB_Validated(object sender, EventArgs e)
        {
            float f = float.Parse(Magnet_TB.Text.Replace(",", "."), CultureInfo.InvariantCulture);
            Root.MagneticRadius = (int)Math.Round( f/ 100.0 * System.Windows.SystemParameters.PrimaryScreenWidth);
            if (Root.MagneticRadius == 0 && f != 0.0)
            {
                Root.MagneticRadius = Math.Sign(f);
                Magnet_TB.Text = (Root.MagneticRadius / System.Windows.SystemParameters.PrimaryScreenWidth * 100.0).ToString("#0.0000", CultureInfo.InvariantCulture);
            }
        }

        private void DefArrStartCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.DefaultArrow_start = DefArrStartCb.Checked;
        }

        private void OpenIntoSnapCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.OpenIntoSnapMode = OpenIntoSnapCb.Checked;
        }

        private void WidthAtPenSelCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.WidthAtPenSel = WidthAtPenSelCb.Checked;
        }

        private void ToolBarHeight_Validated(object sender, EventArgs e)
        {
            Root.ToolbarHeight = float.Parse(ToolBarHeight.Text.Replace(",", "."), CultureInfo.InvariantCulture) / 100;
        }

        private void ValidateOnEnter(object sender, KeyPressEventArgs e)
        {
            if(e.KeyChar=='\r')
            {
                this.SelectNextControl(this.ActiveControl, true, true, true, true);
                (sender as TextBox).Select();
                e.Handled = true;
            }
        }

        private void BoardAtOpenCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            Root.BoardAtOpening = BoardAtOpenCombo.SelectedIndex;
        }

        private void BoardCustColorPnl_Click(object sender, EventArgs e)
        {
            PenModifyDlg dlg = new PenModifyDlg(Root);
            dlg.Text = Root.Local.BoardCustColorModifyTitle;
            Microsoft.Ink.DrawingAttributes at = new Microsoft.Ink.DrawingAttributes();

            at.Transparency = (byte)(255 - Root.Gray1[0]);
            at.Color = Color.FromArgb(Root.Gray1[0], Root.Gray1[1], Root.Gray1[2], Root.Gray1[3]);
            at.Width = 0;

            if (dlg.ModifyPen(ref at))
            {
                Root.Gray1[0] = 255 - at.Transparency;
                Root.Gray1[1] = at.Color.R;
                Root.Gray1[2] = at.Color.G;
                Root.Gray1[3] = at.Color.B;
                BoardCustColorPnl.BackColor = Color.FromArgb(Root.Gray1[0], at.Color);
            }
            dlg.Dispose();
        }

        private void WsUrlTxt_TextChanged(object sender, EventArgs e)
        {
            Root.ObsUrl = WsUrlTxt.Text;
        }

        private void WsPwdTxt_TextChanged(object sender, EventArgs e)
        {
            Root.ObsPwd = WsPwdTxt.Text;
        }

        private void FfmpegCmdTxt_TextChanged(object sender, EventArgs e)
        {
            // the box wraps (Multiline) for reading, but the command is one line: a pasted or Ctrl+Enter
            // line break would split the ini entry and the ffmpeg arguments
            string one = FfmpegCmdTxt.Text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            if (one != FfmpegCmdTxt.Text)
            {
                int caret = FfmpegCmdTxt.SelectionStart;
                FfmpegCmdTxt.Text = one;   // re-enters this handler with clean text
                FfmpegCmdTxt.SelectionStart = Math.Min(caret, one.Length);
                return;
            }
            Root.FFMpegCmd = FfmpegCmdTxt.Text;
        }

        private void VideoOption_Changed(object sender, EventArgs e)
        {
            if ((sender as RadioButton).Checked)
                Root.VideoRecordMode = (VideoRecordMode)Int32.Parse((string)(sender as Control).Tag);
            M3UOptions.Enabled = Root.IsVideoRecordingSelected() && Root.CreateM3U;
            UpdateVideoSections();
            Root.UnsetHotkey();
            Root.SetHotkey();
        }

        private void ToolbarDwg_Click(object sender, EventArgs e)
        {
            PenModifyDlg dlg = new PenModifyDlg(Root);
            dlg.Text = "";
            Microsoft.Ink.DrawingAttributes at = new Microsoft.Ink.DrawingAttributes();

            at.Transparency = (byte)(255 - Root.ToolbarBGColor[0]);
            at.Color = Color.FromArgb(Root.ToolbarBGColor[0], Root.ToolbarBGColor[1], Root.ToolbarBGColor[2], Root.ToolbarBGColor[3]);
            at.Width = 0;

            if (dlg.ModifyPen(ref at))
            {
                Root.ToolbarBGColor[0] = 255 - at.Transparency;
                Root.ToolbarBGColor[1] = at.Color.R;
                Root.ToolbarBGColor[2] = at.Color.G;
                Root.ToolbarBGColor[3] = at.Color.B;
                ToolbarDwg.BackColor = Color.FromArgb(Root.ToolbarBGColor[0], at.Color);
                Clip1Btn.BackColor = ToolbarDwg.BackColor;
                Clip2Btn.BackColor = ToolbarDwg.BackColor;
                Clip3Btn.BackColor = ToolbarDwg.BackColor;
            }
            dlg.Dispose();
        }

        private void AltTabActivateCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.AltTabPointer = AltTabActivateCb.Checked;
        }

        private void ClipartsSelBtn_Click(object sender, EventArgs e)
        {
            ImageLister dlg = new ImageLister(Root);
            dlg.FromClpBtn.Visible = false;
            dlg.InsertBtn.Text = Root.Local.ButtonOkText;
            dlg.AutoCloseCb.Visible = false;

            if(dlg.ShowDialog() == DialogResult.OK)
            {
                Root.ImageStampFilling = dlg.ImageStampFilling;
                Root.StampFileNames.Clear();
//                for(int i=0;i<dlg.Images.Images.Count;i++)
                foreach(ListViewItem it in dlg.ImageListViewer.Items)
                {
                    Root.StampFileNames.Add(it.ImageKey);// dlg.Images.Images.Keys[i]);
                }
                Root.FormCollection.ClipartsDlg.Initialize();
            }
            dlg.Dispose();
        }

        private void ClipBtn_Click(object sender, EventArgs e)
        {
            ImageLister dlg = new ImageLister(Root);
            dlg.FromClpBtn.Visible = false;
            dlg.LoadImageBtn.Visible = false;
            dlg.DelBtn.Visible = false;
            dlg.FillingCombo.Visible = false;
            if(dlg.ShowDialog()==DialogResult.OK)
            {
                ((Button)sender).BackgroundImage = FormCollection.getImgFromDiskOrRes(dlg.ImageStamp);
                if((string)(((Control)sender).Tag) == "1")
                    Root.ImageStamp1.ImageStamp = dlg.ImageStamp;
                else if ((string)(((Control)sender).Tag) == "2")
                    Root.ImageStamp2.ImageStamp = dlg.ImageStamp;
                else if ((string)(((Control)sender).Tag) == "3")
                    Root.ImageStamp3.ImageStamp = dlg.ImageStamp;
            }
            dlg.Dispose();
        }

        private void cbLoadSaveEnabled_CheckedChanged(object sender, EventArgs e)
        {
            Root.LoadSaveEnabled = cbLoadSaveEnabled.Checked;
        }

        private void ToolbarOrientationBtn_Click(object sender, EventArgs e)
        {
            Root.ToolbarOrientation += 1;
            if (Root.ToolbarOrientation > Orientation.max)
                Root.ToolbarOrientation = Orientation.min;
            ToolbarOrientationBtn.BackgroundImage = ToolBarOrientationIcons[Root.ToolbarOrientation];
        }

        private void FadingTimeEd_Validating(object sender, CancelEventArgs e)
        {
            float f = -1;
            TextBox tb = (TextBox)sender;
            if (float.TryParse(tb.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out f) && f >= 0)
            {
                Root.TimeBeforeFading = f;
                tb.BackColor = Theme.Input;
                e.Cancel = false;
                for (int i=0;i<Root.MaxPenCount;i++)
                {
                    if(Root.PenAttr[i].ExtendedProperties.Contains(Root.FADING_PEN))
                        Root.PenAttr[i].ExtendedProperties.Add(Root.FADING_PEN, Root.TimeBeforeFading);
                }
            }
            else
            {
                tb.BackColor = Theme.Invalid;
                e.Cancel = true;
            }
        }

        private void ZoomWidthEd_Validating(object sender, CancelEventArgs e)
        {
            if (Int32.TryParse(ZoomWidthEd.Text, out Root.ZoomWidth))
                ZoomWidthEd.BackColor = Theme.Input;
            else
                ZoomWidthEd.BackColor = Theme.Invalid;
        }

        private void ZoomHeightEd_Validating(object sender, CancelEventArgs e)
        {
            if (Int32.TryParse(ZoomHeightEd.Text, out Root.ZoomHeight))
                ZoomHeightEd.BackColor = Theme.Input;
            else
                ZoomHeightEd.BackColor = Theme.Invalid;
        }

        private void ZoomScaleEd_Validating(object sender, CancelEventArgs e)
        {
            if (float.TryParse(ZoomScaleEd.Text.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out Root.ZoomScale))
                ZoomScaleEd.BackColor = Theme.Input;
            else
                ZoomScaleEd.BackColor = Theme.Invalid;
        }

        private void ZoomContinousCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.ZoomContinous = ZoomContinousCb.Checked;
        }

        private void ZoomEnabledCb_SelectedIndexChanged(object sender, EventArgs e)
        {
            Root.ZoomEnabled = ZoomEnabledCb.SelectedIndex;
        }

        private void hiGlobal_Enter(object sender, EventArgs e)
        {
            Root.UnsetHotkey();
        }

        private void hiGlobal_Leave(object sender, EventArgs e)
        {
            Root.SetHotkey();
        }

        private void FormOptions_Leave(object sender, EventArgs e)
        {
        }

        private void cbAllowHotkeyInPointer_CheckedChanged(object sender, EventArgs e)
		{
			Root.AllowHotkeyInPointerMode = cbAllowHotkeyInPointer.Checked;
		}

		private void hi_OnHotkeyChanged(object sender, EventArgs e)
		{
			foreach (Control c in tabPage3.Controls)
			{
				if (c.GetType() != typeof(HotkeyInputBox))
					continue;
				HotkeyInputBox hi = (HotkeyInputBox)c;

				hi.ExternalConflictFlag = false;
				foreach (Control c2 in tabPage3.Controls)
				{
					if (c2.GetType() != typeof(HotkeyInputBox))
						continue;
					if (c == c2)
						continue;
					HotkeyInputBox hi2 = (HotkeyInputBox)c2;

					if (hi.Hotkey.ConflictWith(hi2.Hotkey))
					{
						hi.ExternalConflictFlag = true;
						break;
					}
				}
			}
		}

		private void comboLanguage_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (comboLanguage.Text != Root.Local.GetLanguagenameByFilename(Root.Local.CurrentLanguageFile))
			{
				Root.ChangeLanguage(Root.Local.GetFilenameByLanguagename(comboLanguage.Text));
				FormOptions_LocalReload();
			}
            String local, st;
            using (var f = new StreamReader("lang/" + Root.Local.CurrentLanguageFile + ".txt"))
                local = f.ReadToEnd();
            using (var f = new StreamReader("lang/en-us.txt"))
                st = Root.CompleteConfig(f.ReadToEnd(), "\n" + local);
            if (st != "" && MessageBox.Show("The translation file seems to not include all the required translation. Do you want to add the missing entries ?", Root.Local.CurrentLanguageFile, MessageBoxButtons.YesNo) == DialogResult.Yes)
                using(var f = new StreamWriter("lang/" + Root.Local.CurrentLanguageFile + ".txt"))
                    f.Write(local + "\n" + st);
        }

        private void InverseWheelCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.InverseMousewheel = InverseWheelCb.Checked;
            InverseWheelCb.Text = Root.InverseMousewheel ? Root.Local.OptionsInverseMouseWheelChecked : Root.Local.OptionsInverseMouseWheel;
        }

        private void SnapInPointerKeysChanged(object sender, EventArgs e)
        {
            if(SnapInPointerHoldCb.SelectedIndex>=0)
                Root.SnapInPointerHoldKey = (SnapInPointerKeys)(SnapInPointerHoldCb.SelectedIndex);
            if(SnapInPointerTwiceCb.SelectedIndex>=0)
                Root.SnapInPointerPressTwiceKey = (SnapInPointerKeys)(SnapInPointerTwiceCb.SelectedIndex);
        }

        private void SubToolsBar_cb_CheckedChanged(object sender, EventArgs e)
        {
            Root.SubToolsEnabled = SubToolsBar_cb.Checked;
        }

        private void FormOptions_FormClosed(object sender, FormClosedEventArgs e)
        {
            GC.Collect();
        }

        private void ActivateDbgWinBtn_Click(object sender, EventArgs e)
        {
            Program.ShowWindow(Program.GetConsoleWindow(), 1);
            Console.WriteLine("Debug Window activated");
        }

        private void APIRestEd_Validating(object sender, CancelEventArgs e)
        {
            if (Root.APIRest.ChangeAddress(APIRestEd.Text))
            {
                e.Cancel = false;
                APIRestEd.BackColor = Theme.Input;
                Root.APIRestUrl = APIRestEd.Text;
            }
            else
            {
                e.Cancel = true;
                APIRestEd.BackColor = Theme.Invalid;
                Root.APIRest.ChangeAddress(Root.APIRestUrl);
            }
        }

        private void APIRestEd_KeyPress(object sender, KeyPressEventArgs e)
        {
            if(e.KeyChar=='\r')
            {
                this.SelectNextControl(this.ActiveControl, true, true, true, true);
                (sender as TextBox).Select();
                e.Handled = true;
            }
        }

        private void FitToCurveEd_CheckedChanged(object sender, EventArgs e)
        {
            Root.FitToCurve = FitToCurveEd.Checked;
        }

        private void CaptStrokesOnlyCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.StrokesOnlySnapshot = CaptStrokesOnlyCb.Checked;
        }

        private void PensOnTwoLinesCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.PensOnTwoLines = PensOnTwoLinesCb.Checked;
        }

        private void MeasureEnabledCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.MeasureEnabled = MeasureEnabledCb.Checked;
            if (!Root.MeasureEnabled)
                Root.MeasureWhileDrawing = false;
            MeasurementBox.Enabled = Root.MeasureEnabled;
        }

        private void Measure2ScaleEd_Validated(object sender, EventArgs e)
        {
            Root.Measure2Scale = Double.Parse(Measure2ScaleEd.Text, CultureInfo.InvariantCulture);
        }

        private void Measure2DigEd_Validated(object sender, EventArgs e)
        {
            Root.Measure2Digits = int.Parse(Measure2DigEd.Text);
        }

        private void Measure2DigEd_Validating(object sender, CancelEventArgs e)
        {
            int tempi;
            if ((int.TryParse(((TextBox)sender).Text.Replace(",", "."), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out tempi))&& tempi>=0 && tempi<=9)
                ((TextBox)sender).BackColor = Theme.Input;
            else
            {
                e.Cancel = true;
                ((TextBox)sender).BackColor = Theme.Invalid;
                ((TextBox)sender).Select();
            }
        }

        private void Measure2UnitEd_TextChanged(object sender, EventArgs e)
        {
            Root.Measure2Unit = Measure2UnitEd.Text;
        }

        private void MeasureAngleCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.MeasureAnglCounterClockwise = MeasureAngleCb.Checked;
        }

        private void ColorPickerEnaCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.ColorPickerEnabled = ColorPickerEnaCb.Checked;
        }

        private void comboPensLineStyle_Changed(object sender,EventArgs e)
        {
            Panel p = (Panel)sender;
            string s = Root.NextLineStyleString(Root.LineStyleToString(Root.PenAttr[(int)p.Tag].ExtendedProperties));
            p.BackgroundImage = FormCollection.getImgFromDiskOrRes("DashStyle" + s);
            DashStyle ds = Root.LineStyleFromString(s);
            if (ds == DashStyle.Custom)
                try { Root.PenAttr[(int)p.Tag].ExtendedProperties.Remove(Root.DASHED_LINE_GUID); }catch { }
            else
                Root.PenAttr[(int)p.Tag].ExtendedProperties.Add(Root.DASHED_LINE_GUID, ds);
        }

        private void SwapSnapBehaviorsCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.SwapSnapsBehaviors = !SwapSnapsBehviorsCb.Checked;
        }

        private void AltAsOneCommandCb_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
                AltAsOneCommandCb.CheckState = CheckState.Indeterminate;
            //else
            //    AltAsOneCommandCb.Checked = !AltAsOneCommandCb.Checked;
        }

        private void AltAsOneCommandCb_CheckStateChanged(object sender, EventArgs e)
        {
           switch(AltAsOneCommandCb.CheckState)
           {
                case CheckState.Checked:
                    Root.AltAsOneCommand = 2;
                    break;
                case CheckState.Indeterminate:
                    Root.AltAsOneCommand = 1;
                    break;
                case CheckState.Unchecked:
                    Root.AltAsOneCommand = 0;
                    break;
           }
        }

        private void AltAsOneCommandCb_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
                AltAsOneCommandCb.CheckState = CheckState.Indeterminate;
        }

        private void CbHKRot_CheckedChanged(object sender, EventArgs e)
        {
            CheckBox cb = (CheckBox)sender;
            if (cb.Checked)
            {
                Root.LineStyleRotateEnabled |= Convert.ToUInt32((int)(cb.Tag));                
            }
            else
            {
                Root.LineStyleRotateEnabled &= 0xFF ^ Convert.ToUInt32((int)(cb.Tag));
            }
        }

        private void Click4StrokeCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.ButtonClick_For_LineStyle = Click4StrokeCb.Checked;
        }

        private void SpotColorPnl_Click(object sender, EventArgs e)
        {   // Copied from  ToolbarDwg_Click
            PenModifyDlg dlg = new PenModifyDlg(Root);
            dlg.Text = "";
            Microsoft.Ink.DrawingAttributes at = new Microsoft.Ink.DrawingAttributes();

            at.Transparency = (byte)(255 - Root.SpotLightColor.A);
            at.Color = Color.FromArgb(Root.SpotLightColor.A, Root.SpotLightColor.R, Root.SpotLightColor.G, Root.SpotLightColor.B);
            at.Width = 0;

            if (dlg.ModifyPen(ref at))
            {
                Root.SpotLightColor = Color.FromArgb(255 - at.Transparency, at.Color);
                SpotColorPnl.BackColor = Root.SpotLightColor;
            }
            dlg.Dispose();
        }

        private void SpotOnAltCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.SpotOnAlt = SpotOnAltCb.Checked;
        }

        private void SpotRadTb_Validated(object sender, EventArgs e)
        {
            Root.SpotLightRadius = (int)(float.Parse(SpotRadTb.Text, CultureInfo.InvariantCulture) /100.0F*System.Windows.SystemParameters.PrimaryScreenWidth);
        }

        private void NewArrowEditBtn_Click(object sender, EventArgs e)
        {
            ArrowSelDlg dlg = new ArrowSelDlg(Root);
            dlg.ShowDialog();
        }

        private void MagnetAngleEd_Validated(object sender, EventArgs e)
        {
            Root.MagneticAngle = float.Parse(MagnetAngleEd.Text, CultureInfo.InvariantCulture);
            Root.MagneticAngleTolerance = Root.MagneticAngle * (Root.MagneticAngleTolRatio);
        }


        private void IndexOnDockUndockCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.CreateIndexOnUndock = M3UIndexOnUndockCb.Checked;
        }

        private void FfmegFileNameTxt_Validated(object sender, EventArgs e)
        {
            Root.FFMpegFileName = FfmegFileNameTxt.Text;
        }

        private void IndexDefaultTxt_Validated(object sender, EventArgs e)
        {
            Root.IndexDefaultText = M3UIndexDefaultTxt.Text;
        }

        private void CreateM3u_CheckedChanged(object sender, EventArgs e)
        {
            Root.CreateM3U = CreateM3u.Checked;
            M3UOptions.Enabled = Root.IsVideoRecordingSelected() && Root.CreateM3U;
        }

        private void IndexDefaultTxt_TextChanged(object sender, EventArgs e)
        {

        }

        private void UndockOnIndexCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.UndockOnIndexCreate = UndockOnM3UIndexCb.Checked;
        }

        private void NoEditM3Cb_CheckedChanged(object sender, EventArgs e)
        {
            Root.NoEditM3UEntry = NoEditM3UIndexCb.Checked;
        }

        private void tbSnapFileTemplate_TextChanged(object sender, EventArgs e)
        {
            string s = Root.ExpandVarCmd(tbSnapFileTemplate.Text, 0, 0, 0, 0);
            if (s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                tbSnapFileTemplate.BackColor = Theme.Invalid;
            }
            else
            {
                tbSnapFileTemplate.BackColor = Theme.Input;
            }
            toolTip.SetToolTip(tbSnapFileTemplate, "ex: " + s);
        }

        private void tbSnapFileTemplate_Validating(object sender, CancelEventArgs e)
        {
            if (Root.ExpandVarCmd(tbSnapFileTemplate.Text,0,0,0,0).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                tbSnapFileTemplate.BackColor = Theme.Invalid;
                e.Cancel = true;
            }
            else
            {
                tbSnapFileTemplate.BackColor = Theme.Input;
                e.Cancel = false;
            }
        }

        private void tbSnapFileTemplate_Validated(object sender, EventArgs e)
        {
            Root.SnapshotFileTemplate = tbSnapFileTemplate.Text;
        }

        private void tbSnapPath_TextChanged(object sender, EventArgs e)
        {
            string s = Root.ExpandVarCmd(tbSnapPath.Text, 0, 0, 0, 0).Replace("/","\\");
            if (s.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                tbSnapPath.BackColor = Theme.Invalid;
            }
            else
            {
                tbSnapPath.BackColor = Theme.Input;
            }
            toolTip.SetToolTip(tbSnapPath, "ex: " + s);
        }

        private void StartFoldedCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.KeepDockedAtOpen = StartFoldedCb.Checked;
        }

        private void KeepUnfoldedPointerCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.KeepUnDockedAtPointer = KeepUnfoldedPointerCb.Checked;
        }

        private void ExtraPensCb_CheckedChanged(object sender, EventArgs e)
        {
            Root.PensExtraSet = ExtraPensCb.Checked;
        }

        private void VideoTabCtrl_Selecting(object sender, TabControlCancelEventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;     // to prevent comments from users about delay when displaying pens tab
        }

        private void VideoTabCtrl_SelectedIndexChanged(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.Default;
        }

        private void cbPagesEnabled_CheckedChanged(object sender, EventArgs e)
        {
            Root.PagesEnabled =  (sender as CheckBox).Checked;
        }

        private void MeasureWhileDrawing_CheckedChanged(object sender, EventArgs e)
        {
            Root.MeasureWhileDrawing = (sender as CheckBox).Checked;
        }

        private void TextBackgroundCb_Click(object sender, EventArgs e)
        {
        }

        private void TextBackgroundLst_SelectedIndexChanged(object sender, EventArgs e)
        {
            Root.TextBackground = TextBackgroundLst.SelectedIndex;
        }

        private void DefaultFontColorCb_Click(object sender, EventArgs e)
        {
            bool b = ((CheckBox)sender).Checked;
            pboxDefaultFontColor.Visible = b;
            pboxDefaultFontColor.AccessibleName = b ? "255" : "0";
            Root.DefaultFontColor = Color.FromArgb(b ? 255 : 0, pboxDefaultFontColor.BackColor);
        }

        private void DefaultTagColorCb_Click(object sender, EventArgs e)
        {
            bool b = ((CheckBox)sender).Checked;
            pboxDefaultTagColor.Visible = b;
            pboxDefaultTagColor.AccessibleName = b ? "255" : "0";
            Root.DefaultTagColor = Color.FromArgb(b ? 255 : 0, pboxDefaultTagColor.BackColor);           
        }
    }
}
 
