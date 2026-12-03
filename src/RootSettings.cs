using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>The declaration of every ini key ppInk reads or writes (config.ini, pens.ini, hotkeys.ini, defaults.ini).</summary>
    public partial class Root
    {
        Settings settings;
        public Settings Settings { get { return settings ?? (settings = DeclareSettings()); } }

        static double ScreenWidth { get { return System.Windows.SystemParameters.PrimaryScreenWidth; } }
        static double FromScreenPct(double pct) { return pct / 100.0 * ScreenWidth; }
        static string ToScreenPct(double v) { return Settings.Inv(v / ScreenWidth * 100.0); }

        public void ReadOptions(string file)
        {
            string file2 = Path.GetFileName(file);
            if (!File.Exists(file))
                file = Program.RunningFolder + file2;
            if (!File.Exists(file))
                file = Program.ProgramFolder + file2;
            if (!File.Exists(file))
                return;
            Console.WriteLine("loading " + file);
            using (var reader = new StreamReader(file))
                Settings.Load(reader);
        }

        public void SaveOptions(string file)
        {
            if (!File.Exists(file))
                file = Program.RunningFolder + file;
            if (!File.Exists(file))
                return;
            List<string> lines = Settings.Save(File.ReadAllLines(file));
            File.WriteAllLines(file, lines);
        }

        Settings DeclareSettings()
        {
            var s = new Settings(MaxPenCount);
            DeclarePenSettings(s);
            foreach (HotkeyDef hd in HotkeyMap.All)
            {
                if (hd.IniKey == null)
                    continue;
                Hotkey hk = Hotkeys[hd.Id];
                s.Custom(hd.IniKey, p => hk.Parse(p), () => hk.ToStringInvariant());
            }

            float tempf;

            // ---------------- general ----------------
            s.Custom("LANGUAGE_FILE", ChangeLanguage, () => Local.CurrentLanguageFile);
            s.Custom("ALT_AS_TEMPORARY_COMMAND",
                p => { int i; AltAsOneCommand = (p.ToUpper() == "TRUE" || p.ToUpper() == "ON") ? 2 : int.TryParse(p, out i) ? i : 0; },
                () => AltAsOneCommand == 2 ? "True" : AltAsOneCommand == 1 ? "1" : "False");
            s.ReadOnly("CURSOR_ARROW", p => cursorarrowFileName = p);
            s.ReadOnly("CURSOR_TARGET", p => cursortargetFileName = p);
            s.ReadOnly("CURSOR_ERASER", p => cursoreraserFileName = p);
            s.ReadOnly("CURSOR_SNAP", p => cursorsnapFileName = p);
            s.ReadOnly("CURSOR_RED", p => cursorredFileName = p);
            s.Bool("BUTTONCLICK_FOR_LINESTYLE", () => ButtonClick_For_LineStyle, v => ButtonClick_For_LineStyle = v);
            s.Custom("LINESTYLEROTATE",
                p => { try { LineStyleRotateEnabled = Convert.ToUInt32(Convert.ToInt32(p, 2)); } catch { LineStyleRotateEnabled = 0xFF; } },
                () => { string r = ""; for (int i = 0; i < 8; i++) r = (((LineStyleRotateEnabled & (1 << i)) != 0) ? "1" : "0") + r; return r; });
            s.Bool("EXTRA_PENS_SET", () => PensExtraSet, v => PensExtraSet = v);
            s.Bool("PENS_ON_TWO_LINES", () => PensOnTwoLines, v => PensOnTwoLines = v);
            s.Int("PENWIDTH_DELTA", () => PenWidth_Delta, v => PenWidth_Delta = v);
            s.Bool("WHITE_TRAY_ICON", () => WhiteTrayIcon, v => WhiteTrayIcon = v);
            s.Bool("HIDE_IN_ALTTAB", () => globalRoot.HideInAltTab, v => globalRoot.HideInAltTab = v);
            s.Custom("SNAPSHOT_PATH",
                p =>
                {
                    SnapshotBasePath = p.Replace('\\', '/');
                    if (!SnapshotBasePath.EndsWith("/"))
                        SnapshotBasePath += "/";
                    Environment.SetEnvironmentVariable("PPINK_SNAP_DIR", SnapshotBasePath);
                },
                () => SnapshotBasePath);
            s.ReadOnly("SAVEDSTROKE_PATH", p =>
            {
                SaveStrokesPath = Environment.ExpandEnvironmentVariables(p).Replace('\\', '/');
                if (!SaveStrokesPath.EndsWith("/"))
                    SaveStrokesPath += "/";
            });
            s.Bool("AUTOSAVE_STROKES", () => AutoSaveStrokesAtExit, v => AutoSaveStrokesAtExit = v);
            s.Str("SNAPSHOT_FILE", () => SnapshotFileTemplate, v => SnapshotFileTemplate = v);
            s.Bool("OPEN_INTO_SNAP", () => OpenIntoSnapMode, v => OpenIntoSnapMode = v);
            s.Bool("DRAWING_ICON", () => ToolsEnabled, v => ToolsEnabled = v);
            s.Bool("FITTOCURVE", () => FitToCurve, v => FitToCurve = v);
            s.Custom("ARROW",           // angle in degrees, length in % of the screen width
                p =>
                {
                    string[] tab = p.Split(',');
                    if (tab.Length != 2) return;
                    if (Settings.TryFloat(tab[0], out tempf)) ArrowAngle = tempf * Math.PI / 180;
                    if (Settings.TryFloat(tab[1], out tempf)) ArrowLen = FromScreenPct(tempf);
                },
                () => Settings.Inv(ArrowAngle / Math.PI * 180.0) + "," + ToScreenPct(ArrowLen));
            s.Custom("DEFAULT_ARROW",
                p => { if (p.ToUpper() == "START") DefaultArrow_start = true; if (p.ToUpper() == "END") DefaultArrow_start = false; },
                () => DefaultArrow_start ? "START" : "END");

            // ---------------- text and numbering ----------------
            s.Custom("TEXT",            // font, italic, bold, size in % of the screen width
                p => ReadFontSpec(p, (f, i, b, sz) => { TextFont = f; if (i.HasValue) TextItalic = i.Value; if (b.HasValue) TextBold = b.Value; if (sz.HasValue) TextSize = sz.Value; }),
                () => TextFont + "," + Settings.FormatBool(TextItalic) + "," + Settings.FormatBool(TextBold) + "," + ToScreenPct(TextSize));
            s.ReadOnly("TEXTDIALOG_OPACITY", p =>
            {
                double d;
                TextDlgHiddenOpacity = (double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 0 && d <= 1.0) ? d : 1.0;
            });
            s.ReadOnly("TEXTDIALOG_MODIFY_VISIBLE", p => TextDlgHiddenModify = Settings.IsFalse(p));
            s.Int("TEXT_BACKGROUND", () => TextBackground, v => TextBackground = v, 0, 5);
            s.Custom("TEXT_DEFAULT_COLOR",
                p => { try { DefaultFontColor = StringToColor(p); OriginalDefFontColor = DefaultFontColor; } catch { } },
                () => DefaultFontColor == OriginalDefFontColor ? "" : DefaultFontColor.ToString());
            s.Custom("NUMBER_DEFAULT_COLOR",
                p => { try { DefaultTagColor = StringToColor(p); OriginalDefTagColor = DefaultTagColor; } catch { } },
                () => DefaultTagColor == OriginalDefTagColor ? "" : DefaultTagColor.ToString());
            s.Custom("NUMBERS",
                p => ReadFontSpec(p, (f, i, b, sz) => { TagFont = f; if (i.HasValue) TagItalic = i.Value; if (b.HasValue) TagBold = b.Value; if (sz.HasValue) TagSize = sz.Value; }),
                () => TagFont + "," + Settings.FormatBool(TagItalic) + "," + Settings.FormatBool(TagBold) + "," + ToScreenPct(TagSize));
            s.Str("NUMBER_CURRENT_FORMAT", () => TagFormatting, v => TagFormatting = v);
            s.Custom("NUMBER_FORMATS", p => TagFormattingList = p.Split(';'), () => string.Join(";", TagFormattingList));

            // ---------------- magnet ----------------
            s.Custom("MAGNET",
                p =>
                {
                    if (Settings.IsFalse(p)) MagneticRadius = -MIN_MAGNETIC;
                    else if (Settings.IsTrue(p)) MagneticRadius = MIN_MAGNETIC;
                    else if (Settings.TryFloat(p, out tempf)) MagneticRadius = (int)FromScreenPct(tempf);
                },
                () => ToScreenPct(MagneticRadius));
            s.ReadOnly("MAGNETIC_ANGLE_TOLERANCE", p =>
            {
                if (Settings.TryFloat(p, out tempf))
                {
                    MagneticAngleTolRatio = tempf / 100.0F;
                    MagneticAngleTolerance = MagneticAngle * MagneticAngleTolRatio;
                }
            });
            s.Float("MAGNETIC_ANGLE", () => MagneticAngle, v => { MagneticAngle = v; MagneticAngleTolerance = MagneticAngle * MagneticAngleTolRatio; });

            // ---------------- toolbar contents ----------------
            s.Bool("ERASER_ICON", () => EraserEnabled, v => EraserEnabled = v);
            s.Bool("POINTER_ICON", () => PointerEnabled, v => PointerEnabled = v);
            s.Bool("ALTTAB_POINTER", () => AltTabPointer, v => AltTabPointer = v);
            s.Bool("ALTTAB_START", () => AltTabStart, v => AltTabStart = v);
            s.Bool("PEN_WIDTH_AT_SELECTION", () => WidthAtPenSel, v => WidthAtPenSel = v);
            s.Bool("PEN_WIDTH_ICON", () => PenWidthEnabled, v => PenWidthEnabled = v);
            s.Bool("SUBTOOLSBAR_ENABLED", () => SubToolsEnabled, v => SubToolsEnabled = v);
            s.Bool("SNAPSHOT_ICON", () => SnapEnabled, v => SnapEnabled = v);
            s.Bool("SNAPSHOT_STROKESONLY", () => StrokesOnlySnapshot, v => StrokesOnlySnapshot = v);
            s.Custom("CLOSE_ON_SNAP",
                p =>
                {
                    if (Settings.IsFalse(p)) CloseOnSnap = "false";
                    else if (Settings.IsTrue(p)) CloseOnSnap = "true";
                    else if (p.ToUpper() == "BLANKONLY") CloseOnSnap = "blankonly";
                },
                () => CloseOnSnap == "true" ? "True" : CloseOnSnap == "false" ? "False" : "BlankOnly");
            s.Bool("ALWAYS_HIDE_TOOLBAR", () => AlwaysHideToolbar, v => AlwaysHideToolbar = v);
            s.Bool("TOOLBAR_DOCKED_AT_OPEN", () => KeepDockedAtOpen, v => KeepDockedAtOpen = v);
            s.Bool("TOOLBAR_UNDOCKED_AT_POINTER", () => KeepUnDockedAtPointer, v => KeepUnDockedAtPointer = v);
            s.Bool("UNDO_ICON", () => UndoEnabled, v => UndoEnabled = v);
            s.Bool("CLEAR_ICON", () => ClearEnabled, v => ClearEnabled = v);
            s.Bool("PAN_ICON", () => PanEnabled, v => PanEnabled = v);
            s.Bool("PAGES_ICON", () => PagesEnabled, v => PagesEnabled = v);
            s.Bool("LOADSAVE_ICON", () => LoadSaveEnabled, v => LoadSaveEnabled = v);
            s.Bool("INKVISIBLE_ICON", () => InkVisibleEnabled, v => InkVisibleEnabled = v);
            s.Bool("ALLOW_DRAGGING_TOOLBAR", () => AllowDraggingToolbar, v => AllowDraggingToolbar = v);
            s.Bool("ALLOW_HOTKEY_IN_POINTER_MODE", () => AllowHotkeyInPointerMode, v => AllowHotkeyInPointerMode = v);
            s.Int("ZOOM_ICON", () => ZoomEnabled, v => ZoomEnabled = v, 0, 3);
            s.Bool("COLORPICKUP_ENABLED", () => ColorPickerEnabled, v => ColorPickerEnabled = v);

            // ---------------- toolbar placement and look ----------------
            s.Int("TOOLBAR_LEFT", () => gpButtonsLeft, v => gpButtonsLeft = v);
            s.Int("TOOLBAR_TOP", () => gpButtonsTop, v => gpButtonsTop = v);
            s.Float("TOOLBAR_HEIGHT", () => (float)ToolbarHeight, v => ToolbarHeight = v);
            s.Custom("CANVAS_CURSOR", p => { if (p == "0") CanvasCursor = 0; else if (p == "1") CanvasCursor = 1; }, () => CanvasCursor.ToString());
            s.Custom("WINDOW_POS",      // top,left[,width[,opacity[,locked[,snapToEdges]]]]
                p =>
                {
                    string[] tab = p.Split(',');
                    int v;
                    if (tab.Length >= 2 && int.TryParse(tab[0], out v)) { FormTop = v; if (int.TryParse(tab[1], out v)) FormLeft = v; }
                    if (tab.Length >= 3 && int.TryParse(tab[2], out v)) FormWidth = v;
                    if (tab.Length >= 4 && int.TryParse(tab[3], out v)) FormOpacity = v;
                    if (tab.Length >= 5) FormLocked = tab[4].Trim() == "1";
                    if (tab.Length >= 6) FormSnapToEdges = tab[5].Trim() != "0";
                },
                FloatingWindowPosString);
            s.Custom("INKING_AREA",     // left,top,width,height; -1 = full screen
                p =>
                {
                    int[] t;
                    if (Settings.TryInts(p, 4, out t) && t[2] > 0 && t[3] > 0)
                    {
                        int a = t[0] < 0 ? -1 : Math.Min(Math.Max(SystemInformation.VirtualScreen.Left, t[0]), SystemInformation.VirtualScreen.Right - t[2]);
                        int b = t[1] < 0 ? -1 : Math.Min(Math.Max(SystemInformation.VirtualScreen.Top, t[1]), SystemInformation.VirtualScreen.Bottom - t[3]);
                        WindowRect = new Rectangle(a, b, t[2], t[3]);
                    }
                },
                () => (WindowRect.Width <= 0 || WindowRect.Height <= 0) ? "-1,-1,-1,-1"
                        : Settings.JoinInts(WindowRect.Left, WindowRect.Top, WindowRect.Width, WindowRect.Height));
            s.Custom("GRAY_BOARD1", p => { int[] t; if (Settings.TryInts(p, 4, out t)) Array.Copy(t, Gray1, 4); }, () => Settings.JoinInts(Gray1));
            s.Custom("GRAY_BOARD2", p => { int[] t; if (Settings.TryInts(p, 4, out t)) Array.Copy(t, Gray2, 4); }, () => Settings.JoinInts(Gray2));
            s.Custom("TOOLBAR_MOREMENU", p => ToolbarMoreMenu = !Settings.IsFalse(p), () => Settings.FormatBool(ToolbarMoreMenu));
            s.Custom("TOOLBAR_COLOR",
                p =>
                {
                    int[] t;
                    // upstream's old default (WhiteSmoke) is kept out: ggInk's icons are drawn for a dark toolbar
                    if (Settings.TryInts(p, 4, out t) && !(t[1] == 245 && t[2] == 245 && t[3] == 245))
                        Array.Copy(t, ToolbarBGColor, 4);
                },
                () => Settings.JoinInts(ToolbarBGColor));
            s.Custom("TOOLBAR_DIRECTION",
                p =>
                {
                    switch (p.ToUpper())
                    {
                        case "LEFT": ToolbarOrientation = Orientation.toLeft; break;
                        case "RIGHT": ToolbarOrientation = Orientation.toRight; break;
                        case "UP": ToolbarOrientation = Orientation.toUp; break;
                        case "DOWN": ToolbarOrientation = Orientation.toDown; break;
                    }
                },
                () => ToolbarOrientation == Orientation.toLeft ? "Left" : ToolbarOrientation == Orientation.toRight ? "Right"
                    : ToolbarOrientation == Orientation.toUp ? "Up" : ToolbarOrientation == Orientation.toDown ? "Down" : "");

            // ---------------- spotlight, selection, boards ----------------
            s.Custom("SPOT_COLOR", p => { int[] t; if (Settings.TryInts(p, 4, out t)) SpotLightColor = Settings.ArgbFrom(t); }, () => Settings.ArgbString(SpotLightColor));
            s.Custom("SPOT_RADIUS", p => { if (Settings.TryFloat(p, out tempf)) SpotLightRadius = (int)FromScreenPct(tempf); }, () => ToScreenPct(SpotLightRadius));
            s.Bool("SPOT_ON_ALT", () => SpotOnAlt, v => SpotOnAlt = v);
            s.ReadOnly("ARROW_ON_ALT", p => DisableArrowOnAltPress = Settings.IsFalse(p));
            s.ReadOnly("SELECTION_COLOR", p => { int[] t; if (Settings.TryInts(p, 4, out t)) SelectionFramePen.Color = Settings.ArgbFrom(t); });
            s.Custom("BOARDATOPENING",
                p => { int i; if (int.TryParse(p, out i)) BoardAtOpening = i; if (BoardAtOpening != 4) BoardSelected = BoardAtOpening; },
                () => BoardAtOpening.ToString());

            // ---------------- video / API ----------------
            s.Custom("VIDEO_RECORD_MODE",
                p => { try { VideoRecordMode = (VideoRecordMode)Enum.Parse(typeof(VideoRecordMode), p, false); } catch { } },
                () => VideoRecordMode.ToString());
            s.Str("OBS_WS_URL", () => ObsUrl, v => ObsUrl = v);
            s.Str("OBS_WS_PWD", () => ObsPwd, v => ObsPwd = v);
            s.Str("FFMPEG_FILENAME", () => FFMpegFileName, v => FFMpegFileName = v);
            s.Str("FFMPEG_CMD", () => FFMpegCmd, v => FFMpegCmd = v);
            s.Bool("CREATE_M3U", () => CreateM3U, v => CreateM3U = v);
            s.Bool("CREATE_INDEX_ON_UNDOCK", () => CreateIndexOnUndock, v => CreateIndexOnUndock = v);
            s.Bool("UNDOCK_ON_CREATE_INDEX", () => UndockOnIndexCreate, v => UndockOnIndexCreate = v);
            s.Str("INDEX_DEFAULT", () => IndexDefaultText, v => IndexDefaultText = v);
            s.Bool("NOEDIT_M3U_ENTRY", () => NoEditM3UEntry, v => NoEditM3UEntry = v);
            s.Str("RESTSERVER_URL", () => APIRestUrl, v => APIRestUrl = v);

            // ---------------- clip arts and arrow heads ----------------
            s.Int("IMAGESTAMP_SIZE", () => StampSize, v => StampSize = v);
            s.Int("IMAGESTAMP_FILLING", () => ImageStampFilling, v => ImageStampFilling = v);
            s.Custom("IMAGESTAMP_FILENAMES",
                p =>
                {
                    if (p.Length == 0) return;
                    foreach (string st1 in p.Replace('\\', '/').Trim(';').Split(';'))
                    {
                        string st2 = Path.IsPathRooted(st1) ? st1 : Program.RunningFolder + st1;
                        if (!ContainsInsensitive(StampFileNames, st2))
                            StampFileNames.Insert(StampFileNames.Count, st2);
                    }
                },
                () => JoinPathList(System.Linq.Enumerable.Cast<string>(StampFileNames)));
            s.Custom("IMAGESTAMP1", p => FillImageStampFromConfig(p, ref ImageStamp1), () => ImageStampString(ImageStamp1));
            s.Custom("IMAGESTAMP2", p => FillImageStampFromConfig(p, ref ImageStamp2), () => ImageStampString(ImageStamp2));
            s.Custom("IMAGESTAMP3", p => FillImageStampFromConfig(p, ref ImageStamp3), () => ImageStampString(ImageStamp3));
            s.Custom("ARROW_HEAD",
                p => { if (p.Length == 0) return; foreach (string st1 in p.Replace('\\', '/').Trim(';').Split(';')) ArrowHead.Add(st1.StartsWith(".") && !Path.IsPathRooted(st1) ? Program.RunningFolder + st1 : st1); },
                () => JoinPathList(ArrowHead));
            s.Custom("ARROW_TAIL",
                p => { if (p.Length == 0) return; foreach (string st1 in p.Replace('\\', '/').Trim(';').Split(';')) ArrowTail.Add(st1.Contains(".") && !Path.IsPathRooted(st1) ? Program.RunningFolder + st1 : st1); },
                () => JoinPathList(ArrowTail));

            // ---------------- fading, zoom, misc ----------------
            s.Float("FADING_TIME", () => TimeBeforeFading, v => TimeBeforeFading = v >= 0.0f ? v : 0.0f);
            s.ReadOnly("FADING_DECREASE", p => { int i; if (int.TryParse(p, out i) && i > 0 && i < 255) DecreaseFading = (byte)i; });
            s.Custom("ZOOM",            // width;height;scale;continuous
                p =>
                {
                    if (p.Length == 0) return;
                    try
                    {
                        string[] stt = p.Split(';');
                        int.TryParse(stt[0], out ZoomWidth);
                        int.TryParse(stt[1], out ZoomHeight);
                        float.TryParse(stt[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ZoomScale);
                        if (Settings.IsTrue(stt[3]) || stt[3].ToUpper() == "Y")
                            ZoomContinous = true;
                    }
                    catch { }
                },
                () => ZoomWidth + ";" + ZoomHeight + ";" + Settings.Inv(ZoomScale) + ";" + (ZoomContinous ? "Y" : "N"));
            s.Bool("INVERSE_MOUSEWHEEL_CONTROL", () => InverseMousewheel, v => InverseMousewheel = v);
            s.Int("SNAP_IN_POINTER_HOLD_KEY", () => (int)SnapInPointerHoldKey, v => SnapInPointerHoldKey = (SnapInPointerKeys)v);
            s.Int("SNAP_IN_POINTER_PRESSTWICE_KEY", () => (int)SnapInPointerPressTwiceKey, v => SnapInPointerPressTwiceKey = (SnapInPointerKeys)v);
            s.Bool("SWAP_SNAPSHOT_BEHAVIORS", () => SwapSnapsBehaviors, v => SwapSnapsBehaviors = v);
            s.Bool("DIRECTX", () => DirectX, v => DirectX = v);
            s.Int("REDRAW_FPS", () => RedrawFps, v => RedrawFps = v, FormDisplay.MinRedrawFps, FormDisplay.MaxRedrawFps);
            s.ReadOnly("WINDOWMODE_UNSELECTED", p => { int[] t; if (Settings.TryInts(p, 4, out t)) WindowModeBorderUnselected = Settings.ArgbFrom(t); });
            s.ReadOnly("WINDOWMODE_SELECTED", p => { int[] t; if (Settings.TryInts(p, 4, out t)) WindowModeBorderSelected = Settings.ArgbFrom(t); });
            s.ReadOnly("ERASE_ON_FOCUSLOST", p => { if (Settings.IsTrue(p)) EraseOnLoosingFocus = true; });
            s.ReadOnly("INIT_AT_EACH_UNFOLD", p => ReinitForms = Settings.IsTrue(p));

            // ---------------- measures ----------------
            s.Bool("MEASURES_ENABLED", () => MeasureEnabled, v => MeasureEnabled = v);
            s.Bool("MEASURE_WHILE_DRAWING", () => MeasureWhileDrawing, v => MeasureWhileDrawing = v);
            s.Bool("MEASURE_SAVE_SCALE", () => Measure_Save_Scale, v => Measure_Save_Scale = v);
            s.Custom("MEASURE_LEN_SCALE",
                p => { double d; if (double.TryParse(p, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d)) Measure2Scale = d; },
                () => Settings.Inv(Measure2Scale));
            s.Int("MEASURE_LEN_DECIMALS", () => Measure2Digits, v => Measure2Digits = v);
            s.Str("MEASURE_LEN_UNIT", () => Measure2Unit, v => Measure2Unit = v);
            s.Bool("MEASURE_ANGLE_DIR", () => MeasureAnglCounterClockwise, v => MeasureAnglCounterClockwise = v);

            // ---------------- init-only pen width presets ----------------
            s.ReadOnly("PENWIDTH_THIN_DEFAULT", p => { if (Settings.TryFloat(p, out tempf)) PenWidthThin = tempf; });
            s.ReadOnly("PENWIDTH_NORMAL_DEFAULT", p => { if (Settings.TryFloat(p, out tempf)) PenWidthNormal = tempf; });
            s.ReadOnly("PENWIDTH_THICK_DEFAULT", p => { if (Settings.TryFloat(p, out tempf)) PenWidthThick = tempf; });

            return s;
        }

        void DeclarePenSettings(Settings s)
        {
            s.Add(new PenSetting("ENABLED",
                (pen, p) => { if (Settings.IsTrue(p)) PenEnabled[pen] = true; else if (Settings.IsFalse(p)) PenEnabled[pen] = false; },
                pen => Settings.FormatBool(PenEnabled[pen])));
            s.Add(new PenSetting("RED",
                (pen, p) => { int c; if (int.TryParse(p, out c) && c >= 0 && c <= 255) { Color o = PenAttr[pen].Color; PenAttr[pen].Color = Color.FromArgb(c, o.G, o.B); } },
                pen => PenAttr[pen].Color.R.ToString()));
            s.Add(new PenSetting("GREEN",
                (pen, p) => { int c; if (int.TryParse(p, out c) && c >= 0 && c <= 255) { Color o = PenAttr[pen].Color; PenAttr[pen].Color = Color.FromArgb(o.R, c, o.B); } },
                pen => PenAttr[pen].Color.G.ToString()));
            s.Add(new PenSetting("BLUE",
                (pen, p) => { int c; if (int.TryParse(p, out c) && c >= 0 && c <= 255) { Color o = PenAttr[pen].Color; PenAttr[pen].Color = Color.FromArgb(o.R, o.G, c); } },
                pen => PenAttr[pen].Color.B.ToString()));
            // ini files store opacity; Microsoft.Ink stores transparency
            s.Add(new PenSetting("ALPHA",
                (pen, p) => { int c; if (int.TryParse(p, out c) && c >= 0 && c <= 255) PenAttr[pen].Transparency = (byte)(255 - c); },
                pen => (255 - PenAttr[pen].Transparency).ToString()));
            s.Add(new PenSetting("WIDTH",
                (pen, p) => { int w; if (int.TryParse(p, out w) && w >= 30 && w <= 3000) PenAttr[pen].Width = w; },
                pen => ((int)PenAttr[pen].Width).ToString()));
            s.Add(new PenSetting("LINESTYLE",
                (pen, p) =>
                {
                    DashStyle ds = LineStyleFromString(p);
                    if (ds == DashStyle.Custom)
                        PenAttr[pen].ExtendedProperties.Unset(DASHED_LINE_GUID);
                    else
                        PenAttr[pen].ExtendedProperties.Add(DASHED_LINE_GUID, ds);
                },
                pen => LineStyleToString(PenAttr[pen].ExtendedProperties)));
            s.Add(new PenSetting("FADING",       // Y = default fading time, N = no fading, else seconds
                (pen, p) =>
                {
                    float k;
                    if (p.ToUpper() == "N")
                        k = -1;
                    else if (p.ToUpper() == "Y" || !Settings.TryFloat(p, out k))
                        k = TimeBeforeFading;
                    if (k >= 0)
                        PenAttr[pen].ExtendedProperties.Add(FADING_PEN, k);
                    else if (PenAttr[pen].ExtendedProperties.Contains(FADING_PEN))
                        PenAttr[pen].ExtendedProperties.Remove(FADING_PEN);
                },
                pen =>
                {
                    if (!PenAttr[pen].ExtendedProperties.Contains(FADING_PEN))
                        return "N";
                    float f = (float)PenAttr[pen].ExtendedProperties[FADING_PEN].Data;
                    return f == TimeBeforeFading ? "Y" : Settings.Inv(f);
                }));
            s.Add(new PenSetting("HOTKEY",
                (pen, p) => Hotkey_Pens[pen].Parse(p),
                pen => Hotkey_Pens[pen].ToStringInvariant()));
        }

        /// <summary>"font,italic,bold,size%" as used by TEXT and NUMBERS.</summary>
        static void ReadFontSpec(string p, Action<string, bool?, bool?, int?> apply)
        {
            string[] tab = p.Split(',');
            if (tab.Length != 4) return;
            Func<string, bool?> b = x => Settings.IsTrue(x) ? true : Settings.IsFalse(x) ? false : (bool?)null;
            float f;
            int? size = Settings.TryFloat(tab[3], out f) ? (int?)(int)FromScreenPct(f) : null;
            apply(tab[0], b(tab[1]), b(tab[2]), size);
        }

        static string JoinPathList(IEnumerable<string> list)
        {
            var parts = new List<string>();
            foreach (string st1 in list)
            {
                string[] sts = st1.Split('%');
                string part = sts[0].Contains(".") ? MakeRelativePath(Program.RunningFolder, sts[0]).Replace('\\', '/') : sts[0];
                if (sts.Length == 2)
                    part += "%" + sts[1];
                parts.Add(part);
            }
            string r = string.Join(";", parts);
            return r.Length > 0 ? r : " ";
        }

        string ImageStampString(ClipArtData st)
        {
            return MakeRelativePath(Program.RunningFolder, st.ImageStamp).Replace('\\', '/') + ";" + st.Wstored + ";" + st.Hstored + ";"
                + Fill2Str(st.Filling) + ";" + (st.PatternLine ? "Line;" + Settings.Inv(st.Distance) : "Point");
        }
    }
}
