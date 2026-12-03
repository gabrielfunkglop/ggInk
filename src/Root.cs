using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Ink;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Net.WebSockets;
using System.Text.RegularExpressions;
using System.Collections.Specialized;
using System.Drawing.Drawing2D;
using gInk.Apng;
using System.ComponentModel;

namespace gInk
{
    public static class Global
    {
        public static string ProgramFolder = "";
    }

    public class Tools
    {
        public const int Invalid = -1;
        public const int Hand = 0; public const int Line = 1; public const int Rect = 2; public const int Oval = 3;
        public const int StartArrow = 4; public const int EndArrow = 5; public const int NumberTag = 6;
        public const int Edit = 7; public const int txtLeftAligned = 8; public const int txtRightAligned = 9;
        public const int Move = 10; public const int Copy = 11; public const int Scale = 12; public const int Rotate = 13;
        public const int Poly = 21; public const int ClipArt = 22; public const int PatternLine = 23;
        public static readonly int[] All = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 21, 22, 23 };
        public static readonly string[] Names = { "Hand", "Line", "Rect", "Oval", "StartArrow", "EndArrow", "Numbering", "Edit", "Text Left Aligned", "Text Right Aligned",
                                                  "Move", "Copy", "Resize", "Rotate", "PolyLine", "ClipArt", "PatternOnStroke"};
    }
    public class Filling {
        public const int NoFrame = -1;      // for Stamps
        public const int Empty = 0;
        public const int PenColorFilled = 1;
        public const int Outside = 2;
        public const int WhiteFilled = 3;
        public const int BlackFilled = 4;
        public const int Modulo = 5;
        public const int Invalid = Modulo + 1;
        public static readonly string[] Names = { "NoFrames","Empty", "Pen Colored", "Outside", "White Colored", "Black Colored" };  //starting at -1
    } // applicable to Hand,Rect,Oval

    public class Orientation{
        public const int min = 0;
        public const int toLeft = 0;    // original
        public const int toRight = 1;
        public const int Horizontal = 1;
        public const int Vertical = 2;
        public const int toUp = 2;
        public const int toDown = 3;
        public const int max = 3;
    }

    public class ClipArtData
    {
        public string ImageStamp;
        public int X=-1;
        public int Y=-1;
        public int Wstored=-1;
        public int Hstored=-1;
        public int Filling=gInk.Filling.NoFrame;
        public bool PatternLine=false;
        public double Distance=double.MaxValue;
        public bool Store = false;
        public ClipArtData Clone() { return new ClipArtData() { ImageStamp = ImageStamp, X = X, Y = Y, Wstored = Wstored, Hstored = Hstored, Filling = Filling, PatternLine = PatternLine, Distance = Distance, Store = Store }; }
    };

    public enum VideoRecordMode {NoVideo=0 , OBSRec=1 , OBSBcst=2 , FfmpegRec=3 };
    public enum VideoRecInProgress { Dead = -2, Unknown = -1, Stopped=0, Starting=1, Recording=2, Stopping = 3, Pausing=4, Paused=5, Resuming=6, Streaming = 7 };

    public enum SnapInPointerKeys { None=0, Shift=1, Control=2, Alt=3 };

    public class AnimationStructure
    {
        public ApngImage Image;
        public long Idx;
        public DateTime T0;
        public bool DeleteAtDend;
        public bool DeleteRequested;
        public DateTime TEnd;
        public int Loop;
    }



    public class TestMessageFilter : IMessageFilter
	{
		public Root Root;

		public TestMessageFilter(Root root)
		{
			Root = root;
		}

		public bool PreFilterMessage(ref Message m)
		{
			if (m.Msg == 0x0312 || m.Msg == Program.StartInkingMsg)                    // 0x0312 is the global hotkey WM_HOTKEY
            {
                //Keys key = (Keys)(((int)m.LParam >> 16) & 0xFFFF);                  // The key of the hotkey that was pressed.
                //int modifier = (int)m.LParam & 0xFFFF;       // The modifier of the hotkey that was pressed.
                int id = (m.Msg == 0x0312)?m.WParam.ToInt32():0;                                        // The id of the hotkey that was pressed.
                if(id ==1)      // Hotkeys[HotkeyId.CreateIndex];
                {
                    Root?.FormCollection?.AddM3UEntry(null);
                    return true;
                }
                else
                {
                    bool activePointer = (m.Msg == 0x0312 && (Root.FormCollection != null && Root.FormCollection.Visible));
                    Root.callshortcut();
                    if (activePointer)           // StartInkingMsg is received twice, therefore we have to froce pointerMode at that time...
                    {
                        Root.FormCollection.btPointer_Click(null, null);
                        if (Root.AltTabPointer && !Root.PointerMode && !Root.IsDockedBeforePen && !Root.FormCollection.Initializing) // to unfold the bar if AltTabPointer option has been set
                        {
                            Root.UnDock();
                        }

                    }
                    return true;
                }
            }
			return false;
		}
	}

    public static class globalRoot {
        public static bool HideInAltTab=true;
    };

    public partial class Root
    {
        public Local Local = new Local();
        public const int MaxPenCount = 20;
        public const int MaxDisplayedPens = 10;
        public const int SavedPenDA = MaxPenCount;
        public const int LassoPercent = 80;

        //public Guid TYPE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 0);
        public static readonly Guid TEXT_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 1);
        public static readonly Guid TEXTX_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 2);
        public static readonly Guid TEXTY_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 3);
        public static readonly Guid TEXTHALIGN_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 4);
        public static readonly Guid TEXTVALIGN_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 5);
        public static readonly Guid TEXTFONT_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 6);
        public static readonly Guid TEXTFONTSIZE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 7);
        public static readonly Guid TEXTFONTSTYLE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 8);
        public static readonly Guid TEXTWIDTH_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 9);
        public static readonly Guid TEXTHEIGHT_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 0, 10);

        public static readonly Guid ISDELETION_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 0);
        public static readonly Guid ISSTROKE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 1);
        public static readonly Guid ISTAG_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 2);
        public static readonly Guid ISLASSO_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 3);
        //not yet used : 
        //public Guid ISRECT_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 2);
        //public Guid ISOVAL_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 1, 3);

        public static readonly Guid ISFILLEDCOLOR_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 12, 1);
        public static readonly Guid ISFILLEDWHITE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 12, 2);
        public static readonly Guid ISFILLEDBLACK_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 12, 3);
        public static readonly Guid ISFILLEDOUTSIDE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 12, 4);
        public static readonly Guid IMAGE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 4);
        public static readonly Guid IMAGE_X_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 5);
        public static readonly Guid IMAGE_Y_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 6);
        public static readonly Guid IMAGE_W_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 7);
        public static readonly Guid IMAGE_H_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 8);
        public static readonly Guid ISHIDDEN_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 10);
        public static readonly Guid ISBACKGROUND_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 11);
        public static readonly Guid ANIMATIONFRAMEIMG_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 12);
        public static readonly Guid IMAGE_ON_LINE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 19);
        public static readonly Guid REPETITIONDISTANCE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 20);
        public static readonly Guid LISTOFPOINTS_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 21);
        public static readonly Guid ARROWSTART_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 22);    // pointing head
        public static readonly Guid ARROWSTART_X_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 23);    // pointing head
        public static readonly Guid ARROWSTART_Y_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 24);    // pointing head
        public static readonly Guid ARROWSTART_FN_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 25);    // Original FileName
        public static readonly Guid ARROWEND_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 32);      // tail
        public static readonly Guid ARROWEND_X_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 33);      // tail
        public static readonly Guid ARROWEND_Y_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 34);      // tail
        public static readonly Guid ARROWEND_FN_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 2, 35);    // 

        public static readonly Guid FADING_PEN = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 3, 1);
        public static readonly Guid DASHED_LINE_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 3, 2);        // will contain DashStyle style
        public static readonly Guid ROTATION_GUID = new Guid(10, 11, 12, 10, 0, 0, 0, 0, 0, 3, 3);           // applies to both Text and Images

        public static int MIN_MAGNETIC = 25;
        // options
        public bool ReinitForms = false;
        public int ToolbarOrientation = Orientation.toLeft;
        public bool[] PenEnabled = new bool[MaxPenCount];
        public bool PensOnTwoLines = true;
        public bool PensExtraSet = true;
        public bool ToolsEnabled = true;
        public bool EraserEnabled = true;
        public bool PointerEnabled = true;
        public bool AltTabPointer = false;
        public bool PenWidthEnabled = false;
        public bool WidthAtPenSel = true;
        public bool SnapEnabled = true;
        public bool UndoEnabled = true;
        public bool ClearEnabled = true;
        public bool PagesEnabled = false;
        public bool LoadSaveEnabled = true;
        public bool ToolbarMoreMenu = true;  // Save/Load/Pages are grouped in a "More" menu instead of separate buttons
        public bool PanEnabled = true;
        public bool InkVisibleEnabled = true;
        public DrawingAttributes[] PenAttr = new DrawingAttributes[MaxPenCount+1]; //+1 for SavedPenDA
        public bool AutoScroll;
        public bool WhiteTrayIcon;
        public string SnapshotBasePath;
        public string SaveStrokesPath;
        public bool AutoSaveStrokesAtExit;
        public bool SwapSnapsBehaviors=false;
        public int CanvasCursor = 0;
        public bool AllowDraggingToolbar = true;
        public bool AllowHotkeyInPointerMode = true;
        public int gpButtonsLeft, gpButtonsTop;

        // advanced options
        public string CloseOnSnap = "blankonly";
        public bool AlwaysHideToolbar = false;
        public bool KeepDockedAtOpen = false;
        public bool KeepUnDockedAtPointer = false;
        public float ToolbarHeight = 0.06f;
        public int AltAsOneCommand = 2;

        public Color WindowModeBorderUnselected = Color.DarkGray;
        public Color WindowModeBorderSelected = Color.Black;

        public string cursorarrowFileName = "cursorarrow";
        public string cursortargetFileName = "cursortarget";
        public string cursoreraserFileName = "cursoreraser";
        public string cursorsnapFileName = "cursorsnap";
        public string cursorredFileName = "cursorred";

        public int CursorX, CursorY;
        public int CursorX0 = int.MinValue, CursorY0 = int.MinValue;

        public double LongClickTime = 1.0;

        // the two grays for "white board" effect
        public int[] Gray1 = new int[] { 80, 150, 150, 150 };
        public int[] Gray2 = new int[] {100, 100, 100, 100};
        public int[] ToolbarBGColor = new int[] { 255, 32, 32, 35 };
        public int BoardAtOpening = 0;      // 0:Transparent/1:White/2:Customed/3:Black/4:AtSelection
        public int BoardSelected = 0;       // by default transparent

        //measurement tools
        public static bool MeasureEnabled = true;
        public static double Measure2Scale = 1.0;
        public static int Measure2Digits=1;
        public static string Measure2Unit = "Pixel";
        public static bool MeasureAnglCounterClockwise = true;
        public static bool MeasureWhileDrawing = false;
        public static bool Measure_Save_Scale = true;


        // hotkey options
		/// <summary>Every named hotkey, by HotkeyId (see HotkeyMap).</summary>
		public readonly HotkeySet Hotkeys = new HotkeySet();
		public Hotkey[] Hotkey_Pens = new Hotkey[MaxPenCount];



        public UInt32 LineStyleRotateEnabled= 0xFF;  // field of bits


        public float LongHKPressDelay = 2.5F;
        public bool AltTabStart = false;

        public bool ButtonClick_For_LineStyle = false;

        public bool DirectX = true;
        public int RedrawFps = 60;    // overlay frames per second while inking (FormDisplay.MinRedrawFps..MaxRedrawFps)

        /// <summary>Current tool, filling and Alt-temporary saved tool; see ToolState.</summary>
        public readonly ToolState ToolState = new ToolState();
        public int ToolSelected { get { return ToolState.Tool; } }          // which tool (Hand,Line,...) is selected; change it through FormCollection.SelectTool
        public int FilledSelected { get { return ToolState.Filling; } set { ToolState.SetFilling(value); } }   // which filling (None, pen colour, ...) is selected
        public bool EraserMode { get { return ToolState.EraserMode; } set { ToolState.EraserMode = value; } }
		public bool Docked = false;
		public bool PointerMode { get { return ToolState.PointerMode; } set { ToolState.PointerMode = value; } }
        public bool IsDockedBeforePen = false;
        public DateTime PointerChangeDate = DateTime.MinValue;

        public bool FingerInAction = false;  // true when mouse down, either drawing or snapping or whatever
		public int Snapping = 0;  // <=0: not snapping, 1: waiting finger, 2:dragging
		public int SnappingX = -1, SnappingY = -1;
		public Rectangle SnappingRect;
        public DateTime SnappingTime = DateTime.MaxValue;
		public int UponButtonsUpdate = 0;
		public bool UponTakingSnap = false;
		public bool UponBalloonSnap = false;
		public bool UponSubPanelUpdate = false;
		public bool UponAllDrawingUpdate = false;
		public bool MouseMovedUnderSnapshotDragging = false; // used to pause re-drawing when mouse is not moving during dragging to take a screenshot
        public int PenWidth_Delta = 5;

        public bool LassoMode { get { return ToolState.LassoMode; } set { ToolState.LassoMode = value; } }
        public bool PanMode { get { return ToolState.PanMode; } set { ToolState.PanMode = value; } }
		public bool InkVisible = true;
        public int MagneticRadius= MIN_MAGNETIC;        // Magnet Radius; <=0 means off;
        public int MinMagneticRadius() { return Math.Max(Math.Abs(MagneticRadius), MIN_MAGNETIC); }
        public float MagneticAngle = 15.0F;
        public float MagneticAngleTolRatio  = 0.2F;
        public float MagneticAngleTolerance = 15.0F *.2F;

        public Stroke StrokeHovered;            // contains the "selection" for edit/move/copy/erase else is null
        public Pen SelectionFramePen = new Pen(Color.Red, 1);

        public bool SubToolsEnabled = true;

        public bool DefaultArrow_start = true;

		//public Ink UponUndoStrokes;

        public int CurrentArrow = 0;
        public List<string> ArrowHead = new List<string>();
        public List<string> ArrowTail = new List<string>();

        public NotifyIcon trayIcon;
		public ContextMenu trayMenu;
		public FormCollection FormCollection;
		AppCommands commands;
		/// <summary>The one command interface used by the toolbar, hotkeys and the REST API.</summary>
		public AppCommands Commands { get { return commands ?? (commands = new AppCommands(this)); } }
		public FormDisplay FormDisplay;
		public FormButtonHitter FormButtonHitter;
		public FormOptions FormOptions;

		public int CurrentPen { get { return ToolState.CurrentPen; } set { ToolState.CurrentPen = value; } }  // defaut pen
		public int LastPen { get { return ToolState.LastPen; } set { ToolState.LastPen = value; } }
		public float GlobalPenWidth = 80;

        // those are constants initialised from ini files
        public float PenWidthThin = 30;
        public float PenWidthNormal = 80;
        public float PenWidthThick = 500;

        public bool FitToCurve = true;
		public bool gpPenWidthVisible = false;
		public string SnapshotFileFullPath = ""; // used to record the last snapshot file name, to select it when the balloon is clicked
        public string SnapshotFileTemplate = "$YYYY$-$MM$-$DD$ $H$-$M$-$S$.png";
        public bool SnapIgnoreBackgroundStroke = true; // for the moment not customizable by user

        public int FormTop = 100, FormLeft = 100, FormWidth = 56, FormOpacity = -85; // negative opacity means that the window is not displayed
        public bool FormLocked = false;      // floating button cannot be dragged
        public bool FormSnapToEdges = true;  // floating button docks against the nearest screen edge when dropped
        public CallForm callForm = null;
        public bool OpenIntoSnapMode = false;

        public double ArrowAngle = 15 * Math.PI /180;   // 15°
        public double ArrowLen = 0.0185 * System.Windows.SystemParameters.PrimaryScreenWidth; // == 1.85% of screen width

        public int TagNumbering = 1;
        public string TagFormatting = "{0}";
        public string[] TagFormattingList = "{0};{1};{2}".Split(';');
        public int TagSize = 25;
        public string TagFont = "";
        public bool TagItalic = false;
        public bool TagBold = false;
        public int TextSize = 25;
        public string TextFont = "Arial";
        public bool TextItalic = false;
        public bool TextBold = false;
        public double TextDlgHiddenOpacity = .1;
        public bool TextDlgHiddenModify = false;
        public Color DefaultFontColor = Color.Transparent;
        public Color OriginalDefFontColor = Color.Transparent;
        public Color DefaultTagColor = Color.Transparent;
        public Color OriginalDefTagColor = Color.Transparent;

        public int TextBackground = 0;

        public VideoRecordMode VideoRecordMode = VideoRecordMode.NoVideo;
        public string ObsUrl = "ws://localhost:4444";
        public string ObsPwd = "obs";
        public string FFMpegFileName = "CAPT_%DD%%MM%%YY%_%H%%M%%S%_$nn$.mkv";
        public string FFMpegCmd = "ffmpeg.exe -f gdigrab  -framerate 15 -offset_x $xx$ -offset_y $yy$ -video_size $ww$x$hh$ -show_region 1 -i desktop -vcodec libx264 %USERPROFILE%/$FN$";

        public bool CreateM3U = true;
        public bool CreateIndexOnUndock = false;
        public string IndexDefaultText = "%H%:%M%:%S% = ";
        public bool UndockOnIndexCreate = false;
        public bool NoEditM3UEntry = false;

        //public string VideoOutFileName = "";

        public string CurrentVideoFileName= "";
        public string CurrentIndexFileName = "";
        public DateTime CurrentVideoStartTime;
        public int VideoRecordCounter = 0;
        public int IndexRecordCounter = 0;
        public VideoRecInProgress VideoRecInProgress = VideoRecInProgress.Stopped;
        public Process FFmpegProcess = null;
        public bool VideoRecordWindowInProgress = false;
        public ClientWebSocket ObsWs;
        public Task ObsRecvTask;
        public CancellationTokenSource ObsCancel = new CancellationTokenSource();

        public int StampSize = 128;
        public StringCollection StampFileNames = new StringCollection();
        public ClipArtData ImageStamp = new ClipArtData { ImageStamp = "", X = -1, Y = -1, Wstored=-1, Hstored=-1, Filling = (int)(Filling.NoFrame),PatternLine=false,Distance = -1, Store=false};
        public float StampScaleRatio = .1F;
        public int ImageStampFilling = 0;
        public ClipArtData  ImageStamp1 = new ClipArtData { ImageStamp = "", X = -1, Y = -1, Wstored = -1, Hstored = -1, Filling = (int)(Filling.NoFrame), PatternLine = false, Distance = -1, Store = false };
        public ClipArtData  ImageStamp2 = new ClipArtData { ImageStamp = "", X = -1, Y = -1, Wstored = -1, Hstored = -1, Filling = (int)(Filling.NoFrame), PatternLine = false, Distance = -1, Store = false };
        public ClipArtData  ImageStamp3 = new ClipArtData { ImageStamp = "", X = -1, Y = -1, Wstored = -1, Hstored = -1, Filling = (int)(Filling.NoFrame), PatternLine = false, Distance = -1, Store = false };

        public float TimeBeforeFading = 5.0F;     //5s default
        public byte DecreaseFading = 10;     //10 (/255)  ; must be a positive value

        public int ZoomWidth = 100;
        public int ZoomHeight = 100;
        public float ZoomScale = 3.0F;
        public bool ZoomContinous = false;
        public int ZoomEnabled = 3;

        public Color SpotLightColor = Color.FromArgb(128, Color.Orange);
        public int SpotLightRadius = 200;
        public bool SpotOnAlt = true;
        public bool DisableArrowOnAltPress = false;

        public Rectangle WindowRect = new Rectangle(Int32.MinValue, Int32.MinValue, -1, -1);
        public bool EraseOnLoosingFocus = false;
        public bool ResizeDrawingWindow = false;

        public SnapInPointerKeys SnapInPointerHoldKey = SnapInPointerKeys.Shift;
        public SnapInPointerKeys SnapInPointerPressTwiceKey = SnapInPointerKeys.Control;
        
        public bool InverseMousewheel=false;

        public string APIRestUrl="";
        public APIRest APIRest;
        public bool APIRestCloseOnSnap = false;
        public bool APIRestAltPressed = false;

        public bool StrokesOnlySnapshot=true;
        //public string ProgramFolder;

        public bool ColorPickerEnabled = true;
        public bool ColorPickerMode { get { return ToolState.ColorPickerMode; } set { ToolState.ColorPickerMode = value; } }
        public Color PickupColor;
        public byte PickupTransparency;
        

        public string ExpandVarCmd(string cmd, int x, int y, int w, int h)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd);
            cmd = cmd.Replace("$FN$", CurrentVideoFileName);
            cmd = cmd.Replace("$xx$", x.ToString());
            cmd = cmd.Replace("$yy$", y.ToString());
            cmd = cmd.Replace("$ww$", w.ToString());
            cmd = cmd.Replace("$hh$", h.ToString());
            cmd = cmd.Replace("$nn$", VideoRecordCounter.ToString());
            cmd = cmd.Replace("$NN$", VideoRecordCounter.ToString("000"));
            cmd = cmd.Replace("$ii$", IndexRecordCounter.ToString());
            cmd = cmd.Replace("$II$", IndexRecordCounter.ToString("000"));
            DateTime dt = DateTime.Now;
            cmd = cmd.Replace("$H$", dt.Hour.ToString("00"));
            cmd = cmd.Replace("$M$", dt.Minute.ToString("00"));
            cmd = cmd.Replace("$S$", dt.Second.ToString("00"));
            cmd = cmd.Replace("$DD$", dt.Day.ToString("00"));
            cmd = cmd.Replace("$MM$", dt.Month.ToString("00"));
            cmd = cmd.Replace("$YY$", (dt.Year % 100).ToString("00"));
            cmd = cmd.Replace("$YYYY$", dt.Year.ToString("00"));
            return cmd;
        }

        public bool IsVideoRecordingSelected()
        {
            return VideoRecordMode == VideoRecordMode.FfmpegRec || VideoRecordMode == VideoRecordMode.OBSRec;
        }


        public Root()
		{
            /*Global.ProgramFolder = Path.GetDirectoryName(Path.GetFullPath(Environment.GetCommandLineArgs()[0])).Replace('\\','/');
            if (Global.ProgramFolder[Global.ProgramFolder.Length - 1] != '/')
                Global.ProgramFolder += '/';
            */
            SelectionFramePen.DashPattern = new float[]{4,4};       // dashed red line for selection drawing
			for (int p = 0; p < MaxPenCount; p++)
				Hotkey_Pens[p] = new Hotkey();

			trayMenu = new ContextMenu();
			trayMenu.MenuItems.Add(Local.MenuEntryAbout + "...", OnAbout);
			trayMenu.MenuItems.Add(Local.MenuEntryOptions + "...", OnOptions);
			trayMenu.MenuItems.Add("-");
			trayMenu.MenuItems.Add(Local.MenuEntryExit, OnExit);

            SetDefaultPens();
			SetDefaultConfig();
            ReadOptions(Program.RunningFolder + "defaults.ini");
            ReadOptions(Program.RunningFolder + "config.ini");
            ReadOptions(Program.RunningFolder + "pensdef.ini");
            ReadOptions(Program.RunningFolder + "pens.ini");
			ReadOptions(Program.RunningFolder + "hotkeys.ini");
            Hotkeys[HotkeyId.SnapClose].Parse("Escape");

            if (TagFont=="")     // if no options, we apply text parameters
            {
                TagFont = TextFont;
                TagBold = TextBold;
                TagItalic = TextItalic;
                TagSize = TextSize;
            }
            
			//FormCollection = null;
			//FormDisplay = null;
            FormCollection = new FormCollection(this);
            FormButtonHitter = new FormButtonHitter(this);
            FormDisplay = new FormDisplay(this);  // FormDisplay is created at the end to ensure other objects are created.

            APIRest = new APIRest(this);

            Size size = SystemInformation.SmallIconSize;
			trayIcon = new NotifyIcon();
			trayIcon.Text = Theme.AppName;
			trayIcon.ContextMenu = trayMenu;
			trayIcon.Visible = true;
			trayIcon.MouseClick += TrayIcon_Click;
			trayIcon.BalloonTipText = Local.NotificationSnapshot;
			trayIcon.BalloonTipClicked += TrayIcon_BalloonTipClicked;
			SetTrayIconColor();

			SetHotkey();

			TestMessageFilter mf = new TestMessageFilter(this);
			Application.AddMessageFilter(mf);
        }

        public void callshortcut()
        {
            TagNumbering = 1; //reset tag counter 
            if ((FormCollection == null || !FormCollection.Visible) && (FormDisplay == null || !FormDisplay.Visible))
            {
                if (FormOpacity > 0) callForm?.Hide();
                //if (FormOpacity > 0) callForm.Close();
                StartInk();
                if (OpenIntoSnapMode)
                    FormCollection.btSnap_Click(null,null);
            }
            /*
            else if (PointerMode)
            {
                //Root.UnPointer();
                SelectPen(LastPen);
            }
            else
            {
                //Root.Pointer();
                SelectPen(PenMode.Pointer);
            }*/

        }

        private void TrayIcon_BalloonTipClicked(object sender, EventArgs e)
		{
            //string snapbasepath = SnapshotBasePath;
            //snapbasepath = Environment.ExpandEnvironmentVariables(snapbasepath);
            //System.Diagnostics.Process.Start(snapbasepath);            
            string fullpath;
            try
            {
                fullpath = System.IO.Path.GetFullPath(SnapshotFileFullPath);
            }
            catch
            {
                fullpath = ExpandVarCmd(SnapshotBasePath,0,0,0,0);
            }
			System.Diagnostics.Process.Start("explorer.exe", string.Format("/select,\"{0}\"", fullpath));
		}

		private void TrayIcon_Click(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{

                if ((FormDisplay == null || !FormDisplay.Visible) && (FormCollection == null || !FormCollection.Visible))
				{
                    callshortcut();
                    //ReadOptions("pens.ini");
                    //ReadOptions("config.ini");
                    //ReadOptions("hotkeys.ini");
                    //StartInk();
				}
				else if (Docked)
					UnDock();
			}
		}

		public void StartInk()
		{
            
            if (FormCollection == null)
                FormCollection = new FormCollection(this);
            if (FormButtonHitter == null)
                FormButtonHitter = new FormButtonHitter(this);
            if (FormDisplay == null)
                FormDisplay = new FormDisplay(this);  // FormDisplay is created at the end to ensure other objects are created.
            if (FormDisplay.Visible|| FormCollection.Visible)
				return;
            FormCollection.Initialize();
            FormButtonHitter.Initialize();
            FormDisplay.Initialize();

            Docked = KeepDockedAtOpen;//false;
            PointerMode = false; // we have to reset pointer mode when starting drawing;
            ResizeDrawingWindow = false;
            UponTakingSnap = false;

			if (CurrentPen < 0)
				CurrentPen = 0;
			if (!PenEnabled[CurrentPen])
			{
				CurrentPen = 0;
				while (CurrentPen < MaxPenCount && !PenEnabled[CurrentPen])
					CurrentPen++;
				if (CurrentPen == MaxPenCount)
					CurrentPen = -2;
			}
			SelectPen(CurrentPen);
			SetInkVisible(true);
			FormCollection.ButtonsEntering = 1;
			FormDisplay.Show();
			FormCollection.Show();
			FormDisplay.DrawButtons(true);

            FormCollection.Document.Reset();

            SetForegroundWindow(FormCollection.Handle);
        }
        public void StopInk()
		{
            FormCollection.Initializing = true;
            try { FormCollection.Hide(); FormCollection.tiSlide.Enabled = false; } catch { }
            try { FormDisplay.Hide(); FormDisplay.timer1.Enabled = false; FormDisplay.StopRedrawPacer(); } catch { }
			try { FormButtonHitter.Hide(); FormButtonHitter.timer1.Enabled = false; } catch { }


            if (ReinitForms)
            {
                FormCollection = null;
            }
            //  The FormCollection is destroyed, therefore all following calls to the form and its controls will not hit
            try
            {                
                ObsRecvTask?.Dispose();
            }
            catch { }
            finally
            {
                ObsRecvTask = null;
            }
            try
            {
                ObsWs?.Dispose();
            }
            catch { }
            finally
            {
                ObsWs = null;
            }
            try
            {
                ObsCancel.Cancel();
                ObsCancel.Dispose();
            }
            catch { }
            finally
            {
                ObsCancel = new CancellationTokenSource();
            }

            //FormDisplay = null;
            //FormButtonHitter = null;

            if (UponBalloonSnap)
			{
				ShowBalloonSnapshot();
				UponBalloonSnap = false;
			}
            //if (FormOpacity > 0) callForm.Show();
            if (FormOpacity > 0 && !ResizeDrawingWindow)
            {
                if (callForm == null)
                    callForm = new CallForm(this);
                callForm.Show();
                callForm.Top = FormTop;
                callForm.Left = FormLeft;
                callForm.Width = FormWidth;
                callForm.Height = FormWidth;
                callForm.Opacity = FormOpacity / 100.0;
            }

            GC.Collect();
        }

        public void ClearInk()
		{
			FormCollection.IC.Ink.DeleteStrokes();
            FormDisplay.ClearCanvus();
            FormDisplay.DrawButtons(true);
            FormDisplay.UpdateFormDisplay(true);
        }

        public void ShowBalloonSnapshot()
		{
			trayIcon.ShowBalloonTip(3000);
		}

		public void UndoInk()
		{
			if (!FormCollection.Document.CanUndo)
				return;
            // the last stroke is about to go: if it was a number tag, the next tag reuses its number
            if (FormCollection.IC.Ink.Strokes.Count > 0 && FormCollection.IC.Ink.Strokes[FormCollection.IC.Ink.Strokes.Count - 1].Info().IsTag)
                TagNumbering--;
			FormCollection.Document.Undo();
            if (ToolSelected == Tools.Poly && FormCollection.IC.Ink.Strokes.Count > 0)
                FormCollection.RestorePolylineData(FormCollection.IC.Ink.Strokes[FormCollection.IC.Ink.Strokes.Count - 1]);
			RedrawAll();
		}

		/// <summary>Repaints strokes and buttons after the strokes changed wholesale.</summary>
		public void RedrawAll()
		{
			FormDisplay.ClearCanvus();
			FormDisplay.DrawStrokes();
			FormDisplay.DrawButtons(true);
			FormDisplay.UpdateFormDisplay(true);
		}

		public void Pan(int x, int y)
		{
			if (x == 0 && y == 0)
				return;            
            FormCollection.IC.Ink.Strokes.Move(x, y);
            foreach (Stroke st in FormCollection.IC.Ink.Strokes)
                if (st.Info().IsBackground)
                    continue;
                else
                    FormCollection.MoveStrokeAndProperties(st, x, y, false);
            FormDisplay.ClearCanvus();
			FormDisplay.DrawStrokes();
			FormDisplay.DrawButtons(true);
			FormDisplay.UpdateFormDisplay(true);
		}

		public void SetInkVisible(bool visible)
		{
			InkVisible = visible;
			if (visible)
				FormCollection.btInkVisible.BackgroundImage = FormCollection.image_visible;
			else
				FormCollection.btInkVisible.BackgroundImage = FormCollection.image_visible_not;

			FormDisplay.ClearCanvus();
			FormDisplay.DrawStrokes();
			FormDisplay.DrawButtons(true);
			FormDisplay.UpdateFormDisplay(true);
		}

		public void RedoInk()
		{
			if (FormCollection.Document.Redo())
				RedrawAll();
		}

		public void Dock()
		{
            if ((FormDisplay == null || !FormDisplay.Visible) || (FormCollection == null || !FormCollection.Visible)) 
				return;

			Docked = true;
			gpPenWidthVisible = false;
            switch(ToolbarOrientation)
            {
                case Orientation.toLeft: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockback; break;
                case Orientation.toRight: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dock; break;
                case Orientation.toUp: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockbackV ; break;
                case Orientation.toDown: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockV; break;
            }
            FormCollection.ButtonsEntering = -1;
			UponButtonsUpdate |= 0x2;
		}

		public void UnDock()
		{
            if (FormCollection != null && FormCollection.AddM3UEntryInProgress)
                return;

            if ((FormDisplay == null || !FormDisplay.Visible) || (FormCollection == null || !FormCollection.Visible))
				return;

			Docked = false;
            switch (ToolbarOrientation)
            {
                case Orientation.toLeft: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dock; break;
                case Orientation.toRight: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockback; break;
                case Orientation.toUp: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockV; break;
                case Orientation.toDown: FormCollection.btDock.BackgroundImage = gInk.Properties.Resources.dockbackV; break;
            }
			FormCollection.ButtonsEntering = 1;
			UponButtonsUpdate |= 0x2;

            if(CreateIndexOnUndock && CurrentIndexFileName != "")
            {
                FormCollection.AddM3UEntry();
            }
        }

		public void Pointer()
		{
			if (PointerMode == true)
				return;
            if (ColorPickerMode)
                FormCollection.StartStopPickUpColor(0);
            FormCollection.ClipartsDlg.Hide();
            PointerChangeDate = DateTime.Now.AddMilliseconds(100);
            PointerMode = true;
            IsDockedBeforePen = Docked;

            FormDisplay.DrawBorder(false);
			FormCollection.ToThrough();
			FormButtonHitter.Show();
            FormButtonHitter.timer1_Tick(null,null); // Force Size recomputation for alt+tab processing
            if (ColorPickerMode)
                FormCollection.StartStopPickUpColor(0);
            FormCollection.SpotLightTemp = false;
        }

        public void UnPointer()
		{
			if (PointerMode == false)
				return;
            if (FormCollection == null)
                return;

            PointerChangeDate = DateTime.Now.AddMilliseconds(100);
            PointerMode = false;

            FormCollection.AddPointerSnaps();
			FormButtonHitter.Hide();
			FormCollection.ToUnThrough();
            FormCollection.ToTopMost();
            AppGetFocus();
			FormCollection.Activate();
            FormCollection.Select();                       
		}

		public void SelectPen(int pen)
		{
			FormCollection.SelectPen(pen);
		}

		public void SetDefaultPens()
		{
			PenEnabled[0] = false;
            try
            {
                PenAttr[0] = new DrawingAttributes();
                PenAttr[0].Color = Color.FromArgb(80, 80, 80);
                PenAttr[0].Width = 80;
                PenAttr[0].Transparency = 0;            
            }
            catch(Exception e)
            {
                Console.WriteLine($"Original Exception : {e.ToString()}");
                throw new Exception("You seem to face the regression produced by Windows 24H2 Update.\nTry to revert microsoft.ink.dll running **as an admin** `install_microsoft_ink_dll.bat`");
            }

			PenEnabled[1] = true;
			PenAttr[1] = new DrawingAttributes();
			PenAttr[1].Color = Color.FromArgb(225, 60, 60);
			PenAttr[1].Width = 80;
			PenAttr[1].Transparency = 0;

			PenEnabled[2] = true;
			PenAttr[2] = new DrawingAttributes();
			PenAttr[2].Color = Color.FromArgb(30, 110, 200);
			PenAttr[2].Width = 80;
			PenAttr[2].Transparency = 0;

			PenEnabled[3] = true;
			PenAttr[3] = new DrawingAttributes();
			PenAttr[3].Color = Color.FromArgb(235, 180, 55);
			PenAttr[3].Width = 80;
			PenAttr[3].Transparency = 0;

			PenEnabled[4] = true;
			PenAttr[4] = new DrawingAttributes();
			PenAttr[4].Color = Color.FromArgb(120, 175, 70);
			PenAttr[4].Width = 80;
			PenAttr[4].Transparency = 0;

			PenEnabled[5] = true;
			PenAttr[5] = new DrawingAttributes();
			PenAttr[5].Color = Color.FromArgb(235, 125, 15);
			PenAttr[5].Width = 500;
			PenAttr[5].Transparency = 175;

            PenEnabled[6] = true;
            PenAttr[6] = new DrawingAttributes();
			PenAttr[6].Color = Color.FromArgb(230, 230, 230);
			PenAttr[6].Width = 80;
			PenAttr[6].Transparency = 0;

            PenEnabled[7] = true;
            PenAttr[7] = new DrawingAttributes();
			PenAttr[7].Color = Color.FromArgb(250, 140, 200);
			PenAttr[7].Width = 80;
			PenAttr[7].Transparency = 0;

            PenEnabled[8] = true;
            PenAttr[8] = new DrawingAttributes();
			PenAttr[8].Color = Color.FromArgb(25, 180, 175);
			PenAttr[8].Width = 80;
			PenAttr[8].Transparency = 0;

            PenEnabled[9] = true;
            PenAttr[9] = new DrawingAttributes();
			PenAttr[9].Color = Color.FromArgb(145, 70, 160);
			PenAttr[9].Width = 500;
			PenAttr[9].Transparency = 175;

            for(int i=10;i<=19;i++)
            {
                PenEnabled[i] = PenEnabled[i-10];
                PenAttr[i] = new DrawingAttributes();
                PenAttr[i].Color = PenAttr[i-10].Color;
                PenAttr[i].Width = PenAttr[i-10].Width;
                PenAttr[i].Transparency = PenAttr[i - 10].Transparency;
            }

            PenAttr[SavedPenDA] = null;

        }

		public void SetDefaultConfig()
		{
			Hotkeys[HotkeyId.Global].Control = true;
			Hotkeys[HotkeyId.Global].Alt = true;
			Hotkeys[HotkeyId.Global].Shift = false;
			Hotkeys[HotkeyId.Global].Win = false;
			Hotkeys[HotkeyId.Global].Key = 'G';

			AutoScroll = false;
			WhiteTrayIcon = false;
			SnapshotBasePath = "%USERPROFILE%/Pictures/gInk/";
            Environment.SetEnvironmentVariable("PPINK_SNAP_DIR", SnapshotBasePath);
            SaveStrokesPath = SnapshotBasePath;
            AutoSaveStrokesAtExit = true;
		}

		public void SetTrayIconColor()
		{
			if (WhiteTrayIcon)
			{
				if (File.Exists("icon_white.ico"))
					trayIcon.Icon = new Icon("icon_white.ico");
				else
					trayIcon.Icon = global::gInk.Properties.Resources.icon_white;
			}
			else
			{
				if (File.Exists("icon_red.ico"))
					trayIcon.Icon = new Icon("icon_red.ico");
				else
					trayIcon.Icon = global::gInk.Properties.Resources.tray_logo;
			}
		}

        private int GetPenNumber(string sName)
        {
            int penid = -1;
            string st = sName.Substring(3, 2);
            if (st.EndsWith("_"))
                st = st.Substring(0, 1);
            int.TryParse(st, out penid);
            return penid;
        }

        private static Color StringToColor(string colorStr)
        {
            TypeConverter cc = TypeDescriptor.GetConverter(typeof(Color));
            var result = (Color)cc.ConvertFromString(colorStr);
            return result;
        }

        private string FillImageStampFromConfig(string sPara, ref ClipArtData ImgStamp)
        {
            if (sPara.Length == 0)
                sPara = "";
            string[] lst = sPara.Split(';');
            try { ImgStamp.X = int.Parse(lst[1]); }
                catch { ImgStamp.X = -1; }
            ImgStamp.Wstored = ImgStamp.X;
            try { ImgStamp.Y = int.Parse(lst[2]); }
                catch { ImgStamp.Y = -1; }
            ImgStamp.Hstored = ImgStamp.Y;
            try
            {
                switch(lst[3][0])
                {
                    case 'B':
                        ImgStamp.Filling = Filling.BlackFilled;
                        break;
                    case 'E':
                        ImgStamp.Filling = Filling.Empty;
                        break;
                    case 'N':
                        ImgStamp.Filling = Filling.NoFrame;
                        break;
                    case 'W':
                        ImgStamp.Filling = Filling.WhiteFilled;
                        break;
                    case 'P':
                        ImgStamp.Filling = Filling.PenColorFilled;
                        break;
                    default:
                        ImgStamp.Filling = Filling.NoFrame;
                        break;
                }
            }
            catch { ImgStamp.Filling = Filling.NoFrame; }

            try { ImgStamp.PatternLine = lst[4][0] == 'L'; }
                catch { ImgStamp.PatternLine = false; }

            try { ImgStamp.Distance = double.Parse(lst[5],CultureInfo.InvariantCulture); }
                catch { ImgStamp.Distance = Double.MaxValue; }

            sPara = lst[0];
            if (!Path.IsPathRooted(sPara))
                sPara = Program.RunningFolder + sPara;
            sPara = sPara.Replace('\\', '/').ToLower();
            if (!ContainsInsensitive(StampFileNames, sPara))
                StampFileNames.Insert(StampFileNames.Count, sPara);
            ImgStamp.ImageStamp = sPara;
            return sPara;
        }

        private string Fill2Str(int i)
        {
            if (i == Filling.NoFrame) return "NoFrame";
            else if (i == Filling.Empty) return "Empty";
            else if (i == Filling.PenColorFilled) return "PenColor";
            else if (i == Filling.WhiteFilled) return "White";
            else if (i == Filling.BlackFilled) return "Black";
            else return "????";
        }

        public string FloatingWindowPosString()
        {
            return FormTop.ToString() + "," + FormLeft.ToString() + "," + FormWidth.ToString() + "," + FormOpacity.ToString()
                   + "," + (FormLocked ? "1" : "0") + "," + (FormSnapToEdges ? "1" : "0");
        }

        /// <summary>
        /// Rewrites a single "Key = value" line of an ini file (appending it if missing), leaving every other
        /// line untouched. Used to persist the floating button immediately without saving other pending changes.
        /// </summary>
        public void SaveSingleOption(string file, string key, string value)
        {
            try
            {
                if (!File.Exists(file))
                    file = Program.RunningFolder + file;
                if (!File.Exists(file))
                    return;
                List<string> lines = new List<string>(File.ReadAllLines(file));
                bool found = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    string l = lines[i];
                    int eq = l.IndexOf('=');
                    if (eq <= 0 || l.TrimStart().StartsWith("#"))
                        continue;
                    if (string.Equals(l.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = l.Substring(0, eq).TrimEnd() + " = " + value;
                        found = true;
                    }
                }
                if (!found)
                    lines.Add(key + " = " + value);
                File.WriteAllLines(file, lines);
            }
            catch (Exception e)
            {
                Program.WriteErrorLog("SaveSingleOption " + key + ": " + e.Message);
            }
        }

        public void SaveFloatingWindow()
        {
            SaveSingleOption("config.ini", "Window_POS", FloatingWindowPosString());
        }

        public String CompleteConfig(string NewConfig, string OldConfig)
        {
            string appending = "";
            foreach(String st in NewConfig.Split('\n')) {
                String st1=st.TrimStart(' ', '\r', '\t');
                if (st1 == "" || st1.StartsWith("#") || st1.StartsWith("-") || st1.StartsWith("["))
                    continue;
                string key = st.Split('=')[0].Trim(' ', '\r', '\t');
                if (!Regex.Match(OldConfig,@"\n\s*"+key+@"\s*=").Success)
                {
                    appending += st.Trim(' ', '\r', '\t') + "\n";
                }
            }
            return appending;
        }

        

		internal void OnAbout(object sender, EventArgs e)
		{
			FormAbout FormAbout = new FormAbout();
			FormAbout.Show();
		}
		/*
		private void OnPenSetting(object sender, EventArgs e)
		{
			System.Diagnostics.Process.Start("notepad.exe", "pens.ini");
		}
		*/
		internal void OnOptions(object sender, EventArgs e)
		{
            //ReadOptions("pens.ini");
            //ReadOptions("config.ini");
            //ReadOptions("hotkeys.ini");
            if (FormOptions == null)
                FormOptions = new FormOptions(this);
            //if (FormDisplay != null || FormCollection != null)
            if (FormDisplay.Visible|| FormCollection.Visible)
                return;
			FormOptions.Show();
		}

        public void SetHotkey()
		{
			int modifier = 0;
			if (Hotkeys[HotkeyId.Global].Control) modifier |= 0x2;
			if (Hotkeys[HotkeyId.Global].Alt) modifier |= 0x1;
			if (Hotkeys[HotkeyId.Global].Shift) modifier |= 0x4;
			if (Hotkeys[HotkeyId.Global].Win) modifier |= 0x8;
			//if (modifier != 0)
				RegisterHotKey(IntPtr.Zero, 0, modifier, Hotkeys[HotkeyId.Global].Key);
            modifier = 0;
            if(IsVideoRecordingSelected() && CreateM3U)
            {
                if (Hotkeys[HotkeyId.CreateIndex].Control) modifier |= 0x2;
                if (Hotkeys[HotkeyId.CreateIndex].Alt) modifier |= 0x1;
                if (Hotkeys[HotkeyId.CreateIndex].Shift) modifier |= 0x4;
                if (Hotkeys[HotkeyId.CreateIndex].Win) modifier |= 0x8;
                //if (modifier != 0)
                    RegisterHotKey(IntPtr.Zero, 1, modifier, Hotkeys[HotkeyId.CreateIndex].Key);
            }
        }

        public void UnsetHotkey()
		{
            try {  UnregisterHotKey(IntPtr.Zero, 0); } catch { }
            try { UnregisterHotKey(IntPtr.Zero, 1); } catch { }
        }

        public void ChangeLanguage(string filename)
		{
			Local.LoadLocalFile(filename);

			trayMenu.MenuItems.Clear();
			trayMenu.MenuItems.Add(Local.MenuEntryAbout + "...", OnAbout);
			trayMenu.MenuItems.Add(Local.MenuEntryOptions + "...", OnOptions);
			trayMenu.MenuItems.Add("-");
			trayMenu.MenuItems.Add(Local.MenuEntryExit, OnExit);
		}

		internal void OnExit(object sender, EventArgs e)
		{
			UnsetHotkey();

			trayIcon.Dispose();
			Application.Exit();
		}

        public int HiMetricToPixel(double hi)
        {
            try
            {
                return Convert.ToInt32(hi * 0.037795280352161);
            }
            catch
            {
                return hi< 0 ? int.MinValue : int.MaxValue;
            }
}

public int PixelToHiMetric(double pi)
        {
            try
            {
                return Convert.ToInt32(pi / 0.037795280352161);
            }
            catch
            {
                return pi < 0 ? int.MinValue : int.MaxValue;
            }
        }

        public static String MakeRelativePath(String fromPath, String toPath)
        {
            if (String.IsNullOrEmpty(fromPath)) throw new ArgumentNullException("fromPath");
            if (String.IsNullOrEmpty(toPath)) throw new ArgumentNullException("toPath");

            Uri fromUri = new Uri(fromPath);
            Uri toUri = new Uri(toPath);

            if (fromUri.Scheme != toUri.Scheme) { return toPath; } // path can't be made relative.

            Uri relativeUri = fromUri.MakeRelativeUri(toUri);
            String relativePath = Uri.UnescapeDataString(relativeUri.ToString());

            if (toUri.Scheme.Equals("file", StringComparison.InvariantCultureIgnoreCase))
            {
                relativePath = relativePath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
            }

            return relativePath;
        }

        // Should be considered as Obsolete as transfered in FormCollection;
        public double ConvertMeasureLength(double hl)
        {
            return hl * 0.037795280352161 * Measure2Scale;
        }

        public string LineStyleToString(ExtendedProperties props)
        {
            if (!props.Contains(DASHED_LINE_GUID))
                return "Stroke";
            else
                switch ((DashStyle)(props[DASHED_LINE_GUID].Data))
                {
                    case DashStyle.Solid:
                        return "Solid";
                    case DashStyle.Dash:
                        return "Dash";
                    case DashStyle.Dot:
                        return "Dot";
                    case DashStyle.DashDot:
                        return "DashDot";
                    case DashStyle.DashDotDot:
                        return "DashDotDot";
                }
            return "Stroke"; //by default
        }

        public DashStyle LineStyleFromString(string s)
        {
            switch (s.ToUpper())
            {
                case "STROKE":
                    return DashStyle.Custom;
                case "SOLID":
                    return DashStyle.Solid;
                case "DASH":
                    return DashStyle.Dash;
                case "DOT":
                    return DashStyle.Dot;
                case "DASHDOT":
                    return DashStyle.DashDot;
                case "DASHDOTDOT":
                    return DashStyle.DashDotDot;
            }
            throw (new Exception("Unknown LineStyle String :" + s));
        }

        public string NextLineStyleString(string s,bool CustomList=false)
        {
            UInt32 u = CustomList ? LineStyleRotateEnabled : 0xFF;
            if (u == 0)
                u = 0xFF;
            String st;

            switch (s.ToUpper())
            {
                case "STROKE":
                    st = "Solid";
                    return ((u & 0x2) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
                case "SOLID":
                    st = "Dash";
                    return ((u & 0x4) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
                case "DASH":
                    st = "Dot";
                    return ((u & 0x8) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
                case "DOT":
                    st = "DashDot";
                    return ((u & 0x10) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
                case "DASHDOT":
                    st = "DashDotDot";
                    return ((u & 0x20) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
                case "DASHDOTDOT":
                    st = "Stroke";
                    return ((u & 0x1) != 0) ? st : NextLineStyleString(st, CustomList);
                    //break;
            }
            return "Stroke"; //default : original stroke
        }


        public void AppGetFocus()
        {
            SetForegroundWindow(Process.GetCurrentProcess().MainWindowHandle);
        }

        public bool ContainsInsensitive(StringCollection Arr, string key)
        {
            foreach (string s in Arr)
                if (s.Equals(key, StringComparison.InvariantCultureIgnoreCase))
                    return true;
            return false;
        }

        public String InputBox(string prompt="", string title="ggInk", string deflt="")
        {
            Size size = new System.Drawing.Size(300, 100);
            Form inputBox = new Form();      
            inputBox.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            inputBox.Text = title;
            inputBox.ClientSize = size;
            inputBox.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            inputBox.TopMost = true;

            Label promptText = new Label();
            promptText.Size = new System.Drawing.Size(size.Width - 10, 45);            
            promptText.Location = new System.Drawing.Point(5, 5);
            promptText.Text = prompt;
            inputBox.Controls.Add(promptText);

            TextBox textBox = new TextBox();
            textBox.Size = new System.Drawing.Size(size.Width - 10, 23);
            textBox.Location = new System.Drawing.Point(5, 45);
            textBox.Text = deflt;
            inputBox.Controls.Add(textBox);

            Button okButton = new Button();
            okButton.DialogResult = System.Windows.Forms.DialogResult.OK;
            okButton.Name = "okButton";
            okButton.Size = new System.Drawing.Size(75, 23);
            okButton.Text = "&OK";
            okButton.Location = new System.Drawing.Point(size.Width - 80 - 80, 70);
            inputBox.Controls.Add(okButton);

            Button cancelButton = new Button();
            cancelButton.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            cancelButton.Name = "cancelButton";
            cancelButton.Size = new System.Drawing.Size(75, 23);
            cancelButton.Text = "&Cancel";
            cancelButton.Location = new System.Drawing.Point(size.Width - 80, 70);
            inputBox.Controls.Add(cancelButton);

            inputBox.AcceptButton = okButton;
            inputBox.CancelButton = cancelButton;

            DialogResult result = inputBox.ShowDialog();
            if (result == DialogResult.OK)
                return textBox.Text;
            else
                return "";
        }

        [DllImport("user32.dll")]
		private static extern int RegisterHotKey(IntPtr hwnd, int id, int fsModifiers, int vk);
		[DllImport("user32.dll")]
		private static extern int UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")]
        internal static extern IntPtr SetForegroundWindow(IntPtr hWnd);
    }
}

