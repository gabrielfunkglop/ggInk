using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Ink;
using System.Net.WebSockets;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;
using System.Drawing.Imaging;
using System.Globalization;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace gInk
{
    using ListPoint = List<Point>;

    public partial class FormCollection : Form
    {
        [Flags, Serializable]
        public enum RegisterTouchFlags
        {
            TWF_NONE = 0x00000000,
            TWF_FINETOUCH = 0x00000001, //Specifies that hWnd prefers noncoalesced touch input.
            TWF_WANTPALM = 0x00000002 //Setting this flag disables palm rejection which reduces delays for getting WM_TOUCH messages.
        }
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterTouchWindow(IntPtr hWnd, RegisterTouchFlags flags);

        // to load correctly customed cursor file
        static class MyNativeMethods
        {
            public static System.Windows.Forms.Cursor LoadCustomCursor(string path)
            {
                IntPtr hCurs = LoadCursorFromFile(path);
                if (hCurs == IntPtr.Zero) throw new Win32Exception();
                var curs = new System.Windows.Forms.Cursor(hCurs);
                // Note: force the cursor to own the handle so it gets released properly
                //var fi = typeof(System.Windows.Forms.Cursor).GetField("ownHandle", BindingFlags.NonPublic | BindingFlags.Instance);
                //fi.SetValue(curs, true);
                return curs;
            }
            [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
            private static extern IntPtr LoadCursorFromFile(string path);
        }

        public Dictionary<int, AnimationStructure> Animations = new Dictionary<int, AnimationStructure>();
        public int AniPoolIdx;

        // Button/Tooblar
        /*const double NormSizePercent = 0.85;
        const double SmallSizePercent = 0.44;
        const double TopPercent = 0.06;
        const double SmallButtonNext = 0.44;
        const double InterButtonGap = NormSizePercent * .05;*/
        const double NormSizePercent = 0.96;
        const double SmallSizePercent = 0.47;
        const double TopPercent = 0.02;
        const double SmallButtonNext = 0.98 - .47;
        const double InterButtonGap = .02;


        // hotkeys
        const int VK_SHIFT = 0x10;
        const int VK_CONTROL = 0x11;
        const int VK_MENU = 0x12;
        const int VK_LCONTROL = 0xA2;
        const int VK_RCONTROL = 0xA3;
        const int VK_LSHIFT = 0xA0;
        const int VK_RSHIFT = 0xA1;
        const int VK_LMENU = 0xA4;
        const int VK_RMENU = 0xA5;
        const int VK_LWIN = 0x5B;
        const int VK_RWIN = 0x5C;
        private PenModifyDlg PenModifyDlg;
        public Root Root;
        public InkOverlay IC;

        public Button[] btPen;
        public Bitmap image_dock, image_dockback;
        public Bitmap image_pointer, image_pointer_act;
        public Bitmap image_eraser_act, image_eraser;
        public Bitmap image_visible_not, image_visible;
        public Bitmap image_lasso_act, image_lasso;
        public System.Windows.Forms.Cursor cursorred, cursortarget, cursorsnap, cursorerase;
        public System.Windows.Forms.Cursor cursortip;
        public System.Windows.Forms.Cursor tempArrowCursor = null;
        public bool Initializing;

        public bool? oldShiftPensExtra = null;
        public int FirstPenDisplayed;

        public DateTime MouseTimeDown;

        /// <summary>
        /// Shared start of every toolbar button click. Returns null when the click must be ignored (it ended a toolbar
        /// drag); otherwise whether it was a long press (held longer than LongClickTime, or a right-click context menu).
        /// Hotkeys and the REST API call the Cmd* methods directly with an explicit longPress instead.
        /// </summary>
        bool? BeginToolbarClick(ref object sender)
        {
            longClickTimer.Stop(); // the mouse-up can arrive after the long-click timer fired
            bool forcedLong = false;
            if (sender is ContextMenu)
            {
                sender = (sender as ContextMenu).SourceControl;
                forcedLong = true;
            }
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return null;
            }
            return forcedLong || (sender != null && (DateTime.Now - MouseTimeDown).TotalSeconds > Root.LongClickTime);
        }

        public object MouseDownButtonObject;
        public int ButtonsEntering = 0;  // -1 = exiting
        public int gpButtonsLeft, gpButtonsTop, gpButtonsWidth, gpButtonsHeight; // the default location, fixed
        public Size VisibleToolbar = new Size();

        public bool gpPenWidth_MouseOn = false;
        public int gpSubTools_MouseOn = 0;

        public int PrimaryLeft, PrimaryTop;

        public int LastPenSelected = 0;
        public int SavedTool { get { return Root.ToolState.SavedTool; } set { Root.ToolState.SavedTool = value; } }
        public int SavedFilled { get { return Root.ToolState.SavedFilling; } set { Root.ToolState.SavedFilling = value; } }
        public int SavedPen { get { return Root.ToolState.SavedPen; } set { Root.ToolState.SavedPen = value; } }
        public readonly PolyLineTool Poly = new PolyLineTool();
        private bool FromHandToLineOnShift = false;

        public bool SnapWithoutClosing = false;

        // we have local variables for font to have an session limited default font characteristics
        public int TextSize = 25;
        public string TextFont = "Arial";
        public bool TextItalic = false;
        public bool TextBold = false;
        public int TagSize = 16;
        public string TagFont = "Arial";
        public bool TagItalic = false;
        public bool TagBold = false;

        private bool SetWindowInputRectFlag = false;

        public ImageLister ClipartsDlg;
        private Object btClipSel;

        internal List<Stroke> FadingList = new List<Stroke>();

        public ZoomForm ZoomForm = new ZoomForm();
        private Bitmap ZoomImage, ZoomImage2;
        int ZoomFormRePosX;
        int ZoomFormRePosY;
        string ZoomSaveStroke;
        public MouseButtons CurrentMouseButton = MouseButtons.None;

        public string SaveStrokeFile;
        public List<string> PointerModeSnaps = new List<string>();

        public Button[] Btn_SubTools;

        public ToolTip MetricToolTip = new ToolTip();

        public Strokes StrokesSelection, InprogressSelection;
        public bool AppendToSelection;

        public readonly PatternLineTool Pattern = new PatternLineTool();
        public List<ListPoint> StoredPatternPoints = new List<ListPoint>();

        public List<Bitmap> StoredArrowImages = new List<Bitmap>();

        InkDocument document;
        /// <summary>The strokes being drawn: undo history per page, pages, autosave.</summary>
        public InkDocument Document
        {
            get
            {
                if (document == null)
                    document = new InkDocument(() => IC?.Ink)
                    {
                        SaveFile = SaveStrokes,
                        LoadFile = LoadStrokes,
                        ClearBoard = () => CmdClear(false),
                        StrokesFolder = () => Root.SaveStrokesPath,
                        SaveFailed = fn => PageFileError(Root.Local.FileCanNotWrite, fn),
                        LoadFailed = fn => PageFileError(Root.Local.FileCanNotRead, fn),
                    };
                return document;
            }
        }
        void PageFileError(string message, string fn)
        {
            bool inking = IC.Enabled;       // false in pointer mode: leave it so
            AllowInteractions(true);        // the overlay takes the clicks while inking: let the message box be reached
            try { MessageBox.Show(this, string.Format(message, fn), Theme.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { if (inking) AllowInteractions(false); }
        }

        public int PageIndex { get { return Document.PageIndex; } }
        public int PageMax { get { return Document.PageCount - 1; } }

        public static double Measure2Scale = Root.Measure2Scale;



        // http://www.csharp411.com/hide-form-from-alttab/
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // turn on WS_EX_TOOLWINDOW style bit
                cp.ExStyle |= 0x80;
                return cp;
            }
        }

        static class NativeMethods
        {
            [DllImport("kernel32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool CloseHandle(IntPtr hObject);

            //[DllImport("kernel32.dll")]
            //public static extern IntPtr OpenThread(ThreadAccess dwDesiredAccess, bool bInheritHandle, uint dwThreadId);

            [DllImport("kernel32.dll")]
            public static extern uint SuspendThread(IntPtr hThread);

            [DllImport("kernel32.dll")]
            public static extern uint ResumeThread(IntPtr hThread);
        }

        public static System.Windows.Forms.Cursor getCursFromDiskOrRes(string name, System.Windows.Forms.Cursor nocurs)
        {
            string filename;
            string[] namesize = name.Split('%');
            float scale = 1.0F;
            System.Windows.Forms.Cursor curs = null;
            Bitmap bmp = null;
            int[] cursorsize = new int[2];
            int[] hotSpot = new int[2];
            if (namesize.Length > 1)
                scale = float.Parse(namesize[1], CultureInfo.InvariantCulture);
            try
            {
                {
                    string[] exts = { ".cur", ".ico" };
                    foreach (string ext in exts)
                    {
                        filename = Program.RunningFolder + namesize[0] + ext;
                        if (File.Exists(filename))
                            try
                            {
                                curs = new System.Windows.Forms.Cursor(filename);
                                hotSpot[0] = curs.HotSpot.X; hotSpot[1] = curs.HotSpot.Y;
                                // required to handle every cursor size such as 128x128
                                bmp = new Bitmap(filename);
                                cursorsize[0] = bmp.Width; cursorsize[1] = bmp.Height;
                                break;
                            }
                            catch (Exception e)
                            {
                                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:\n{1}\n", filename, e));
                            }
                    }
                }
                {
                    string[] exts = { ".ani" };
                    foreach (string ext in exts)
                    {
                        filename = Program.RunningFolder + namesize[0] + ext;
                        if (File.Exists(filename))
                            try
                            {
                                curs = new System.Windows.Forms.Cursor(filename);
                                return curs;
                            }
                            catch (Exception e)
                            {
                                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:\n{1}\n", filename, e));
                            }
                    }
                }
                {
                    string[] exts = { ".bmp", ".png", ".tif", ".jpg", ".jpeg" };
                    foreach (string ext in exts)
                    {
                        filename = Program.RunningFolder + namesize[0] + ext;
                        if (File.Exists(filename))
                            try
                            {
                                bmp = new Bitmap(filename);
                                cursorsize[0] = bmp.Width; cursorsize[1] = bmp.Height;
                                hotSpot[0] = bmp.Width / 2; hotSpot[1] = bmp.Height / 2;
                                try
                                {
                                    string fn1 = Path.GetFileNameWithoutExtension(namesize[0]);
                                    fn1 = fn1.Split('@')[1];
                                    string[] lst = fn1.Split('.');
                                    int dx = int.Parse(lst[0]);
                                    int dy = int.Parse(lst[1]);
                                    hotSpot[0] = dx;
                                    hotSpot[1] = dy;
                                }
                                catch
                                {
                                    ;
                                }
                            }
                            catch (Exception e)
                            {
                                Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:\n{1}\n", filename, e));
                            }
                    }
                }
            }
            catch
            {
                return nocurs;
            }
            if (bmp == null)
            {
                curs = new System.Windows.Forms.Cursor(((System.Drawing.Icon)Properties.Resources.ResourceManager.GetObject(namesize[0])).Handle);
                cursorsize[0] = 128; cursorsize[1] = 128;
                hotSpot[0] = (int)(cursorsize[0] * (1.0 * curs.HotSpot.X) / curs.Size.Width); hotSpot[1] = (int)(cursorsize[1] * (1.0 * curs.HotSpot.Y) / curs.Size.Height);
                if (hotSpot[0] >= cursorsize[0] || hotSpot[1] >= cursorsize[1])
                {
                    hotSpot[0] = cursorsize[0] / 2;
                    hotSpot[1] = cursorsize[1] / 2;
                }
                bmp = new Bitmap(cursorsize[0], cursorsize[1], PixelFormat.Format32bppArgb);
                Graphics mg = Graphics.FromImage(bmp);
                curs.DrawStretched(mg, new Rectangle(0, 0, bmp.Width, bmp.Height));
                mg.Dispose();
            }
            if (bmp.PixelFormat != PixelFormat.Format32bppArgb)
            {
                bmp.MakeTransparent(bmp.GetPixel(0, 0));
            }
            Bitmap imgout = new Bitmap((int)Math.Round(cursorsize[0] * scale), (int)Math.Round(cursorsize[1] * scale), PixelFormat.Format32bppArgb);
            Graphics myGraphics = Graphics.FromImage(imgout);
            myGraphics.DrawImage(bmp, 0, 0, imgout.Width, imgout.Height);
            myGraphics.Dispose();
            return CreateCursorFromBitmap(imgout, (int)Math.Round(hotSpot[0] * scale), (int)Math.Round(hotSpot[1] * scale));
        }

        string[] ImageExts = { ".png" };

        public static Bitmap getImgFromDiskOrRes(string name, string[] exts = null, bool tileSelected = true)
        {
            Bitmap img = loadImgFromDiskOrRes(name, exts);
            // toolbar icons are refitted to one size, and active ones rebuilt on one tile (see ToolbarIcons)
            if (!Path.HasExtension(name) && !Path.IsPathRooted(name))
                img = ToolbarIcons.Get(name, img, n => ImgExists(n, exts) ? loadImgFromDiskOrRes(n, exts) : null, tileSelected);
            return img;
        }

        private static bool ImgExists(string name, string[] exts)
        {
            foreach (string ext in exts ?? new[] { ".png", ".jpg", ".jpeg" })
                if (File.Exists(Program.RunningFolder + name + ext)) return true;
            return Properties.Resources.ResourceManager.GetObject(name) != null;
        }

        private static Bitmap loadImgFromDiskOrRes(string name, string[] exts)
        {
            string filename;
            if (Path.HasExtension(name))
                exts = new string[] { "" };
            else if (exts == null)
            {
                exts = new string[] { ".png", ".jpg", ".jpeg" };
            }
            foreach (string ext in exts)
            {
                if (Path.IsPathRooted(name))
                    filename = name + ext;
                else
                    filename = Program.RunningFolder + name + ext;
                if (File.Exists(filename))
                    try
                    {
                        return new Bitmap(filename);
                    }
                    catch (Exception e)
                    {
                        Program.WriteErrorLog(string.Format("File {0} found but can not be loaded:{1} \n", filename, e));
                        return getImgFromDiskOrRes("unknown");
                    }
            }
            try
            {
                return new Bitmap((Bitmap)Properties.Resources.ResourceManager.GetObject(name));
            }
            catch
            {
                return getImgFromDiskOrRes("unknown");
            }
        }

        private double WidthForHalfDiag = 18.0 * global::gInk.Properties.Resources._null.Width * Math.Sqrt(2) / 2.0 / 300.0;
        private Bitmap BuildArrowBtn(string head, string tail, Color col)
        {
            Bitmap b = new Bitmap(global::gInk.Properties.Resources._null);
            Graphics g = Graphics.FromImage(b);

            g.CompositingQuality = CompositingQuality.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int i, j;
            Bitmap b1 = PrepareArrowBitmap(head, col, 0, (int)Math.Round(WidthForHalfDiag), (float)(-225.0 * Math.PI / 180.0), out i);

            /*            g.DrawImage(b1, new Rectangle(b.Width / 2, 0, b.Width / 2, b.Height / 2), 0, b1.Height / 2, b1.Width / 2, b1.Height / 2,GraphicsUnit.Pixel);
                        b1.Dispose();
                        b1 = PrepareArrowBitmap(tail, col, 0, (int)Math.Round(WidthForHalfDiag), (float)(-45.0 * Math.PI / 180.0), out j);

                        g.DrawImage(b1, new Rectangle(0, b.Height / 2, b.Width / 2, b.Height / 2), b1.Width / 2, 0, b1.Width / 2, b1.Height / 2, GraphicsUnit.Pixel);
                        Pen p = new Pen(col,2);
                        g.DrawLine(p, (1F - .25F * i / 150.0F) * b.Width, ( .25F * i / 150.0F) * b.Height, (.25F * j / 150.0F) * b.Width, (1F - .25F * j / 150.0F) * b.Height);
            */
            g.DrawImage(b1, new Rectangle((int)(.375 * b.Width), 0, (int)(.75 * b.Width), (int)(.75 * b.Height)), 0, (int)(.375 * b1.Height), (int)(.75 * b1.Width), (int)(.75 * b1.Height), GraphicsUnit.Pixel);
            b1.Dispose();
            b1 = PrepareArrowBitmap(tail, col, 0, (int)Math.Round(WidthForHalfDiag), (float)(-45.0 * Math.PI / 180.0), out j);

            g.DrawImage(b1, new Rectangle(0, (int)(.375 * b.Height), (int)(.75 * b.Width), (int)(.75 * b.Height)), (int)(.375 * b1.Width), 0, (int)(.75 * b1.Width), (int)(.75 * b1.Height), GraphicsUnit.Pixel);
            Pen p = new Pen(col, Math.Max(2f, b.Width / 24f));
            g.DrawLine(p, (1F - .25F * i / 150.0F) * b.Width, (.25F * i / 150.0F) * b.Height, (.25F * j / 150.0F) * b.Width, (1F - .25F * j / 150.0F) * b.Height);
            b1.Dispose();
            g.Dispose();
            return b;
        }

        // ---- toolbar groups -------------------------------------------------------------------------
        // The bar reads as groups (pens | shapes | stamps | selection tools | view | actions) with a thin
        // divider in a wider gap between them. A group start sets newToolbarGroup; the first button then
        // placed with GroupGap gets the wider gap, and the divider's position is kept for painting.
        List<int> toolbarSeparators = new List<int>();   // along the bar's main axis, in gpButtons coordinates
        bool newToolbarGroup;
        int toolbarGap, toolbarGroupGap;

        private int GroupGap(Button previous)
        {
            if (!newToolbarGroup) return toolbarGap;
            newToolbarGroup = false;
            if (previous == btDock) return toolbarGap;   // the first group needs no divider
            int o = Root.ToolbarOrientation, half = toolbarGroupGap / 2;
            if (o == Orientation.toLeft) toolbarSeparators.Add(previous.Right + half);
            else if (o == Orientation.toRight) toolbarSeparators.Add(previous.Left - half);
            else if (o == Orientation.toUp) toolbarSeparators.Add(previous.Bottom + half);
            else toolbarSeparators.Add(previous.Top - half);
            return toolbarGroupGap;
        }

        private void gpButtons_PaintSeparators(object sender, PaintEventArgs e)
        {
            if (toolbarSeparators.Count == 0) return;
            bool horizontal = Root.ToolbarOrientation <= Orientation.Horizontal;
            int cross = horizontal ? gpButtons.Height : gpButtons.Width;
            Color bg = gpButtons.BackColor;
            // a hairline a little lighter than the bar, whatever colour the user gave the bar
            Color line = Color.FromArgb(255, Math.Min(255, bg.R + 48), Math.Min(255, bg.G + 48), Math.Min(255, bg.B + 52));
            using (Pen p = new Pen(line, Math.Max(1f, cross / 80f)))
                foreach (int at in toolbarSeparators)
                {
                    if (horizontal) e.Graphics.DrawLine(p, at, cross * 0.22f, at, cross * 0.78f);
                    else e.Graphics.DrawLine(p, cross * 0.22f, at, cross * 0.78f, at);
                }
        }

        private void SetButtonPosition(Button previous, Button current, int spacing, int Orient = -1)
        {
            if (Orient < Orientation.min)
                Orient = Root.ToolbarOrientation;

            if (Orient == Orientation.toLeft)
            {
                current.Left = previous.Left + previous.Width + spacing;
                current.Top = previous.Top;
            }
            else if (Orient == Orientation.toRight)
            {
                current.Left = previous.Left - spacing - current.Width;
                current.Top = previous.Top;
            }
            else if (Orient == Orientation.toDown)
            {
                current.Left = previous.Left;
                current.Top = previous.Top - spacing - current.Height;
            }
            else if (Orient == Orientation.toUp)
            {
                current.Left = previous.Left;
                current.Top = previous.Top + previous.Height + spacing;
            }
        }

        private void SetSmallButtonNext(Button previous, Button current, int incr, int Orient = -1)
        {
            if (Orient < Orientation.min)
                Orient = Root.ToolbarOrientation;

            if (Orient <= Orientation.Horizontal)
            {
                current.Left = previous.Left;
                current.Top = previous.Top + incr;
            }
            else
            {
                current.Left = previous.Left + incr;
                current.Top = previous.Top;
            }
        }

        public Bitmap buildPenIcon(Color col, int transparency, bool Sel, bool Fading, string LineStyle = "Stroke", float width = 100.0F)
        {
            Bitmap fg, img, Overlay;
            ImageAttributes imageAttributes = new ImageAttributes();
            bool Highlighter = transparency >= 100;
            bool Large = width >= (Root.PenWidthNormal + Root.PenWidthThick) / 2;

            float[][] colorMatrixElements = {
                       new float[] {col.R/255.0f,  0,  0,  0, 0},
                       new float[] {0,  col.G / 255.0f,  0,  0, 0},
                       new float[] {0,  0,  col.B / 255.0f,  0, 0},
                       new float[] {0,  0,  0,  (255-transparency) / 255.0f, 0},
                       new float[] {0,  0,  0,     0,  1}};
            ColorMatrix colorMatrix = new ColorMatrix(colorMatrixElements);
            imageAttributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            img = getImgFromDiskOrRes((Highlighter ? "Lpen" : (Large ? "PRpen" : "pen")) + (Sel ? "S" : "") + "_bg", ImageExts);
            fg = getImgFromDiskOrRes((Highlighter ? "Lpen" : (Large ? "PRpen" : "pen")) + (Sel ? "S" : "") + "_col", ImageExts);

            Graphics g = Graphics.FromImage(img);
            g.DrawImage(fg, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, imageAttributes);

            Overlay = getImgFromDiskOrRes("fadingTag", ImageExts);
            if (Fading)
                g.DrawImage(Overlay, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);

            Overlay.Dispose();
            Overlay = getImgFromDiskOrRes(LineStyle + "LSTag", ImageExts);
            g.DrawImage(Overlay, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
            Overlay.Dispose();
            fg.Dispose();
            return img;
        }

        public struct IconInfo
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetIconInfo(IntPtr hIcon, ref IconInfo pIconInfo);
        [DllImport("user32.dll")]
        public static extern IntPtr CreateIconIndirect(ref IconInfo icon);

        /// Create a cursor from a bitmap, with the hot spot in the middle
        public static System.Windows.Forms.Cursor CreateCursorFromBitmap(Bitmap bmp, int hotX = -1, int hotY = -1)
        {
            IntPtr ptr = (bmp).GetHicon();
            IconInfo tmp = new IconInfo();
            GetIconInfo(ptr, ref tmp);
            tmp.xHotspot = hotX >= 0 ? hotX : (bmp.Width / 2);
            tmp.yHotspot = hotY >= 0 ? hotY : (bmp.Height / 2);
            tmp.fIcon = false;
            ptr = CreateIconIndirect(ref tmp);
            System.Windows.Forms.Cursor cu = new System.Windows.Forms.Cursor(ptr);
            cu.Tag = 2;
            return cu;
        }

        public Bitmap buildColorPicker(Color col, int transparency)
        {
            Bitmap img, dest;
            ImageAttributes imageAttributes = new ImageAttributes();

            float[][] colorMatrixElements = {
                       new float[] {col.R/255.0f,  0,  0,  0, 0},
                       new float[] {0,  col.G / 255.0f,  0,  0, 0},
                       new float[] {0,  0,  col.B / 255.0f,  0, 0},
                       new float[] {0,  0,  0, (255 - transparency) / 255.0f, 0},
                       new float[] {0,  0,  0,     0,  1}};
            ColorMatrix colorMatrix = new ColorMatrix(colorMatrixElements);
            imageAttributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            img = getImgFromDiskOrRes("picker", ImageExts);
            dest = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppPArgb);
            Graphics g = Graphics.FromImage(dest);
            g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, imageAttributes);
            img.Dispose();
            return dest;
        }

        public FormCollection(Root root)
        {
            Root = root;

            /* // Kept for debug if required
            using (StreamWriter sw = File.AppendText("LogKey.txt"))
                sw.WriteLine("Start inking");
            */

            //Console.WriteLine("A=" + (DateTime.Now.Ticks/1e7).ToString());
            InitializeComponent();

            //Console.WriteLine("B=" + (DateTime.Now.Ticks/1e7).ToString());
            ClipartsDlg = new ImageLister(Root);
            Initializing = true;

            int nbPen = 0;
            for (int b = 0; b < Root.MaxDisplayedPens; b++)
                if (Root.PenEnabled[b])
                    nbPen++;
            btPen = new Button[Root.MaxPenCount];
            gpButtons.Paint += gpButtons_PaintSeparators;
            // a toolbar button's hover / press look changed: capture the toolbar picture again
            ToolbarButton.HotChanged += b => { if (b.Parent == gpButtons) Root.UponButtonsUpdate |= 0x2; };

            for (int b = 0; b < Root.MaxDisplayedPens; b++)
            {
                btPen[b] = new ToolbarButton();
                btPen[b].Name = string.Format("pen{0}", b);
                btPen[b].FlatAppearance.BorderSize = 0;
                btPen[b].FlatAppearance.MouseOverBackColor = System.Drawing.Color.Transparent;
                btPen[b].FlatStyle = System.Windows.Forms.FlatStyle.Flat;

                btPen[b].ContextMenu = new ContextMenu();
                btPen[b].ContextMenu.Popup += new System.EventHandler(btColor_Click);
                btPen[b].Click += new System.EventHandler(btColor_Click);

                btPen[b].BackColor = System.Drawing.Color.Transparent;
                btPen[b].BackgroundImageLayout = ImageLayout.Stretch;
                this.toolTip.SetToolTip(this.btPen[b], Root.Local.ButtonNamePen[b] + " (" + Root.Hotkey_Pens[b].ToString() + ")");

                btPen[b].MouseDown += gpButtons_MouseDown;
                btPen[b].MouseMove += gpButtons_MouseMove;
                btPen[b].MouseUp += gpButtons_MouseUp;

                gpButtons.Controls.Add(btPen[b]);
            }

            IC = new InkOverlay(this.Handle);
            Console.WriteLine("Module of IC " + IC.GetType().Module.FullyQualifiedName);
            IC.CollectionMode = CollectionMode.InkOnly;
            IC.AutoRedraw = false;
            IC.DynamicRendering = false;
            IC.EraserMode = InkOverlayEraserMode.StrokeErase;
            IC.CursorInRange += IC_CursorInRange;
            IC.MouseDown += IC_MouseDown;
            IC.MouseMove += IC_MouseMove;
            IC.MouseUp += IC_MouseUp;
            IC.CursorDown += IC_CursorDown;
            IC.MouseWheel += IC_MouseWheel;
            IC.Stroke += IC_Stroke;

            StrokesSelection = IC.Ink.CreateStrokes();

            foreach (Control ct in gpButtons.Controls)
            {
                if (ct.GetType() == typeof(Button))
                {
                    ct.MouseDown += new MouseEventHandler(this.btAllButtons_MouseDown);
                    ct.MouseUp += new MouseEventHandler(this.btAllButtons_MouseUp);
                    ct.ContextMenu = new ContextMenu();
                    ct.ContextMenu.Popup += new EventHandler(this.btAllButtons_RightClick);
                }
            }
            CreateMoreButton();
            Theme.Style(toolTip);

            PenModifyDlg = new PenModifyDlg(Root); // It seems to be a little long to build so we prepare it.

            Btn_SubTools = new Button[] { Btn_SubTool0, Btn_SubTool1, Btn_SubTool2, Btn_SubTool3, Btn_SubTool4, Btn_SubTool5, Btn_SubTool6, Btn_SubTool7 };

            ClipartsDlg.Initialize();
            Initialize();
        }

        public double ConvertMeasureLength(double hl)
        {
            return hl * 0.037795280352161 * Measure2Scale;
        }


        // ---------------------------------------------------------------- "More" menu (Save / Load / Pages)
        public ToolbarButton btMore;
        private ContextMenuStrip MoreMenu;

        private bool UseMoreMenu
        {
            get { return Root.ToolbarMoreMenu && (Root.PagesEnabled || Root.LoadSaveEnabled); }
        }

        private void CreateMoreButton()
        {
            btMore = new ToolbarButton();
            btMore.Name = "btMore";
            btMore.FlatStyle = FlatStyle.Flat;
            btMore.FlatAppearance.BorderSize = 0;
            btMore.FlatAppearance.MouseOverBackColor = Color.Transparent;
            btMore.FlatAppearance.MouseDownBackColor = Color.Transparent;
            btMore.BackColor = Color.Transparent;
            btMore.BackgroundImageLayout = ImageLayout.Stretch;
            btMore.BackgroundImage = ToolbarIcons.Even(MoreButtonImage());
            btMore.TabStop = false;
            btMore.Visible = false;
            btMore.Click += (s, e) => ShowMoreMenu();
            toolTip.SetToolTip(btMore, Root.Local.UiMoreHint);
            gpButtons.Controls.Add(btMore);

            MoreMenu = new ContextMenuStrip();
            Theme.Style(MoreMenu);
        }

        private static Bitmap MoreButtonImage()
        {
            Bitmap bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            using (SolidBrush b = new SolidBrush(Theme.Text))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                for (int i = -1; i <= 1; i++)
                    g.FillEllipse(b, 32 + i * 13 - 3.6f, 32 - 3.6f, 7.2f, 7.2f);
            }
            return bmp;
        }

        private void ShowMoreMenu()
        {
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }
            toolTip.SetToolTip(btMore, Root.Local.UiMoreHint);  // the language may have changed since
            MoreMenu.Items.Clear();
            if (Root.LoadSaveEnabled)
            {
                AddMoreItem(Root.Local.UiMoreSave, () => CmdSaveStrokes(false));
                AddMoreItem(Root.Local.UiMoreSaveAs, () => CmdSaveStrokes(true));
                AddMoreItem(Root.Local.UiMoreOpenLast, () => CmdLoadStrokes(false));
                AddMoreItem(Root.Local.UiMoreOpenFile, () => CmdLoadStrokes(true));
            }
            if (Root.PagesEnabled)
            {
                if (MoreMenu.Items.Count > 0) MoreMenu.Items.Add(new ToolStripSeparator());
                AddMoreItem(Root.Local.PagePrevHK, () => CmdPagePrev());
                AddMoreItem(Root.Local.PageNextHK, () => CmdPageNext());
            }
            Point p = gpButtons.PointToScreen(new Point(btMore.Left, btMore.Top));
            Size ms = MoreMenu.GetPreferredSize(Size.Empty);
            Rectangle wa = Screen.FromPoint(p).WorkingArea;
            // open towards the free side of the screen
            int y = (p.Y - ms.Height - 6 >= wa.Top) ? p.Y - ms.Height - 6 : p.Y + btMore.Height + 6;
            int x = Math.Min(p.X, wa.Right - ms.Width);
            MoreMenu.Show(new Point(x, y));
        }

        private void AddMoreItem(string text, Action act)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            it.Click += (s, e) => { act(); Root.UponButtonsUpdate |= 0x2; };
            MoreMenu.Items.Add(it);
        }

        private string MemoHintClose;
        private string MemoHintDock;

        public void Initialize()
        {

            if (Root.FormOptions?.Visible ?? false)
            {
                // this is to validate the active field if the options are open. Not the best solution but nothing else found 
                Root.FormOptions.Close();
                Root.FormOptions.Show();
            }

            Console.WriteLine("A=" + (DateTime.Now.Ticks / 1e7).ToString());

            MeasureNumberFormat = (NumberFormatInfo)NumberFormatInfo.CurrentInfo.Clone();
            MeasureNumberFormat.NumberDecimalDigits = Root.Measure2Digits;
            Measure2Scale = Root.Measure2Scale;

            for (int i = 0; i < StoredArrowImages.Count; i++)
                try { StoredArrowImages[i].Dispose(); } catch { }
            StoredArrowImages.Clear();

            Root.Snapping = 0;
            Root.ColorPickerMode = false;
            Root.PenAttr[Root.SavedPenDA] = null;
            StrokesSelection.Clear();
            FadingList.Clear();

            Animations.Clear();
            AniPoolIdx = 0;

            if (Root.WindowRect.Width <= 0 || Root.WindowRect.Height <= 0)
            {
                this.Left = SystemInformation.VirtualScreen.Left;
                this.Top = SystemInformation.VirtualScreen.Top;
                this.Width = SystemInformation.VirtualScreen.Width;
                this.Height = SystemInformation.VirtualScreen.Height - 2;
                PrimaryLeft = Screen.PrimaryScreen.Bounds.Left - SystemInformation.VirtualScreen.Left;
                PrimaryTop = Screen.PrimaryScreen.Bounds.Top - SystemInformation.VirtualScreen.Top;
            }
            else // window mode
            {
                this.Left = Math.Min(Math.Max(SystemInformation.VirtualScreen.Left, Root.WindowRect.Left), SystemInformation.VirtualScreen.Right - Root.WindowRect.Width);
                this.Top = Math.Min(Math.Max(SystemInformation.VirtualScreen.Top, Root.WindowRect.Top), SystemInformation.VirtualScreen.Bottom - Root.WindowRect.Height);
                this.Width = Root.WindowRect.Width;
                this.Height = Root.WindowRect.Height;
                PrimaryLeft = 0; // top corner: Screen.PrimaryScreen.Bounds.Left - SystemInformation.VirtualScreen.Left;
                PrimaryTop = 0;  //             Screen.PrimaryScreen.Bounds.Top - SystemInformation.VirtualScreen.Top;
            }

            try
            {
                ZoomImage?.Dispose();
            }
            catch { }
            finally
            {
                ZoomImage = new Bitmap(Root.ZoomWidth, Root.ZoomHeight);
            }
            try
            {
                ZoomImage2?.Dispose();
            }
            catch { }
            finally
            {
                ZoomImage2 = new Bitmap(Root.ZoomWidth, Root.ZoomHeight);
            }
            ZoomForm.pictureBox1.BackgroundImage = ZoomImage;
            ZoomForm.pictureBox2.BackgroundImage = ZoomImage2;
            ZoomFormRePosX = ZoomImage.Width / 2;
            ZoomFormRePosY = ZoomImage.Height / 2;
            ZoomForm.Width = (int)(Root.ZoomWidth * Root.ZoomScale);
            ZoomForm.Height = (int)(Root.ZoomHeight * Root.ZoomScale);
            ZoomSaveStroke = Path.GetFullPath(Environment.ExpandEnvironmentVariables("%temp%/ZoomSave.strokes.txt")).Replace('\\', '/');

            //ClipartsDlg.Initialize();

            //loading default params
            TextFont = Root.TextFont;
            TextBold = Root.TextBold;
            TextItalic = Root.TextItalic;
            TextSize = Root.TextSize;
            TagFont = Root.TagFont;
            TagBold = Root.TagBold;
            TagItalic = Root.TagItalic;
            TagSize = Root.TagSize;

            gpButtons.BackColor = Color.FromArgb(Root.ToolbarBGColor[0], Root.ToolbarBGColor[1], Root.ToolbarBGColor[2], Root.ToolbarBGColor[3]);
            gpPenWidth.BackColor = Color.FromArgb(Root.ToolbarBGColor[0], Root.ToolbarBGColor[1], Root.ToolbarBGColor[2], Root.ToolbarBGColor[3]);
            gpSubTools.BackColor = Color.FromArgb(Root.ToolbarBGColor[0], Root.ToolbarBGColor[1], Root.ToolbarBGColor[2], Root.ToolbarBGColor[3]);

            longClickTimer.Interval = (int)(Root.LongClickTime * 1000 + 100);

            //usefull? this.DoubleBuffered = true;

            int nbPen = 0;
            for (int b = 0; b < Root.MaxDisplayedPens; b++)
                if (Root.PenEnabled[b])
                    nbPen++;

            FirstPenDisplayed = 0;
            while (!Root.PenEnabled[FirstPenDisplayed])
                FirstPenDisplayed++;
            oldShiftPensExtra = null;

            // set dimensions and positions 
            int dim = (int)Math.Round(Screen.PrimaryScreen.Bounds.Height * Root.ToolbarHeight);
            int dim1 = (int)(dim * NormSizePercent);
            int dim1s = (int)(dim * SmallSizePercent);
            int dim2 = (int)(dim * TopPercent);
            int dim2s = (int)(dim * SmallButtonNext);
            int dim3 = (int)(dim * InterButtonGap);
            int dim4 = dim1 + dim3;
            int dim4s = dim1s + dim3;
            // the full-height buttons (eraser, pointer, undo, ...) take one small column along the bar and the
            // full height across it, so the bar keeps one rhythm; on a vertical bar the two swap
            bool verticalBar = Root.ToolbarOrientation > Orientation.Horizontal;
            int bigW = verticalBar ? dim1 : dim1s, bigH = verticalBar ? dim1s : dim1;

            int penSec = Root.PensOnTwoLines ? ((int)Math.Ceiling(nbPen / 2.0) * dim4s) : (nbPen * dim4);

            // groups shown, for the dividers between them (same order and tests as the placement below)
            toolbarGap = dim3;
            toolbarGroupGap = Math.Max(dim3 * 2, (int)(dim * 0.16));
            toolbarSeparators.Clear();
            newToolbarGroup = false;
            int nbGroups = (nbPen > 0 || Root.PensExtraSet ? 1 : 0)
                         + (Root.ToolsEnabled ? 2 : 0)
                         + (Root.EraserEnabled || Root.PanEnabled || Root.PointerEnabled ? 1 : 0)
                         + (Root.ZoomEnabled > 0 || Root.PenWidthEnabled || Root.InkVisibleEnabled ? 1 : 0)
                         + 1;   // actions: always at least the close button
            int groupGaps = Math.Max(0, nbGroups - 1) * (toolbarGroupGap - dim3);

            if (Root.ToolbarOrientation <= Orientation.Horizontal)
            {
                gpButtons.Height = dim;
                gpButtons.Width = groupGaps + (int)((dim1 * .5 + dim3) + (penSec + (Root.PensExtraSet ? (dim4 / 6) : 0) + (Root.ToolsEnabled ? (6 * dim4s) : 0) + (Root.EraserEnabled ? dim4s : 0) + (Root.PanEnabled ? 2 * dim4s : 0)
                                                                     + (Root.PointerEnabled ? dim4s : 0) + (Root.PenWidthEnabled ? dim4s : 0) + (Root.InkVisibleEnabled ? dim4s : 0) + (Root.ZoomEnabled > 0 ? dim4s : 0)
                                                                     + (Root.SnapEnabled ? dim4s : 0) + (Root.UndoEnabled ? dim4s : 0) + (Root.ClearEnabled ? dim4s : 0)
                                                                     + (UseMoreMenu ? dim4s : ((Root.PagesEnabled ? dim4s : 0) + (Root.LoadSaveEnabled ? dim4s : 0)))
                                                                     + ((Root.VideoRecordMode != VideoRecordMode.NoVideo) ? dim4s : 0)
                                                                     + dim1s));
            }
            else //Vertical
            {
                gpButtons.Width = dim;
                gpButtons.Height = groupGaps + (int)((dim1 * .5 + dim3) + (penSec + (Root.PensExtraSet ? (dim4 / 6) : 0) + (Root.ToolsEnabled ? (6 * dim4s) : 0) + (Root.EraserEnabled ? dim4s : 0) + (Root.PanEnabled ? 2 * dim4s : 0)
                                                                      + (Root.PointerEnabled ? dim4s : 0) + (Root.PenWidthEnabled ? dim4s : 0) + (Root.InkVisibleEnabled ? dim4s : 0) + (Root.ZoomEnabled > 0 ? dim4s : 0)
                                                                      + (Root.SnapEnabled ? dim4s : 0) + (Root.UndoEnabled ? dim4s : 0) + (Root.ClearEnabled ? dim4s : 0)
                                                                      + (UseMoreMenu ? dim4s : ((Root.PagesEnabled ? dim4s : 0) + (Root.LoadSaveEnabled ? dim4s : 0)))
                                                                      + ((Root.VideoRecordMode != VideoRecordMode.NoVideo) ? dim4s : 0)
                                                                      + dim1s));
            }

            //

            if (Root.ToolbarOrientation == Orientation.toLeft)
            {
                btDock.Height = dim1;
                btDock.Width = dim1 / 2;
                btDock.BackgroundImage = getImgFromDiskOrRes(Root.Docked ? "dockback" : "dock");
                btDock.Top = dim2;
                btDock.Left = 0;
            }
            else if (Root.ToolbarOrientation == Orientation.toRight)
            {
                btDock.Height = dim1;
                btDock.Width = dim1 / 2;
                btDock.BackgroundImage = getImgFromDiskOrRes(!Root.Docked ? "dockback" : "dock");
                btDock.Top = dim2;
                btDock.Left = gpButtons.Width - btDock.Width;
            }
            else if (Root.ToolbarOrientation == Orientation.toDown)
            {
                btDock.Width = dim1;
                btDock.Height = dim1 / 2;
                btDock.BackgroundImage = getImgFromDiskOrRes(!Root.Docked ? "dockbackV" : "dockV");
                btDock.Top = gpButtons.Height - btDock.Height;
                btDock.Left = dim2;
            }
            else if (Root.ToolbarOrientation == Orientation.toUp)
            {
                btDock.Width = dim1;
                btDock.Height = dim1 / 2;
                btDock.BackgroundImage = getImgFromDiskOrRes(Root.Docked ? "dockbackV" : "dockV");
                btDock.Top = 0;
                btDock.Left = dim2;
            }

            Button prev = btDock;

            bool NextBelow = false;
            for (int b = 0; b < Root.MaxDisplayedPens; b++)
            {

                if (Root.PenEnabled[b])
                {
                    if (Root.PensOnTwoLines)
                    {
                        btPen[b].Width = dim1s;
                        btPen[b].Height = dim1s;

                        if (NextBelow)
                        {
                            SetSmallButtonNext(prev, btPen[b], dim2s);
                            NextBelow = false;
                        }
                        else
                        {
                            SetButtonPosition(prev, btPen[b], GroupGap(prev));
                            prev = btPen[b];
                            NextBelow = true;
                        }
                    }
                    else
                    {
                        btPen[b].Width = dim1;
                        btPen[b].Height = dim1;

                        SetButtonPosition(prev, btPen[b], GroupGap(prev));
                        prev = btPen[b];
                    }

                    toolTip.SetToolTip(btPen[b], Root.Local.ButtonNamePen[b] + " (" + Root.Hotkey_Pens[b].ToString() + ")");
                    btPen[b].Visible = true;
                }
                else
                    btPen[b].Visible = false;
            }

            if (Root.PensExtraSet)
            {
                btExtraPens.Visible = true;
                if(Root.ToolbarOrientation == Orientation.toUp || Root.ToolbarOrientation == Orientation.toDown)
                {
                    btExtraPens.Height = dim1/6;
                    btExtraPens.Width = dim1;
                    btExtraPens.BackgroundImage = getImgFromDiskOrRes("ExtraPensV");
                }
                else
                {
                    btExtraPens.Height = dim1;
                    btExtraPens.Width = dim1 / 6;
                    btExtraPens.BackgroundImage = getImgFromDiskOrRes("ExtraPens");
                }
                SetButtonPosition(prev, btExtraPens, GroupGap(prev));
                prev = btExtraPens;
            }
            else
                btExtraPens.Visible = false;

            newToolbarGroup = true;
            if (Root.ToolsEnabled)
            {
                // background images loaded/applied in SelectTool
                btHand.Height = dim1s;
                btHand.Width = dim1s;
                btHand.Visible = true;
                SetButtonPosition(prev, btHand, GroupGap(prev));
                btLine.Height = dim1s;
                btLine.Width = dim1s;
                btLine.Visible = true;
                SetSmallButtonNext(btHand, btLine, dim2s);

                btRect.Height = dim1s;
                btRect.Width = dim1s;
                btRect.Visible = true;
                SetButtonPosition(btHand, btRect, GroupGap(btHand));
                btOval.Height = dim1s;
                btOval.Width = dim1s;
                btOval.Visible = true;
                SetSmallButtonNext(btRect, btOval, dim2s);

                btArrow.Height = dim1s;
                btArrow.Width = dim1s;
                btArrow.Visible = true;
                SetButtonPosition(btRect, btArrow, GroupGap(btRect));
                btNumb.Height = dim1s;
                btNumb.Width = dim1s;
                btNumb.Visible = true;
                SetSmallButtonNext(btArrow, btNumb, dim2s);

                btText.Height = dim1s;
                btText.Width = dim1s;
                btText.Visible = true;
                SetButtonPosition(btArrow, btText, GroupGap(btArrow));

                newToolbarGroup = true;   // stamps
                btClipArt.Height = dim1s;
                btClipArt.Width = dim1s;
                btClipArt.Visible = true;
                btClipArt.Text = "";
                btClipArt.Font = new Font(btClipArt.Font.Name, dim1s * .5F, btClipArt.Font.Style);
                SetButtonPosition(btText, btClipArt, GroupGap(btText));
                // seven shape tools leave the text tool alone in its column: centre it there instead of
                // leaving an empty slot under it (only now, as the stamps line up on the text button)
                SetSmallButtonNext(btText, btText, dim2s / 2);
                btClip1.Height = dim1s;
                btClip1.Width = dim1s;
                btClip1.Visible = true;
                btClip1.Text = "";
                btClip1.Font = btClipArt.Font;
                SetSmallButtonNext(btClipArt, btClip1, dim2s);
                try
                {
                    if ((btClip1.Tag as ClipArtData)?.ImageStamp != Root.ImageStamp1.ImageStamp)
                    {
                        btClip1.BackgroundImage.Dispose();
                        throw (new Exception("Renew button"));
                    }
                }
                catch
                {
                    btClip1.BackgroundImage = getImgFromDiskOrRes(Root.ImageStamp1.ImageStamp, ImageExts);
                    //btClip1.Tag = new ClipArtData { ImageStamp = Root.ImageStamp1.ImageStamp, X=Root.ImageStamp1.Wstored, Y = Root.ImageStamp1.Hstored, Filling = Root.ImageStamp1.Filling };
                    btClip1.Tag = Root.ImageStamp1.Clone();
                }
                btClip2.Height = dim1s;
                btClip2.Width = dim1s;
                btClip2.Visible = true;
                btClip2.Text = "";
                btClip2.Font = btClipArt.Font;
                SetButtonPosition(btClipArt, btClip2, GroupGap(btClipArt));
                try
                {
                    if ((btClip2.Tag as ClipArtData)?.ImageStamp != Root.ImageStamp2.ImageStamp)
                    {
                        btClip2.BackgroundImage.Dispose();
                        throw (new Exception("Renew button"));
                    }
                }
                catch
                {
                    btClip2.BackgroundImage = getImgFromDiskOrRes(Root.ImageStamp2.ImageStamp, ImageExts);
                    //btClip2.Tag = new ClipArtData { ImageStamp = Root.ImageStamp2.ImageStamp, X = Root.ImageStamp2.Wstored, Y = Root.ImageStamp2.Wstored, Filling = Root.ImageStamp2.Filling };
                    btClip2.Tag = Root.ImageStamp2.Clone();
                }
                btClip3.Height = dim1s;
                btClip3.Width = dim1s;
                btClip3.Visible = true;
                btClip3.Text = "";
                btClip3.Font = btClipArt.Font;
                SetSmallButtonNext(btClip2, btClip3, dim2s);
                try
                {
                    if ((btClip3.Tag as ClipArtData)?.ImageStamp != Root.ImageStamp3.ImageStamp)
                    {
                        btClip3.BackgroundImage.Dispose();
                        throw (new Exception("Renew button"));
                    }
                }
                catch
                {
                    btClip3.BackgroundImage = getImgFromDiskOrRes(Root.ImageStamp3.ImageStamp, ImageExts);
                    //btClip3.Tag = new ClipArtData { ImageStamp = Root.ImageStamp3.ImageStamp, X = Root.ImageStamp3.Wstored, Y = Root.ImageStamp3.Wstored, Filling = Root.ImageStamp3.Filling};
                    btClip3.Tag = Root.ImageStamp3.Clone();
                }
                prev = btClip2;
            }
            else
            {
                btHand.Visible = false;
                btLine.Visible = false;
                btRect.Visible = false;
                btOval.Visible = false;
                btArrow.Visible = false;
                btNumb.Visible = false;
                btText.Visible = false;

                btClipArt.Visible = false;
                btClip1.Visible = false;
                btClip2.Visible = false;
                btClip3.Visible = false;
            }

            newToolbarGroup = true;
            if (Root.EraserEnabled)
            {
                btEraser.Height = bigH;
                btEraser.Width = bigW;
                btEraser.Visible = true;
                image_eraser_act = getImgFromDiskOrRes("eraser_act", ImageExts);
                image_eraser = getImgFromDiskOrRes("eraser", ImageExts);
                btEraser.BackgroundImage = image_eraser;
                SetButtonPosition(prev, btEraser, GroupGap(prev));
                prev = btEraser;
            }
            else
                btEraser.Visible = false;

            if (Root.PanEnabled)
            {
                btLasso.Height = dim1s;
                btLasso.Width = dim1s;
                btLasso.Visible = true;
                image_lasso_act = getImgFromDiskOrRes("lasso_act", ImageExts);
                image_lasso = getImgFromDiskOrRes("lasso", ImageExts);
                btLasso.BackgroundImage = image_lasso;
                SetButtonPosition(prev, btLasso, GroupGap(prev));
                prev = btLasso;

                btPan.Height = dim1s;
                btPan.Width = dim1s;
                btPan.Visible = true;
                btPan.BackgroundImage = getImgFromDiskOrRes("pan", ImageExts);
                SetSmallButtonNext(prev, btPan, dim2s);

                btEdit.Height = dim1s;
                btEdit.Width = dim1s;
                btEdit.Visible = true;
                SetButtonPosition(prev, btEdit, GroupGap(prev));
                prev = btEdit;

                btScaleRot.Height = dim1s;
                btScaleRot.Width = dim1s;
                btScaleRot.Visible = true;
                btScaleRot.BackgroundImage = getImgFromDiskOrRes("scale", ImageExts);
                SetSmallButtonNext(prev, btScaleRot, dim2s);
            }
            else
            {
                btLasso.Visible = false;
                btPan.Visible = false;
                btEdit.Visible = false;
                btScaleRot.Visible = false;
            }

            if (Root.PointerEnabled)
            {
                btPointer.Height = bigH;
                btPointer.Width = bigW;
                btPointer.Visible = true;
                image_pointer = getImgFromDiskOrRes("pointer", ImageExts);
                image_pointer_act = getImgFromDiskOrRes("pointer_act", ImageExts);
                SetButtonPosition(prev, btPointer, GroupGap(prev));
                prev = btPointer;
            }
            else
                btPointer.Visible = false;

            newToolbarGroup = true;
            if (Root.ZoomEnabled > 0)
            {
                btMagn.Height = dim1s;
                btMagn.Width = dim1s;
                btMagn.Visible = true;
                this.btMagn.BackgroundImage = getImgFromDiskOrRes((Root.MagneticRadius > 0) ? "Magnetic_act" : "Magnetic", ImageExts);
                SetButtonPosition(prev, btMagn, GroupGap(prev));
                prev = btMagn;

                btZoom.Height = dim1s;
                btZoom.Width = dim1s;
                btZoom.Visible = true;
                btZoom.BackgroundImage = getImgFromDiskOrRes("Zoom", ImageExts);
                SetSmallButtonNext(btMagn, btZoom, dim2s);
                btZoom.Visible = true;
            }
            else
            {
                btMagn.Visible = false;
                btZoom.Visible = false;
            }

            if (Root.PenWidthEnabled)
            {
                btPenWidth.Height = bigH;
                btPenWidth.Width = bigW;
                btPenWidth.Visible = true;
                btPenWidth.BackgroundImage = getImgFromDiskOrRes("penwidth", ImageExts);
                SetButtonPosition(prev, btPenWidth, GroupGap(prev));
                prev = btPenWidth;
            }
            else
                btPenWidth.Visible = false;

            if (Root.InkVisibleEnabled)
            {
                btInkVisible.Visible = true;
                btInkVisible.Height = bigH;
                btInkVisible.Width = bigW;
                image_visible_not = getImgFromDiskOrRes("visible_not", ImageExts);
                image_visible = getImgFromDiskOrRes("visible", ImageExts);
                btInkVisible.BackgroundImage = image_visible;
                SetButtonPosition(prev, btInkVisible, GroupGap(prev));
                prev = btInkVisible;
            }
            else
                btInkVisible.Visible = false;

            newToolbarGroup = true;
            if (Root.SnapEnabled)
            {
                btSnap.Visible = true;
                btSnap.Height = bigH;
                btSnap.Width = bigW;
                btSnap.BackgroundImage = getImgFromDiskOrRes("snap", ImageExts); ;
                SetButtonPosition(prev, btSnap, GroupGap(prev));
                prev = btSnap;
            }
            else
                btSnap.Visible = false;

            if (Root.UndoEnabled)
            {
                btUndo.Visible = true;
                btUndo.Height = bigH;
                btUndo.Width = bigW;
                btUndo.BackgroundImage = getImgFromDiskOrRes("undo", ImageExts);
                SetButtonPosition(prev, btUndo, GroupGap(prev));
                prev = btUndo;
            }
            else
                btUndo.Visible = false;

            if (Root.ClearEnabled)
            {
                btClear.Visible = true;
                btClear.Height = bigH;
                btClear.Width = bigW;
                btClear.BackgroundImage = getImgFromDiskOrRes("garbage", ImageExts);
                SetButtonPosition(prev, btClear, GroupGap(prev));
                prev = btClear;
            }
            else
                btClear.Visible = false;

            btMore.Visible = UseMoreMenu;
            if (UseMoreMenu)
            {
                btPagePrev.Visible = false;
                btPageNext.Visible = false;
                btSave.Visible = false;
                btLoad.Visible = false;
                btMore.Height = bigH;
                btMore.Width = bigW;
                SetButtonPosition(prev, btMore, GroupGap(prev));
                prev = btMore;
            }
            else if (Root.PagesEnabled)
            {
                btPagePrev.Height = dim1s;
                btPagePrev.Width = dim1s;
                btPagePrev.Visible = true;
                btPagePrev.BackgroundImage = getImgFromDiskOrRes("PagePrev", ImageExts);
                SetButtonPosition(prev, btPagePrev, GroupGap(prev));
                btPageNext.Height = dim1s;
                btPageNext.Width = dim1s;
                btPageNext.Visible = true;
                btPageNext.BackgroundImage = getImgFromDiskOrRes("PageNext", ImageExts);
                SetSmallButtonNext(btPagePrev, btPageNext, dim2s);
                prev = btPagePrev;
            }
            else
            {
                btPagePrev.Visible = false;
                btPageNext.Visible = false;
            }

            if (Root.LoadSaveEnabled && !UseMoreMenu)
            {
                btSave.Height = dim1s;
                btSave.Width = dim1s;
                btSave.Visible = true;
                btSave.BackgroundImage = getImgFromDiskOrRes("save", ImageExts);
                SetButtonPosition(prev, btSave, GroupGap(prev));
                btLoad.Height = dim1s;
                btLoad.Width = dim1s;
                btLoad.Visible = true;
                btLoad.BackgroundImage = getImgFromDiskOrRes("open", ImageExts);
                SetSmallButtonNext(btSave, btLoad, dim2s);
                prev = btSave;
            }
            else if (!UseMoreMenu)
            {
                btSave.Visible = false;
                btLoad.Visible = false;
            }

            if (Root.VideoRecordMode != VideoRecordMode.NoVideo)
            {
                btVideo.Height = bigH;
                btVideo.Width = bigW;
                btVideo.Visible = true;
                SetButtonPosition(prev, btVideo, GroupGap(prev));
                SetVidBgImage();
                if (Root.VideoRecordMode == VideoRecordMode.OBSBcst || Root.VideoRecordMode == VideoRecordMode.OBSRec)
                {

                    if (Root.ObsRecvTask == null || Root.ObsRecvTask.IsCompleted)
                    {
                        Root.VideoRecordWindowInProgress = true;
                        try
                        {
                            Root.ObsRecvTask.Dispose();
                        }
                        catch { }
                        finally
                        {
                            Root.ObsRecvTask = Task.Run(() => ReceiveObsMesgs(this));
                        }
                    }
                    while (Root.VideoRecordWindowInProgress)
                        Task.Delay(50);
                    Task.Delay(100);
                    if (Root.VideoRecordMode == VideoRecordMode.OBSRec)
                        Task.Run(() => SendInWs(Root.ObsWs, "GetRecordingStatus", new CancellationToken()));
                    else
                        Task.Run(() => SendInWs(Root.ObsWs, "GetStreamingStatus", new CancellationToken()));
                }
                prev = btVideo;
            }
            else
                btVideo.Visible = false;

            btStop.Height = bigH;
            btStop.Width = bigW;
            btStop.BackgroundImage = getImgFromDiskOrRes("exit", ImageExts);
            SetButtonPosition(prev, btStop, GroupGap(prev));

            // the full-height buttons are one column wide; ToolbarButton draws their icon as a square the
            // width of the button, so it matches the small ones (ToolbarIcons gives every icon one fit)
            foreach (ToolbarButton big in new[] { btEraser, btPointer, btPenWidth, btInkVisible, btSnap, btUndo, btClear, btMore, btVideo, btStop })
                if (big != null) big.SquareIcon = true;
            // stamps are user pictures that fill their whole image: bring them to the icons' size too
            foreach (ToolbarButton stamp in new[] { btClip1, btClip2, btClip3 })
                stamp.IconScale = 0.66f;

            gpButtonsWidth = gpButtons.Width;
            gpButtonsHeight = gpButtons.Height;
            VisibleToolbar.Width = gpButtonsWidth;
            VisibleToolbar.Height = gpButtonsHeight;
            gpButtonsLeft = Root.gpButtonsLeft;
            gpButtonsTop = Root.gpButtonsTop;
            if (((true || Root.AllowDraggingToolbar) && (
                  !(IsInsideVisibleScreen(gpButtonsLeft, gpButtonsTop) &&
                  IsInsideVisibleScreen(gpButtonsLeft + gpButtonsWidth, gpButtonsTop) &&
                  IsInsideVisibleScreen(gpButtonsLeft, gpButtonsTop + gpButtonsHeight) &&
                  IsInsideVisibleScreen(gpButtonsLeft + gpButtonsWidth, gpButtonsTop + gpButtonsHeight))
                  ||
                  (gpButtonsLeft == 0 && gpButtonsTop == 0)))
                || (!Root.AllowDraggingToolbar))
            {
                if (Root.WindowRect.Width <= 0 || Root.WindowRect.Height <= 0)
                {
                    switch (Root.ToolbarOrientation)
                    {
                        case Orientation.toLeft:
                            gpButtonsLeft = Screen.PrimaryScreen.WorkingArea.Right - gpButtons.Width + PrimaryLeft;
                            gpButtonsTop = Screen.PrimaryScreen.WorkingArea.Bottom - gpButtons.Height - 15 + PrimaryTop;
                            gpButtons.Left = gpButtonsLeft + gpButtons.Width;
                            gpButtons.Top = gpButtonsTop;
                            VisibleToolbar.Width = 0;
                            break;
                        case Orientation.toRight:
                            gpButtonsLeft = Screen.PrimaryScreen.WorkingArea.Left + PrimaryLeft;
                            gpButtonsTop = Screen.PrimaryScreen.WorkingArea.Bottom - gpButtons.Height - 15 + PrimaryTop;
                            gpButtons.Left = gpButtonsLeft;
                            gpButtons.Top = gpButtonsTop;
                            VisibleToolbar.Width = 0;
                            break;
                        case Orientation.toUp:
                            gpButtonsLeft = Screen.PrimaryScreen.WorkingArea.Right - gpButtons.Width - 15 + PrimaryLeft;
                            gpButtonsTop = Screen.PrimaryScreen.WorkingArea.Bottom - gpButtons.Height + PrimaryTop;
                            gpButtons.Left = gpButtonsLeft;
                            gpButtons.Top = gpButtonsTop + gpButtons.Height;
                            VisibleToolbar.Height = 0;
                            break;
                        case Orientation.toDown:
                            gpButtonsLeft = Screen.PrimaryScreen.WorkingArea.Right - gpButtons.Width - 15 + PrimaryLeft;
                            gpButtonsTop = Screen.PrimaryScreen.WorkingArea.Top + PrimaryTop;
                            gpButtons.Left = gpButtonsLeft;
                            gpButtons.Top = gpButtonsTop;
                            VisibleToolbar.Height = 0;
                            break;
                    }
                }
                else
                {
                    if (Root.ToolbarOrientation <= Orientation.Horizontal)
                    {
                        gpButtonsLeft = this.ClientRectangle.Right - gpButtons.Width;
                        gpButtonsTop = this.ClientRectangle.Bottom - gpButtons.Height;
                        gpButtons.Left = gpButtonsLeft + gpButtons.Width;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Width = 0;
                    }
                    else
                    {
                        gpButtonsLeft = this.ClientRectangle.Right - gpButtons.Width;
                        gpButtonsTop = this.ClientRectangle.Top;
                        gpButtons.Left = gpButtonsLeft;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Height = 0;
                    }
                }
                Root.gpButtonsLeft = gpButtonsLeft;
                Root.gpButtonsTop = gpButtonsTop;
            }
            else
            {
                switch (Root.ToolbarOrientation)
                {
                    case Orientation.toLeft:
                        gpButtons.Left = gpButtonsLeft + gpButtonsWidth;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Width = 0;
                        break;
                    case Orientation.toRight:
                        gpButtons.Left = gpButtonsLeft;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Width = 0;
                        break;
                    case Orientation.toUp:
                        gpButtons.Left = gpButtonsLeft + gpButtonsHeight;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Height = 0;
                        break;
                    case Orientation.toDown:
                        gpButtons.Left = gpButtonsLeft;
                        gpButtons.Top = gpButtonsTop;
                        VisibleToolbar.Height = 0;
                        break;
                }

            }

            pboxPenWidthIndicator.Top = 0;
            pboxPenWidthIndicator.Left = (int)Math.Sqrt(Root.GlobalPenWidth * 30.0F);
            gpPenWidth.Controls.Add(pboxPenWidthIndicator);

            tempArrowCursor = null;
            try
            {
                cursorred?.Dispose();
            }
            catch { }
            finally
            {
                cursorred = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            }
            try
            {
                cursortarget?.Dispose();
            }
            catch { }
            finally
            {
                cursortarget = getCursFromDiskOrRes(Root.cursortargetFileName, System.Windows.Forms.Cursors.SizeNWSE);
            }
            try
            {
                cursorerase?.Dispose();
            }
            catch { }
            finally
            {
                cursorerase = getCursFromDiskOrRes(Root.cursoreraserFileName, System.Windows.Forms.Cursors.No);
            }

            try
            {
                cursorsnap?.Dispose();
            }
            catch { }
            finally
            {
                cursorsnap = getCursFromDiskOrRes(Root.cursorsnapFileName, System.Windows.Forms.Cursors.Cross);
            }

            IC.Ink.Strokes.Clear();
            IC.Enabled = true;

            LastTickTime = DateTime.Parse("1987-01-01");
            tiSlide.Enabled = true;

            MemoHintDock = Root.Local.ButtonNameDock + " (" + Root.Hotkeys[HotkeyId.DockUndock].ToString() + ")";
            this.toolTip.SetToolTip(this.btDock, MemoHintDock);
            this.toolTip.SetToolTip(this.btExtraPens, Root.Local.ExtraPensHint);
            this.toolTip.SetToolTip(this.btPenWidth, Root.Local.ButtonNamePenwidth);
            this.toolTip.SetToolTip(this.btEraser, Root.Local.ButtonNameErasor + " (" + Root.Hotkeys[HotkeyId.Eraser].ToString() + ")");
            this.toolTip.SetToolTip(this.btPan, Root.Local.ButtonNamePan + " (" + Root.Hotkeys[HotkeyId.Pan].ToString() + ")");
            this.toolTip.SetToolTip(this.btScaleRot, Root.Local.ButtonNameScaleRotate + " (" + Root.Hotkeys[HotkeyId.ScaleRotate].ToString() + ")");
            this.toolTip.SetToolTip(this.btPointer, Root.Local.ButtonNameMousePointer + " (" + Root.Hotkeys[HotkeyId.Global].ToString() + ")");
            this.toolTip.SetToolTip(this.btInkVisible, Root.Local.ButtonNameInkVisible + " (" + Root.Hotkeys[HotkeyId.InkVisible].ToString() + ")");
            this.toolTip.SetToolTip(this.btSnap, Root.Local.ButtonNameSnapshot + " (" + Root.Hotkeys[HotkeyId.Snap].ToString() + ")");
            this.toolTip.SetToolTip(this.btUndo, Root.Local.ButtonNameUndo + " (" + Root.Hotkeys[HotkeyId.Undo].ToString() + ")");
            this.toolTip.SetToolTip(this.btClear, Root.Local.ButtonNameClear + " (" + Root.Hotkeys[HotkeyId.Clear].ToString() + ")");
            this.toolTip.SetToolTip(this.btVideo, Root.Local.ButtonNameVideo + " (" + Root.Hotkeys[HotkeyId.Video].ToString() + ")");
            MemoHintClose = Root.Local.ButtonNameExit + " (" + Root.Hotkeys[HotkeyId.Close].ToString() + "/Alt+F4)";
            this.toolTip.SetToolTip(this.btStop, MemoHintClose);
            this.toolTip.SetToolTip(this.btHand, Root.Local.ButtonNameHand + " (" + Root.Hotkeys[HotkeyId.Hand].ToString() + ")");
            this.toolTip.SetToolTip(this.btLine, Root.Local.ButtonNameLine + " (" + Root.Hotkeys[HotkeyId.Line].ToString() + ")");
            this.toolTip.SetToolTip(this.btRect, Root.Local.ButtonNameRect + " (" + Root.Hotkeys[HotkeyId.Rect].ToString() + ")");
            this.toolTip.SetToolTip(this.btOval, Root.Local.ButtonNameOval + " (" + Root.Hotkeys[HotkeyId.Oval].ToString() + ")");
            this.toolTip.SetToolTip(this.btArrow, Root.Local.ButtonNameArrow + " (" + Root.Hotkeys[HotkeyId.Arrow].ToString() + ")");
            this.toolTip.SetToolTip(this.btNumb, Root.Local.ButtonNameNumb + " (" + Root.Hotkeys[HotkeyId.Numb].ToString() + ")");
            this.toolTip.SetToolTip(this.btText, Root.Local.ButtonNameText + " (" + Root.Hotkeys[HotkeyId.Text].ToString() + ")");
            this.toolTip.SetToolTip(this.btEdit, Root.Local.ButtonNameEdit + " (" + Root.Hotkeys[HotkeyId.Edit].ToString() + ")");
            this.toolTip.SetToolTip(this.btMagn, Root.Local.ButtonNameMagn + " (" + Root.Hotkeys[HotkeyId.Magnet].ToString() + ")");
            this.toolTip.SetToolTip(this.btZoom, Root.Local.ButtonNameZoom + " (" + Root.Hotkeys[HotkeyId.Zoom].ToString() + ")");
            this.toolTip.SetToolTip(this.btClipArt, Root.Local.ButtonNameClipArt + " (" + Root.Hotkeys[HotkeyId.ClipArt].ToString() + ")");
            this.toolTip.SetToolTip(this.btClip1, Root.Local.ButtonNameClipArt + "-1 (" + Root.Hotkeys[HotkeyId.ClipArt1].ToString() + ")");
            this.toolTip.SetToolTip(this.btClip2, Root.Local.ButtonNameClipArt + "-2 (" + Root.Hotkeys[HotkeyId.ClipArt2].ToString() + ")");
            this.toolTip.SetToolTip(this.btClip3, Root.Local.ButtonNameClipArt + "-3 (" + Root.Hotkeys[HotkeyId.ClipArt3].ToString() + ")");
            this.toolTip.SetToolTip(this.btPagePrev, String.Format(Root.Local.ButtonPageNextPrev, ""));
            this.toolTip.SetToolTip(this.btPageNext, String.Format(Root.Local.ButtonPageNextPrev, ""));
            this.toolTip.SetToolTip(this.btSave, String.Format(Root.Local.SaveStroke, ""));
            this.toolTip.SetToolTip(this.btLoad, String.Format(Root.Local.LoadStroke, ""));
            this.toolTip.SetToolTip(this.btLasso, Root.Local.ButtonNameLasso + " (" + Root.Hotkeys[HotkeyId.Lasso].ToString() + ")");

            if (Root.ToolbarOrientation <= Orientation.Horizontal)
            {
                gpSubTools.Height = dim;
                gpSubTools.Width = dim1 * 8 + dim3 * 8 + dim1s;
            }
            else
            {
                gpSubTools.Width = dim;
                gpSubTools.Height = dim1 * 8 + dim3 * 8 + dim1s;
            }
            gpPenWidth.Height = dim;
            setPenWidthBarPosition();

            Btn_SubTool0.Height = dim1;
            Btn_SubTool0.Width = dim1;
            int o;
            if ((Root.ToolbarOrientation == Orientation.toLeft) || (Root.ToolbarOrientation == Orientation.toRight))
            {
                Btn_SubTool0.Top = dim2;
                Btn_SubTool0.Left = 0;
                o = Orientation.toLeft;
            }
            else
            {
                Btn_SubTool0.Top = 0;
                Btn_SubTool0.Left = dim2;
                o = Orientation.toUp;
            }
            prev = Btn_SubTool0;
            for (int i = 1; i < Btn_SubTools.Length; i++)
            {
                Btn_SubTools[i].Width = dim1;
                Btn_SubTools[i].Height = dim1;
                SetButtonPosition(prev, Btn_SubTools[i], dim3, o);
                prev = Btn_SubTools[i];
            }
            Btn_SubToolClose.Height = dim1s;
            Btn_SubToolClose.Width = dim1s;
            SetButtonPosition(prev, Btn_SubToolClose, dim3, o);
            Btn_SubToolPin.Height = dim1s;
            Btn_SubToolPin.Width = dim1s;
            SetSmallButtonNext(Btn_SubToolClose, Btn_SubToolPin, dim2s, o);

            ToTransparent();
            ToTopMost();
            StopAllZooms();
            Root.PointerMode = true; // will be set to false within SelectPen(0) below
            SelectPen(0);
            IC.DefaultDrawingAttributes.Width = Root.PenAttr[0].Width; //required to ensure width
            SelectTool(Tools.Hand, Filling.Empty); // Select Hand Drawing by Default

            SaveStrokeFile = "";

            Pattern.Reset();
            Pattern.Points.Clear();
            StoredPatternPoints.Clear();

            Console.WriteLine("C=" + (DateTime.Now.Ticks / 1e7).ToString());
        }

        private void SetSubBarPosition(Panel Tb, Button RefButton)
        {
            if (Root.ToolbarOrientation <= Orientation.Horizontal)
            {
                Tb.Left = gpButtonsLeft + RefButton.Left; // gpButtonsLeft + btPenWidth.Left - gpPenWidth.Width / 2 + btPenWidth.Width / 2;
                Tb.Top = gpButtonsTop - Tb.Height - 10;
                if (!(IsInsideVisibleScreen(Tb.Left, Tb.Top) && IsInsideVisibleScreen(Tb.Right, Tb.Bottom)))
                    Tb.Top = gpButtonsTop + gpButtonsHeight + 10;
            }
            else
            {
                Tb.Top = gpButtonsTop + RefButton.Top;
                Tb.Left = gpButtonsLeft - Tb.Width - 10; // gpButtonsLeft + btPenWidth.Left - gpPenWidth.Width / 2 + btPenWidth.Width / 2;
                if (!(IsInsideVisibleScreen(Tb.Left, Tb.Top) && IsInsideVisibleScreen(Tb.Right, Tb.Bottom)))
                    Tb.Left = gpButtonsLeft + gpButtonsWidth + 10;
            }
        }

        private void setPenWidthBarPosition()
        {
            SetSubBarPosition(gpPenWidth, btPenWidth);
        }

        private void setClipArtDlgPosition()
        {
            if (Root.Docked)
            {
                ClipartsDlg.Left = Screen.PrimaryScreen.Bounds.Right - ClipartsDlg.Width - 1;
                ClipartsDlg.Top = Screen.PrimaryScreen.Bounds.Bottom - ClipartsDlg.Height - 1;
            }
            else if (Root.ToolbarOrientation <= Orientation.Horizontal)
            {
                ClipartsDlg.Left = gpButtons.Right - ClipartsDlg.Width - 1;
                ClipartsDlg.Top = gpButtons.Top - ClipartsDlg.Height - 1;
                if (!(IsInsideVisibleScreen(ClipartsDlg.Left, ClipartsDlg.Top) && IsInsideVisibleScreen(ClipartsDlg.Right, ClipartsDlg.Bottom)))
                    ClipartsDlg.Top = gpButtons.Bottom + 1;
            }
            else // vertical
            {
                ClipartsDlg.Left = gpButtons.Left - ClipartsDlg.Width - 1;
                ClipartsDlg.Top = gpButtons.Top + 1;
                if (!(IsInsideVisibleScreen(ClipartsDlg.Left, ClipartsDlg.Top) && IsInsideVisibleScreen(ClipartsDlg.Right, ClipartsDlg.Bottom)))
                    ClipartsDlg.Left = gpButtons.Right + 1;
            }
        }

        // I want to be able to use the space,escape,... I must not leave leave the application handle those and generate clicks...
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            return true;
        }

        //public override bool PreProcessMessage(ref Message msg)
        //[System.Security.Permissions.PermissionSet(System.Security.Permissions.SecurityAction.Demand, Name = "FullTrust")]

        public void AltTabActivate()
        {
            if (Initializing)
            {
                Initializing = false;
                return;
            }
            if (ButtonsEntering != 0 || DateTime.Now <= Root.PointerChangeDate)
            {
                return;
            }

            if (Root.FormButtonHitter.Visible && (Math.Min(Root.FormButtonHitter.Width, Root.FormButtonHitter.Height) <= Math.Min(Root.FormCollection.btDock.Width, Root.FormCollection.btDock.Height) * 1.5))
            {
                //Console.WriteLine("process ");
                SelectPen(LastPenSelected);
                if (SavedTool == Tools.Invalid)
                    SavedTool = Tools.Hand;
                if (SavedFilled < 0)
                    SavedFilled = Filling.NoFrame;
                SelectTool(SavedTool, SavedFilled);
                SavedTool = -1;
                SavedFilled = -1;
                Root.FormDisplay.DrawBorder(true);
                Root.UnDock();
                Root.UponAllDrawingUpdate = true;
                Root.UponButtonsUpdate |= 0x7;

            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);


        public static string GetExecutableName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return string.Empty;

            // Récupérer le PID
            GetWindowThreadProcessId(hWnd, out uint processId);

            if (processId == 0) return string.Empty;

            try
            {
                // Ouvrir le processus via .NET
                using (Process proc = Process.GetProcessById((int)processId))
                {
                    return proc.ProcessName; // Retourne le nom sans l'extension .exe
                }
            }
            catch (Exception)
            {
                // Gère les cas où le processus s'est fermé ou si les permissions sont insuffisantes
                return string.Empty;
            }
        }


        private static IntPtr getWindowBelowAtPos(IntPtr curr_hwnd, int left0, int top0)
        {
            Console.WriteLine($"???? {curr_hwnd} = {left0}, {top0}");
            POINT targetPoint = new POINT { X = left0, Y = top0 };
            int matchCount = 0;
            RECT rect;
            GetWindowThreadProcessId(curr_hwnd, out uint myProcessId);
            IntPtr foundHwnd = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                // On ne traite que les fenêtres visibles
                if (IsWindowVisible(hWnd))
                {
                    GetWindowThreadProcessId(hWnd, out uint processId);
                    if (processId == myProcessId) return true; // next loop we are still in ppInk
                    if (GetWindowRect(hWnd, out rect))
                    {
                        // Vérifie si le point est à l'intérieur du rectangle de la fenêtre
                        if (PtInRect(ref rect, targetPoint))
                        {
                            // Récupération du titre de la fenêtre
                            foundHwnd = hWnd;
                            StringBuilder titleBuilder = new StringBuilder(256);
                            GetWindowText(hWnd, titleBuilder, titleBuilder.Capacity);
                            string title = titleBuilder.ToString();

                            // Si la fenêtre n'a pas de titre, on affiche une mention générique
                            if (string.IsNullOrWhiteSpace(title))
                            {
                                title = "[Fenêtre sans nom / Arrière-plan]";
                            }

                            matchCount++;
                            Console.WriteLine($"{matchCount}. Nom({hWnd} - {GetExecutableName(hWnd)}): {title}");
                            Console.WriteLine($"   Coordonnées -> Left: {rect.Left}, Top: {rect.Top}, Right: {rect.Right}, Bottom: {rect.Bottom}");
                            Console.WriteLine(new string('-', 40));
                            return false;
                        }
                    }
                }
                return (matchCount<=2); // Continue le parcours de l'énumération ; normalement toujours true ; sortie par le return au dessus
            }, IntPtr.Zero);

            return foundHwnd;
        }

        protected override void WndProc(ref Message msg)
        {

            if (msg.Msg == 0x001C) //WM_ACTIVATEAPP : generated through alt+tab
            {
                if (Initializing || AddM3UEntryInProgress)        // This is normally because we have not yet finish initialisation, we ignore the action...
                    return;
                //tests showed that this is useless
                /*if (Control.MouseButtons == MouseButtons.Right)
                {
                    Root.FormCollection.AddM3UEntry();
                    return;
                }*/
                if (Root.FormDisplay != null && Root.FormDisplay.Visible)
                {
                    //Console.WriteLine(Root.FormDisplay.HasFocus() ? "WM_ACT" : "!WM");
                    Root.FormDisplay.DrawBorder(Root.FormDisplay.HasFocus());
                    Root.FormDisplay.UpdateFormDisplay(true);
                }
                if (Root.FormDisplay == null || !Root.FormDisplay.Visible)
                    return;

                if (!Root.AltTabPointer || DateTime.Now < Root.PointerChangeDate)
                    return;

                if (msg.WParam == IntPtr.Zero)      // WParam = 0 => losing Focus ; WParam = 1 => Getting Focus
                {
                    //Console.WriteLine("desactivating " + Root.PointerMode.ToString());
                    if (Root.EraseOnLoosingFocus)
                    {
                        Root.ClearInk();
                    }
                    Root.Snapping = 0;
                    Root.ColorPickerMode = false;
                    if (!Root.PointerMode)
                    {
                        //Console.WriteLine("process ");
                        SavedTool = Root.ToolSelected;
                        SavedFilled = Root.FilledSelected;

                        SelectPen(PenMode.Pointer);
                        Root.Dock();
                    }
                    return;
                }
                else
                {
                    if (Root.PointerMode)
                        AltTabActivate();
                    return;
                }
            }
            base.WndProc(ref msg);
        }

        private void SetVidBgImage()
        {
            if (Root.VideoRecInProgress == VideoRecInProgress.Dead)
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidDead", ImageExts);
            if (Root.VideoRecInProgress == VideoRecInProgress.Stopped)
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidStop", ImageExts);
            else if (Root.VideoRecInProgress == VideoRecInProgress.Recording)
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidRecord", ImageExts);
            else if (Root.VideoRecInProgress == VideoRecInProgress.Streaming)
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidBroadcast", ImageExts);
            else if (Root.VideoRecInProgress == VideoRecInProgress.Paused)
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidPause", ImageExts);
            else
            {
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidUnk", ImageExts);
                //Console.WriteLine("VideoRecInProgress " + Root.VideoRecInProgress.ToString());
            }
            Root.UponButtonsUpdate |= 0x2;
        }

        private void IC_MouseWheel(object sender, CancelMouseEventArgs e)
        {
            if (Root.PointerMode)   // Wheel shall not be taken into account in edit mode
                return;
            if (ZoomForm.Visible && ((GetKeyState(VK_CONTROL)) & 0x8000) != 0)
            {
                int t = Math.Sign(e.Delta);
                ZoomForm.Height += t * (int)(10.0F * Root.ZoomHeight / Root.ZoomWidth);
                ZoomForm.Width += t * 10;
                return;
            }
            if (Root.InverseMousewheel ^ (GetKeyState(VK_SHIFT) & 0x8000) != 0)
            {
                int p = LastPenSelected + (e.Delta > 0 ? 1 : -1);
                if (p >= Root.MaxPenCount)
                    p = 0;
                if (p < 0)
                    p = Root.MaxPenCount - 1;
                while (!Root.PenEnabled[p])
                {
                    p += (e.Delta > 0 ? 1 : -1);
                    if (p >= Root.MaxPenCount)
                        p = 0;
                    if (p < 0)
                        p = Root.MaxPenCount - 1;
                }
                SelectPen(p);
                return;
            }
            else
            {
                if (Root.ColorPickerMode)
                {
                    int i = Root.PickupTransparency + (e.Delta > 0 ? 2 : -2);
                    Root.PickupTransparency = (byte)Math.Min(Math.Max(0, i), 255);
                    this.Cursor = CreateCursorFromBitmap(buildColorPicker(Root.PickupColor, Root.PickupTransparency));
                }
                else if (Root.ToolSelected == Tools.NumberTag)
                {
                    TagSize += (e.Delta > 0 ? 1 : -1);
                    TagSize = Math.Min(Math.Max(4, TagSize), 255);
                }
                else
                    PenWidth_Change(e.Delta > 0 ? Root.PenWidth_Delta : -Root.PenWidth_Delta);
                return;
            }
        }

        public bool AltIsDown { get { return AltKeyPressed(); } }

        private bool AltKeyPressed()
        {
            return ((short)(GetKeyState(VK_LMENU) | GetKeyState(VK_RMENU)) & 0x8000) == 0x8000;
        }

        private void btAllButtons_MouseDown(object sender, MouseEventArgs e)
        {
            MouseTimeDown = DateTime.Now;
            MouseDownButtonObject = sender;
            longClickTimer.Start();
            longClickTimer.Tag = sender;
            //Console.WriteLine(string.Format("MD {0} {1}", DateTime.Now.Second, DateTime.Now.Millisecond));
            gpButtons_MouseDown(sender, e);
        }

        private void btAllButtons_MouseUp(object sender, MouseEventArgs e)
        {
            //Console.WriteLine("MU " + (sender as Control).Name);
            MouseDownButtonObject = null;
            (sender as Button).RightToLeft = RightToLeft.No;
            longClickTimer.Stop();
            IsMovingToolbar = 0;
            gpButtons_MouseUp(sender, e);
        }

        private void btAllButtons_RightClick(object sender, EventArgs e)
        {
            MouseTimeDown = DateTime.FromBinary(0);
            MouseDownButtonObject = null;
            longClickTimer.Stop();
            sender = (sender as ContextMenu).SourceControl;
            (sender as Button).RightToLeft = RightToLeft.No;
            //Console.WriteLine(string.Format("RC {0}", (sender as Control).Name));
            (sender as Button).PerformClick();
        }

        private void longClickTimer_Tick(object sender, EventArgs e)
        {
            Button bt = MouseDownButtonObject as Button;
            MouseDownButtonObject = null;
            longClickTimer.Stop();
            //Console.WriteLine(string.Format("!LC {0}", bt.Name));
            bt.RightToLeft = RightToLeft.Yes;
            bt.PerformClick();
            if (IsMovingToolbar < 2)
                IsMovingToolbar = 0;
        }

        private int getStrokeProperties(Stroke st)
        {
            return st.Info().Fill;     // NoFrame and fading are not reported
        }

        private void setStrokeProperties(ref Stroke st, int FilledSelected)
        {
            StrokeInfo info = st.Info();
            info.IsStroke = FilledSelected != Filling.PenColorFilled && FilledSelected != Filling.Outside && st.DrawingAttributes.Width > 0;
            info.Fill = FilledSelected;
            try
            {
                // if the penattributes is not fading there is no properties and it will turn into an exception
                if (st.DrawingAttributes.ExtendedProperties.Contains(Root.FADING_PEN))
                    st.Info().FadeAtTicks = DateTime.Now.AddSeconds((float)(st.DrawingAttributes.ExtendedProperties[Root.FADING_PEN].Data)).Ticks;
            }
            catch { };

        }

        int NB_ELLIPSE_PTS = 36 * 3;
        internal Stroke AddEllipseStroke(int CursorX0, int CursorY0, int CursorX, int CursorY, int FilledSelected)
        {
            Point[] pts = new Point[NB_ELLIPSE_PTS + 1];
            int dX = CursorX - CursorX0;
            int dY = CursorY - CursorY0;

            for (int i = 0; i < NB_ELLIPSE_PTS + 1; i++)
            {
                pts[i] = new Point(CursorX0 + (int)(dX * Math.Cos(Math.PI * (i + NB_ELLIPSE_PTS / 8) / (NB_ELLIPSE_PTS / 2))),
                                   CursorY0 + (int)(dY * Math.Sin(Math.PI * (i + NB_ELLIPSE_PTS / 8) / (NB_ELLIPSE_PTS / 2))));
                Console.WriteLine("{0} - {1} - {2}", i, pts[i].X, pts[i].Y);
            }
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pts);
            Stroke st = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st.DrawingAttributes = Root.FormCollection.IC.DefaultDrawingAttributes.Clone();
            st.DrawingAttributes.AntiAliased = true;
            st.DrawingAttributes.FitToCurve = Root.FitToCurve;
            setStrokeProperties(ref st, FilledSelected);
            Root.FormCollection.IC.Ink.Strokes.Add(st);
            if (st.Info().IsFading)
                FadingList.Add(st);
            return st;
        }

        internal Stroke AddRectStroke(int CursorX0, int CursorY0, int CursorX, int CursorY, int FilledSelected)
        {
            Point[] pts = new Point[9];
            int i = 0;
            pts[i++] = new Point(CursorX0, CursorY0);
            pts[i++] = new Point(CursorX0, (CursorY0 + CursorY) / 2);
            pts[i++] = new Point(CursorX0, CursorY);
            pts[i++] = new Point((CursorX0 + CursorX) / 2, CursorY);
            pts[i++] = new Point(CursorX, CursorY);
            pts[i++] = new Point(CursorX, (CursorY0 + CursorY) / 2);
            pts[i++] = new Point(CursorX, CursorY0);
            pts[i++] = new Point((CursorX0 + CursorX) / 2, CursorY0);
            pts[i++] = new Point(CursorX0, CursorY0);

            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pts);
            Stroke st = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st.DrawingAttributes = Root.FormCollection.IC.DefaultDrawingAttributes.Clone();
            if (FilledSelected == Filling.NoFrame)
                st.DrawingAttributes.Transparency = 255;
            st.DrawingAttributes.AntiAliased = true;
            st.DrawingAttributes.FitToCurve = false;
            setStrokeProperties(ref st, FilledSelected);
            Root.FormCollection.IC.Ink.Strokes.Add(st);
            if (st.Info().IsFading)
                FadingList.Add(st);
            return st;
        }

        internal Stroke AddImageStroke(int CursorX0, int CursorY0, int CursorX, int CursorY, string fn, int Filling = -10)
        {
            Point org_sz;
            try
            {
                org_sz = ClipartsDlg.ImgSizes[ClipartsDlg.ImageListViewer.LargeImageList.Images.IndexOfKey(Root.ImageStamp.ImageStamp)];
            }
            catch
            {
                org_sz = new Point(128, 128); // should not impact the system
            }
            if (Filling == -10)
                Filling = Root.ImageStamp.Filling;
            Stroke st = AddRectStroke(CursorX0, CursorY0, CursorX, CursorY, Filling);
            try
            {
                string fn1 = Path.GetFileNameWithoutExtension(fn);
                fn1 = fn1.Split('@')[1];
                string[] lst = fn1.Split('.');
                int dx = int.Parse(lst[0]);
                int dy = int.Parse(lst[1]);
                dx = (int)(dx * (CursorX - CursorX0) * 1.0 / org_sz.X);
                dy = (int)(dy * (CursorY - CursorY0) * 1.0 / org_sz.Y);
                CursorX -= dx;
                CursorX0 -= dx;
                CursorY -= dy;
                CursorY0 -= dy;
            }
            catch
            {
                ;
            }
            st.Info().ImageFile = fn;
            st.Info().ImageX = (double)CursorX0;
            st.Info().ImageY = (double)CursorY0;
            st.Info().ImageW = (double)(CursorX - CursorX0);
            st.Info().ImageH = (double)(CursorY - CursorY0);
            st.Info().Rotation = 0.0D;
            if (st.Info().IsFading)
                FadingList.Add(st);

            if (ClipartsDlg.Animations.ContainsKey(fn))
            {
                AnimationStructure ani = buildAni(fn);
                Animations.Add(AniPoolIdx, ani);
                st.Info().AnimationFrame = AniPoolIdx;
                AniPoolIdx++;
            }
            return st;
        }

        internal AnimationStructure buildAni(string fn)
        {
            AnimationStructure ani = new AnimationStructure();
            if (!ClipartsDlg.Animations.ContainsKey(fn))
                ClipartsDlg.LoadImage(fn);
            ani.Image = ClipartsDlg.Animations[fn];
            ani.Idx = 0;
            ani.DeleteRequested = false;
            ani.Loop = int.MaxValue;
            ani.TEnd = DateTime.MaxValue;
            Double d;
            string s = Regex.Match(Path.GetFileNameWithoutExtension(fn), "\\[(.*)\\]$").Groups[1].Value;
            bool l = false;
            if (s.EndsWith("X", StringComparison.InvariantCultureIgnoreCase))
            {
                s = s.Remove(s.Length - 1);
                l = true;
            }
            if (Double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d))
            {
                ani.DeleteAtDend = d < 0;
                if (l)
                    ani.Loop = (int)Math.Abs(d * ani.Image.NumFrames - 1);
                else
                    ani.TEnd = DateTime.Now.AddSeconds(.1 + Math.Abs(d));
            }
            ani.T0 = DateTime.Now.AddSeconds(.1 + ani.Image.Frames[ani.Idx].GetDelay());
            return ani;
        }

        internal Stroke AddLineStroke(int CursorX0, int CursorY0, int CursorX, int CursorY)
        {
            Point[] pts = new Point[2];
            pts[0] = new Point(CursorX0, CursorY0);
            pts[1] = new Point(CursorX, CursorY);

            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pts);
            Stroke st = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st.DrawingAttributes = Root.FormCollection.IC.DefaultDrawingAttributes.Clone();
            st.DrawingAttributes.AntiAliased = true;
            st.DrawingAttributes.FitToCurve = false;
            setStrokeProperties(ref st, 0);
            Root.FormCollection.IC.Ink.Strokes.Add(st);
            if (st.Info().IsFading)
                FadingList.Add(st);
            return st;
        }

        internal Stroke ExtendPolyLineStroke(Stroke st, int CursorX, int CursorY, int FilledSelected)
        {
            Point[] pts = st.GetPoints();
            Array.Resize<Point>(ref pts, pts.GetLength(0) + 1);
            Point[] pts2 = new Point[1];
            pts2[0] = new Point(CursorX, CursorY);

            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pts2);
            pts[pts.Length - 1] = new Point(pts2[0].X, pts2[0].Y);

            Stroke st1 = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st1.DrawingAttributes = st.DrawingAttributes.Clone();
            st1.DrawingAttributes.AntiAliased = true;
            st1.DrawingAttributes.FitToCurve = false;
            setStrokeProperties(ref st1, FilledSelected);
            Root.FormCollection.IC.Ink.DeleteStroke(st);
            Root.FormCollection.IC.Ink.Strokes.Add(st1);
            if (st1.Info().IsFading)
                FadingList.Add(st1);
            return st1;
        }

        public double ArrowVarLen()
        {
            return Root.ArrowLen * Math.Max(.5, Math.Pow(IC.DefaultDrawingAttributes.Width / Root.PenWidthNormal, .7));
        }

        public Bitmap PrepareArrowBitmap(string fn, Color col, int transparency, double PenWidth_p, float angle_r, out int conn_len)
        {
            string[] fn_size = fn.Split('%');
            float scale = 1.0F;
            if (fn_size.Length >= 2)
                scale = float.Parse(fn_size[1], CultureInfo.InvariantCulture);
            ImageAttributes imageAttributes = new ImageAttributes();
            Bitmap bmpi = getImgFromDiskOrRes(fn_size[0], ImageExts);
            // bmpi = new Bitmap(bmpi, (int)Math.Round(scale*bmpi.Width, 0), (int)Math.Round(scale*bmpi.Height, 0));
            conn_len = 0;
            int i = bmpi.Height / 2 + 1; //normally line 101
            while (conn_len < bmpi.Width && !bmpi.GetPixel(conn_len, i).ToArgb().Equals(Color.Blue.ToArgb()))
                conn_len++;
            if (conn_len == bmpi.Width)
                conn_len = bmpi.Width / 2;
            conn_len = bmpi.Width / 2 - conn_len;

            float[][] colorMatrixElements = {
                       new float[] {col.R/255.0f,  0,  0,  0, 0},
                       new float[] {0,  col.G / 255.0f,  0,  0, 0},
                       new float[] {0,  0,  col.B / 255.0f,  0, 0},
                       new float[] {0,  0,  0, (255 - transparency) / 255.0f, 0},
                       new float[] {0,  0,  0,     0,  1}};
            ColorMatrix colorMatrix = new ColorMatrix(colorMatrixElements);
            imageAttributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            float f = (float)(scale * PenWidth_p / 18.0F);
            float w = (float)(Math.Abs(Math.Cos(angle_r)) * f * bmpi.Width + Math.Abs(Math.Sin(angle_r)) * f * bmpi.Height);
            float h = (float)(Math.Abs(Math.Sin(angle_r)) * f * bmpi.Width + Math.Abs(Math.Cos(angle_r)) * f * bmpi.Height);
            conn_len = (int)Math.Round(conn_len * f, 0);

            Bitmap bmpo = new Bitmap((int)Math.Round(w, 0), (int)Math.Round(h, 0), PixelFormat.Format32bppPArgb);
            Graphics g = Graphics.FromImage(bmpo);

            g.TranslateTransform(-bmpi.Width / 2, -bmpi.Height / 2);
            g.ScaleTransform(f, f, MatrixOrder.Append);
            if (Path.GetFileName(fn)[0] != '!')
                g.RotateTransform(180 + angle_r / (float)Math.PI * 180.0F, MatrixOrder.Append);
            g.TranslateTransform(w / 2, h / 2, MatrixOrder.Append);
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(bmpi, new Rectangle(0, 0, bmpi.Width, bmpi.Height), 0, 0, bmpi.Width, bmpi.Height, GraphicsUnit.Pixel, imageAttributes);

            g.Dispose();
            bmpi.Dispose();
            return bmpo;
        }

        internal Stroke AddArrowStroke(int CursorX0, int CursorY0, int CursorX, int CursorY)
        // arrow at starting point
        {
            Point[] pts = new Point[2];
            double theta = Math.Atan2(CursorY - CursorY0, CursorX - CursorX0);
            double len = Math.Sqrt((CursorX - CursorX0) * (CursorX - CursorX0) + (CursorY - CursorY0) * (CursorY - CursorY0));
            double scale = (Root.FormCollection.IC.DefaultDrawingAttributes.Width * 0.037795280352161) / 18.0;

            double l = ArrowVarLen();

            /*pts[0] = new Point((int)(CursorX0 + Math.Cos(theta + Root.ArrowAngle) * l), (int)(CursorY0 + Math.Sin(theta + Root.ArrowAngle) * l));
            pts[1] = new Point(CursorX0, CursorY0);
            pts[2] = new Point((int)(CursorX0 + Math.Cos(theta - Root.ArrowAngle) * l), (int)(CursorY0 + Math.Sin(theta - Root.ArrowAngle) * l));
            pts[3] = new Point(CursorX0, CursorY0);
            pts[4] = new Point(CursorX, CursorY);*/
            int l1, l2;
            Bitmap bmp = PrepareArrowBitmap(Root.ArrowHead[Root.CurrentArrow], Root.FormCollection.IC.DefaultDrawingAttributes.Color, Root.FormCollection.IC.DefaultDrawingAttributes.Transparency,
                                       Root.HiMetricToPixel(Root.FormCollection.IC.DefaultDrawingAttributes.Width), (float)theta, out l1);
            StoredArrowImages.Add(bmp);
            int i = StoredArrowImages.Count - 1;
            bmp = PrepareArrowBitmap(Root.ArrowTail[Root.CurrentArrow], Root.FormCollection.IC.DefaultDrawingAttributes.Color, Root.FormCollection.IC.DefaultDrawingAttributes.Transparency,
                                       Root.HiMetricToPixel(Root.FormCollection.IC.DefaultDrawingAttributes.Width), (float)(Math.PI + theta), out l2);
            StoredArrowImages.Add(bmp);
            int j = StoredArrowImages.Count - 1;

            pts[0] = new Point((int)Math.Round(CursorX0 + Math.Cos(theta) * scale * l1), (int)Math.Round(CursorY0 + Math.Sin(theta) * scale * l1));
            pts[1] = new Point((int)Math.Round(CursorX - Math.Cos(theta) * scale * l2), (int)Math.Round(CursorY - Math.Sin(theta) * scale * l2));

            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pts);
            Stroke st = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st.DrawingAttributes = Root.FormCollection.IC.DefaultDrawingAttributes.Clone();
            st.DrawingAttributes.AntiAliased = true;
            st.DrawingAttributes.FitToCurve = false;
            setStrokeProperties(ref st, 0);
            st.Info().ArrowStartIndex = i;
            st.Info().ArrowStartX = CursorX0;
            st.Info().ArrowStartY = CursorY0;
            st.Info().ArrowStartFile = Root.ArrowHead[Root.CurrentArrow];
            st.Info().ArrowEndIndex = j;
            st.Info().ArrowEndX = CursorX;
            st.Info().ArrowEndY = CursorY;
            st.Info().ArrowEndFile = Root.ArrowTail[Root.CurrentArrow];

            Root.FormCollection.IC.Ink.Strokes.Add(st);
            if (st.Info().IsFading)
                FadingList.Add(st);
            return st;
        }

        internal Stroke AddNumberTagStroke(int CursorX0, int CursorY0, int CursorX, int CursorY, string txt)
        // arrow at starting point
        {
            // for the filling, filled color is not used but this state is used to note that we edit the tag number
            Stroke st = AddEllipseStroke(CursorX0, CursorY0, (int)(CursorX0 + TagSize * 1.2), (int)(CursorY0 + TagSize * 1.2), Root.FilledSelected == Filling.PenColorFilled ? 0 : Root.FilledSelected);
            st.Info().IsStroke = true;
            Point pt = new Point(CursorX0, CursorY0);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);
            st.Info().IsTag = true;
            st.Info().Text = txt;
            st.Info().TextX = (double)pt.X;
            st.Info().TextY = (double)pt.Y;
            //st.ExtendedProperties.Add(Root.TEXTFORMAT_GUID, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            st.Info().TextHAlign = StringAlignment.Center;
            st.Info().TextVAlign = StringAlignment.Center;
            st.Info().TextFont = TagFont;
            st.Info().TextFontSize = (double)TagSize;
            st.Info().TextFontStyle = (TagItalic ? FontStyle.Italic : FontStyle.Regular) | (TagBold ? FontStyle.Bold : FontStyle.Regular);
            ApplyDefaultColor(st, Root.DefaultTagColor);
            st.Info().Rotation = 0.0;
            return st;
        }

        /// <summary>Gives a new text or tag the default colour set in the options, if any (alpha 0 = keep the pen's colour).</summary>
        static void ApplyDefaultColor(Stroke st, Color c)
        {
            if (c.A == 0)
                return;
            st.DrawingAttributes.Color = Color.FromArgb(c.R, c.G, c.B);
            st.DrawingAttributes.Transparency = (byte)(255 - c.A);
        }

        double TextTheta = 0.0;
        internal Stroke AddTextStroke(int CursorX0, int CursorY0, int CursorX, int CursorY, string txt, StringAlignment Align, int  fil_in = -1)
        // arrow at starting point
        {
            Point pt = new Point(CursorX0, CursorY0);
            //IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);
            Point[] pts = new Point[9] { pt, pt, pt, pt, pt, pt, pt, pt, pt };

            Stroke st = Root.FormCollection.IC.Ink.CreateStroke(pts);
            st.DrawingAttributes = Root.FormCollection.IC.DefaultDrawingAttributes.Clone();
            st.DrawingAttributes.Width = 100; // no width to hide the point;
            st.DrawingAttributes.FitToCurve = false;
            st.Info().Text = txt;
            st.Info().TextX = (double)pt.X;
            st.Info().TextY = (double)pt.Y;
            st.Info().TextHAlign = Align;
            st.Info().TextVAlign = StringAlignment.Near;
            st.Info().TextFont = TextFont;
            st.Info().TextFontSize = (double)TextSize;
            st.Info().TextFontStyle = (TextItalic ? FontStyle.Italic : FontStyle.Regular) | (TextBold ? FontStyle.Bold : FontStyle.Regular);
            st.Info().Rotation = TextTheta;
            int fil;
            if (fil_in < 0)
                fil_in = Root.TextBackground;
            switch (fil_in / 2)
            {
                case 1:
                    fil = Filling.WhiteFilled;
                    break;
                case 2:
                    fil = Filling.BlackFilled;
                    break;
                default:
                    fil = Filling.Empty;
                    break;
            };
            setStrokeProperties(ref st, fil);
            st.Info().IsStroke = false;
            if ((fil_in % 2) == 1)
                st.Info().IsStroke = true;
            ApplyDefaultColor(st, Root.DefaultFontColor);
            Root.FormCollection.IC.Ink.Strokes.Add(st);
            if (st.Info().IsFading)
                FadingList.Add(st);
            return st;
        }

        bool TextEdited = false;    // used to prevent random toolbar closing when using esc in a dialog box
        internal DialogResult ModifyTextInStroke(Stroke stk, string txt,bool  invisibleDlg = false)
        {
            // required to access the dialog box
            AllowInteractions(true);
            //ToThrough();

            FormInput inp = new FormInput(Root.Local.DlgTextCaption, Root.Local.DlgTextLabel, txt, true, Root, stk, invisibleDlg);

            Point pt = stk.GetPoint(0);
            IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
            pt = PointToScreen(pt);
            inp.Top = pt.Y - inp.Height - 10;// +this.Top ;
            inp.Left = pt.X;// +this.Left;
            //Console.WriteLine("Edit {0},{1}", inp.Left, inp.Top);
            Screen scr = Screen.FromPoint(pt);
            if ((inp.Right >= scr.Bounds.Right) || (inp.Top <= scr.Bounds.Top))
            {   // if the dialog can not be displayed above the text we will display it in the middle of the primary screen
                inp.Top = ((int)(scr.Bounds.Top + scr.Bounds.Bottom - inp.Height) / 2);//System.Windows.SystemParameters.PrimaryScreenHeight)-inp.Height) / 2;
                inp.Left = ((int)(scr.Bounds.Left + scr.Bounds.Right - inp.Width) / 2);// System.Windows.SystemParameters.PrimaryScreenWidth) - inp.Width) / 2;
            }
            DialogResult ret = inp.ShowDialog();  // cancellation process is within the cancel button
            TextEdited = true;
            AllowInteractions(false);
            try
            {
                IC.Cursor = cursorred;
            }
            catch
            {
                IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            }
            System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y);

            return ret;
        }

        private float NearestStroke(Point pt, bool ptInPixel, out Stroke minStroke, out float pos, bool Search4Text = true, bool butLast = false, bool Magnet = true, Func<Stroke, bool> ignore = null)
        {
            if (ptInPixel)
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);

            float dst = 10000000000;
            float dst1 = dst;
            float pos1;
            pos = 0;
            //if (IC.Ink.Strokes.Count == 0)
            //    return dst;
            //minStroke = IC.Ink.Strokes[0];
            minStroke = null;
            //foreach (Stroke st in IC.Ink.Strokes)
            //reverse the order to select to most ontop :
            for (int i = IC.Ink.Strokes.Count - (butLast ? 2 : 1); i >= 0; i--)
            {
                Stroke st = IC.Ink.Strokes[i];
                if (st.Info().IsDeletion || (ignore != null && ignore(st)))
                    continue;
                //Rectangle r = st.GetBoundingBox();
                //float mag = Root.PixelToHiMetric(Root.MinMagneticRadius());
                //if (Magnet && (pt.X < (r.Left - mag) || pt.X > (r.Left + mag) || pt.Y < (r.Top - mag) || pt.Y > (r.Bottom + mag)))
                //    continue;
                pos1 = st.NearestPoint(pt, out dst1);
                if ((dst1 < dst) && (!Search4Text || (st.Info().HasText)))
                {
                    dst = dst1;
                    minStroke = st;
                    pos = pos1;
                }
            };
            return dst;
        }

        private void MagneticEffect(int cursorX0, int cursorY0, ref int cursorX, ref int cursorY, bool Magnetic = false, Func<Stroke, bool> ignore = null)
        {
            int dist(int x, int y)
            {
                if (x == int.MaxValue || y == int.MinValue)
                    return int.MaxValue;
                else
                    return x * x + y * y;
            };
            /*
                First : looking for a point on a stroke next to the pointer
            */
            Stroke st;
            float pos;
            Point pt = new Point(int.MaxValue, int.MaxValue);
            int x2 = int.MaxValue, y2 = int.MaxValue;//, x_a = int.MaxValue, y_a = int.MaxValue;
            if ((Control.ModifierKeys & Keys.Control) != Keys.None && (Control.ModifierKeys & Keys.Shift) != Keys.None)  // if both ctrl and shift are pressed, no magnetic effect
                return;
            if ((Control.ModifierKeys & Keys.Control) != Keys.None || (Control.ModifierKeys & Keys.Shift) != Keys.None)  // force temporarily Magnetic off if ctrl or shift is depressed
                Magnetic = false;
            if ((Magnetic || (Control.ModifierKeys & Keys.Control) != Keys.None) &&
                (NearestStroke(new Point(cursorX, cursorY), true, out st, out pos, false, ignore == null, true, ignore) < Root.PixelToHiMetric(Root.MinMagneticRadius())))
            {
                pt = st.GetPoint((int)Math.Round(pos));
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                //cursorX = pt.X;
                //cursorY = pt.Y;
                //return;
            }

            /*
                Second : looking for remarquable points around text
            */
            if ((Magnetic || (ModifierKeys & Keys.Control) != Keys.None))
                foreach (Stroke stk in IC.Ink.Strokes)
                {
                    if (stk.Info().HasTextSize && (ignore == null || !ignore(stk)))
                    {
                        int x0 = Root.HiMetricToPixel((int)stk.Info().TextX);
                        int y0 = Root.HiMetricToPixel((int)stk.Info().TextY);
                        int x1, y1;
                        if (stk.Info().TextHAlign == StringAlignment.Near)
                        {
                            x1 = (int)(x0 + stk.Info().TextWidth);
                        }
                        else
                        {
                            x1 = x0;
                            x0 = (int)(x1 - stk.Info().TextWidth);
                        }
                        if (stk.Info().TextVAlign == StringAlignment.Near)
                        {
                            y1 = (int)(y0 + stk.Info().TextHeight);
                        }
                        else
                        {
                            y1 = y0;
                            y0 = (int)(y1 - stk.Info().TextHeight);
                        }
                        //Console.WriteLine("{0},{1}   {2},{3}    {4},{5}       <= {6},{7}", x0, y0, cursorX, cursorY, x1, y1, (float)stk.Info().TextWidth, (float)stk.Info().TextHeight);
                        if ((x0 - Root.MinMagneticRadius()) <= cursorX && cursorX <= (x1 + Root.MinMagneticRadius())
                            && (y0 - Root.MinMagneticRadius()) <= cursorY && cursorY <= (y1 + Root.MinMagneticRadius()))
                        {
                            int d = dist(cursorX - x0, cursorY - y0);
                            x2 = x0;
                            y2 = y0;
                            int d1 = dist(cursorX - (x1 + x0) / 2, cursorY - y0);
                            if (d1 < d)
                            {
                                x2 = (x1 + x0) / 2;
                                y2 = y0;
                                d = d1;
                            };
                            d1 = dist(cursorX - x1, cursorY - y0);
                            if (d1 < d)
                            {
                                x2 = x1;
                                y2 = y0;
                                d = d1;
                            };
                            d1 = dist(cursorX - x1, cursorY - (y0 + y1) / 2);
                            if (d1 < d)
                            {
                                x2 = x1;
                                y2 = (y0 + y1) / 2;
                                d = d1;
                            };
                            d1 = dist(cursorX - x1, cursorY - y1);
                            if (d1 < d)
                            {
                                x2 = x1;
                                y2 = y1;
                                d = d1;
                            };
                            d1 = dist(cursorX - (x0 + x1) / 2, cursorY - y1);
                            if (d1 < d)
                            {
                                x2 = (x0 + x1) / 2;
                                y2 = y1;
                                d = d1;
                            };
                            d1 = dist(cursorX - x0, cursorY - y1);
                            if (d1 < d)
                            {
                                x2 = x0;
                                y2 = y1;
                                d = d1;
                            };
                            d1 = dist(cursorX - x0, cursorY - (y0 + y1) / 2);
                            if (d1 < d)
                            {
                                x2 = x0;
                                y2 = (y0 + y1) / 2;
                                d = d1;
                            };
                            // the assumption is that text are not overlaying, therefore we don't need to carry on searching...
                            break;
                            //cursorX = x2;
                            //cursorY = y2;
                            //return;
                        };
                    };
                };
            //Console.WriteLine("***** {0},{1} {2},{3}=>{4} {5},{6}=>{7}", cursorX,cursorY, pt.X, pt.Y, dist(pt.X - cursorX, pt.Y - cursorY),x2, y2, dist(x2 - cursorX, y2 - cursorY));
            if (dist(pt.X - cursorX, pt.Y - cursorY) < dist(x2 - cursorX, y2 - cursorY))
            {
                x2 = pt.X;
                y2 = pt.Y;
            }
            if (x2 != int.MaxValue && y2 != int.MaxValue)
            {
                cursorX = x2;
                cursorY = y2;
                return;
            }
            /*
                Next : on axis @+/-2 every 15�
            */
            double theta = Math.Atan2(cursorY - cursorY0, cursorX - cursorX0) * 180.0 / Math.PI;
            double theta2;
            if (theta < 0)
                theta = theta + 360.0;
            theta2 = (((theta + Root.MagneticAngle / 2.0F) % Root.MagneticAngle) - Root.MagneticAngle / 2.0F) % 360.0;
            if (theta2 < 0) theta2 += 360.0;
            if ((Magnetic || (ModifierKeys & Keys.Shift) != Keys.None) &&
                (Math.Abs(theta2) < Root.MagneticAngleTolerance || Math.Abs(theta2) > (360.0 - Root.MagneticAngleTolerance)))
            {
                theta -= theta2;
                if ((Math.Abs(theta) < 45.0) || (Math.Abs(theta - 180.0) < 45.0) || (Math.Abs(theta + 180.0) < 45.0))
                    cursorY = (int)((cursorX - cursorX0) * Math.Tan(theta / 180.0 * Math.PI) + cursorY0);
                else
                    cursorX = (int)((cursorY - cursorY0) / Math.Tan(theta / 180.0 * Math.PI) + cursorX0);
                return;
            }
        }

        int TransformXc = int.MinValue;
        int TransformYc = int.MinValue;

        private void Scale(Strokes Sel, Stroke Hover, int Xc, int Yc, int X0, int Y0, int X, int Y)
        {
            if (Xc == int.MinValue || Xc == int.MaxValue)
            {
                if (Sel != null && Sel.Count > 0)
                {
                    Rectangle r = Sel.GetBoundingBox();
                    Xc = (r.Left + r.Right) / 2;
                    Yc = (r.Top + r.Bottom) / 2;
                }
                else if (Hover != null)
                {
                    Rectangle r = Hover.GetBoundingBox();
                    Xc = (r.Left + r.Right) / 2;
                    Yc = (r.Top + r.Bottom) / 2;
                }
                else
                    return;
            }
            double k = Math.Sqrt((X0 - Xc) * (X0 - Xc) + (Y0 - Yc) * (Y0 - Yc));
            k = Math.Sqrt((X - Xc) * (X - Xc) + (Y - Yc) * (Y - Yc)) / k;

            // alpha kept but not usable for the moment : X,Y is current point where as X0 Y0 is prev : k is factor between current and previous mot original
            //    double alpha = Math.Atan2(Y0 - Yc,  X0 - Xc) - Math.Atan2(Y - Yc, X - Xc);
            ScaleRotate(Sel, Hover, Xc, Yc, k, 0.0);
        }

        private void Rotate(Strokes Sel, Stroke Hover, int Xc, int Yc, int X0, int Y0, int X, int Y)
        {
            if (Xc == int.MinValue || Xc == int.MaxValue)
            {
                if (Sel != null && Sel.Count > 0)
                {
                    Rectangle r = Sel.GetBoundingBox();
                    Xc = (r.Left + r.Right) / 2;
                    Yc = (r.Top + r.Bottom) / 2;
                }
                else if (Hover != null)
                {
                    Rectangle r = Hover.GetBoundingBox();
                    Xc = (r.Left + r.Right) / 2;
                    Yc = (r.Top + r.Bottom) / 2;
                }
                else
                    return;
            }
            double alpha = Math.Atan2(Y - Yc, X - Xc) - Math.Atan2(Y0 - Yc, X0 - Xc);
            //double k = Math.Sqrt((X0 - Xc) * (X0 - Xc) + (Y0 - Yc) * (Y0 - Yc));
            //k = Math.Sqrt((X - Xc) * (X - Xc) + (Y - Yc) * (Y - Yc)) / k;

            // alpha kept but not usable for the moment : X,Y is current point where as X0 Y0 is prev : k is factor between current and previous mot original
            //    double alpha = Math.Atan2(Y0 - Yc,  X0 - Xc) - Math.Atan2(Y - Yc, X - Xc);
            ScaleRotate(Sel, Hover, Xc, Yc, 1.0, alpha / Math.PI * 180.0);
        }

        public void ScaleRotate(Strokes Sel, Stroke Hover, int Xc, int Yc, Double k, Double deg, bool applyOnPen = true)
        {
            void ModifyProperties(Stroke s)
            {
                if (s.Info().HasImage)
                {
                    Point p = s.GetPoint(0);
                    Double W, H, rot;
                    IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);
                    s.Info().ImageX = (double)p.X;
                    s.Info().ImageY = (double)p.Y;
                    W = s.Info().ImageW * k;
                    H = s.Info().ImageH * k;
                    s.Info().ImageW = W;
                    s.Info().ImageH = H;
                    rot = s.Info().Rotation + deg;
                    s.Info().Rotation = rot;
                    rot = rot * Math.PI / 180.0;
                    if (s.Info().HasPointList)
                    {
                        int i1 = 0;
                        double d1 = 0;
                        double d2 = s.Info().RepetitionDistance * k;
                        s.Info().RepetitionDistance = d2;
                        ListPoint pts = getEquiPointsFromStroke(s, d2, ref i1, ref d1, -(int)(W * Math.Cos(rot) - H * Math.Sin(rot)) / 2, -(int)(W * Math.Sin(rot) + H * Math.Cos(rot)) / 2, true);
                        StoredPatternPoints[s.Info().PointListIndex].Clear();
                        StoredPatternPoints[s.Info().PointListIndex].AddRange(pts);
                    }
                }
                if (s.Info().HasTextFont)
                {
                    Point p = s.GetPoint(0);
                    if (s.Info().IsTag)
                    {
                        int minX = p.X, maxX=p.X, minY = p.Y, maxY=p.Y;
                        foreach(Point pt in s.GetPoints())
                        {
                            if (pt.X < minX) minX = pt.X;
                            if (pt.Y < minY) minY = pt.Y;
                            if (pt.X > maxX) maxX = pt.X;
                            if (pt.Y > maxY) maxY = pt.Y;
                        }
                        p.X = (int)(minX + .5 * (maxX - minX));
                        p.Y = (int)(minY + .5 * (maxY - minY));
                    }
                    //IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);
                    s.Info().TextX = (double)p.X;
                    s.Info().TextY = (double)p.Y;
                    s.Info().TextFontSize = (s.Info().TextFontSize * k);
                    if(s.Info().HasTextSize)
                    {
                        s.Info().TextWidth = (s.Info().TextWidth * k);
                        s.Info().TextHeight = (s.Info().TextHeight * k);
                    }
                    s.Info().Rotation = s.Info().Rotation + deg;
                }
                if (s.Info().HasArrowStart)
                {
                    //Point p = new Point(s.Info().ArrowStartX,s.Info().ArrowStartY);
                    Double theta;
                    Point p = s.GetPoint(0);
                    Point p1 = s.GetPoint(1);
                    theta = Math.Atan2(p1.Y - p.Y, p1.X - p.X);
                    int i = s.Info().ArrowStartIndex;
                    string fn = s.Info().ArrowStartFile;
                    int l;
                    StoredArrowImages[i].Dispose();
                    double kk = Math.Max(1, s.DrawingAttributes.Width * 0.037795280352161);// code copied from Root.HiMetricToPixel in order to not have rounding;
                    StoredArrowImages[i] = PrepareArrowBitmap(fn, s.DrawingAttributes.Color, s.DrawingAttributes.Transparency, kk, (float)theta, out l);
                    kk = kk / 18.0f;
                    IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);

                    p.Offset((int)Math.Round(-kk * l * Math.Cos(theta)), (int)Math.Round(-kk * l * Math.Sin(theta)));
                    s.Info().ArrowStartX = (int)p.X;
                    s.Info().ArrowStartY = (int)p.Y;
                }
                if (s.Info().HasArrowEnd)
                {
                    //Point p = new Point(s.Info().ArrowEndX,s.Info().ArrowEndY);
                    Double theta;
                    Point p = s.GetPoint(1);
                    Point p1 = s.GetPoint(0);
                    theta = Math.Atan2(p1.Y - p.Y, p1.X - p.X);
                    int i = s.Info().ArrowEndIndex;
                    string fn = s.Info().ArrowEndFile;
                    int l;
                    StoredArrowImages[i].Dispose();
                    double kk = Math.Max(1, s.DrawingAttributes.Width * 0.037795280352161);// code copied from Root.HiMetricToPixel in order to not have rounding;
                    StoredArrowImages[i] = PrepareArrowBitmap(fn, s.DrawingAttributes.Color, s.DrawingAttributes.Transparency, kk, (float)theta, out l);
                    kk = kk / 18.0f;
                    IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);
                    p.Offset((int)Math.Round(-kk * l * Math.Cos(theta)), (int)Math.Round(-kk * l * Math.Sin(theta)));
                    s.Info().ArrowEndX = (int)p.X;
                    s.Info().ArrowEndY = (int)p.Y;
                }
            }
            if (k == 0)
                return;
            Matrix m = new Matrix(1, 0, 0, 1, 0, 0);
            m.Translate(+Xc, +Yc);
            m.Scale((float)k, (float)k);
            m.Rotate((float)deg);
            m.Translate(-Xc, -Yc);
            if (Sel != null && Sel.Count > 0)
            {
                if (double.IsNaN(Sel.GetBoundingBox().Width * k))
                    return;
                Sel.Transform(m, false);
                foreach (Stroke s in Sel)
                {
                    if (applyOnPen)
                        s.DrawingAttributes.Width = (float)(s.DrawingAttributes.Width * k);
                    if (s.Deleted)
                        continue;
                    ModifyProperties(s);
                }
            }
            else if (Hover != null)
            {
                if (double.IsNaN(Hover.GetBoundingBox().Width * k))
                    return;
                if (applyOnPen)
                    Hover.DrawingAttributes.Width = (float)(Hover.DrawingAttributes.Width * k);
                Hover.Transform(m, false);
                ModifyProperties(Hover);
            }
        }
        private void mInkObject_StrokesDeleting(object sender, InkOverlayStrokesDeletingEventArgs e)
        {
            // Store strokes for later undo. They must be stored in 
            // a separate Ink object. 
            Console.WriteLine("deleting ");
        }

        int dbgcpt = 0;
        private Stroke currentStroke = null;
        private int penDownStrokeId = 0;        // the stroke the pen is drawing now, whatever the tool
        private Point moveGrabOffset;           // from the pen to the grabbed (magnetised) point of the moved stroke, in pixels
        private Point moveLastXY;               // where the grabbed point was put last, in ink space
        private int HideMetricCountDown = 0;


        private void IC_Stroke(object sender, InkCollectorStrokeEventArgs e)
        {
            if (e.Cursor.Inverted)
            {
                Console.WriteLine("del");
                e.Cancel = true;
                return;
            }
            Rectangle r = e.Stroke.GetBoundingBox(BoundingBoxMode.PointsOnly);
            bool HitTouch = Math.Max(r.Width, r.Height) < 2 * e.Stroke.DrawingAttributes.Width;    // To take into account PenWidth extension done by GetBoundingBox
            //Console.WriteLine(string.Format("IC_Stroke X0={0} X0=X{1} / Type{2} / Hit{3}", Root.CursorX0, (Root.CursorX0== Root.CursorX)&&(Root.CursorY0 == Root.CursorY), e.Cursor.Tablet.DeviceKind.ToString(),HitTouch));
            movedStroke = null; // reset the moving object
            Root.FingerInAction = false;        // this is done a little before MouseUp ; but it looks like the one from MouseUp is not always done...
            try { if (e.Stroke.Info().IsStroke) e.Stroke.Info().IsStroke = false; } catch { } // the ISSTROKE set for drawin
            // redundant ????
            /*try {
                e.Stroke.Info().FadeAtTicks = DateTime.Now.AddSeconds((float)(e.Stroke.DrawingAttributes.ExtendedProperties[Root.FADING_PEN].Data)).Ticks;
            } catch { };
            */
            if (ZoomCapturing)
            {
                IC.Ink.DeleteStroke(e.Stroke); // the stroke that was just inserted has to be replaced.
                /* //trying to prevent capturing the rectangle but is not working
                Root.UponAllDrawingUpdate = true;
                Root.FormDisplay.timer1_Tick(null, null);
                Root.FormDisplay.Update();
                */
                //#if ((Root.CursorX0 == Int32.MinValue)|| ((Root.CursorX0 == Root.CursorX)&& (Root.CursorY0 == Root.CursorY)))
                if (HitTouch || ((Root.CursorX0 == Root.CursorX) && (Root.CursorY0 == Root.CursorY)))
                    return;
                else
                {
                    ZoomCapturing = false;
                    ZoomCaptured = true;
                }
                SaveStrokes(ZoomSaveStroke);
                Bitmap capt = new Bitmap(Math.Abs(Root.CursorX0 - Root.CursorX), Math.Abs(Root.CursorY0 - Root.CursorY));
                using (Graphics g = Graphics.FromImage(capt))
                {
                    Point p = PointToScreen(new Point(Math.Min(Root.CursorX0, Root.CursorX), Math.Min(Root.CursorY0, Root.CursorY)));
                    Size sz = new Size(capt.Width, capt.Height);
                    g.CopyFromScreen(p, Point.Empty, sz);
                    try { ClipartsDlg.Originals.Remove(Path.GetTempPath().Replace("\\","/")+"_ZoomClip"); } catch { }
                    ClipartsDlg.Originals.Add(Path.GetTempPath().Replace("\\", "/") + "_ZoomClip", capt);
                    IC.Ink.Strokes.Clear();
                    Stroke st;
                    if (Root.WindowRect.Width > 0)
                    {
                        st = AddImageStroke(0, 0, Width, Height, Path.GetTempPath().Replace("\\", "/") + "_ZoomClip", Filling.NoFrame);
                    }
                    else
                    {
                        Screen scr = Screen.FromPoint(MousePosition);
                        st = AddImageStroke(scr.Bounds.Left, scr.Bounds.Top, scr.Bounds.Right, scr.Bounds.Bottom, Path.GetTempPath().Replace("\\", "/") + "_ZoomClip", Filling.NoFrame);
                    }
                    st.Info().Clear(Root.FADING_PEN);;  // if the pen was fading we need to remove that 
                    //if (Root.CanvasCursor == 1)
                    SetPenTipCursor();
                }

                return;
            }
            else if (Root.ToolSelected == Tools.Hand)
            {
                Console.WriteLine("Hand");
                //Stroke st = e.Stroke;// IC.Ink.Strokes[IC.Ink.Strokes.Count-1];
                Stroke st = e.Stroke;// IC.Ink.Strokes[IC.Ink.Strokes.Count-1];
                try
                {
                    //if (e.Stroke.GetPoint(0).Equals(e.Stroke.GetPoint(1)) || e.Stroke.GetPoint(0).Equals(e.Stroke.GetPoint(2)))
                    //    st.SetPoints(st.GetPoints(1, st.GetPoints().Length - 1));
                    if (e.Stroke.GetPoints().Length >= 3)
                        if (e.Stroke.GetPoint(0).Equals(e.Stroke.GetPoint(2)))
                            st.SetPoint(0, e.Stroke.GetPoint(1));
                } catch { }
                setStrokeProperties(ref st, Root.FilledSelected);
                if (st.Info().IsFading)
                    FadingList.Add(st);
            }
            else if (Root.ToolSelected == Tools.PatternLine && Pattern.Step == PatternLineTool.GetStroke) // the stroke the images follow: ready for a new one
                Pattern.Finish(this, Root, e.Stroke);
            else
            {
                //#if (Root.CursorX0 == Int32.MinValue) // process when clicking touchscreen with just a short press;
                if (HitTouch) // process when clicking touchscreen with just a short press;
                {
                    Point p = System.Windows.Forms.Cursor.Position;
                    p = Root.FormDisplay.PointToClient(p);
                    Root.CursorX = p.X;
                    Root.CursorY = p.Y;
                }
                if (Root.LassoMode)
                {
                    Point[] pts = e.Stroke.GetPoints();
                    if (pts.Length >= 3)
                    {
                        InprogressSelection = IC.Ink.HitTest(pts, Root.LassoPercent, out _);
                        InprogressSelection.Remove(e.Stroke);
                    }
                    Console.WriteLine("Lasso capt " + InprogressSelection?.Count.ToString() ?? "0");
                }
                IC.Ink.DeleteStroke(e.Stroke); // the stroke that was just inserted has to be replaced.

                //#if ((Root.ToolSelected == Tools.Line) && (Root.CursorX0 != Int32.MinValue))
                ShapeTool shape = ShapeTool.For(Root.ToolSelected);
                if (shape != null && !HitTouch)   // line, rectangle, oval, arrows
                    shape.Commit(this, Root.ToolSelected, Root.CursorX0, Root.CursorY0, Root.CursorX, Root.CursorY,
                                 ShapeTool.IsAlternateButton(CurrentMouseButton), Root.FilledSelected);
                else if (Root.ToolSelected == Tools.ClipArt || (Root.ToolSelected == Tools.PatternLine && Pattern.Step == PatternLineTool.GetSize))
                    ClipArtTool.Commit(this, Root, HitTouch, ShapeTool.IsAlternateButton(CurrentMouseButton));
                else if (Root.ToolSelected == Tools.PatternLine && Pattern.Step == PatternLineTool.GetDistance)
                    Pattern.TakeDistance(this, Root);
                else if (Root.ToolSelected == Tools.NumberTag)
                    TextTool.PlaceNumberTag(this, Root, Root.CursorX, Root.CursorY);
                else if (Root.ToolSelected == Tools.Edit) // Edit
                {
                    float pos;
                    Stroke minStroke;
                    if (NearestStroke(new Point(Root.CursorX, Root.CursorY), true, out minStroke, out pos, false, false) <= 1 + Root.PixelToHiMetric(Root.MinMagneticRadius() / (Root.MagneticRadius >= 0 ^ ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) ? 1 : 10)))
                    {
                        if (minStroke.Info().HasText)
                        {
                            ModifyTextInStroke(minStroke, minStroke.Info().Text, Root.TextDlgHiddenOpacity <= 1.0 && Root.TextDlgHiddenModify);
                            SelectTool(Tools.Hand, Filling.Empty); // Good Idea ????
                            ComputeTextBoxSize(ref minStroke);

                        }
                        else
                        {
                            AllowInteractions(true);
                            DrawingAttributes da = minStroke.DrawingAttributes.Clone();
                            int fil = getStrokeProperties(minStroke);
                            if (PenModifyDlg.ModifyPenAndFilling(ref da, ref fil))
                            {
                                minStroke.DrawingAttributes = da;
                                setStrokeProperties(ref minStroke, fil);
                            }
                            if (minStroke.Info().HasArrowStart)
                            {
                                ArrowSelDlg dlg = new ArrowSelDlg(Root);
                                dlg.Initialize(minStroke);
                                dlg.ShowDialog();
                            }
                            AllowInteractions(false);
                        }
                    }
                }
                else if (TextTool.Handles(Root.ToolSelected))  // new text
                    TextTool.PlaceText(this, Root, Root.CursorX, Root.CursorY, Root.ToolSelected);
                else if ((Root.ToolSelected == Tools.Move) || (Root.ToolSelected == Tools.Copy))// Move : do Nothing
                    movedStroke = null;
                else if (Root.ToolSelected == Tools.Poly && Poly.Accepts(HitTouch, Root.CursorX, Root.CursorY, Root.MinMagneticRadius()))
                    Poly.Click(this, Root.CursorX0, Root.CursorY0, Root.CursorX, Root.CursorY, Root.FilledSelected, Root.MinMagneticRadius());
            }
            if (!Root.LassoMode && !Root.FormCollection.ZoomCapturing)
                SaveUndoStrokes();
            Root.UponAllDrawingUpdate = true;
            /*Root.FormDisplay.ClearCanvus();
            Root.FormDisplay.DrawStrokes();
            Root.FormDisplay.DrawButtons(true);
            Root.FormDisplay.UpdateFormDisplay(true);*/

            // reset the CursorX0/Y0 : this seems to introduce a wrong interim drawing
            //CurrentMouseButton = MouseButtons.None;
            Root.CursorX0 = Int32.MinValue;
            Root.CursorY0 = Int32.MinValue;
            bool redefineScale = ((CurrentMouseButton == MouseButtons.Right) || ((int)CurrentMouseButton == 2)); // right button pressed
            if (Root.MeasureWhileDrawing)
            {
                if (redefineScale &&
                    (Root.ToolSelected == Tools.Hand || Root.ToolSelected == Tools.Line ||
                     Root.ToolSelected == Tools.StartArrow || Root.ToolSelected == Tools.EndArrow)
                    )
                {
                    Double l = StrokeLength(IC.Ink.Strokes[IC.Ink.Strokes.Count - 1]);
                    Double f = ConvertMeasureLength(l);
                    string st;
                    Double g;
                    while (true)
                    {
                        st = string.Format(MeasureNumberFormat, "{0:N}", f);
                        AllowInteractions(true);
                        st = Root.InputBox(Root.Local.ReScalePrompt + " (" + Root.Measure2Unit + ")", Theme.AppName, st);
                        AllowInteractions(false);
                        if (st == "")
                            break;
                        if (Double.TryParse(st.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out g))
                        {
                            Measure2Scale *= g / f;
                            Root.Measure2Scale = Measure2Scale;
                            break;
                        }

                    }
                    MetricToolTip.Show(MeasureStroke(IC.Ink.Strokes[IC.Ink.Strokes.Count - 1]), this, Root.CursorX, Root.CursorY - 80);
                }
            }
            HideMetricCountDown = 3000 / tiSlide.Interval; // in case we do not get through IC_stroke

            currentStroke = null;
            IC.Selection.Clear();
            Console.WriteLine(" ------------------ " + (dbgcpt++).ToString());
        }

        private List<Point> getEquiPointsFromStroke(Stroke stk, double dist, ref int Start, ref double Remain, int Xoff = 0, int Yoff = 0, bool ConvertInkSpaceToPixel = true)
        // remain indicates how much length remains previous extractions at position Start, updated to match new array
        {
            List<Point> o = new List<Point>();
            Point[] pts = stk.GetPoints(Start, stk.PacketCount - Start);        // hope that PacketCount==
            int i = 1;
            double x, y, p;
            while (i < pts.Length)
            {
                x = pts[i].X - pts[i - 1].X;
                y = pts[i].Y - pts[i - 1].Y;
                double d = Math.Sqrt(x * x + y * y);
                p = Remain - d;
                //Console.WriteLine("*** {0} = {1} % {2} == {3}", Remain, d, dist,"");
                while (p < 0) // the new point(s) is on latest segment
                {
                    double k = Remain / d;
                    Point pt = new Point() { X = (int)(pts[i].X + x * (k - 1)), Y = (int)(pts[i].Y + y * (k - 1)) };
                    x = pts[i].X - pt.X;
                    y = pts[i].Y - pt.Y;
                    d = Math.Sqrt(x * x + y * y);
                    Remain = dist;
                    p = Remain - d;
                    //Point pt = new Point(pts[i].X, pts[i].Y);
                    //Console.Write(pts[i - 1]); Console.Write(pts[i]); Console.Write(pt);
                    //Console.WriteLine(" - {0} - {1}", Remain, p);
                    if (ConvertInkSpaceToPixel)
                        IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                    pt.X += Xoff;
                    pt.Y += Yoff;
                    o.Add(pt);
                    //p += dist;
                }
                Remain = p; // for next Loop
                //Console.WriteLine("* {0}", Remain);
                i++;
            }
            Start += pts.Length - 1;
            Console.WriteLine(Remain.ToString() + "*");
            return o;
        }


        public void ComputeTextBoxSize(ref Stroke st)
        {
            System.Drawing.StringFormat stf = new System.Drawing.StringFormat(System.Drawing.StringFormatFlags.NoClip);
            stf.Alignment = st.Info().TextHAlign;
            stf.LineAlignment = st.Info().TextVAlign;
            SizeF layoutSize = new SizeF(2000.0F, 2000.0F);
            layoutSize = Root.FormDisplay.gOneStrokeCanvus.MeasureString(st.Info().Text,
                            new Font(st.Info().TextFont, (float)st.Info().TextFontSize,
                            (System.Drawing.FontStyle)(int)st.Info().TextFontStyle), layoutSize, stf);
            st.Info().TextWidth = (double)layoutSize.Width;
            st.Info().TextHeight = (double)layoutSize.Height;
            if (!st.Info().IsTag)
            {
                Point pt = new Point((int)st.Info().TextX, (int)st.Info().TextY);
                //IC.Renderer.PixelToInkSpace(IC.Handle, ref pt);
                Point pt2 = new Point((int)layoutSize.Width, (int)layoutSize.Height);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt2);
                if (stf.Alignment == StringAlignment.Near) //align Left
                    st.SetPoints(new Point[] { pt, new Point((int)(pt.X+pt2.X / 2),pt.Y+0), new Point((int)(pt.X+pt2.X),pt.Y+0),
                                               new Point((int)(pt.X+pt2.X),(int)(pt.Y+pt2.Y/2)),new Point((int)(pt.X+pt2.X),(int)(pt.Y+pt2.Y)),
                                               new Point((int)(pt.X+pt2.X/2),(int)(pt.Y+pt2.Y)),new Point((int)(pt.X+0),(int)(pt.Y+pt2.Y)),
                                               new Point((int)(pt.X+0),(int)(pt.Y+pt2.Y/2)),pt });
                else //align right
                    st.SetPoints(new Point[] { pt, new Point((int)(pt.X-pt2.X / 2),pt.Y+0), new Point((int)(pt.X-pt2.X),pt.Y+0),
                                               new Point((int)(pt.X-pt2.X),(int)(pt.Y+pt2.Y/2)),new Point((int)(pt.X-pt2.X),(int)(pt.Y+pt2.Y)),
                                               new Point((int)(pt.X-pt2.X/2),(int)(pt.Y+pt2.Y)),new Point((int)(pt.X-0),(int)(pt.Y+pt2.Y)),
                                               new Point((int)(pt.X-0),(int)(pt.Y+pt2.Y/2)),pt });
                if (st.Info().HasRotation)
                {
                    double d = st.Info().Rotation;
                    st.Info().Rotation = 0.0;
                    ScaleRotate(null, st, pt.X, pt.Y, 1.0, d);
                }
            }
        }

        /// <summary>Records the present strokes as an undo step.</summary>
        private void SaveUndoStrokes()
        {
            Document.Checkpoint();
        }
        Stroke movedStroke = null;


        private void IC_CursorDown(object sender, InkCollectorCursorDownEventArgs e)
        {
            Console.WriteLine("CursorDown :" + e.Cursor.Tablet.DeviceKind.ToString());
            if (e.Cursor.Inverted)
            {
                Console.WriteLine("!!!del");
                return;
            }
            if (ZoomCapturing)
            {
                e.Stroke.Info().IsHidden = true; // we set the ISTROKE_GUID in order to draw the inprogress as a line
                e.Stroke.DrawingAttributes.Color = Color.Purple;
                e.Stroke.DrawingAttributes.Transparency = 0;
                e.Stroke.DrawingAttributes.Width = Root.PixelToHiMetric(1);
            }
            else if (Root.ToolSelected == Tools.Hand)
                e.Stroke.Info().IsStroke = true; // we set the ISTROKE_GUID in order to draw the inprogress as a line
            else
                e.Stroke.Info().IsHidden = true; // Others should be hidden.

            penDownStrokeId = e.Stroke.Id;

            if (Root.LassoMode)
            {
                e.Stroke.Info().IsLasso = true;
                //ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection);
                //Console.WriteLine("StrokesSel " + StrokesSelection.Count.ToString());
            }

            if (!Root.InkVisible && Root.Snapping <= 0 && !(Root.LassoMode || ZoomCapturing || Root.EraserMode))
            {
                Root.SetInkVisible(true);
            }

            //Root.FormDisplay.ClearCanvus(Root.FormDisplay.gOneStrokeCanvus);
            //Root.FormDisplay.DrawStrokes(Root.FormDisplay.gOneStrokeCanvus);
            //Root.FormDisplay.DrawButtons(Root.FormDisplay.gOneStrokeCanvus, false);
            if (Root.ToolSelected != Tools.Hand)
            {
                Point p;
                try
                {
                    if (e.Stroke.BezierPoints.Length > 0)
                    {
                        p = e.Stroke.BezierPoints[0];
                        IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);
                    }
                    else
                    {
                        //throw new System.ApplicationException("Empty Stroke");
                        p = System.Windows.Forms.Cursor.Position;
                        p = Root.FormDisplay.PointToClient(p);
                    }
                }
                catch
                {
                    p = System.Windows.Forms.Cursor.Position;
                    p = Root.FormDisplay.PointToClient(p);
                }
                Root.CursorX = p.X;
                Root.CursorY = p.Y;
            }

            if (Root.EraserMode) // we are deleting the nearest object for clicking...
            {
                e.Stroke.Info().IsDeletion = true;
                float pos;
                Stroke minStroke;
                if (NearestStroke(new Point(Root.CursorX, Root.CursorY), true, out minStroke, out pos, false, false) < 1 + Root.PixelToHiMetric(Root.MinMagneticRadius() / (Root.MagneticRadius >= 0 ^ ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) ? 1 : 10)))
                {
                    try
                    {
                        if (minStroke.Info().HasAnimationFrame)
                            Animations.Remove(minStroke.Info().AnimationFrame);
                    }
                    catch { };
                    IC.Ink.DeleteStroke(minStroke);
                }
            }
            else if (Root.ToolSelected == Tools.PatternLine && Pattern.Step == PatternLineTool.GetStroke) // now drawing the stroke the images follow
                Pattern.StartLine(e.Stroke);

            switch (Root.ToolSelected)
            {
                case Tools.Hand:
                case Tools.Line:
                case Tools.Poly:
                case Tools.Rect:
                case Tools.Oval:
                case Tools.StartArrow:
                case Tools.EndArrow:
                    currentStroke = e.Stroke;
                    break;
            }

        }

        private Stroke SavHoveredForSelection;

        float ZoomScreenRatio;

        private void IC_MouseDown(object sender, CancelMouseEventArgs e)
        {
            Console.WriteLine("MouseDown");
            CurrentMouseButton = e.Button;
            Screen scr = Screen.FromPoint(e.Location);
            ZoomScreenRatio = (float)(scr.Bounds.Width) / scr.Bounds.Height;
            if (gpSubTools.Visible && (int)(Btn_SubToolPin.Tag) != 1)
            {
                gpSubTools.Visible = false;
                Root.UponAllDrawingUpdate = true;
            }
            if (Root.gpPenWidthVisible)
            {
                Root.gpPenWidthVisible = false;
                Root.UponSubPanelUpdate = true;
            }
            if (Root.LassoMode)     // in MouseDown to get it also on short press;
            {
                ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection);
                //Console.WriteLine("StrokesSel " + StrokesSelection.Count.ToString());
            }

            Root.FingerInAction = true;

            if (Root.Snapping == 1)
            {
                Root.SnappingX = e.X;
                Root.SnappingY = e.Y;
                Root.SnappingRect = new Rectangle(e.X, e.Y, 0, 0);
                Root.Snapping = 2;
                Root.SnappingTime = DateTime.UtcNow;
            }

            /*if (!Root.InkVisible && Root.Snapping <= 0)
            {
                Root.SetInkVisible(true);
            }*/

            LasteXY.X = e.X;
            LasteXY.Y = e.Y;
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref LasteXY);
            if (Root.ToolSelected == Tools.Poly && Poly.Started)
            {
                Root.CursorX0 = Poly.LastX;
                Root.CursorY0 = Poly.LastY;
            }
            else
            {
                Root.CursorX0 = e.X;
                Root.CursorY0 = e.Y;
            }
            if (Root.ToolSelected != Tools.Hand && !Root.LassoMode)
                MagneticEffect(Root.CursorX0 - 1, Root.CursorY0, ref Root.CursorX0, ref Root.CursorY0, Root.MagneticRadius > 0); // analysis of magnetic will be done within the function
            moveGrabOffset = new Point(Root.CursorX0 - e.X, Root.CursorY0 - e.Y);
            moveLastXY = new Point(Root.CursorX0, Root.CursorY0);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref moveLastXY);
            if (Root.InkVisible)
            {
                Root.CursorX = Root.CursorX0;
                Root.CursorY = Root.CursorY0;
            }

            if (Root.LassoMode && IC.Ink.Strokes.Count > 0)
                AppendToSelection = ((int)e.Button == 1) || (e.Button == MouseButtons.Left);

            SavHoveredForSelection = Root.LassoMode ? Root.StrokeHovered : null;

            if (Root.ToolSelected == Tools.Move || Root.ToolSelected == Tools.Copy || Root.ToolSelected == Tools.Scale || Root.ToolSelected == Tools.Rotate)  // Scale & Rotate here to init movedStroke
            {
                float pos;
                Guid[] arrows_guids = { Root.ARROWSTART_GUID, Root.ARROWEND_GUID };
                if (StrokesSelection.Count > 0)
                {
                    movedStroke = null;
                    //Console.WriteLine("## " + StrokesSelection.Count.ToString() + " / " + IC.Ink.Strokes.Count.ToString());
                    if ((Root.ToolSelected == Tools.Copy && (((int)e.Button == 1) || (e.Button == MouseButtons.Left))) ||
                        (Root.ToolSelected == Tools.Move && (((int)e.Button == 2) || (e.Button == MouseButtons.Right))))
                    {
                        foreach (Stroke s in StrokesSelection) // to ensure no deleted strokes
                            try
                            {
                                float f = s.DrawingAttributes.Width;
                            }
                            catch
                            {
                                StrokesSelection.Remove(s);
                            }
                        Stroke[] lst = new Stroke[StrokesSelection.Count];
                        for (int i = 0; i < StrokesSelection.Count; i++)
                        {
                            //lst[i] = Root.FormCollection.IC.Ink.CreateStroke(StrokesSelection[i].GetPoints());
                            TabletPropertyDescriptionCollection properties = new TabletPropertyDescriptionCollection();
                            foreach (Guid property in StrokesSelection[i].PacketDescription)
                                properties.Add(new TabletPropertyDescription(property, StrokesSelection[i].GetPacketDescriptionPropertyMetrics(property)));
                            lst[i] = Root.FormCollection.IC.Ink.CreateStroke(StrokesSelection[i].GetPacketData(), properties);
                            //lst[i] = Root.FormCollection.IC.Ink.CreateStroke(StrokesSelection[i].GetPoints());

                            lst[i].DrawingAttributes = StrokesSelection[i].DrawingAttributes.Clone();
                            foreach (ExtendedProperty prop in StrokesSelection[i].ExtendedProperties)
                            {
                                if (prop.Id == Root.LISTOFPOINTS_GUID)
                                {
                                    StoredPatternPoints.Add(new ListPoint(StoredPatternPoints[(int)prop.Data]));
                                    lst[i].ExtendedProperties.Add(prop.Id, StoredPatternPoints.Count - 1);
                                }
                                else if (arrows_guids.Contains(prop.Id))
                                {
                                    StoredArrowImages.Add(new Bitmap(StoredArrowImages[(int)prop.Data]));
                                    lst[i].ExtendedProperties.Add(prop.Id, StoredArrowImages.Count - 1);
                                }
                                else
                                    lst[i].ExtendedProperties.Add(prop.Id, prop.Data);
                            }
                            Root.FormCollection.IC.Ink.Strokes.Add(lst[i]);
                        }
                        StrokesSelection.Clear();
                        for (int i = 0; i < lst.Length; i++)
                        {
                            StrokesSelection.Add(lst[i]);
                        }
                    }
                    //Console.WriteLine("$$ " + StrokesSelection.Count.ToString() + " / " + IC.Ink.Strokes.Count.ToString());
                }
                else if (NearestStroke(new Point(Root.CursorX, Root.CursorY), true, out movedStroke, out pos, false, true) > 1 + Root.PixelToHiMetric(Root.MinMagneticRadius() / (Root.MagneticRadius >= 0 ^ ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) ? 1 : 10))) //not hovering a stroke
                    movedStroke = null;
                else if (Root.ToolSelected == Tools.Copy)
                {
                    Stroke copied = movedStroke;
                    //movedStroke = Root.FormCollection.IC.Ink.CreateStroke(copied.GetPoints());
                    TabletPropertyDescriptionCollection properties = new TabletPropertyDescriptionCollection();
                    foreach (Guid property in copied.PacketDescription)
                        properties.Add(new TabletPropertyDescription(property, copied.GetPacketDescriptionPropertyMetrics(property)));
                    movedStroke = Root.FormCollection.IC.Ink.CreateStroke(copied.GetPacketData(), properties);
                    movedStroke.DrawingAttributes = copied.DrawingAttributes.Clone();
                    foreach (ExtendedProperty prop in copied.ExtendedProperties)
                    {
                        if (prop.Id == Root.LISTOFPOINTS_GUID)
                        {
                            StoredPatternPoints.Add(new ListPoint(StoredPatternPoints[(int)prop.Data]));
                            movedStroke.ExtendedProperties.Add(prop.Id, StoredPatternPoints.Count - 1);
                        }
                        else if (arrows_guids.Contains(prop.Id))
                        {
                            StoredArrowImages.Add(new Bitmap(StoredArrowImages[(int)prop.Data]));
                            movedStroke.ExtendedProperties.Add(prop.Id, StoredArrowImages.Count - 1);
                        }
                        else
                            movedStroke.ExtendedProperties.Add(prop.Id, prop.Data);
                    }
                    Root.FormCollection.IC.Ink.Strokes.Add(movedStroke);
                }
            }
            if (!(Root.EraserMode || Root.ToolSelected == Tools.Edit || Root.ToolSelected == Tools.Move || Root.ToolSelected == Tools.Copy || Root.LassoMode))
                MetricToolTip.Hide(this);

        }


        public Point LasteXY;
        private long lastHintDraw;

        private void IC_MouseMove(object sender, CancelMouseEventArgs e)
        {
            float pos;
            //Console.WriteLine("MouseMove");
            if ((Math.Abs(Root.SnappingX - e.X) < 5 && Math.Abs(Root.SnappingY - e.Y) < 5 
                && (DateTime.UtcNow - Root.SnappingTime).TotalSeconds >= Root.LongClickTime))
            {
                IC_MouseUp(null, e);
            }

                if (!Focused && Root.WindowRect.Width > 0 && !Root.AltTabPointer)
            {
                Focus();
                AltTabActivate();
                //Root.UnPointer();
                //Root.FormDisplay.DrawBorder(true);
            }

            if (Root.ColorPickerMode)
            {
                using (Bitmap bmp = new Bitmap(1, 1))
                    try
                    {
                        Point p = new Point(MousePosition.X, MousePosition.Y);
                        Graphics.FromImage(bmp).CopyFromScreen(p, Point.Empty, new Size(1, 1));
                        Root.PickupColor = bmp.GetPixel(0, 0);
                        try
                        {
                            if (this.Cursor?.Tag != null && (int)this.Cursor?.Tag == 2)
                                this.Cursor?.Dispose();
                        }
                        catch { }
                        this.Cursor = CreateCursorFromBitmap(buildColorPicker(Root.PickupColor, Root.PickupTransparency));
                    }
                    catch { }
            }

            Root.StrokeHovered = null;
            if (e.Button == MouseButtons.None)
            {
                if (Root.ToolSelected == Tools.txtLeftAligned || Root.ToolSelected == Tools.txtRightAligned)
                {
                    Stroke ms;
                    float pos1;
                    if ((Control.ModifierKeys & Keys.Control) != Keys.None
                        && NearestStroke(new Point(e.X, e.Y), true, out ms, out pos1, false, false) < 1 + Root.PixelToHiMetric(Root.MinMagneticRadius() / (Root.MagneticRadius >= 0 ^ ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) ? 1 : 10))
                        && ms.PacketCount >= 2)
                    {
                        Root.StrokeHovered = ms;
                        int i = (int)Math.Floor(pos1);
                        if (i == ms.PacketCount - 1)
                            i--;
                        Point p = ms.GetPoint(i);
                        Point p1 = ms.GetPoint(i + 1);
                        TextTheta = (ms.PacketCount == 2 ? 180.0 : 0.0) + Math.Atan2(p1.Y - p.Y, p1.X - p.X) * 180.0 / Math.PI; // it looks like the arrrow is generated in the reversed order.
                        if (TextTheta >= 91.0 && TextTheta < 270.0)  // to prevent text upside down
                            TextTheta -= 180.0;
                    }
                    else
                    {
                        Root.StrokeHovered = null;
                        TextTheta = 0;
                    }
                }
                else if (Root.EraserMode || Root.ToolSelected == Tools.Edit || Root.ToolSelected == Tools.Move || Root.ToolSelected == Tools.Copy || Root.LassoMode
                         || Root.ToolSelected == Tools.Scale || Root.ToolSelected == Tools.Rotate)
                {
                    if (NearestStroke(new Point(e.X, e.Y), true, out Root.StrokeHovered, out pos, false) > 1 + Root.PixelToHiMetric(Root.MinMagneticRadius() / (Root.MagneticRadius >= 0 ^ ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) ? 1 : 10)))
                    {
                        Root.StrokeHovered = null;
                        SavHoveredForSelection = null;
                        MetricToolTip.Hide(this);
                        return;
                    }
                    else if (Root.StrokeHovered?.Id != SavHoveredForSelection?.Id) // I do not know why comparing Objects is not good
                    {
                        if (Root.MeasureEnabled)
                            MetricToolTip.Show(MeasureStroke(Root.StrokeHovered)
                                               + (Root.LassoMode ? ("\n" + MeasureAllStrokes(StrokesSelection, InprogressSelection, Root.StrokeHovered)) : ""), this, e.Location.X, e.Location.Y - 80);
                        return;
                    }
                    else
                    {
                        //Console.WriteLine("{0} vs. {1}",Root.StrokeHovered?.Id,SavHoveredForSelection?.Id);
                        Root.StrokeHovered = null;
                        MetricToolTip.Hide(this);
                        return;
                    }
                }
                else
                {
                    if (!Root.MeasureWhileDrawing)
                        MetricToolTip.Hide(this);
                    return;
                }
            }

            //MetricToolTip.Hide(this);
            //Console.WriteLine("Cursor {0},{1} - {2}", e.X, e.Y, e.Button);
            Root.CursorX = e.X;
            Root.CursorY = e.Y;
            if (ZoomCapturing)
            {
                if (Root.WindowRect.Width > 0)
                    Root.CursorY = (int)(Root.CursorY0 + (Root.CursorX - Root.CursorX0) / (1.0 * Width / Height) * Math.Sign(Root.CursorY - Root.CursorY0) * Math.Sign(Root.CursorX - Root.CursorX0));
                else
                    Root.CursorY = (int)(Root.CursorY0 + (Root.CursorX - Root.CursorX0) / ZoomScreenRatio * Math.Sign(Root.CursorY - Root.CursorY0) * Math.Sign(Root.CursorX - Root.CursorX0));
            }
            else if (Root.ToolSelected != Tools.Hand)
                MagneticEffect(Root.CursorX0, Root.CursorY0, ref Root.CursorX, ref Root.CursorY, Root.ToolSelected > Tools.Hand && Root.MagneticRadius > 0);

            /*if (LasteXY.X == 0 && LasteXY.Y == 0)
            {
                LasteXY.X = e.X;
                LasteXY.Y = e.Y;
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref LasteXY);
            }*/

            Point currentxy = new Point(e.X, e.Y);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref currentxy);

            if (Root.Snapping == 2)
            {
                int left = Math.Min(Root.SnappingX, e.X);
                int top = Math.Min(Root.SnappingY, e.Y);
                int width = Math.Abs(Root.SnappingX - e.X);
                int height = Math.Abs(Root.SnappingY - e.Y);
                Root.SnappingRect = new Rectangle(left, top, width, height);

                if (LasteXY != currentxy)
                    Root.MouseMovedUnderSnapshotDragging = true;
            }
            else if (Root.PanMode && Root.FingerInAction)
            {
                Root.Pan(currentxy.X - LasteXY.X, currentxy.Y - LasteXY.Y);
            }
            else if ((Root.ToolSelected == Tools.Move) || (Root.ToolSelected == Tools.Copy))
            {
                if (StrokesSelection.Count > 0)
                {
                    try
                    {
                        StrokesSelection.Move(currentxy.X - LasteXY.X, currentxy.Y - LasteXY.Y);
                        foreach (Stroke st in StrokesSelection)
                            MoveStrokeAndProperties(st, currentxy.X - LasteXY.X, currentxy.Y - LasteXY.Y, false);
                    } catch { }
                    Root.FormDisplay.ClearCanvus();
                    Root.FormDisplay.DrawStrokes();
                    Root.FormDisplay.UpdateFormDisplay(true);
                }
                else if (movedStroke != null)
                {
                    // the grabbed point follows the pen and is attracted like the end of a line: by the other strokes
                    // and by the magnetic angles from where it started (same Ctrl / Shift rules)
                    int gx = e.X + moveGrabOffset.X, gy = e.Y + moveGrabOffset.Y;
                    int movedId = movedStroke.Id;
                    MagneticEffect(Root.CursorX0, Root.CursorY0, ref gx, ref gy, Root.MagneticRadius > 0,
                                   s => s.Id == movedId || s.Id == penDownStrokeId);
                    Point grabbed = new Point(gx, gy);
                    IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref grabbed);
                    MoveStrokeAndProperties(movedStroke, grabbed.X - moveLastXY.X, grabbed.Y - moveLastXY.Y, true);
                    moveLastXY = grabbed;

                    Root.FormDisplay.ClearCanvus();
                    Root.FormDisplay.DrawStrokes();
                    Root.FormDisplay.UpdateFormDisplay(true);
                }
            }

            if (Root.ToolSelected == Tools.Scale && TransformXc != int.MinValue && (((int)e.Button == 1) || (e.Button == MouseButtons.Left)))
            {
                //Console.WriteLine(String.Format("{0}.{1}   {2}.{3}   {4}.{5}", TransformXc, TransformYc, LasteXY.X, LasteXY.Y, currentxy.X, currentxy.Y));
                Scale(StrokesSelection, movedStroke, TransformXc, TransformYc, LasteXY.X, LasteXY.Y, currentxy.X, currentxy.Y);
                Root.UponAllDrawingUpdate = true;
            }
            if (Root.ToolSelected == Tools.Rotate && TransformXc != int.MinValue && (((int)e.Button == 1) || (e.Button == MouseButtons.Left)))
            {
                //Console.WriteLine(String.Format("{0}.{1}   {2}.{3}   {4}.{5}", TransformXc, TransformYc, LasteXY.X, LasteXY.Y, currentxy.X, currentxy.Y));
                Rotate(StrokesSelection, movedStroke, TransformXc, TransformYc, LasteXY.X, LasteXY.Y, currentxy.X, currentxy.Y);
                Root.UponAllDrawingUpdate = true;
            }

            if (currentStroke != null && Root.MeasureEnabled && Root.MeasureWhileDrawing)
            {
                if ((DateTime.Now.Ticks - lastHintDraw) > (200 * 10000))
                {
                    string str = "?????";
                    Double dx = Root.CursorX0 == int.MinValue ? 0 : ConvertMeasureLength(Math.Abs(Root.PixelToHiMetric(Root.CursorX - Root.CursorX0)));
                    Double dy = Root.CursorY0 == int.MinValue ? 0 : ConvertMeasureLength(Math.Abs(Root.PixelToHiMetric(Root.CursorY - Root.CursorY0)));

                    switch (Root.ToolSelected)
                    {
                        case Tools.Hand:
                            str = string.Format(MeasureNumberFormat, Root.Local.FormatLength,
                                                ConvertMeasureLength(StrokeLength(currentStroke)), Root.Measure2Unit);
                            break;
                        case Tools.Line:
                        case Tools.EndArrow:
                        case Tools.StartArrow:
                            str = string.Format(MeasureNumberFormat, Root.Local.FormatLength,
                                                Math.Sqrt(dx * dx + dy * dy), Root.Measure2Unit);
                            break;
                        case Tools.Rect:
                            str = string.Format(MeasureNumberFormat, Root.Local.FormatRectSize, dx, dy, Root.Measure2Unit);
                            break;
                        case Tools.Oval:
                            str = string.Format(MeasureNumberFormat, Root.Local.FormatEllipseSize, dx, dy, Root.Measure2Unit);
                            break;
                        case Tools.Poly:
                            str = string.Format(MeasureNumberFormat, Root.Local.FormatLength,
                                                ConvertMeasureLength(StrokeLength(Poly.InProgress)) + Math.Sqrt(dx * dx + dy * dy), Root.Measure2Unit);
                            break;
                    }

                    MetricToolTip.Show(str, this, e.X, e.Y - 80);
                    lastHintDraw = DateTime.Now.Ticks;
                }
            }
            HideMetricCountDown = 3000 / tiSlide.Interval;

            LasteXY = currentxy;
        }

        private void IC_MouseUp(object sender, CancelMouseEventArgs e)
        {
            Console.WriteLine("MouseUp");
            Root.FingerInAction = false;
            if (Root.ColorPickerMode)
                StartStopPickUpColor(2);
            if (Root.Snapping == 2)
            {
                int left, top, width, height;
                
                width = Math.Abs(Root.SnappingX - e.X);
                height = Math.Abs(Root.SnappingY - e.Y);
                if ((e.Button == MouseButtons.Right || (int)e.Button == 2) ||
                    (width < 5 && height < 5 && (DateTime.UtcNow - Root.SnappingTime).TotalSeconds >= Root.LongClickTime)) // equiv click droit
                {
                    Console.WriteLine("Snap sub window");               
                    GetCursorPos(out POINT absPos);
                    IntPtr hwndBelow = getWindowBelowAtPos(this.Handle,absPos.X, absPos.Y); // ??? Probl
                    //GetWindowRect(hwndBelow, out RECT rectBelow);
                    DwmGetWindowAttribute(hwndBelow, 9, out RECT rectBelow, Marshal.SizeOf(typeof(RECT)));
                    Point relPos = this.PointToClient(new Point(rectBelow.Left,rectBelow.Top));
                    left = relPos.X;
                    top = relPos.Y;
                    width = rectBelow.Right - rectBelow.Left;
                    height = rectBelow.Bottom - rectBelow.Top;
                }
                else
                {
                    Console.WriteLine("Standard Snap");
                    left = Math.Min(Root.SnappingX, e.X);
                    top = Math.Min(Root.SnappingY, e.Y);
                    width = Math.Abs(Root.SnappingX - e.X);
                    height = Math.Abs(Root.SnappingY - e.Y);
                }
                Console.WriteLine($"capt: {left},{top} - {width},{height}");
                if (width < 5 || height < 5)
                {
                    if (Root.ResizeDrawingWindow)
                    {
                        left = SystemInformation.VirtualScreen.Left - this.Left;
                        top = SystemInformation.VirtualScreen.Top - this.Top;
                        width = SystemInformation.VirtualScreen.Width;
                        height = SystemInformation.VirtualScreen.Height;
                    }
                    else
                    {
                        left = 0;
                        top = 0;
                        width = this.Width;
                        height = this.Height;
                    }
                }
                Root.SnappingRect = new Rectangle(left + this.Left, top + this.Top, width, height);
                Root.UponTakingSnap = true;
                ExitSnapping(false);
                //CurrentMouseButton = MouseButtons.None;
            }
            else if (Root.PanMode)
            {
                SaveUndoStrokes();
            }
            else if (Root.LassoMode && (SavHoveredForSelection != null) && (Root.CursorX0 == Int32.MinValue || (Math.Abs(e.X - Root.CursorX0) < Root.MinMagneticRadius() && Math.Abs(e.Y - Root.CursorY0) < Root.MinMagneticRadius())))
            {
                try
                {
                    if (((int)CurrentMouseButton == 1) || (CurrentMouseButton == MouseButtons.Left))
                    {
                        StrokesSelection.Add(SavHoveredForSelection);
                    }
                    else
                    {
                        StrokesSelection.Remove(SavHoveredForSelection);
                    }
                } catch { }
                Root.UponAllDrawingUpdate = true;
            }
            else
            {
                Root.UponAllDrawingUpdate = true;
            }

            if (Root.ToolSelected == Tools.Scale || Root.ToolSelected == Tools.Rotate)
            {
                Point p = new Point(e.X, e.Y);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref p);
                if (e.Button == MouseButtons.Right || (int)e.Button == 2)
                {
                    if (TransformXc == int.MinValue)
                    {
                        TransformXc = int.MaxValue;
                        TransformYc = int.MaxValue;
                    }
                    else
                    {
                        TransformXc = p.X;
                        TransformYc = p.Y;
                    }
                }
                else if (TransformXc == int.MaxValue || TransformXc == int.MinValue)
                {
                    TransformXc = p.X;
                    TransformYc = p.Y;
                }
                try
                {
                    IC.Cursor = cursorred;
                }
                catch
                {
                    IC.Cursor = getCursFromDiskOrRes(Root.cursorredFileName, System.Windows.Forms.Cursors.NoMove2D);
                }
            }

            // due to asynchronism, IC_MouseUp Could occur before IC_Stroke and then prevent the special strokes to be created but to be kept for pan,....
            if (Root.PanMode)
            {
                Root.CursorX0 = int.MinValue;
                Root.CursorY0 = int.MinValue;
            }
            CurrentMouseButton = MouseButtons.None;
        }

        private void IC_CursorInRange(object sender, InkCollectorCursorInRangeEventArgs e)
        {
            if (e.Cursor.Inverted && Root.CurrentPen != -1)
            {
                EnterEraserMode(true);
                /*
				// temperary eraser icon light
				if (btEraser.Image == image_eraser)
				{
					btEraser.Image = image_eraser_act;
					Root.FormDisplay.DrawButtons(true);
					Root.FormDisplay.UpdateFormDisplay();
				}
				*/
            }
            else if (!e.Cursor.Inverted && Root.CurrentPen != -1)
            {
                EnterEraserMode(false);
                /*
				if (btEraser.Image == image_eraser_act)
				{
					btEraser.Image = image_eraser;
					Root.FormDisplay.DrawButtons(true);
					Root.FormDisplay.UpdateFormDisplay();
				}
				*/
            }
        }

        public void MoveStrokeAndProperties(Stroke movedStroke, int DeltaX, int DeltaY, bool moveStroke = true)
        {
            Point m = new Point(DeltaX, DeltaY);
            IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref m);
            if (movedStroke == null || movedStroke.Deleted)
                return;

            if (moveStroke)
                movedStroke.Move(DeltaX, DeltaY);

            if (movedStroke.Info().HasText)
            {
                movedStroke.Info().TextX = (movedStroke.Info().TextX) + DeltaX;
                movedStroke.Info().TextY = (movedStroke.Info().TextY) + DeltaY;
            }
            if (movedStroke.Info().HasImageX)
            {
                Point pt = new Point(movedStroke.GetPoint(0).X, movedStroke.GetPoint(0).Y);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                movedStroke.Info().ImageX = (double)pt.X;
                movedStroke.Info().ImageY = (double)pt.Y;
            }
            if (movedStroke.Info().HasPointList)
            {
                int ii = movedStroke.Info().PointListIndex;
                //StoredPatternPoints[ii].ForEach(pt => pt.Offset(DeltaX, DeltaY));
                ListPoint lst = StoredPatternPoints[ii];
                for (int i = 0; i < lst.Count; i++)
                {
                    Point pt = new Point(lst[i].X + m.X, lst[i].Y + m.Y);
                    lst[i] = pt;
                }
            }
            if (movedStroke.Info().HasArrowStartX)
            {
                movedStroke.Info().ArrowStartX = movedStroke.Info().ArrowStartX + m.X;
                movedStroke.Info().ArrowStartY = movedStroke.Info().ArrowStartY + m.Y;
            }
            if (movedStroke.Info().HasArrowEndX)
            {
                movedStroke.Info().ArrowEndX = movedStroke.Info().ArrowEndX + m.X;
                movedStroke.Info().ArrowEndY = movedStroke.Info().ArrowEndY + m.Y;
            }
        }

        public Double StrokeLength(Stroke st)
        {
            int j;
            Point pt, pt1;
            Double sum = 0.0F;

            if (st == null)
                return 0;
            pt = st.GetPoint(0);
            j = st.GetPoints().Length;
            for (int i = 1; i < j; i++)
            {
                pt1 = st.GetPoint(i);
                sum += Math.Sqrt((1.0 * pt1.X - pt.X) * (pt1.X - pt.X) + (1.0 * pt1.Y - pt.Y) * (pt1.Y - pt.Y));
                pt = pt1;
            }
            return sum;
        }

        NumberFormatInfo MeasureNumberFormat;
        public string MeasureStroke(Stroke st)
        {
            int j;
            Point pt, pt1;
            Double ang = Double.NaN;
            Double larg, lng;
            string str = "";
            const int EIGHT_NB_ELLIPSE_PTS = 15;

            try
            {
                j = st.GetPoints().Length;
            }
            catch
            {
                return "";
            }
            str = string.Format(MeasureNumberFormat, Root.Local.FormatLength, ConvertMeasureLength(StrokeLength(st)), Root.Measure2Unit);
            if (j == 9 && st.GetPoint(0) == st.GetPoint(j - 1)) // shortcut to check it is a rectangle
            {
                pt = st.GetPoint(0);
                pt1 = st.GetPoint(2);
                pt.X -= pt1.X; pt.Y -= pt1.Y;
                lng = Math.Sqrt(pt.X * pt.X + pt.Y * pt.Y);
                pt = st.GetPoint(4);
                pt.X -= pt1.X; pt.Y -= pt1.Y;
                larg = Math.Sqrt(pt.X * pt.X + pt.Y * pt.Y);
                str += string.Format(MeasureNumberFormat, " " + Root.Local.FormatRectSize, ConvertMeasureLength(lng), ConvertMeasureLength(larg), Root.Measure2Unit);
            }
            else if (j == NB_ELLIPSE_PTS + 1 && st.GetPoint(0) == st.GetPoint(j - 1)) // shortcut to check it is a rectangle
            {
                pt = st.GetPoint(EIGHT_NB_ELLIPSE_PTS + (NB_ELLIPSE_PTS) / 4);
                pt1 = st.GetPoint(EIGHT_NB_ELLIPSE_PTS + (3 * NB_ELLIPSE_PTS) / 4);
                pt.X -= pt1.X; pt.Y -= pt1.Y;
                lng = Math.Sqrt(pt.X * pt.X + pt.Y * pt.Y);
                pt = st.GetPoint(EIGHT_NB_ELLIPSE_PTS);
                pt1 = st.GetPoint(EIGHT_NB_ELLIPSE_PTS + NB_ELLIPSE_PTS / 2);
                pt.X -= pt1.X; pt.Y -= pt1.Y;
                larg = Math.Sqrt(pt.X * pt.X + pt.Y * pt.Y);
                str += string.Format(MeasureNumberFormat, " " + Root.Local.FormatEllipseSize, ConvertMeasureLength(lng), ConvertMeasureLength(larg), Root.Measure2Unit);
            }
            else if (j == 3)
            {
                pt = st.GetPoint(1);
                pt1 = st.GetPoint(0);
                ang = Math.Atan2(pt1.Y - pt.Y, pt1.X - pt.X);
                pt1 = st.GetPoint(2);
                ang -= Math.Atan2(pt1.Y - pt.Y, pt1.X - pt.X);
                str += string.Format("\n" + Root.Local.FormatAngle, (Root.MeasureAnglCounterClockwise ? 1 : -1) * ang / Math.PI * 180);
            }
            return str;
        }

        public string MeasureAllStrokes(Strokes sts1, Strokes sts2, Stroke Hovered, bool LengthOnly = false)
        {
            double sum = 0;
            int c = 0;
            foreach (Stroke st in sts1)
                try
                {
                    if (!st.Deleted)
                    {
                        sum += StrokeLength(st);
                        c++;
                    }
                } catch { }
            if (sts2 != null)
            {
                foreach (Stroke st in sts2)
                    try
                    {
                        sum += StrokeLength(st);
                        c++;
                    } catch { }
            }
            if (Hovered != null && !sts1.Contains(Hovered) && (sts2 == null || !sts2.Contains(Hovered)))
            {
                sum += StrokeLength(Hovered);
                c++;
            }
            if (LengthOnly)
                return ConvertMeasureLength(sum).ToString(CultureInfo.InvariantCulture);// for REST_API
            else
                return string.Format(MeasureNumberFormat, Root.Local.FormaTotalLength, ConvertMeasureLength(sum), Root.Measure2Unit, c);
        }

        public void ActivateStrokesInput(bool active)
        {
            // note: the "rectangle" defines the area IC is covering : when active, the cursor is IC.Cursor but it is this.Cursor when not active
            Rectangle rect;
            if (active)
                rect = new Rectangle(0, 0, 0, 0);  // full area
            else
                rect = new Rectangle(0, 0, 1, 1);  // only one pixel so inactive..
            int i = 5;
            while (i > 0)
                try
                {

                    IC.SetWindowInputRectangle(rect);
                    return;
                }
                catch (Exception e)
                {
                    Console.WriteLine("SetWindowInputRect Exception :" + e.Message);
                    Thread.Sleep(1);
                    i--;
                    if (i <= 0)
                        throw (e);
                }
        }

        public void ToTransparent()
        {
            UInt32 dwExStyle = GetWindowLong(this.Handle, -20);
            SetWindowLong(this.Handle, -20, dwExStyle | 0x00080000);
            SetLayeredWindowAttributes(this.Handle, 0x00FFFFFF, 1, 0x2);
        }

        public void ToTopMost()
        {
            TopMost = true;
            SetWindowPos(this.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0020);
        }

        public void ToThrough()
        {
            UInt32 dwExStyle = GetWindowLong(this.Handle, -20);
            //SetWindowLong(this.Handle, -20, dwExStyle | 0x00080000);
            //SetWindowPos(this.Handle, (IntPtr)0, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0004 | 0x0010 | 0x0020);
            //SetLayeredWindowAttributes(this.Handle, 0x00FFFFFF, 1, 0x2);
            SetWindowLong(this.Handle, -20, dwExStyle | 0x00080000 | 0x00000020);
            //SetWindowPos(this.Handle, (IntPtr)(1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010 | 0x0020);
        }

        public void ToUnThrough()
        {
            UInt32 dwExStyle = GetWindowLong(this.Handle, -20);
            //SetWindowLong(this.Handle, -20, (uint)(dwExStyle & ~0x00080000 & ~0x0020));
            SetWindowLong(this.Handle, -20, (uint)(dwExStyle & ~0x0020));
            //SetWindowPos(this.Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010 | 0x0020);

            //dwExStyle = GetWindowLong(this.Handle, -20);
            //SetWindowLong(this.Handle, -20, dwExStyle | 0x00080000);
            //SetLayeredWindowAttributes(this.Handle, 0x00FFFFFF, 1, 0x2);
            //SetWindowPos(this.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0020);
        }

        public void EnterEraserMode(bool enter)
        {
            int exceptiontick = 0;
            bool exc;
            do
            {
                exceptiontick++;
                exc = false;
                try
                {
                    if (enter)
                    {
                        IC.EditingMode = InkOverlayEditingMode.Delete;
                        Root.EraserMode = true;
                    }
                    else
                    {
                        IC.EditingMode = InkOverlayEditingMode.Ink;
                        Root.EraserMode = false;
                    }
                }
                catch
                {
                    Thread.Sleep(50);
                    exc = true;
                }
            }
            while (exc && exceptiontick < 3);
        }

        /// <summary>
        /// Selects a drawing tool. <paramref name="filled"/> = -1 lets ToolState.Resolve apply the re-press rules
        /// (cycle filling, Line/Poly, text alignment, next arrow). Applies the selection's side effects (cursor,
        /// selection handling, dialogs), then commits it to Root.ToolState; the icons follow via RefreshToolIcons.
        /// </summary>
        public void SelectTool(int tool, int filled = -1)
        {
            // clip-art "S" (stamp along a line) markers consume the clip slot chosen by the last button press
            btClipArt.Text = (tool == Tools.PatternLine && (btClipSel != btClip1.Tag) && (btClipSel != btClip2.Tag) && (btClipSel != btClip3.Tag)) ? "S" : "";
            btClip1.FlatAppearance.BorderSize = btClipSel == btClip1.Tag ? 3 : 0;
            btClip1.Text = (tool == Tools.PatternLine && (btClipSel == btClip1.Tag)) ? "S" : "";
            btClip2.FlatAppearance.BorderSize = btClipSel == btClip2.Tag ? 3 : 0;
            btClip2.Text = (tool == Tools.PatternLine && (btClipSel == btClip2.Tag)) ? "S" : "";
            btClip3.FlatAppearance.BorderSize = btClipSel == btClip3.Tag ? 3 : 0;
            btClip3.Text = (tool == Tools.PatternLine && (btClipSel == btClip3.Tag)) ? "S" : "";
            btClipSel = null;

            if (AltKeyPressed() && Root.AltAsOneCommand >= 1)
                Root.ToolState.SaveForTemporary(tool, LastPenSelected);

            ToolSelection sel = ToolState.Resolve(Root.ToolSelected, Root.FilledSelected, tool, filled);
            Root.FilledSelected = sel.Filling;
            Root.UponButtonsUpdate |= 0x2;
            EnterEraserMode(false);

            if (!ToolState.IsSelectionTool(tool))  // drawing tools clear the selection
            {
                InprogressSelection = null;
                StrokesSelection.Clear();
                Root.UponAllDrawingUpdate = true;
            }
            if (sel.ResetPolyLine)
            Poly.Reset();
            if (sel.AdvanceArrow && ++Root.CurrentArrow >= Root.ArrowHead.Count)
                Root.CurrentArrow = 0;

            tool = sel.Tool;
            if (tool == Tools.NumberTag)
            {
                if (Root.FilledSelected == Filling.PenColorFilled)
                    SetTagNumber();    // the "pen colour" state of the numbering tool edits the next number
                SetCanvasCursor(cursorred, Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            }
            else if (tool == Tools.Edit)
            {
                SetCanvasCursor(cursorred, Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
                ModifyStrokesSelection(true, ref InprogressSelection, StrokesSelection);
                if (StrokesSelection?.Count > 0)
                {
                    DrawingAttributes da;
                    int fil;
                    try
                    {
                        da = StrokesSelection[0].DrawingAttributes.Clone();
                        fil = getStrokeProperties(StrokesSelection[0]);
                    }
                    catch
                    {
                        da = IC.DefaultDrawingAttributes.Clone();
                        fil = Filling.Invalid;
                    }
                    AllowInteractions(true);
                    if (PenModifyDlg.ModifyPenAndFilling(ref da, ref fil))
                    {
                        Stroke stk;
                        for (int i = 0; i < StrokesSelection.Count; i++)
                        {
                            stk = StrokesSelection[i];
                            stk.DrawingAttributes = da.Clone();
                            setStrokeProperties(ref stk, fil);
                        }
                    }
                    AllowInteractions(false);
                    Root.UponAllDrawingUpdate = true;
                }
            }
            else if (ToolState.IsText(tool))
                SetCanvasCursor(cursorred, Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            else if (tool == Tools.Move || tool == Tools.Copy)
            {
                ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection);
                SetCanvasCursor(cursorred, Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            }
            else if (tool == Tools.Scale || tool == Tools.Rotate)
            {
                TransformXc = int.MinValue;
                TransformYc = int.MinValue;
                ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection);
                SetCanvasCursor(cursortarget, Root.cursortargetFileName,
                    tool == Tools.Scale ? System.Windows.Forms.Cursors.NoMoveHoriz : System.Windows.Forms.Cursors.NoMove2D);
            }
            else if (tool == Tools.PatternLine)
            {
                StrokesSelection.Clear();
                TransformXc = int.MinValue;
                TransformYc = int.MinValue;

                Pattern.Begin(Root.ImageStamp);
                if (Pattern.Step < PatternLineTool.GetStroke)
                    SetCanvasCursor(cursortarget, Root.cursortargetFileName, System.Windows.Forms.Cursors.NoMoveHoriz);
                else
                    SetCanvasCursor(cursorred, Root.cursorredFileName, System.Windows.Forms.Cursors.NoMoveHoriz);
            }

            Root.UponButtonsUpdate |= 0x2;
            Root.ToolState.Commit(tool);
            RefreshToolIcons();
        }

        internal void SetCanvasCursor(System.Windows.Forms.Cursor preferred, string fallbackFile, System.Windows.Forms.Cursor fallback)
        {
            try
            {
                IC.Cursor = preferred;
            }
            catch
            {
                IC.Cursor = getCursFromDiskOrRes(fallbackFile, fallback);
            }
        }

        /// <summary>Redraws the tool buttons (and the open sub-toolbar) from Root.ToolState.</summary>
        public void RefreshToolIcons()
        {
            int tool = Root.ToolSelected;
            int fill = Root.FilledSelected;
            string[] fillSuffix = { "_act", "_filledC", "_out", "_filledW", "_filledB" };   // indexed by Filling
            Func<string, string> filledIcon = basename => basename + (fill >= 0 && fill < fillSuffix.Length ? fillSuffix[fill] : "");

            btHand.BackgroundImage = getImgFromDiskOrRes(tool == Tools.Hand ? filledIcon("tool_hand") : "tool_hand", ImageExts);
            btRect.BackgroundImage = getImgFromDiskOrRes(tool == Tools.Rect ? filledIcon("tool_rect") : "tool_rect", ImageExts);
            btOval.BackgroundImage = getImgFromDiskOrRes(tool == Tools.Oval ? filledIcon("tool_oval") : "tool_oval", ImageExts);

            string line = "tool_line";
            if (tool == Tools.Line)
                line = "tool_line_act";
            else if (tool == Tools.Poly)
                line = fill == Filling.Empty ? "tool_mlines_act" : "tool_mlines" + fillSuffix[Math.Min(Math.Max(fill, 0), fillSuffix.Length - 1)];
            btLine.BackgroundImage = getImgFromDiskOrRes(line, ImageExts);

            btArrow.BackgroundImage?.Dispose();
            btArrow.BackgroundImage = ToolbarIcons.Even(BuildArrowBtn(Root.ArrowHead[Root.CurrentArrow], Root.ArrowTail[Root.CurrentArrow], Theme.Text),
                ToolState.IsArrow(tool), 0.92f);

            string numb = "tool_numb";
            if (tool == Tools.NumberTag)
                numb = fill == Filling.WhiteFilled ? "tool_numb_fillW" : fill == Filling.BlackFilled ? "tool_numb_fillB" : "tool_numb_act";
            btNumb.BackgroundImage = getImgFromDiskOrRes(numb, ImageExts);

            btText.BackgroundImage = getImgFromDiskOrRes(tool == Tools.txtRightAligned ? "tool_txtR_act" : tool == Tools.txtLeftAligned ? "tool_txtL_act" : "tool_txtL", ImageExts);
            btEdit.BackgroundImage = tool == Tools.Edit ? getImgFromDiskOrRes("tool_edit_act") : getImgFromDiskOrRes("tool_edit", ImageExts);
            btClipArt.BackgroundImage = getImgFromDiskOrRes(tool == Tools.ClipArt ? "tool_clipart_act" : "tool_clipart", ImageExts);
            btScaleRot.BackgroundImage = getImgFromDiskOrRes(tool == Tools.Scale ? "scale_act" : tool == Tools.Rotate ? "rotate_act" : "scale", ImageExts);
            if (tool == Tools.Move)
                btPan.BackgroundImage = getImgFromDiskOrRes("pan1_act", ImageExts);
            else if (tool == Tools.Copy)
                btPan.BackgroundImage = getImgFromDiskOrRes("pan_copy", ImageExts);

            if (!gpSubTools.Visible)
                return;
            if ((tool == Tools.Hand && subTools_title.Contains("Hand")) || (tool == Tools.Rect && subTools_title.Contains("Rect"))
                || (tool == Tools.Oval && subTools_title.Contains("Oval")))
                changeActiveTool(fill, false, 1);
            else if (ToolState.IsLine(tool) && subTools_title.Contains("Line"))
                changeActiveTool(tool == Tools.Line ? 0 : fill + 1, false, 1);
            else if (ToolState.IsArrow(tool) && subTools_title.Contains("Arrow"))
                changeActiveTool(0, false, 1);
            else if (ToolState.IsText(tool) && subTools_title.Contains("Text"))
                changeActiveTool(tool == Tools.txtRightAligned ? 1 : 0, false, 1);
        }

        public void SelectPen(int pen)
        // -4 = Lasso, -3 = pan, -2 = pointer, -1 = erasor, >=0 = pens
        {
            bool bb = Root.ColorPickerMode;

            btEraser.BackgroundImage = image_eraser;
            btPointer.BackgroundImage = image_pointer;
            btLasso.BackgroundImage = image_lasso;
            btPan.BackgroundImage.Dispose();    // will be set after
                                                //Console.WriteLine("SelectPen : " + pen.ToString());
                                                //System.Diagnostics.StackTrace t = new System.Diagnostics.StackTrace();
                                                //Console.WriteLine(t.ToString());
            if (pen == PenMode.Lasso)
            {
                if (AltKeyPressed() && Root.AltAsOneCommand >= 1 && SavedPen < 0)
                {
                    SavedPen = LastPenSelected;
                }
                SelectTool(-1, 0);       // Alt will be processed inhere

                /*for (int b = 0; b < Root.MaxDisplayedPens; b++)
                {
                    try
                    {
                        btPen[b].BackgroundImage.Dispose();
                    }
                    catch { }
                    //btPen[b].Image = image_pen[b];
                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b+FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];
                }*/
                recomputePensSet();

                btLasso.BackgroundImage = image_lasso_act;
                EnterEraserMode(false);
                Root.UnPointer();
                btPan.BackgroundImage = getImgFromDiskOrRes("pan", ImageExts);
                Root.PanMode = false;
                Root.LassoMode = true;
                StrokesSelection.Clear();
                InprogressSelection = null;
                Root.UponAllDrawingUpdate = true;
                try
                {
                    ActivateStrokesInput(true);
                }
                catch
                {
                    // as a backup we assert the flag to do it later... 
                    SetWindowInputRectFlag = true;
                }
                try
                {
                    if (IC.Cursor?.Tag != null && (int)IC.Cursor?.Tag == 2)
                        IC.Cursor?.Dispose();
                    IC.Cursor = cursorred;
                }
                catch
                {
                    IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
                }
            }
            else if (pen == PenMode.Pan)
            {
                if (AltKeyPressed() && Root.AltAsOneCommand >= 1 && SavedPen < 0)
                {
                    SavedPen = LastPenSelected;
                }
                SelectTool(-1, 0);       // Alt will be processed inhere
                /*for (int b = 0; b < Root.MaxDisplayedPens; b++)
                {
                    try
                    {
                        btPen[b].BackgroundImage.Dispose();
                    }
                    catch { }
                    //btPen[b].Image = image_pen[b];
                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];                    
                }*/
                recomputePensSet();
                btPan.BackgroundImage = getImgFromDiskOrRes("pan_act", ImageExts);
                EnterEraserMode(false);
                Root.UnPointer();
                Root.PanMode = true;
                ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection); // not used inhere but just because button is in the part of the subtools
                Root.LassoMode = false;
                try  // see  https://github.com/pubpub-zz/ppInk/issues/381
                {
                    ActivateStrokesInput(false);
                }
                catch
                {
                    // No way to postpone a new attempt and considered as of no use.
                }
            }
            else if (pen == PenMode.Pointer)
            {
                if (AltKeyPressed() && Root.AltAsOneCommand >= 1 && SavedPen < 0)
                {
                    SavedPen = LastPenSelected;
                }
                SelectTool(-1, 0);       // Alt will be processed inhere
                /*
                for (int b = 0; b < Root.MaxDisplayedPens; b++)
                    //btPen[b].Image = image_pen[b];
                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), 
                                                            Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];
                */
                recomputePensSet();
                btPan.BackgroundImage = getImgFromDiskOrRes("pan", ImageExts);
                btPointer.BackgroundImage = image_pointer_act;
                EnterEraserMode(false);
                Root.Pointer();
                Root.PanMode = false;
                // no change in selections : this will be reset ater returning from pointer mod
                Root.LassoMode = false;
            }
            else if (pen == PenMode.Eraser)
            {
                if (AltKeyPressed() && Root.AltAsOneCommand >= 1 && SavedPen < 0)
                {
                    SavedPen = LastPenSelected;
                }
                SelectTool(-1, 0);       // Alt will be processed inhere
                                         //if (this.Cursor != System.Windows.Forms.Cursors.Default)
                                         //	this.Cursor = System.Windows.Forms.Cursors.Default;

                /*for (int b = 0; b < Root.MaxDisplayedPens; b++)
                    //btPen[b].Image = image_pen[b];
                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), 
                                                            Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];
                */
                recomputePensSet();
                btPan.BackgroundImage = getImgFromDiskOrRes("pan", ImageExts);
                btEraser.BackgroundImage = image_eraser_act;
                EnterEraserMode(true);
                Root.UnPointer();
                Root.PanMode = false;
                ModifyStrokesSelection(AppendToSelection, ref InprogressSelection, StrokesSelection);
                foreach (Stroke st in StrokesSelection)
                {
                    try
                    {
                        if (st.Info().HasAnimationFrame)
                            Animations.Remove(st.Info().AnimationFrame);
                    }
                    catch { };
                }
                IC.Ink.Strokes.Remove(StrokesSelection);
                IC.Ink.DeleteStrokes(StrokesSelection);
                StrokesSelection.Clear();
                Root.LassoMode = false;
                Root.UponAllDrawingUpdate = true;
                // !!!!!!!!!!!!!!! random exception
                for (int i = 0; i < 10; i++)
                {
                    try
                    {
                        IC.Cursor = new System.Windows.Forms.Cursor(cursorerase.Handle);
                    }
                    catch
                    {
                        cursorerase = getCursFromDiskOrRes(Root.cursoreraserFileName, System.Windows.Forms.Cursors.No);
                        //Console.WriteLine(e.Message);
                        continue;
                    }
                    break;
                }

                try // see  https://github.com/pubpub-zz/ppInk/issues/381
                {
                    ActivateStrokesInput(true);
                }
                catch
                {
                    // as a backup we assert the flag to do it later...
                    SetWindowInputRectFlag = true;
                }
            }
            else if (pen >= 0)
            {
                // clearing selection or not depends on tools :  if pen is selected, action will be defined in SelectTool
                btPan.BackgroundImage = getImgFromDiskOrRes("pan", ImageExts);
                if (AltKeyPressed() && Root.AltAsOneCommand >= 1 && pen != LastPenSelected)
                {
                    if (Root.PenAttr[Root.SavedPenDA] != null)
                        Root.PenAttr[LastPenSelected] = Root.PenAttr[Root.SavedPenDA];
                    Root.PenAttr[Root.SavedPenDA] = null;
                    Root.UponButtonsUpdate |= 0x2;
                    if (SavedPen < 0)
                        SavedPen = LastPenSelected;
                }
                if (this.Cursor != System.Windows.Forms.Cursors.Arrow)
                    this.Cursor = System.Windows.Forms.Cursors.Arrow;
                float w = IC.DefaultDrawingAttributes.Width;
                IC.DefaultDrawingAttributes = Root.PenAttr[pen].Clone();
                if (pen == LastPenSelected)
                    IC.DefaultDrawingAttributes.Width = w;
                /*else if (Root.PenWidthEnabled && !Root.WidthAtPenSel)
                {
                    IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
                }*/
                else if (Root.PenWidthEnabled)
                {
                    if (Root.WidthAtPenSel)
                        Root.GlobalPenWidth = Root.PenAttr[pen].Width;
                    IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
                }
                LastPenSelected = pen;
                IC.DefaultDrawingAttributes.AntiAliased = true;
                IC.DefaultDrawingAttributes.FitToCurve = Root.FitToCurve;
                /*for (int b = 0; b < Root.MaxDisplayedPens; b++)
                {
                    //btPen[b].Image = image_pen[b];
                    bool sel;
                    int i;
                    if (FirstPenDisplayed < Root.MaxDisplayedPens)
                        sel = b == pen;
                    else
                        sel = (b + Root.MaxDisplayedPens) == pen;
                    if (sel)
                        i = pen - (pen % Root.MaxDisplayedPens);
                    else
                        i = FirstPenDisplayed;

                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, b == pen,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];
                }*/
                recomputePensSet(FirstPenDisplayed, pen);
                //btPen[pen].Image = image_pen_act[pen];
                EnterEraserMode(false);
                Root.UnPointer();
                Root.LassoMode = false;
                Root.PanMode = false;
                try
                {
                    ActivateStrokesInput(true);
                }
                catch
                {
                    // as a backup we assert the flag to do it later...
                    SetWindowInputRectFlag = true;
                }

                if (bb)
                    StartStopPickUpColor(1);
                else if (Root.CanvasCursor == 0)
                {
                    //cursorred = new System.Windows.Forms.Cursor(gInk.Properties.Resources.cursorred.Handle);
                    try
                    {
                        IC.Cursor = cursorred;
                    }
                    catch
                    {
                        IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
                    }
                }
                else //if (Root.CanvasCursor == 1)
                    SetPenTipCursor();

            }
            Root.CurrentPen = pen;
            if (Root.gpPenWidthVisible)
            {
                Root.gpPenWidthVisible = false;
                Root.UponSubPanelUpdate = true;
            }
            else
                Root.UponButtonsUpdate |= 0x2;

            if (pen != -2)
                Root.LastPen = pen;
        }

        public void RetreatAndExit(bool Quick = false)
        {
            ToThrough();
            if (ZoomForm.Visible)
                btZoom_click(btZoom, null);
            gpSubTools.Visible = false;
            if (((ClipArtData)btClip1.Tag)?.Wstored > 0)
                Root.ImageStamp1 = ((ClipArtData)btClip1.Tag).Clone();
            if (((ClipArtData)btClip2.Tag)?.Wstored > 0)
                Root.ImageStamp2 = ((ClipArtData)btClip2.Tag).Clone();
            if (((ClipArtData)btClip3.Tag)?.Wstored > 0)
                Root.ImageStamp3 = ((ClipArtData)btClip3.Tag).Clone();
            try
            {
                if (Root.AutoSaveStrokesAtExit)
                    Document.AutoSave();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(Root.Local.FileCanNotWrite, Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath + "AutoSave.strokes.txt")));
                string errorMsg = "Silent exception logged \r\n:" + ex.Message + "\r\n\r\nStack Trace:\r\n" + ex.StackTrace + "\r\n\r\n";
                Program.WriteErrorLog(errorMsg);
            }
            Root.ClearInk();
            SaveUndoStrokes();
            //Root.SaveOptions("config.ini");
            Root.gpPenWidthVisible = false;
            Root.APIRestCloseOnSnap = false;
            if (Quick)
                Root.StopInk();
            else
            {
                LastTickTime = DateTime.Now;
                ButtonsEntering = -9;
            }
        }

        public void btDock_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdDock(lp.Value);
        }

        /// <summary>Command behind btDock_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdDock(bool longPress)
        {

            if (Root.CurrentVideoFileName != "" && longPress)    // longclick or rightclick on dock buttons to open addM3Entry only
            {
                AddM3UEntry();
                return;
            }


            gpSubTools.Visible = false;

            LastTickTime = DateTime.Now;
            if (!Root.Docked)
            {
                Root.Dock();
            }
            else
            {
                if (Root.PointerMode)
                {
                    btPointer_Click(null, null);
                    Root.UponButtonsUpdate |= 0x7;
                }
                Root.UnDock();
            }
        }

        public void btWindowMode_Click2(object sender, EventArgs e)
        {
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }

            Poly.Reset();
            Root.gpPenWidthVisible = false;
            try
            {
                ActivateStrokesInput(false);
            }
            catch
            {
                // as a backup we assert the flag to do it later... 
                // SetWindowInputRectFlag = true;
            }
            if (ZoomForm.Visible)
                btZoom_click(btZoom, null);
            try
            {
                this.Cursor = cursorred;
            }
            catch
            {
                this.Cursor = getCursFromDiskOrRes(Root.cursorredFileName, System.Windows.Forms.Cursors.Cross);

            }
            Root.ResizeDrawingWindow = true;
            Root.SnappingX = -1;
            Root.SnappingY = -1;
            Root.SnappingRect = new Rectangle(0, 0, 0, 0);
            Root.Snapping = 1;
            ButtonsEntering = -2;
            Root.UnPointer();
        }


        public void btPointer_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdPointer(lp.Value);
        }

        /// <summary>Short: toggle pointer mode. Long: window (inking area) mode.</summary>
        public void CmdPointer(bool longPress)
        {
            Poly.Reset();
            Root.gpPenWidthVisible = false;

            if (longPress)
            {
                btWindowMode_Click2(btPointer, EventArgs.Empty);
                return;
            }

            if (!Root.PointerMode)
            {
                SavedTool = Root.ToolSelected;
                SavedFilled = Root.FilledSelected;
                SelectPen(PenMode.Pointer);
                PointerModeSnaps.Clear();
                if (Root.AltTabPointer && !Root.KeepUnDockedAtPointer)
                {
                    Root.Dock();
                }
            }
            else
            {
                tempArrowCursor = null;
                SelectPen(LastPenSelected);
                if (SavedTool == Tools.Invalid)
                    SavedTool = Tools.Hand;
                if (SavedFilled < 0)
                    SavedFilled = Filling.NoFrame;
                SelectTool(SavedTool, SavedFilled);
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.NoFrame;
            }
        }

        public void AddPointerSnaps()
        {
            if (PointerModeSnaps.Count > 0)
            {
                for (int i = PointerModeSnaps.Count - 1; i >= 0; i--) // we have to insert then in the reversed way...
                {
                    Bitmap capt = new Bitmap(PointerModeSnaps[i]);
                    ClipartsDlg.Originals.Add(Path.GetFileNameWithoutExtension(PointerModeSnaps[i]), capt);
                    //Stroke st = AddImageStroke(SystemInformation.VirtualScreen.Left, SystemInformation.VirtualScreen.Top, SystemInformation.VirtualScreen.Right, SystemInformation.VirtualScreen.Bottom, Path.GetFileNameWithoutExtension(PointerModeSnaps[i]), Filling.NoFrame);
                    Rectangle r = RectangleToClient(new Rectangle(Left, Top, Width, Height));
                    //Stroke st = AddImageStroke(Left,Top,Right,Bottom, Path.GetFileNameWithoutExtension(PointerModeSnaps[i]), Filling.NoFrame);
                    Stroke st = AddImageStroke(r.Left, r.Top, r.Right, r.Bottom, Path.GetFileNameWithoutExtension(PointerModeSnaps[i]), Filling.NoFrame);
                    st.Info().Clear(Root.FADING_PEN);;  // if the pen was fading we need to remove that 
                }
                SaveUndoStrokes();
                PointerModeSnaps.Clear();
                Root.UponAllDrawingUpdate = true;
            }
        }

        public void StartStopPickUpColor(int Active)  // Active : 1=Start ; 2 = Apply ; 0 = Cancel
        {
            if (!Root.ColorPickerEnabled || Root.CurrentPen < 0)
                Active = 0;     // we force to get it off
            if (Active == 1)
            {
                if (AltKeyPressed() && Root.PenAttr[Root.SavedPenDA] == null)
                    Root.PenAttr[Root.SavedPenDA] = Root.PenAttr[Root.CurrentPen].Clone();
                try
                {
                    ActivateStrokesInput(false);
                }
                catch
                {
                    // as a backup we assert the flag to do it later... 
                    // SetWindowInputRectFlag = true;
                }
                Root.ColorPickerMode = true;
                Root.PickupTransparency = Root.PenAttr[Root.CurrentPen].Transparency;

                this.Cursor = CreateCursorFromBitmap(buildColorPicker(Root.PickupColor, Root.PickupTransparency));
                System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y); // force cursor refresh

                btPenWidth.BackgroundImage = getImgFromDiskOrRes("tool_picker");
                Root.UponButtonsUpdate |= 0x2;
                return;
            }
            if (Active == 2)
            {
                Root.PenAttr[Root.CurrentPen].Transparency = Root.PickupTransparency;
                Root.PenAttr[Root.CurrentPen].Color = Root.PickupColor;
                btPen[Root.CurrentPen % Root.MaxDisplayedPens].BackgroundImage = buildPenIcon(Root.PenAttr[Root.CurrentPen].Color, Root.PenAttr[Root.CurrentPen].Transparency, true,
                                                            Root.PenAttr[Root.CurrentPen].ExtendedProperties.Contains(Root.FADING_PEN), Root.LineStyleToString(Root.PenAttr[Root.CurrentPen].ExtendedProperties), Root.PenAttr[Root.CurrentPen].Width);// image_pen[b];
                SelectPen(Root.CurrentPen);
                Active = 0;
            }
            if (Active == 0)
            {
                try
                {
                    ActivateStrokesInput(true);
                }
                catch
                {
                    // as a backup we assert the flag to do it later... 
                    SetWindowInputRectFlag = true;
                }
                //if (Root.CanvasCursor == 1)
                SetPenTipCursor();
                /*else
                    try
                    {
                        IC.Cursor = cursorred;
                    }
                    catch
                    {
                        IC.Cursor = getCursFromDiskOrRes("cursorarrow", System.Windows.Forms.Cursors.NoMove2D);
                    }*/
                //System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y); // force cursor refresh
                btPenWidth.BackgroundImage = getImgFromDiskOrRes("penwidth");
                Root.UponButtonsUpdate |= 0x2;
                Root.ColorPickerMode = false;
            }
        }

        private void btPenWidth_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdPenWidth(lp.Value);
        }

        /// <summary>Command behind btPenWidth_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdPenWidth(bool longPress)
        {

            if (Root.PointerMode)
                return;


            if (longPress)
            {
                StartStopPickUpColor(1);
            }
            else if (Root.ColorPickerMode)
                StartStopPickUpColor(0);
            else
            {
                Root.gpPenWidthVisible = !Root.gpPenWidthVisible;
                if (Root.gpPenWidthVisible)
                {
                    setPenWidthBarPosition();
                    pboxPenWidthIndicator.Left = (int)Math.Sqrt(IC.DefaultDrawingAttributes.Width * 30);
                    Root.UponButtonsUpdate |= 0x2;
                }
                else
                    Root.UponSubPanelUpdate = true;
            }
        }

        public void StartSnapshot(bool Continue)
        {
            if (ZoomForm.Visible)
                btZoom_click(btZoom, null);

            if (Root.Snapping > 0)
                return;
            try
            {
                ActivateStrokesInput(false);
            }
            catch
            {
                // as a backup we assert the flag to do it later... 
                // SetWindowInputRectFlag = true;
            }
            Poly.Reset();
            /*try
            {
                this.Cursor = cursorsnap;
            }
            catch*/
            {
                this.Cursor = getCursFromDiskOrRes(Root.cursorsnapFileName, System.Windows.Forms.Cursors.Cross);
            }

            Root.gpPenWidthVisible = false;


            SnapWithoutClosing = Continue;

            Root.SnappingX = -1;
            Root.SnappingY = -1;
            Root.SnappingRect = new Rectangle(0, 0, 0, 0);
            Root.Snapping = 1;
            ButtonsEntering = -2;
            Root.UnPointer();
        }

        public void btSnap_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdSnapshot(lp.Value);
        }

        /// <summary>Command behind btSnap_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdSnapshot(bool longPress)
        {

            StrokesSelection.Clear();
            SpotLightMode = false;
            Root.StrokeHovered = null;
            Root.UponAllDrawingUpdate = true;


            if (ZoomForm.Visible)
                btZoom_click(btZoom, null);


            if (Root.Snapping > 0)
                return;

            if ((longPress) ^ Root.SwapSnapsBehaviors)
            {
                StartSnapshot(true);
            }
            else
            {
                StartSnapshot(false);
            }

            Root.SnappingX = -1;
            Root.SnappingY = -1;
            Root.SnappingRect = new Rectangle(0, 0, 0, 0);
            Root.Snapping = 1;
            ButtonsEntering = -2;
            Root.UnPointer();
        }

        public void ExitSnapping(bool cancel)
        {
            try
            {
                ActivateStrokesInput(true);
            }
            catch
            {
                // as a backup we assert the flag to do it later... 
                SetWindowInputRectFlag = true;
            }

            Root.SnappingX = -1;
            Root.SnappingY = -1;
            if(cancel)
            {
                Root.Snapping = -60;
                ButtonsEntering = 1;
            }
            else
            {
                Root.Snapping = 1;
                ButtonsEntering = 0;
            }
            Root.CursorX0 = int.MinValue;
            Root.CursorY0 = int.MinValue;
            Root.SelectPen(Root.CurrentPen);

            this.Cursor = System.Windows.Forms.Cursors.Arrow;
        }

        public void btStop_Click(object sender, EventArgs e)
        {
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }
            StopAllZooms();
            RetreatAndExit();
        }

        DateTime LastTickTime;
        bool[] LastPenStatus = new bool[Root.MaxDisplayedPens];

        DateTime LongHkPress;

        int SnappingPointerStep = 0;
        DateTime SnappingPointerReset;

        private void gpPenWidth_MouseDown(object sender, MouseEventArgs e)
        {
            gpPenWidth_MouseOn = true;
        }

        private void gpPenWidth_MouseMove(object sender, MouseEventArgs e)
        {
            if (gpPenWidth_MouseOn)
            {
                if (e.X < 10 || gpPenWidth.Width - e.X < 10)
                    return;

                Root.GlobalPenWidth = e.X * e.X / 30.0F;
                pboxPenWidthIndicator.Left = e.X - pboxPenWidthIndicator.Width / 2;
                IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
                Root.UponButtonsUpdate |= 0x2;
            }
        }

        private void gpPenWidth_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.X >= 10 && gpPenWidth.Width - e.X >= 10)
            {
                Root.GlobalPenWidth = e.X * e.X / 30.0F;
                pboxPenWidthIndicator.Left = e.X - pboxPenWidthIndicator.Width / 2;
                IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
            }

            //if (Root.CanvasCursor == 1)
            SetPenTipCursor();

            Root.gpPenWidthVisible = false;
            Root.UponSubPanelUpdate = true;
            gpPenWidth_MouseOn = false;
        }

        private void pboxPenWidthIndicator_MouseDown(object sender, MouseEventArgs e)
        {
            gpPenWidth_MouseOn = true;
        }

        private void pboxPenWidthIndicator_MouseMove(object sender, MouseEventArgs e)
        {
            if (gpPenWidth_MouseOn)
            {
                int x = e.X + pboxPenWidthIndicator.Left;
                if (x < 10 || gpPenWidth.Width - x < 10)
                    return;

                Root.GlobalPenWidth = x * x / 30.0F;
                pboxPenWidthIndicator.Left = x - pboxPenWidthIndicator.Width / 2;
                IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
                Root.UponButtonsUpdate |= 0x2;
            }
        }

        private void pboxPenWidthIndicator_MouseUp(object sender, MouseEventArgs e)
        {
            //if (Root.CanvasCursor == 1)
            SetPenTipCursor();

            Root.gpPenWidthVisible = false;
            Root.UponSubPanelUpdate = true;
            gpPenWidth_MouseOn = false;
        }

        private void SetPenTipCursor()
        {
            Bitmap bitmaptip = (Bitmap)(gInk.Properties.Resources._null).Clone();
            Graphics g = Graphics.FromImage(bitmaptip);
            DrawingAttributes dda = IC.DefaultDrawingAttributes;
            Brush cbrush;
            Point widt;
            if (Root.CanvasCursor == 0)
            {

                try
                {
                    IC.Cursor = cursorred;
                }
                catch
                {
                    IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
                }
                System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y);
                return;
            }
            if (!Root.EraserMode)
            {
                cbrush = new SolidBrush(IC.DefaultDrawingAttributes.Color);
                //Brush cbrush = new SolidBrush(Color.FromArgb(255 - dda.Transparency, dda.Color.R, dda.Color.G, dda.Color.B));
                widt = new Point((int)IC.DefaultDrawingAttributes.Width, 0);
            }
            else
            {
                cbrush = new SolidBrush(Color.Black);
                widt = new Point(60, 0);
            }
            try
            {
                if (Root.FormDisplay != null)
                    IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref widt);
            }
            catch  // not in good context. considered to be able to stop processing at that time
            {
                return;
            }

            IntPtr screenDc = GetDC(IntPtr.Zero);
            const int VERTRES = 10;
            const int DESKTOPVERTRES = 117;
            int LogicalScreenHeight = GetDeviceCaps(screenDc, VERTRES);
            int PhysicalScreenHeight = GetDeviceCaps(screenDc, DESKTOPVERTRES);
            float ScreenScalingFactor = (float)PhysicalScreenHeight / (float)LogicalScreenHeight;
            ReleaseDC(IntPtr.Zero, screenDc);

            int dia = Math.Max((int)(widt.X * ScreenScalingFactor), 2);
            g.FillEllipse(cbrush, 64 - dia / 2, 64 - dia / 2, dia, dia);
            if (dia <= 5)
            {
                Pen cpen = new Pen(Color.FromArgb(50, 128, 128, 128), 2);
                dia += 6;
                g.DrawEllipse(cpen, 64 - dia / 2, 64 - dia / 2, dia, dia);
            }
            try
            {
                if (IC.Cursor?.Tag != null && (int)IC.Cursor?.Tag == 2)
                    IC.Cursor?.Dispose();
            }
            catch { }
            IC.Cursor = new System.Windows.Forms.Cursor(bitmaptip.GetHicon());
            IC.Cursor.Tag = 2;
            System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y);
        }

        short LastESCStatus = 0;
        int ZoomX = -1;
        int ZoomY = -1;

        void RecomputeZoomPos(int ZoomX, int ZoomY, ref int ZoomFormRePosX, ref int ZoomFormRePosY)
        { int d0, d1;
            Point p = new Point(ZoomX, ZoomY);
            Screen scr = Screen.FromPoint(p);
            if (ZoomX < (scr.Bounds.Left + scr.Bounds.Right) / 2)
            {
                d0 = ZoomX + ZoomFormRePosX - scr.Bounds.Left;
                d1 = d0 + ZoomForm.Width;
            }
            else
            {
                d0 = ZoomX + ZoomFormRePosX - scr.Bounds.Right;
                d1 = d0 + ZoomForm.Width;
            }
            if (Math.Sign(d0 * d1) < 0)
            {
                if (ZoomFormRePosX > 0)
                    ZoomFormRePosX = -ZoomImage.Width / 2 - ZoomForm.Width;
                else
                    ZoomFormRePosX = ZoomImage.Width / 2;
            }

            if (ZoomY < (scr.Bounds.Top + scr.Bounds.Bottom) / 2)
            {
                d0 = ZoomY + ZoomFormRePosY - scr.Bounds.Top;
                d1 = d0 + ZoomForm.Height;
            }
            else
            {
                d0 = ZoomY + ZoomFormRePosY - scr.Bounds.Bottom;
                d1 = d0 + ZoomForm.Height;
            }
            if (Math.Sign(d0 * d1) < 0)
            {
                if (ZoomFormRePosY > 0)
                    ZoomFormRePosY = -ZoomImage.Height / 2 - ZoomForm.Height;
                else
                    ZoomFormRePosY = ZoomImage.Height / 2;
            }
        }


        private bool KeyCodeState(SnapInPointerKeys k)
        {
            if (k == SnapInPointerKeys.None)
                return true;
            else if (k == SnapInPointerKeys.Shift)
                return (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
            else if (k == SnapInPointerKeys.Control)
                return (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
            else if (k == SnapInPointerKeys.Alt)
                return (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
            else
                return false;
        }

        int Tick;
        private void tiSlide_Tick(object sender, EventArgs e)
        {
            Initializing = false;
            Tick++;

            if(HideMetricCountDown >0)
            {
                HideMetricCountDown--;
                if (HideMetricCountDown == 0)
                    MetricToolTip.Hide(this);
            }

            if (IC.EditingMode == InkOverlayEditingMode.Delete && !IC.CollectingInk && !Root.EraserMode)
                IC.EditingMode = InkOverlayEditingMode.Ink;

            if (Root.ToolSelected == Tools.PatternLine && Pattern.Step == 2 && Pattern.Line != null)
            {
                Console.Write("Pat "); Console.WriteLine(Pattern.LastPtIndex);
                List<Point> r = getEquiPointsFromStroke(Pattern.Line, Pattern.Distance, ref Pattern.LastPtIndex, ref Pattern.LastPtRemain, -Root.ImageStamp.X / 2, -Root.ImageStamp.Y / 2, true);
                Pattern.Points.AddRange(r);
            }

            if (Root.FormDisplay == null || !Root.FormDisplay.Visible)
                return;

            //if (Tick % 50 == 0) Console.WriteLine("AW."+Tick.ToString()+"="+ GetCaptionOfActiveWindow());

            if (IsMovingToolbar == 2)
            {
                if (MouseButtons.Equals(MouseButtons.None))
                {
                    IsMovingToolbar = 0;
                    return;
                }
                if (MousePosition.X != HitMovingToolbareXY.X || MousePosition.Y != HitMovingToolbareXY.Y)
                {
                    int newleft = gpButtons.Left + MousePosition.X - HitMovingToolbareXY.X;
                    int newtop = gpButtons.Top + MousePosition.Y - HitMovingToolbareXY.Y;

                    if (IsInsideVisibleScreen(newleft, newtop) && IsInsideVisibleScreen(newleft + gpButtons.Width, newtop) &&
                        IsInsideVisibleScreen(newleft, newtop + gpButtons.Height) && IsInsideVisibleScreen(newleft + gpButtons.Width, newtop + gpButtons.Height))
                    {
                        gpButtonsLeft = gpButtonsLeft + newleft - gpButtons.Left;
                        gpButtonsTop = gpButtonsTop + newtop - gpButtons.Top;
                        gpButtons.Left = newleft;
                        gpButtons.Top = newtop;
                        Root.UponAllDrawingUpdate = true; // the toolbar look does not change: FormDisplay reuses its image and only repaints the moved area
                        ToolbarMoved = true;
                        Root.gpButtonsLeft = gpButtonsLeft;
                        Root.gpButtonsTop = gpButtonsTop;
                    }
                    HitMovingToolbareXY.X = MousePosition.X;
                    HitMovingToolbareXY.Y = MousePosition.Y;
                    return;
                }
            }


            if (ZoomForm.Visible && (Root.ZoomContinous || MousePosition.X != ZoomX || MousePosition.Y != ZoomY))
            {
                ZoomX = MousePosition.X;
                ZoomY = MousePosition.Y;
                RecomputeZoomPos(ZoomX, ZoomY, ref ZoomFormRePosX, ref ZoomFormRePosY);
                ZoomForm.Top = MousePosition.Y + ZoomFormRePosY;
                ZoomForm.Left = MousePosition.X + ZoomFormRePosX;

                Bitmap img;
                img = (ZoomForm.pictureBox1.Visible) ? ZoomImage2 : ZoomImage; // this is setting img to point to the ZoomImage(2) : do not dispose it !

                using (Graphics g = Graphics.FromImage(img))
                {
                    Point p = new Point(MousePosition.X - ZoomImage.Width / 2, MousePosition.Y - ZoomImage.Height / 2);
                    Size sz = new Size(ZoomImage.Width, ZoomImage.Height);

                    g.Clear(Color.Black);
                    g.CopyFromScreen(p, Point.Empty, sz);
                    if (ZoomForm.pictureBox1.Visible)
                    {
                        ZoomForm.pictureBox1.Visible = false;
                        ZoomForm.pictureBox2.Visible = true;
                        ZoomForm.pictureBox2.Refresh();
                    }
                    else
                    {
                        ZoomForm.pictureBox1.Visible = true;
                        ZoomForm.pictureBox2.Visible = false;
                        ZoomForm.pictureBox1.Refresh();
                    }
                    //ZoomForm.Refresh();
                }
            }
            if (Root.FFmpegProcess != null && Root.FFmpegProcess.HasExited)
            {
                Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                try
                {
                    btVideo.BackgroundImage.Dispose();
                }
                catch { }
                finally
                {
                    btVideo.BackgroundImage = getImgFromDiskOrRes("VidStop", ImageExts);
                }
                Root.UponButtonsUpdate |= 0x2;
            }
            try
            {
                if (SetWindowInputRectFlag) // alternative to prevent some error when trying to call this function from WM_ACTIVATE event handler
                    try
                    {
                        ActivateStrokesInput(true);
                    }
                    catch
                    {
                        // as a backup we assert the flag to do it later... 
                        ;// overwriten just below SetWindowInputRectFlag = true;
                    }
                SetWindowInputRectFlag = false;
            }
            catch { }
            // ignore the first tick
            if (LastTickTime.Year == 1987)
            {
                //Console.WriteLine("AA=" + (DateTime.Now.Ticks / 1e7).ToString());
                LastTickTime = DateTime.Now;
                return;
            }

            try
            {
                //for (int i = IC.Ink.Strokes.Count - 1; i >= 0; i--)                
                foreach (Stroke st in FadingList)
                {
                    //Stroke st = IC.Ink.Strokes[i];
                    if (st.Deleted)
                        FadingList.Remove(st);
                    else if (st.Info().IsFading)
                    {
                        Int64 j = st.Info().FadeAtTicks;
                        if (DateTime.Now.Ticks > j)
                        {
                            if (st.DrawingAttributes.Transparency == 255)
                            {
                                //IC.Ink.Strokes.RemoveAt(i);
                                FadingList.Remove(st);
                                IC.Ink.DeleteStroke(st);
                            }
                            else if (st.DrawingAttributes.Transparency > (255-Root.DecreaseFading))
                                st.DrawingAttributes.Transparency = 255;
                            else
                                st.DrawingAttributes.Transparency += Root.DecreaseFading;
                            Root.UponAllDrawingUpdate = true;
                        }
                    }
                }
            }
            catch { };

            Size AimedSize = new Size(gpButtonsWidth, gpButtonsHeight);
            Point AimedPos = new Point(gpButtonsLeft, gpButtonsTop);
            if (ButtonsEntering == 0)                  // do nothing
            {
                AimedPos.X = gpButtons.Left; // stay at current location
                AimedPos.Y = gpButtons.Top; // stay at current location
                AimedSize.Width = VisibleToolbar.Width;
                AimedSize.Height = VisibleToolbar.Height;
            }
            else if (ButtonsEntering == -9)              // Full Folding is requested
            {
                switch (Root.ToolbarOrientation)
                {
                    case Orientation.toLeft:
                        AimedPos.X = gpButtonsLeft + gpButtonsWidth;
                        AimedSize.Width = 0;
                        break;
                    case Orientation.toRight:
                        AimedPos.X = gpButtonsLeft;
                        AimedSize.Width = 0;
                        break;
                    case Orientation.toUp:
                        AimedPos.Y = gpButtonsTop + gpButtonsHeight;
                        AimedSize.Height = 0;
                        break;
                    case Orientation.toDown:
                        AimedPos.Y = gpButtonsTop;
                        AimedSize.Height = 0;
                        break;
                }
            }
            else if (ButtonsEntering < 0)               // folding
            {
                int d = 0;
                if (Root.Snapping > 0)                  // if folding for snapping, final should be fully closed
                    d = Math.Max(gpButtonsWidth, gpButtonsHeight) - 0;
                else if (Root.Docked)                   // else final position should show only dock button
                    d = Math.Max(gpButtonsWidth, gpButtonsHeight) - Math.Min(btDock.Width, btDock.Height);
                else                                    // folding with undock is meaningless as security we consider unfolded position for security
                    d = 0;
                switch (Root.ToolbarOrientation)
                {
                    case Orientation.toLeft:
                        AimedPos.X = gpButtonsLeft + d;
                        AimedSize.Width = gpButtonsWidth - d;
                        break;
                    case Orientation.toRight:
                        AimedPos.X = gpButtonsLeft;
                        AimedSize.Width = gpButtonsWidth - d;
                        if (toolTip.GetToolTip(btStop) != MemoHintDock)
                        {
                            btStop.Click -= btStop_Click;
                            btStop.Click += btDock_Click;
                            toolTip.SetToolTip(btStop, MemoHintDock);
                        }
                        break;
                    case Orientation.toUp:
                        AimedPos.Y = gpButtonsTop + d;
                        AimedSize.Height = gpButtonsHeight - d;
                        break;
                    case Orientation.toDown:
                        AimedPos.Y = gpButtonsTop;
                        AimedSize.Height = gpButtonsHeight - d;
                        if (toolTip.GetToolTip(btStop) != MemoHintDock)
                        {
                            btStop.Click -= btStop_Click;
                            btStop.Click += btDock_Click;
                            toolTip.SetToolTip(btStop, MemoHintDock);
                        }
                        break;
                }
            }
            else if (ButtonsEntering > 0)       //unfolding
            {
                int d = 0;
                if (Root.Docked)                //unfolding (eg from snapping mode) to docked position
                    d = Math.Max(gpButtonsWidth, gpButtonsHeight) - Math.Min(btDock.Width, btDock.Height);
                else                           //unfolding to show all toolbar
                    d = 0;
                switch (Root.ToolbarOrientation)
                {
                    case Orientation.toLeft:
                        AimedPos.X = gpButtonsLeft + d;
                        AimedSize.Width = Root.Docked ? btDock.Width : gpButtonsWidth;
                        break;
                    case Orientation.toRight:
                        AimedPos.X = gpButtonsLeft;
                        AimedSize.Width = Root.Docked ? btDock.Width : gpButtonsWidth;
                        if (toolTip.GetToolTip(btStop) != MemoHintClose)
                        {
                            btStop.Click -= btDock_Click;
                            btStop.Click += btStop_Click;
                            toolTip.SetToolTip(btStop, MemoHintClose);
                        }
                        break;
                    case Orientation.toUp:
                        AimedPos.Y = gpButtonsTop + d;
                        AimedSize.Height = Root.Docked ? btDock.Height : gpButtonsHeight;
                        break;
                    case Orientation.toDown:
                        AimedPos.Y = gpButtonsTop;
                        AimedSize.Height = Root.Docked ? btDock.Height : gpButtonsHeight;
                        if (toolTip.GetToolTip(btStop) != MemoHintClose)
                        {
                            btStop.Click -= btDock_Click;
                            btStop.Click += btStop_Click;
                            toolTip.SetToolTip(btStop, MemoHintClose);
                        }
                        break;
                }
            }

            /*Console.WriteLine(gpButtons.Left.ToString() +" "+ AimedPos.X.ToString() + " /  " + gpButtons.Top.ToString() + " " + AimedPos.Y.ToString() + " / " 
                    + gpButtons.Width.ToString() + " " + VisibleToolbar.Width.ToString() + " " + AimedSize.Width.ToString() + " - "
                    + gpButtons.Height.ToString() + " " + VisibleToolbar.Height.ToString() + " " + AimedSize.Height.ToString()  
                    + " = " + ButtonsEntering.ToString());
            */
            if ((gpButtons.Left != AimedPos.X) || (gpButtons.Top != AimedPos.Y) || (VisibleToolbar.Width != AimedSize.Width) || (VisibleToolbar.Height != AimedSize.Height))
            {
                int d;
                d = (int)(.5 * (AimedPos.X - gpButtons.Left));
                if (Math.Abs(d) < (5 * .5))
                    gpButtons.Left = AimedPos.X;
                else
                    gpButtons.Left += d;

                d = (int)(.5 * (AimedPos.Y - gpButtons.Top));
                if (Math.Abs(d) < (5 * .5))
                    gpButtons.Top = AimedPos.Y;
                else
                    gpButtons.Top += d;

                //d = (int)(gpButtons.Width * .9 + AimedSize.Width * .1)
                if (Root.ToolbarOrientation == Orientation.toRight)
                    if (Math.Abs(VisibleToolbar.Width - AimedSize.Width) < 5)
                    {
                        VisibleToolbar.Width = AimedSize.Width;
                        gpButtons.Width = AimedSize.Width;
                    }
                    else
                        VisibleToolbar.Width = (int)(VisibleToolbar.Width * .5 + AimedSize.Width * .5);
                else
                {
                    VisibleToolbar.Width = gpButtonsWidth - Math.Abs(gpButtons.Left - gpButtonsLeft);// Math.Max(gpButtonsWidth - Math.Abs(gpButtons.Left - gpButtonsLeft), btDock.Width);
                    gpButtons.Width = VisibleToolbar.Width;
                }

                if (Root.ToolbarOrientation == Orientation.toDown)
                    if (Math.Abs(VisibleToolbar.Height - AimedSize.Height) < 5)
                    {
                        VisibleToolbar.Height = AimedSize.Height;
                        gpButtons.Height = AimedSize.Height;
                    }
                    else
                        VisibleToolbar.Height = (int)(VisibleToolbar.Height * .5 + AimedSize.Height * .5);
                else
                {
                    VisibleToolbar.Height = gpButtonsHeight - Math.Abs(gpButtons.Top - gpButtonsTop);// Math.Max(gpButtonsHeight - Math.Abs(gpButtons.Top - gpButtonsTop), btDock.Height);
                    gpButtons.Height = VisibleToolbar.Height;
                }

                Root.UponAllDrawingUpdate = true;
                Root.UponButtonsUpdate |= 0x5;
            }
            else if (ButtonsEntering == -9) // and Left=X&&Top==Y
            {
                tiSlide.Enabled = false;
                Root.StopInk();
                return;
            }
            /*else if (ButtonsEntering != 0) // we need redrawing for both fold and unfold
            {
                Root.UponAllDrawingUpdate = true;
                Root.UponButtonsUpdate = 0;
            }
            */
            else if (ButtonsEntering != 0)
            {
                // add a background if required at opening but not when snapping is in progress
                if ((Root.Snapping == 0) && (IC.Ink.Strokes.Count == 0))
                {
                    if ((Root.BoardAtOpening == 1) || (Root.BoardAtOpening == 4 && Root.BoardSelected == 1)) // White
                        AddBackGround(255, 255, 255, 255);
                    else if ((Root.BoardAtOpening == 2) || (Root.BoardAtOpening == 4 && Root.BoardSelected == 2)) // Customed
                        AddBackGround(Root.Gray1[0], Root.Gray1[1], Root.Gray1[2], Root.Gray1[3]);
                    else if ((Root.BoardAtOpening == 3) || (Root.BoardAtOpening == 4 && Root.BoardSelected == 3)) // Black
                        AddBackGround(255, 0, 0, 0);
                    if (Root.BoardAtOpening != 4)    // reset the board selected at opening
                    {
                        Root.BoardSelected = Root.BoardAtOpening;
                    }
                }
                Root.UponButtonsUpdate |= 2;
                ButtonsEntering = 0;
                Console.WriteLine("AB=" + (DateTime.Now.Ticks / 1e7).ToString());
            }



            if (!Root.PointerMode && !this.TopMost)
                ToTopMost();

            // gpPenWidth status

            if (Root.gpPenWidthVisible != gpPenWidth.Visible)
                gpPenWidth.Visible = Root.gpPenWidthVisible;

            bool pressed;

            if (!Root.PointerMode)
            {
                // customized close key or ESC in key : Exit
                short retVal;
                if (Root.Hotkeys[HotkeyId.Close].Key != 0)
                {
                    retVal = GetKeyState(Root.Hotkeys[HotkeyId.Close].Key);
                    if (Root.Snapping > 0)
                        retVal |= GetKeyState(Root.Hotkeys[HotkeyId.SnapClose].Key);
                    if ((retVal & 0x8000) == 0x8000 && (LastESCStatus & 0x8000) == 0x0000 && !TextEdited)
                    {
                        if (Root.Snapping > 0)
                        {
                            ExitSnapping(true);
                        }
                        else if (Root.gpPenWidthVisible)
                        {
                            Root.gpPenWidthVisible = false;
                            Root.UponSubPanelUpdate = true;
                        }
                        else if (Root.Snapping == 0)
                            RetreatAndExit();
                    }
                    LastESCStatus = retVal;
                    TextEdited = false;
                }
            }

            /* // Kept for debug if required
            var array = new byte[256];
            bool OneKeyPressed = false;
            GetKeyboardState(array);
            for(int i=0;i<256;i++)
            {
                if ((array[i] & 0x80) != 0)
                    using (StreamWriter sw = File.AppendText("LogKey.txt"))
                    {
                        sw.WriteLine((OneKeyPressed?"":"\n") + "[" + i.ToString() + "]  return? " + (Root.PointerMode ? "Pointer " : "Nopoint ") + (Root.FormDisplay.HasFocus() ? "Focus " : "NoFoc ") + (Root.AllowHotkeyInPointerMode ? "Allow " : "NoAll ") + Root.Snapping.ToString());
                        Console.WriteLine((OneKeyPressed ? "" : "\n") + "[" + i.ToString() + "]  return? " + (Root.PointerMode ? "Pointer " : "Nopoint ") + (Root.FormDisplay.HasFocus() ? "Focus " : "NoFoc ") + (Root.AllowHotkeyInPointerMode ? "Allow " : "NoAll ") + Root.Snapping.ToString());
                        OneKeyPressed = true;
                    }
            }
            */
            //Console.WriteLine("return? " + (Root.PointerMode ? "Pointer " : "Nopoint ") + (Root.FormDisplay.HasFocus() ? "Focus " : "NoFoc ") + (Root.AllowHotkeyInPointerMode ? "Allow " : "NoAll ") + Root.Snapping.ToString());
            //
            //Console.WriteLine("avt");

            if (Root.PointerMode)
            {
                // we have to use getAsyncKeyState as we do not have the focus
                switch (SnappingPointerStep)
                {
                    case 0:
                        if (KeyCodeState(Root.SnapInPointerHoldKey))
                            SnappingPointerStep += 1;
                        break;
                    case 1:   // awaiting first press
                        if (KeyCodeState(Root.SnapInPointerHoldKey))
                        {
                            if (KeyCodeState(Root.SnapInPointerPressTwiceKey))
                                SnappingPointerStep += 1;
                            // else wait for next key or should check for other keys
                        }
                        else
                            SnappingPointerStep = 0;
                        break;
                    case 2:   // awaiting release
                        if (KeyCodeState(Root.SnapInPointerHoldKey))
                        {
                            if (!KeyCodeState(Root.SnapInPointerPressTwiceKey)) // control released
                            {
                                SnappingPointerStep += 1;
                                SnappingPointerReset = DateTime.Now.AddSeconds(3.0);
                            }
                            // else wait for next key or should check for other keys
                        }
                        else
                            SnappingPointerStep = 0;
                        break;
                    case 3:   // awaiting second release
                        if (DateTime.Now > SnappingPointerReset)
                            SnappingPointerStep = 0;
                        if (KeyCodeState(Root.SnapInPointerHoldKey))
                        {
                            if (KeyCodeState(Root.SnapInPointerPressTwiceKey)) // 
                                SnappingPointerStep = 100;
                            // else wait for next key or should check for other keys
                        }
                        else
                            SnappingPointerStep = 0;
                        break;
                    case 100:
                        SnappingPointerStep += 1;
                        break;
                    case 101:
                        if ((Root.SnapInPointerHoldKey == SnapInPointerKeys.None || !KeyCodeState(Root.SnapInPointerHoldKey)) && !KeyCodeState(Root.SnapInPointerPressTwiceKey)) //all keys released
                        {
                            SnappingPointerStep = 0;
                        }
                        break;
                    default:
                        SnappingPointerStep = 0;
                        break;
                }

                //Console.WriteLine(SnappingPointerStep);
                if (SnappingPointerStep == 100)
                {
                    string fn = Environment.ExpandEnvironmentVariables(DateTime.Now.ToString("'%temp%/CtrlShift'ddMMM-HHmmss'.png'"));
                    Root.FormDisplay.SnapShot(new Rectangle(Left, Top, Width, Height), fn);
                    PointerModeSnaps.Add(fn);
                    Root.trayIcon.ShowBalloonTip(100, "", string.Format(Root.Local.SnappingInPointerMessage, PointerModeSnaps.Count), ToolTipIcon.Info);
                    SnappingPointerStep = 101;      // for security
                    //System.Media.SystemSounds.Asterisk.Play();
                }
            }
            else
                SnappingPointerStep = 0;




            if ((Root.PointerMode || (!Root.FormDisplay.HasFocus() && !Root.AllowHotkeyInPointerMode)) || Root.Snapping > 0)
            {
                return;
            }
            //Console.WriteLine("process Keys");
            //if (!AltKeyPressed() && !Root.PointerMode)//&& (SavedPen>=0 || SavedTool>=0))
            if (!AltKeyPressed() && Root.AltAsOneCommand >= 1)
            {
                if (Root.PenAttr[Root.SavedPenDA] != null && Root.CurrentPen >= 0)
                {
                    Root.PenAttr[Root.CurrentPen] = Root.PenAttr[Root.SavedPenDA];
                    Root.PenAttr[Root.SavedPenDA] = null;
                    btPen[Root.CurrentPen%Root.MaxDisplayedPens].BackgroundImage = buildPenIcon(Root.PenAttr[Root.CurrentPen].Color, Root.PenAttr[Root.CurrentPen].Transparency, true, Root.PenAttr[Root.CurrentPen].ExtendedProperties.Contains(Root.FADING_PEN)
                                                             , Root.LineStyleToString(Root.PenAttr[Root.CurrentPen].ExtendedProperties), Root.PenAttr[Root.CurrentPen].Width);
                    SelectPen(Root.CurrentPen);
                    Root.UponButtonsUpdate |= 0x2;
                }

                if (SavedPen >= 0)
                {
                    SelectPen(SavedPen);
                    SavedPen = -1;
                }

                if (SavedTool >= 0)
                {
                    SelectTool(SavedTool, SavedFilled);
                    SavedTool = -1;
                    SavedFilled = -1;
                }
            }

            if (((AltKeyPressed() || Root.APIRestAltPressed) && !Root.FingerInAction) && tempArrowCursor is null)
            {
                if (Root.SpotOnAlt)
                    SpotLightTemp = true;
                tempArrowCursor = IC.Cursor;
                if (!Root.DisableArrowOnAltPress)
                {
                    try
                    {
                        IC.Cursor = cursorred;
                    }
                    catch
                    {
                        IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
                    }
                    System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y);
                };
            }
            else if (!(tempArrowCursor is null) && !(AltKeyPressed() || Root.APIRestAltPressed))
            {
                SpotLightTemp = false;
                try
                {
                    IC.Cursor = tempArrowCursor;
                    tempArrowCursor = null;
                    System.Windows.Forms.Cursor.Position = new Point(System.Windows.Forms.Cursor.Position.X, System.Windows.Forms.Cursor.Position.Y);
                }
                catch
                {
                    Program.WriteErrorLog("silent exception in IC.Cursor = tempArrowCursor;");
                }
            }

            //if (!Root.FingerInAction && (!Root.PointerMode || Root.AllowHotkeyInPointerMode) && Root.Snapping <= 0)

            /* // Kept for debug if required
            if (OneKeyPressed)
                using(StreamWriter sw = File.AppendText("LogKey.txt"))
                {
                    sw.WriteLine(Root.FingerInAction ? "Finger" : "notFinger");
                    Console.WriteLine(Root.FingerInAction ? "Finger" : "notFinger");
                }
            */

            if (!Root.FingerInAction)
            {
                bool control = ((short)(GetKeyState(VK_LCONTROL) | GetKeyState(VK_RCONTROL)) & 0x8000) == 0x8000;
                //bool alt = (((short)(GetKeyState(VK_LMENU) | GetKeyState(VK_RMENU)) & 0x8000) == 0x8000);
                int alt = Root.AltAsOneCommand == 2 ? -1 : (AltKeyPressed() ? 1 : 0);
                bool shift = ((short)(GetKeyState(VK_LSHIFT) | GetKeyState(VK_RSHIFT)) & 0x8000) == 0x8000;
                bool win = ((short)(GetKeyState(VK_LWIN) | GetKeyState(VK_RWIN)) & 0x8000) == 0x8000;

                bool recomputePens;
                
                if (Root.PensExtraSet && ((shift || control) != oldShiftPensExtra))
                {
                    recomputePens = true;
                    //Console.Write("!!!!! {0} {1} {2} ", (shift || control), FirstPenDisplayed != 0, ((shift || control) ^ (FirstPenDisplayed = 0)));
                    if(oldShiftPensExtra != null)
                        FirstPenDisplayed = (FirstPenDisplayed == 0)? Root.MaxDisplayedPens : 0;
                        while (!Root.PenEnabled[FirstPenDisplayed])
                            FirstPenDisplayed++;
                    //Console.WriteLine(" !! {0}", FirstPenDisplayed);
                }
                else
                    recomputePens = false;
                oldShiftPensExtra = (shift || control);
            

                if (recomputePens)
                    recomputePensSet(FirstPenDisplayed, Root.CurrentPen);

                if (Root.Hotkey_Pens[0].ConflictWith(Root.Hotkey_Pens[1]))
                { // same hotkey for pen 0 and pen 1 : we have to rotate through pens
                    pressed = ((GetKeyState(Root.Hotkey_Pens[0].Key) & 0x8000) == 0x8000) && Root.Hotkey_Pens[0].ModifierMatch(control, alt, shift, win);
                    if (pressed && !LastPenStatus[0])
                    {
                        int p = LastPenSelected + 1;
                        if (p >= Root.MaxPenCount)
                            p = 0;
                        while (!Root.PenEnabled[p])
                        {
                            p += 1;
                            if (p >= Root.MaxPenCount)
                                p = 0;
                        }
                        LongHkPress = DateTime.Now.AddSeconds(Root.LongHKPressDelay);
                        CmdPen(btPen[p], false);
                    }
                    if (LastPenStatus[0] && !pressed)
                        LongHkPress = DateTime.Now.AddYears(1);
                    if (LastPenStatus[0] && pressed && DateTime.Now.CompareTo(LongHkPress) > 0)
                    {
                        LongHkPress = DateTime.Now.AddYears(1);
                        btColor_LongClick(btPen[Root.CurrentPen]);
                    }
                    LastPenStatus[0] = pressed;
                }
                else
                { // standard behavior
                    for (int p = 0; p < Root.MaxDisplayedPens; p++)
                    {
                        pressed = ((GetKeyState(Root.Hotkey_Pens[p].Key) & 0x8000) == 0x8000) && Root.Hotkey_Pens[p].ModifierMatch(control && !Root.PensExtraSet, alt, shift && !Root.PensExtraSet, win);
                        if (pressed && !LastPenStatus[p])
                        {
                            LongHkPress = DateTime.Now.AddSeconds(Root.LongHKPressDelay);
                            CmdPen(btPen[p], false); // behavior with ctrl or shift will be performed through FirstPenDisplayed
                        }
                        if (LastPenStatus[p] && !pressed)
                            LongHkPress = DateTime.Now.AddYears(1);
                        if (LastPenStatus[p] && pressed && DateTime.Now.CompareTo(LongHkPress) > 0)
                        {
                            LongHkPress = DateTime.Now.AddYears(1);
                            btColor_LongClick(btPen[p]);
                        }
                        LastPenStatus[p] = pressed;
                    }
                }

                // if shift is pressed in handtool we go to line tool temporaly
                if (Root.AltAsOneCommand >= 1)
                {
                    if (Root.ToolSelected == Tools.Hand && (shift || control))
                    {
                        CmdTool(btLine, false);
                        FromHandToLineOnShift = true;
                    }
                    if (FromHandToLineOnShift && !(shift || control))
                    {
                        CmdTool(btHand, false);
                        FromHandToLineOnShift = false;
                    }
                }

                PollHotkeys(new Modifiers { Control = control, Alt = alt, Shift = shift, Win = win });

                //Console.WriteLine("LongHkPress" + LongHkPress.ToBinary().ToString());
            }

            if (Root.Snapping < 0)
                Root.Snapping++;
            if (Tick % 100 == 0)
                GC.Collect();

        }

        public void recomputePensSet(int firstPen = -1, int currentPen = -1)
        {
            if(firstPen<0)
            {
                firstPen = FirstPenDisplayed;
                currentPen = Root.CurrentPen;
            }
            int i;
            bool sel;
            for (int b = 0; b < Root.MaxDisplayedPens; b++)
            {

                if (firstPen < Root.MaxDisplayedPens)
                    if ((currentPen >= Root.MaxDisplayedPens) && ((b + Root.MaxDisplayedPens) == currentPen))
                        sel = true;
                    else
                        sel = b == currentPen;
                else
                    sel = (b + Root.MaxDisplayedPens) == currentPen;

                if (sel)
                    i = currentPen - (currentPen % Root.MaxDisplayedPens);
                else
                    i = firstPen;
                try
                {
                    btPen[b].BackgroundImage.Dispose();
                }
                catch { };
                btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + i].Color, Root.PenAttr[b + i].Transparency, sel,
                                        Root.PenAttr[b + i].ExtendedProperties.Contains(Root.FADING_PEN),
                                        Root.LineStyleToString(Root.PenAttr[b + i].ExtendedProperties), Root.PenAttr[b + i].Width);// image_pen[b];
            }
            Root.UponAllDrawingUpdate = true;
            Root.UponButtonsUpdate |= 0x7;
        }

        public void PenWidth_Change(int n)
        {
            Root.GlobalPenWidth += n;
            if (Root.GlobalPenWidth < 1)
                Root.GlobalPenWidth = 1;
            IC.DefaultDrawingAttributes.Width = Root.GlobalPenWidth;
            //if (Root.CanvasCursor == 1)
            if(Root.ToolSelected != Tools.Edit && Root.ToolSelected != Tools.txtLeftAligned && Root.ToolSelected != Tools.txtRightAligned && Root.ToolSelected != Tools.NumberTag && Root.ToolSelected != Tools.Invalid)
                SetPenTipCursor();
            return;
        }

        private bool IsInsideVisibleScreen(int x, int y)
        {
            if (Root.WindowRect.Width > 0 && Root.WindowRect.Height > 0)
            {
                return ClientRectangle.Contains(x, y);
            }            
            x -= PrimaryLeft;
            y -= PrimaryTop;
            //foreach (Screen s in Screen.AllScreens)
			//	Console.WriteLine(s.Bounds);
			//Console.WriteLine(x.ToString() + ", " + y.ToString());

			foreach (Screen s in Screen.AllScreens)
				if (s.Bounds.Contains(x, y))
					return true;
			return false;
		}

		int IsMovingToolbar = 0;
		public bool ToolbarDragging { get { return IsMovingToolbar == 2; } }
		Point HitMovingToolbareXY = new Point();
		bool ToolbarMoved = false;
		private void gpButtons_MouseDown(object sender, MouseEventArgs e)
		{
			if (!Root.AllowDraggingToolbar)
				return;
			if (ButtonsEntering != 0)
				return;

			ToolbarMoved = false;
			IsMovingToolbar = 1;
			HitMovingToolbareXY.X = MousePosition.X;
			HitMovingToolbareXY.Y = MousePosition.Y;
		}

		private void gpButtons_MouseMove(object sender, MouseEventArgs e)
		{            
			if (IsMovingToolbar == 1)
			{
				if (Math.Abs(MousePosition.X - HitMovingToolbareXY.X) > 20 || Math.Abs(MousePosition.Y - HitMovingToolbareXY.Y) > 20)
					IsMovingToolbar = 2;
			}
		}

		private void gpButtons_MouseUp(object sender, MouseEventArgs e)
		{
			IsMovingToolbar = 0;
		}

		private void btInkVisible_Click(object sender, EventArgs e)
		{
			if (ToolbarMoved)
			{
				ToolbarMoved = false;
				return;
			}
            Poly.Reset();
            if (KeyCodeState(SnapInPointerKeys.Alt))
            {
                if (Root.FormCollection.IC.Ink.Strokes[0].Info().IsHidden)
                    Root.FormCollection.IC.Ink.Strokes[0].Info().IsHidden = false;
                else
                    Root.FormCollection.IC.Ink.Strokes[0].Info().IsHidden = true;
                Root.UponAllDrawingUpdate = true;
            }
            else
            Root.SetInkVisible(!Root.InkVisible);
		}

        private Stroke AddBackGround(int A, int B, int C, int D)
        {
            Stroke stk = AddRectStroke(0,0,Width ,Height , Filling.PenColorFilled);
            stk.DrawingAttributes.Transparency = (byte)(255 - A);
            stk.DrawingAttributes.Color = Color.FromArgb(A, B, C, D);
            stk.Info().IsBackground = true;
            SaveUndoStrokes();
            Root.UponAllDrawingUpdate = true;
            return stk;
        }

        private int SelectCleanBackground()
        {
            void CleanBackGround_click(object sender, EventArgs e)
            {
                (sender as Control).Parent.Tag = sender;
            }
            Form prompt = new Form();
            prompt.Width = 525;
            prompt.Height = 150;
            prompt.Text = Root.Local.BoardTitle;
            prompt.StartPosition = FormStartPosition.CenterScreen;
            prompt.TopMost = true;

            Label textLabel = new Label() { Left = 50, Top = 10, AutoSize = true, Text = Root.Local.BoardText };
            prompt.Controls.Add(textLabel);

            Button btn1 = new Button() { Text = Root.Local.BoardTransparent, Left = 25, Width = 100, Top = 30, Name = "0", DialogResult = DialogResult.Yes };
            btn1.Click += CleanBackGround_click;
            prompt.Controls.Add(btn1);

            Button btn2 = new Button() { Text = Root.Local.BoardWhite, Left = 150, Width = 100, Top = 30, Name = "1", DialogResult = DialogResult.Yes };
            btn2.Click += CleanBackGround_click;
            prompt.Controls.Add(btn2);

            Button btn3 = new Button() { Text = Root.Local.BoardGray, Left = 275, Width = 100, Top = 30, Name = "2", DialogResult = DialogResult.Yes };
            btn3.BackColor = Color.FromArgb(Root.Gray1[0], Root.Gray1[1], Root.Gray1[2], Root.Gray1[3]);
            prompt.Controls.Add(btn3);
            btn3.Click += CleanBackGround_click;

            /*Button btn4 = new Button() { Text = Root.Local.BoardGray + " (2)", Left = 400, Width = 100, Top = 30, Name = "Gray2", DialogResult = DialogResult.Yes };
            prompt.Controls.Add(btn4);
            btn4.Click += CleanBackGround_click;*/

            //Button btn5 = new Button() { Text = Root.Local.BoardBlack, Left = 25, Width = 100, Top = 60, Name = "Black", DialogResult = DialogResult.Yes };
            Button btn5 = new Button() { Text = Root.Local.BoardBlack, Left = 400, Width = 100, Top = 30, Name = "3", DialogResult = DialogResult.Yes };
            prompt.Controls.Add(btn5);
            btn5.Click += CleanBackGround_click;

            Button btnCancel = new Button() { Text = Root.Local.ButtonCancelText, Left = 350, Width = 100, Top = 80, DialogResult = DialogResult.Cancel };
            prompt.Controls.Add(btnCancel);

            AllowInteractions(true);
            TextEdited = true;
            DialogResult rst = prompt.ShowDialog();
            AllowInteractions(false);

            if (rst == DialogResult.Yes)
                return Int32.Parse((prompt.Tag as Control).Name);
            else
                return -1;
        }

        public void FadingToggle(int pen)
        {
            if (pen < 0)
                return;
            if (AltKeyPressed() && Root.PenAttr[Root.SavedPenDA] == null)
                Root.PenAttr[Root.SavedPenDA] = Root.PenAttr[pen].Clone();

            if (Root.PenAttr[pen].ExtendedProperties.Contains(Root.FADING_PEN))
            {
                Root.PenAttr[pen].ExtendedProperties.Unset(Root.FADING_PEN);;
            }
            else
                Root.PenAttr[pen].ExtendedProperties.Add(Root.FADING_PEN, Root.TimeBeforeFading);
            //btPen[pen].BackgroundImage = buildPenIcon(Root.PenAttr[pen].Color, Root.PenAttr[pen].Transparency, true, Root.PenAttr[pen].ExtendedProperties.Contains(Root.FADING_PEN));
            //Root.UponButtonsUpdate |= 0x2;
            SelectPen(pen);
        }

        public void btClear_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdClear(lp.Value);
        }

        /// <summary>Command behind btClear_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdClear(bool longPress)
        {
            //if(sender != null)
            //    (sender as Button).RightToLeft = RightToLeft.No;
            btClear.RightToLeft = RightToLeft.No;

            StopAllZooms();

            Poly.Reset();
            if (longPress)
            {   
                int rst = SelectCleanBackground();
                if (rst >= 0)
                {
                    Root.BoardSelected = rst;
                }
                else
                    return;
            }
			//Root.ClearInk(false); <-- code exploded inhere removing clearcanvus
            Root.FormCollection.IC.Ink.DeleteStrokes();
            InprogressSelection = null;
            StrokesSelection.Clear();
            if (Root.BoardSelected == 1) // White
                AddBackGround(255, 255, 255, 255);
            else if (Root.BoardSelected == 2) // Customed
                AddBackGround(Root.Gray1[0], Root.Gray1[1], Root.Gray1[2], Root.Gray1[3]);
            else if (Root.BoardSelected == 3) // Black
                AddBackGround(255, 0, 0, 0);
            SaveUndoStrokes();
            // transferred from ClearInk to prevent some blinking
            if (Root.BoardSelected == 0)
            {
                Root.FormDisplay.ClearCanvus();
            }
            Root.FormDisplay.DrawButtons(true);
            Root.FormDisplay.UpdateFormDisplay(true);
        }

        private void btUndo_Click(object sender, EventArgs e)
		{
			if (ToolbarMoved)
			{
				ToolbarMoved = false;
				return;
			}

			if (!Root.InkVisible)
				Root.SetInkVisible(true);

            if (Root.LassoMode)
            {
                InprogressSelection = null;
                Root.UponAllDrawingUpdate = true;
            }
            else
			    Root.UndoInk();
		}

        public void SelectNextLineStyle(object sender)
        {   
            for (int b = 0; b < Root.MaxPenCount; b++)
                if ((Button)sender == btPen[b])
                {
                    // inspired from FormOptions / comboPensLineStyle_Changed
                    if (AltKeyPressed() && Root.PenAttr[Root.SavedPenDA] == null)
                        Root.PenAttr[Root.SavedPenDA] = Root.PenAttr[b].Clone();
                    string s = Root.NextLineStyleString(Root.LineStyleToString(Root.PenAttr[b].ExtendedProperties),true);
                    DashStyle ds = Root.LineStyleFromString(s);
                    if (ds == DashStyle.Custom)
                        Root.PenAttr[b].ExtendedProperties.Unset(Root.DASHED_LINE_GUID);
                    else
                        Root.PenAttr[b].ExtendedProperties.Add(Root.DASHED_LINE_GUID, ds);
                    btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                            Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN), 
                                                            Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties),Root.PenAttr[b + FirstPenDisplayed].Width);
                    if((b + FirstPenDisplayed) == Root.CurrentPen)
                        SelectPen(Root.CurrentPen);
                    Root.UponButtonsUpdate |= 0x2;  // necessary in case b!= from CurrentPen
                }
        }

        public void btColor_LongClick(object sender)
        {
            for (int b = 0; b < Root.MaxPenCount; b++)
                if ((Button)sender == btPen[b])
                {
                    AllowInteractions(true);
                    //ToThrough();
                    TextEdited = true;

                    SelectPen(b + FirstPenDisplayed);
                    Root.UponButtonsUpdate |= 0x2;
                    float w = Root.PenAttr[b + FirstPenDisplayed].Width;
                    if (PenModifyDlg.ModifyPen(ref Root.PenAttr[b + FirstPenDisplayed]))
                    {
                        if(w!= Root.PenAttr[b + FirstPenDisplayed].Width)
                            LastPenSelected = -1;
                        if ((Root.ToolSelected == Tools.Move) || (Root.ToolSelected == Tools.Copy) || (Root.ToolSelected == Tools.Edit)) // if move
                            SelectTool(Tools.Hand,Filling.Empty);
                        //PreparePenImages(Root.PenAttr[b].Transparency, ref image_pen[b], ref image_pen_act[b]);
                        //btPen[b].Image = image_pen_act[b];
                        btPen[b].BackgroundImage = buildPenIcon(Root.PenAttr[b + FirstPenDisplayed].Color, Root.PenAttr[b + FirstPenDisplayed].Transparency, false,
                                                                Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties.Contains(Root.FADING_PEN),
                                                                Root.LineStyleToString(Root.PenAttr[b + FirstPenDisplayed].ExtendedProperties), Root.PenAttr[b + FirstPenDisplayed].Width);// image_pen[b];
                        //btPen[b].FlatAppearance.MouseDownBackColor = Root.PenAttr[b].Color;
                        //btPen[b].FlatAppearance.MouseOverBackColor = Root.PenAttr[b].Color;
                        SelectPen(b + FirstPenDisplayed);
                        Root.UponButtonsUpdate |= 0x2;
                    };
                    AllowInteractions(false);
                    //ToUnThrough();
                }
            if (ExtraPensByClick)
            {
                FirstPenDisplayed = 0;
                while (!Root.PenEnabled[FirstPenDisplayed])
                    FirstPenDisplayed++;
                recomputePensSet(FirstPenDisplayed, Root.CurrentPen);
                ExtraPensByClick = false;
            }
        }

        public void btColor_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdPen(sender, lp.Value);
        }

        /// <summary>Command behind btColor_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdPen(object sender, bool longPress)
        {
            Poly.Reset();
            //Console.WriteLine(string.Format("{1},t = {0:N3}", tsp.TotalSeconds,e.ToString()));
            if (longPress)
            {
                btColor_LongClick(sender);
            }

            for (int b = 0; b < Root.MaxPenCount; b++)
                if ((Button)sender == btPen[b])
                {
                    if (Root.ButtonClick_For_LineStyle && b == Root.CurrentPen)
                        SelectNextLineStyle(btPen[b]);
                    SelectPen(b + FirstPenDisplayed);
                    if (Root.ToolSelected == Tools.Invalid || Root.ToolSelected == Tools.Move || Root.ToolSelected == Tools.Copy || Root.ToolSelected == Tools.Scale || Root.ToolSelected == Tools.Rotate
                        || (Root.ToolSelected == Tools.Edit || Root.PanMode  || Root.EraserMode )) // if move
                        SelectTool(Tools.Hand, Filling.Empty);
                }
            if(ExtraPensByClick)
            {
                FirstPenDisplayed = 0;
                while (!Root.PenEnabled[FirstPenDisplayed])
                    FirstPenDisplayed++;
                recomputePensSet(FirstPenDisplayed, Root.CurrentPen);
                ExtraPensByClick = false;
            }        
        }

        bool ExtraPensByClick = false;

        private void ExtraPensBtn_Click(object sender, EventArgs e)
        {
            if (FirstPenDisplayed == 0)
                FirstPenDisplayed = Root.MaxDisplayedPens;
            else
                FirstPenDisplayed = 0;
            while (!Root.PenEnabled[FirstPenDisplayed])
                FirstPenDisplayed++;
            recomputePensSet(FirstPenDisplayed, Root.CurrentPen);
            ExtraPensByClick = true;
        }

        private void btVideo_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdVideo(lp.Value);
        }

        /// <summary>Command behind btVideo_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdVideo(bool longPress)
        {
            // long click  = start/stop ; short click = pause(start if not started)/resume
            Poly.Reset();
            if (Root.VideoRecordMode == VideoRecordMode.NoVideo) // button should be hidden but as security we do the check
                return;

            if (Root.VideoRecInProgress == VideoRecInProgress.Stopped) // no recording so we start
            {
                VideoRecordStart();
            }
            else if ((longPress) || Root.VideoRecordMode == VideoRecordMode.OBSBcst) // there is only start/stop for Broadcast 
            {
                VideoRecordStop();
            }
            else if (Root.VideoRecInProgress == VideoRecInProgress.Recording)
            {
                VideoRecordPause();
            }
            else // recording & Shortclick & paused
            {
                VideoRecordResume();
            }
        }

        public void VideoRecordStart()
        {
            Root.VideoRecordCounter += 1;
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                Root.VideoRecordWindowInProgress = true;
                btSnap_Click(null, null);
            }
            else
            {
                /*try
                {
                    Console.Write("-->" + (Root.ObsRecvTask == null).ToString());
                    if (Root.ObsRecvTask != null)
                        Console.Write(" ; " + Root.ObsRecvTask.IsCompleted.ToString());
                }
                finally
                {
                    Console.WriteLine();
                }*/
                if (Root.ObsRecvTask == null || Root.ObsRecvTask.IsCompleted)
                {
                    Root.ObsRecvTask = Task.Run(() => ReceiveObsMesgs(this));
                }
                Task.Run(() => ObsStartRecording(this));
            }
        }
        public void VideoRecordStartFFmpeg(Rectangle rect)
        {
            const int VERTRES = 10;
            const int DESKTOPVERTRES = 117;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            int LogicalScreenHeight = GetDeviceCaps(screenDc, VERTRES);
            int PhysicalScreenHeight = GetDeviceCaps(screenDc, DESKTOPVERTRES);
            float ScreenScalingFactor = (float)PhysicalScreenHeight / (float)LogicalScreenHeight;
            ReleaseDC(IntPtr.Zero, screenDc);

            rect.X = (int)(rect.X * ScreenScalingFactor);
            rect.Y = (int)(rect.Y * ScreenScalingFactor);
            rect.Width = (int)(rect.Width * ScreenScalingFactor / 2) * 2;
            rect.Height = (int)(rect.Height * ScreenScalingFactor / 2) * 2;

            Root.FFmpegProcess = new Process();
            Root.CurrentVideoFileName = Root.ExpandVarCmd(Root.FFMpegFileName, rect.X, rect.Y, rect.Width, rect.Height);
            Root.IndexRecordCounter = 0;
            Root.CurrentVideoStartTime = DateTime.Now;
            string[] cmdArgs = Root.ExpandVarCmd(Root.FFMpegCmd, rect.X, rect.Y, rect.Width, rect.Height).Split(new char[] { ' ' }, 2);
            Console.WriteLine(cmdArgs[0]+" "+cmdArgs[1]);

            Root.FFmpegProcess.StartInfo.FileName = cmdArgs[0];
            Root.FFmpegProcess.StartInfo.Arguments = cmdArgs[1];

            Root.FFmpegProcess.StartInfo.UseShellExecute = false;
            Root.FFmpegProcess.StartInfo.CreateNoWindow = true;
            Root.FFmpegProcess.StartInfo.RedirectStandardInput  = true;
            Root.FFmpegProcess.StartInfo.RedirectStandardOutput = true;
            Root.FFmpegProcess.StartInfo.WindowStyle = ProcessWindowStyle.Minimized;
            Root.FFmpegProcess.Start();
            IntPtr ptr = Root.FFmpegProcess.MainWindowHandle;
            ShowWindow(ptr.ToInt32(), 2);

            Root.VideoRecInProgress = VideoRecInProgress.Recording;
            SetVidBgImage();
            //ExitSnapping();
        }

        DateTime ObsTimeCode;
        static async Task ReceiveObsMesgs(FormCollection frm)
        {
            string HashEncode(string input)
            {
                var sha256 = new SHA256Managed();

                byte[] textBytes = Encoding.ASCII.GetBytes(input);
                byte[] hash = sha256.ComputeHash(textBytes);

                return System.Convert.ToBase64String(hash);
            }

            CancellationToken ct = frm.Root.ObsCancel.Token;
            frm.Root.VideoRecordWindowInProgress = true;
            if (ct.IsCancellationRequested)
            {
                frm.Root.VideoRecordWindowInProgress = false;
                return;
            }
#if !ppInkSmall
            if (frm.Root.ObsWs == null)
            {
                frm.Root.ObsWs = new ClientWebSocket();
                //Console.WriteLine("WS Created");
            }
#else
            return;
#endif
            var rcvBytes = new byte[4096];
            var rcvBuffer = new ArraySegment<byte>(rcvBytes);
            WebSocketReceiveResult rcvResult;
            if (frm.Root.ObsWs.State != WebSocketState.Open)
            {
                try
                {
                    await frm.Root.ObsWs.ConnectAsync(new Uri(frm.Root.ObsUrl), new CancellationTokenSource(200).Token);

                    await SendInWs(frm.Root.ObsWs, "GetAuthRequired", ct);
                    rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                    string st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);

                    var ReturnStructure = (Dictionary<string, object>)st.FromJson<object>();
                    if ((ReturnStructure["authRequired"] as bool?) != true)
                        throw new Exception("authentification not required whereas mandatory");
                    string challenge = ReturnStructure["challenge"] as string;// st.Substring(i, j - i);
                    string salt = ReturnStructure["salt"] as string;// st.Substring(i, j - i);

                    string authResponse = HashEncode(HashEncode(frm.Root.ObsPwd + salt) + challenge);
                    await SendInWs(frm.Root.ObsWs, "Authenticate", ct, ",\"auth\": \"" + authResponse + "\"");
                    rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                    st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);
                    if (!st.Contains("\"ok\""))
                        throw new Exception("authentification failed");
                }
                catch
                {
                    try
                    {
                        await frm.Root.ObsWs.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Authentication failed", new CancellationTokenSource(200).Token);
                    }
                    catch { };
                    frm.Root.ObsWs = null;
                    frm.Root.ObsRecvTask = null;
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Dead;
                    frm.Root.VideoRecordWindowInProgress = false;
                    frm.Root.ObsCancel.Cancel();
                    frm.btVideo.BackgroundImage = FormCollection.getImgFromDiskOrRes("VidDead", frm.ImageExts);
                }
            }
            frm.Root.VideoRecordWindowInProgress = false;
            while (frm.Root.ObsWs != null && frm.Root.ObsWs.State == WebSocketState.Open && !ct.IsCancellationRequested) // && frm.Root.VideoRecInProgress == VideoRecInProgress.Recording )
            {
                //Console.WriteLine("Awaiting....");
                rcvResult = await frm.Root.ObsWs.ReceiveAsync(rcvBuffer, ct);
                //Console.WriteLine("Received....");
                if (ct.IsCancellationRequested)
                    return;
                string st = Encoding.UTF8.GetString(rcvBuffer.Array, 0, rcvResult.Count);
                //Console.WriteLine("resp = " + st);
                var ReturnStructure = (Dictionary<string, object>)st.FromJson<object>();
                object getFromReturnStructure(string k)
                {
                    object o;
                    if (!ReturnStructure.TryGetValue(k, out o))
                        o = null;
                    return o;
                }

                try { frm.Root.CurrentVideoFileName = ReturnStructure["recordingFilename"] as string; } catch { }
                try
                {
                    string stime = ReturnStructure["recordTimecode"] as string;
                    frm.ObsTimeCode = DateTime.ParseExact(stime, "H:mm:ss.fff", CultureInfo.InvariantCulture);                    
                } catch { }

                if (st.Contains("\"RecordingStopped\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                else if (st.Contains("\"RecordingPaused\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Paused;
                else if (st.Contains("StreamStopping"))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                else if (st.Contains("StreamStarted"))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Streaming;
                else if (st.Contains("\"RecordingStarted\"") || st.Contains("\"RecordingStarting\"") || st.Contains("\"RecordingResumed\""))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Recording;
                // cases from getInitialStatus;
                //else if (st.Contains("\"recording - paused\": true") || st.Contains("\"recording-paused\": true") || st.Contains("\"isRecordingPaused\": true"))
                else if ((getFromReturnStructure("recording-paused") as bool? == true) || (getFromReturnStructure("isRecordingPaused") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Paused;
                //else if (st.Contains("\"recording\": true") || st.Contains("\"isRecording\": true"))
                else if ((getFromReturnStructure("recording") as bool? == true)|| (getFromReturnStructure("isRecording") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Recording;
                //else if (st.Contains("\"streaming\": true"))
                else if ((getFromReturnStructure("streaming") as bool? == true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Streaming;
                //else if (st.Contains("\"recording\": false") || st.Contains("\"isRecording\": false") || st.Contains("\"streaming\": false"))
                else if ((getFromReturnStructure("recording") as bool? != true) && (getFromReturnStructure("isRecording") as bool? != true) && (getFromReturnStructure("streaming") as bool? != true))
                    frm.Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                frm.SetVidBgImage();
                //Console.WriteLine("vidbg " + frm.Root.VideoRecInProgress.ToString());
                // for unknown reasons, button update seems unreliable : robustify repeating update after 100ms
                Thread.Sleep(100);
                frm.SetVidBgImage();
                //Console.WriteLine(frm.btVideo.BackgroundImage.ToString()+" vidbg2 " + frm.Root.UponButtonsUpdate);
            }
            frm.btVideo.BackgroundImage = FormCollection.getImgFromDiskOrRes("VidDead", frm.ImageExts); // the recv task is dead so we put the cross;
            //Console.WriteLine("endoft");
        }

        static async Task ObsStartRecording(FormCollection frm)
        {
            //Console.WriteLine("StartRec");
#if ppInkSmall
            return;
#endif
            while ((frm.Root.ObsWs == null || frm.Root.VideoRecordWindowInProgress) && !frm.Root.ObsCancel.Token.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            frm.Root.CurrentIndexFileName = "";
            frm.Root.IndexRecordCounter = 0;
            if (frm.Root.VideoRecordMode == VideoRecordMode.OBSRec)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StartRecording", frm.Root.ObsCancel.Token));
            else if (frm.Root.VideoRecordMode == VideoRecordMode.OBSBcst)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StartStreaming", frm.Root.ObsCancel.Token));
            await Task.Delay(100);
            await Task.Run(() => SendInWs(frm.Root.ObsWs, "GetStreamingStatus", frm.Root.ObsCancel.Token));
            //Console.WriteLine("ExitStartRec");
        }

        public void VideoRecordStop()
        {
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                Root.FFmpegProcess.StandardInput.WriteLine("q");    // to stop properly stops correctly file
                Thread.Sleep(250);
                try { Root.FFmpegProcess.Kill(); } catch { };
                Root.VideoRecInProgress = VideoRecInProgress.Stopped;
                btVideo.BackgroundImage = getImgFromDiskOrRes("VidStop", ImageExts);
                Root.UponButtonsUpdate |= 0x2;
            }
            else
            {
                if (Root.ObsRecvTask == null || Root.ObsRecvTask.IsCompleted)
                {
                    Root.ObsRecvTask = Task.Run(() => ReceiveObsMesgs(this));
                }
                Task.Run(() => ObsStopRecording(this));
            }
            Root.CurrentVideoFileName = "";
            Root.CurrentIndexFileName = "";            
        }

        static async Task ObsStopRecording(FormCollection frm)
        {
            while ((frm.Root.ObsWs == null || frm.Root.VideoRecordWindowInProgress) && !frm.Root.ObsCancel.Token.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            if (frm.Root.VideoRecordMode == VideoRecordMode.OBSRec)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StopRecording", frm.Root.ObsCancel.Token));
            else if (frm.Root.VideoRecordMode == VideoRecordMode.OBSBcst)
                await Task.Run(() => SendInWs(frm.Root.ObsWs, "StopStreaming", frm.Root.ObsCancel.Token));
        }

        public void VideoRecordPause()
        {
            if (Root.VideoRecordMode == VideoRecordMode.FfmpegRec)
            {
                VideoRecordStop();
            }
            else if (Root.VideoRecordMode == VideoRecordMode.OBSRec)
                Task.Run(() => SendInWs(Root.ObsWs, "PauseRecording", Root.ObsCancel.Token));
            else if (Root.VideoRecordMode == VideoRecordMode.OBSRec)
                Task.Run(() => ObsStopRecording(this));
        }

        public void VideoRecordResume()
        {
            Task.Run(() => SendInWs(Root.ObsWs, "ResumeRecording", Root.ObsCancel.Token));
        }

        static async Task SendInWs(ClientWebSocket ws, string cmd, CancellationToken ct, string parameters = "")
        {
            int i = (int)(DateTime.UtcNow.TimeOfDay.TotalMilliseconds);
            //Console.WriteLine(i.ToString()+" : enter " + cmd);
            string msg = string.Format("{{\"message-id\":\"{0}\",\"request-type\":\"{1}\" {2} }}", i, cmd, parameters);
            byte[] sendBytes = Encoding.UTF8.GetBytes(msg);
            var sendBuffer = new ArraySegment<byte>(sendBytes);
            while ((ws.State != WebSocketState.Open) && !ct.IsCancellationRequested)// frm.Root.ObsWs.State != WebSocketState.Open)
                await Task.Delay(50);
            await ws.SendAsync(sendBuffer, WebSocketMessageType.Text, true, ct);
            //Console.WriteLine("exit " + cmd);
        }

        private void btClear_RightToLeftChanged(object sender, EventArgs e)
        {
            /* work in progress
            if((sender as Button).RightToLeft == RightToLeft.No)
                (sender as Button).BackgroundImage = global::gInk.Properties.Resources.blackboard;
            else 
                (sender as Button).BackgroundImage = global::gInk.Properties.Resources.garbage;
            */
            btClear.BackgroundImage = getImgFromDiskOrRes("garbage", ImageExts);
            //Console.WriteLine("R2L " + (sender as Button).Name + " . " + (sender as Button).RightToLeft.ToString());
            Root.UponButtonsUpdate |= 0x2;
        }

        public void SetTagNumber(string init = "")
        {
            AllowInteractions(true);
            //ToThrough();
            int k = -1;
            FormInput inp = new FormInput(Root.Local.DlgTagCaption, Root.Local.DlgTagLabel, "", false, Root, null, false);
            string s = init;
            if (init == "")
                s = String.Format(Root.TagFormatting, Root.TagNumbering, (Char)(64 + Root.TagNumbering), (Char)(96 + Root.TagNumbering));
            inp.TextIn(s);
            while (inp.TextOut().Length > 0)
            {
                if (init == "")
                    if (inp.ShowDialog() == DialogResult.Cancel)
                    {
                        inp.TextIn("");
                        break;
                    }
                init = "";
                if (Int32.TryParse(inp.TextOut(), out k))
                {
                    Root.TagFormatting = Root.TagFormattingList[0];
                    break;
                }
                if ('A' <= inp.TextOut()[0] && inp.TextOut()[0] <= 'Z')
                {
                    k = inp.TextOut()[0] - 'A' + 1;
                    Root.TagFormatting = Root.TagFormattingList[1];
                    break;
                }
                if ('a' <= inp.TextOut()[0] && inp.TextOut()[0] <= 'z')
                {
                    k = inp.TextOut()[0] - 'a' + 1;
                    Root.TagFormatting = Root.TagFormattingList[2];
                    break;
                }
            }
            AllowInteractions(false);
            //ToUnThrough();
            if (inp.TextOut().Length == 0) return;
            Root.TagNumbering = k;
        }

        private void FontBtn_Modify()
        {
            AllowInteractions(true);
            FontDlg.Font = new Font(TextFont, (float)TextSize, (TextItalic ? FontStyle.Italic : FontStyle.Regular) | (TextBold ? FontStyle.Bold : FontStyle.Regular));
            if (FontDlg.ShowDialog() == DialogResult.OK)
            {
                TextFont = FontDlg.Font.Name;
                TextItalic = (FontDlg.Font.Style & FontStyle.Italic) != 0;
                TextBold = (FontDlg.Font.Style & FontStyle.Bold) != 0;
                TextSize = (int)FontDlg.Font.Size;
            }
            AllowInteractions(false);
        }
        private void TagFontBtn_Modify()
        {
            AllowInteractions(true);
            FontDlg.Font = new Font(TagFont, (float)TagSize, (TagItalic ? FontStyle.Italic : FontStyle.Regular) | (TagBold ? FontStyle.Bold : FontStyle.Regular));
            if (FontDlg.ShowDialog() == DialogResult.OK)
            {
                TagFont = FontDlg.Font.Name;
                TagItalic = (FontDlg.Font.Style & FontStyle.Italic) != 0;
                TagBold = (FontDlg.Font.Style & FontStyle.Bold) != 0;
                TagSize = (int)FontDlg.Font.Size;
            }
            AllowInteractions(false);
        }

        public void btTool_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdTool(sender, lp.Value);
        }

        /// <summary>Command behind btTool_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdTool(object sender, bool longPress)
        {
            //btClear.RightToLeft = RightToLeft.No;

            if(ClipartsDlg.Visible)
            {
                //Console.WriteLine("Close ClipArtDlg");
                ClipartsDlg.Close();
            }

            int i = -1;
            if (((Button)sender).Name.Contains("Hand"))
            {
                CustomizeAndOpenSubTools(-1 , "SubToolsHand", new string[] { "tool_hand_act", "tool_hand_filledC", "tool_hand_out", "tool_hand_filledW", "tool_hand_filledB" },Root.Local.HandSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.Hand,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.Hand,Filling.PenColorFilled); return true; },
                                                             ii => { SelectTool(Tools.Hand,Filling.Outside ); return true; },
                                                             ii => { SelectTool(Tools.Hand,Filling.WhiteFilled); return true; },
                                                             ii => { SelectTool(Tools.Hand,Filling.BlackFilled ); return true; } });
                i = Tools.Hand;
                
            }
            else if (((Button)sender).Name.Contains("Line"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsLines", new string[] { "tool_line_act", "tool_mlines", "tool_mlines_filledC", "tool_mlines_out", "tool_mlines_filledW", "tool_mlines_filledB" }, Root.Local.LineSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.Line,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.Poly ,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.Poly ,Filling.PenColorFilled); return true; },
                                                             ii => { SelectTool(Tools.Poly, Filling.Outside); return true; },
                                                             ii => { SelectTool(Tools.Poly,Filling.WhiteFilled); return true; },
                                                             ii => { SelectTool(Tools.Poly,Filling.BlackFilled ); return true; } });
            i = Root.ToolSelected == Tools.Poly ? Tools.Poly : Tools.Line;    // to keep filled
            }

            else if (((Button)sender).Name.Contains("Rect"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsRect", new string[] { "tool_rect_act", "tool_rect_filledC", "tool_rect_out", "tool_rect_filledW", "tool_rect_filledB" }, Root.Local.RectSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.Rect,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.Rect,Filling.PenColorFilled); return true; },
                                                             ii => { SelectTool(Tools.Rect,Filling.Outside); return true; },
                                                             ii => { SelectTool(Tools.Rect,Filling.WhiteFilled); return true; },
                                                             ii => { SelectTool(Tools.Rect,Filling.BlackFilled); return true; } });
                i = Tools.Rect;

            }
            else if (((Button)sender).Name.Contains("Oval"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsOval", new string[] { "tool_oval_act", "tool_oval_filledC", "tool_oval_out", "tool_oval_filledW", "tool_oval_filledB" }, Root.Local.OvalSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.Oval,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.Oval,Filling.PenColorFilled); return true; },
                                                             ii => { SelectTool(Tools.Oval,Filling.Outside ); return true; },
                                                             ii => { SelectTool(Tools.Oval,Filling.WhiteFilled); return true; },
                                                             ii => { SelectTool(Tools.Oval,Filling.BlackFilled ); return true; } });
                i = Tools.Oval;

            }
            else if (((Button)sender).Name.Contains("Arrow"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsArrow", new string[] { "tool_enAr_act", "tool_stAr_act" }, Root.Local.ArrowSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.StartArrow ,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.EndArrow ,Filling.Empty); return true; } });
                if (longPress)
                {
                    AllowInteractions(true);
                    ArrowSelDlg dlg = new ArrowSelDlg(Root);
                    dlg.ShowDialog();//==DialogResult.Cancel
                    if(--Root.CurrentArrow<0)
                        Root.CurrentArrow=Root.ArrowHead.Count-1;
                    AllowInteractions(false);
                }
                i = Root.DefaultArrow_start ? Tools.EndArrow : Tools.StartArrow;
            }
            else if (((Button)sender).Name.Contains("Numb"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsNumb", new string[] { "tool_numb_act", "tool_numb", "tool_numb_fillW", "tool_numb_fillB" }, Root.Local.NumberSubToolsHints,
                     new Func<int, bool>[] { ii => { SelectTool(Tools.NumberTag,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.NumberTag,Filling.PenColorFilled); return true; },  // the setNumber is done in the Case PenColorFilled
                                                             //ii => { SelectTool(Tools.Oval,Filling.Outside ); return true; },
                                                             ii => { SelectTool(Tools.NumberTag,Filling.WhiteFilled); return true; },
                                                             ii => { SelectTool(Tools.NumberTag,Filling.BlackFilled ); return true; } });

                if (longPress)
                {
                    TagFontBtn_Modify();
                    return;
                }
                else
                    i = Tools.NumberTag;
            }
            else if (((Button)sender).Name.Contains("Text"))
            {
                CustomizeAndOpenSubTools(-1, "SubToolsText", new string[] { "tool_txtL_act", "tool_txtR_act" }, Root.Local.TextSubToolsHints,
                                     new Func<int, bool>[] { ii => { SelectTool(Tools.txtLeftAligned ,Filling.Empty); return true; },
                                                             ii => { SelectTool(Tools.txtRightAligned ,Filling.Empty); return true; } });

                i = Tools.txtLeftAligned;
            }
            else if (((Button)sender).Name.Contains("Edit"))
                if (longPress)
                {
                    FontBtn_Modify();
                    return;
                }
                else
                    i = Tools.Edit;
            else if (((Button)sender).Name.Contains("ClipArt"))
            {
                try
                {
                    AllowInteractions(true);
                    TextEdited = true;
                    setClipArtDlgPosition();
                    if (ClipartsDlg.Visible)
                    {
                        ClipartsDlg.Hide();
                        ClipartsDlg.Visible = false;
                    }
                    i = -1;
                    if (ClipartsDlg.ShowDialog() == DialogResult.OK)
                    {
                        //Root.ImageStamp = new ClipArtData { ImageStamp = ClipartsDlg.ImageStamp, X = ClipartsDlg.ImgSizeX, Y = ClipartsDlg.ImgSizeY, Filling = ClipartsDlg.ImageStampFilling,PatternLine = ClipartsDlg.PutClipartOnLine };
                        Root.ImageStamp = ClipartsDlg.getClipArtData();
                        if (ClipartsDlg.PutClipartOnLine)
                            i = Tools.PatternLine;
                        else
                            i = Tools.ClipArt;

                        Pattern.Line = null;
                        Pattern.LastPtIndex = -1;
                        Pattern.LastPtRemain = 0;
                    }
                }
                catch
                {
                    i = -1;
                }
                try
                {
                    AllowInteractions(false);
                }
                catch
                {
                }
                if (i < 0) return;
            }
            else if (((Button)sender).Name.Contains("Clip"))    // i.e.Clip1/Clip2/Clip3
            {
                if (longPress)
                {
                    AllowInteractions(true);
                    TextEdited = true;
                    ImageLister dlg = new ImageLister(Root);
                    dlg.StartPosition = FormStartPosition.CenterScreen;
                    //dlg.Left = gpButtons.Right - dlg.Width - 1;
                    //dlg.Top = gpButtons.Top - dlg.Height - 1;
                    dlg.FromClpBtn.Visible = false;
                    dlg.LoadImageBtn.Visible = false;
                    dlg.DelBtn.Visible = false;
                    i = -1;
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        try
                        {
                            ((Button)sender).BackgroundImage = getImgFromDiskOrRes(dlg.ImageStamp, ImageExts);
                            //((Button)sender).Tag = new ClipArtData { ImageStamp = dlg.ImageStamp, X = dlg.ImgSizeX, Y = dlg.ImgSizeY, Filling = dlg.ImageStampFilling, PatternLine = ClipartsDlg.PutClipartOnLine };
                            ((Button)sender).Tag = dlg.getClipArtData();
                            if (dlg.PutClipartOnLine)
                                i = Tools.PatternLine;
                            else
                                i = Tools.ClipArt;
                        }
                        catch
                        { // case of failure : image from Clipboard but normally handled;
                            MessageBox.Show("error when setting clipart shortcut");
                        }
                    }
                    AllowInteractions(false);
                    if (i < 0) return;
                }
                btClipSel = ((Button)sender).Tag;
                Root.ImageStamp = (ClipArtData)btClipSel;
                if (((ClipArtData)btClipSel).PatternLine)
                    i = Tools.PatternLine;
                else
                    i = Tools.ClipArt;
            }
            int f = -1;
            if (!AltKeyPressed() && Root.AltAsOneCommand>=1 & (Root.PointerMode || Root.EraserEnabled || Root.PanMode || Root.LassoMode) & SavedTool != -1) 
            {
                SavedPen = -1;
                SavedTool = -1;
                f = SavedFilled;
                SavedFilled = -1;
            }
            if (i >= Tools.Hand)
                SelectPen(LastPenSelected);
            SelectTool(i,f);
        }

        public void btEraser_Click(object sender, EventArgs e)
		{
			if (ToolbarMoved)
			{
				ToolbarMoved = false;
				return;
			}

			SelectPen(PenMode.Eraser);
		}


		private void btPan_Click(object sender, EventArgs e)
		{
            CustomizeAndOpenSubTools(-1, "PanSubTools",new string[] { "pan1_act" , "pan_copy","pan_act"  } , Root.Local.PanSubToolsHints,
                                     new Func<int, bool>[] { i => { SelectPen(LastPenSelected); SelectTool(Tools.Move); return true; },
                                                             i => { SelectPen(LastPenSelected); SelectTool(Tools.Copy); return true; },
                                                             i => { SelectPen(PenMode.Pan); return true; } });
			if (ToolbarMoved)
			{
				ToolbarMoved = false;
				return;
            }
            if(sender is int)
            {
                changeActiveTool((int)sender, true, Root.SubToolsEnabled ? 1 : -1);
            }
            else if (Root.ToolSelected == Tools.Move)
            {
                changeActiveTool(1, true, Root.SubToolsEnabled ? 1 : -1);
            }
            else if (Root.ToolSelected == Tools.Copy)
            {
                changeActiveTool(2, true, Root.SubToolsEnabled ? 1 : -1);
            }
            else
            {
                changeActiveTool(0, true, Root.SubToolsEnabled ? 1 : -1);
            }
        }

        private void btScaleRot_Click(object sender, EventArgs e)
        {
            CustomizeAndOpenSubTools(-1, "PanSubTools", new string[] { "scale_act", "rotate_act" }, Root.Local.ScaleSubToolsHints,
                                     new Func<int, bool>[] { i => { SelectPen(LastPenSelected); SelectTool(Tools.Scale); return true; },
                                                             i => { SelectPen(LastPenSelected); SelectTool(Tools.Rotate); return true; }});
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }
            if (sender is int)
            {
                changeActiveTool((int)sender, true, Root.SubToolsEnabled ? 1 : -1);
            }
            else if (Root.ToolSelected == Tools.Scale)
            {
                changeActiveTool(1, true, Root.SubToolsEnabled ? 1 : -1);
            }
            else
            {
                changeActiveTool(0, true, Root.SubToolsEnabled ? 1 : -1);
            }

        }


        private void btMagn_Click(object sender, EventArgs e)
        {
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }
            Root.MagneticRadius *= -1; //invert
            if (Root.MagneticRadius > 0)
                btMagn.BackgroundImage = getImgFromDiskOrRes("Magnetic_act", ImageExts);
            else
                btMagn.BackgroundImage = getImgFromDiskOrRes("Magnetic", ImageExts);
            Root.UponButtonsUpdate |= 0x2;
        }

        short LastF4Status = 0;

        public bool ZoomCapturing=false;
        public bool ZoomCaptured=false;
        public bool SpotLightMode = false;
        public bool SpotLightTemp = false;
       
        private void btZoom_click(object sender, EventArgs e)
        {
            if (ToolbarMoved)
            {
                ToolbarMoved = false;
                return;
            }
            if (ZoomForm.Visible)
            {
                ZoomForm.Hide();
                if ((Root.ZoomEnabled & 2) != 0)
                {
                    StartZoomCapt();
                }
                else
                {
                    SpotLightMode = true;
                    btZoom.BackgroundImage = getImgFromDiskOrRes("flashLight");
                }
            }
            else if (ZoomCapturing || ZoomCaptured)
            {
                bool z = ZoomCaptured;
                StopAllZooms();
                if(!z)
                {
                    SpotLightMode = true;
                    btZoom.BackgroundImage = getImgFromDiskOrRes("flashLight");
                }
            }
            else if (SpotLightMode)
            {
                StopAllZooms();
            }
            else
            {
                if ((Root.ZoomEnabled & 1) != 0)
                    ActivateZoomDyn();
                else // if((Root.ZoomEnabled & 2)!=0)
                    StartZoomCapt();
            }
            Root.UponButtonsUpdate |= 0x2;
        }

        public void StopAllZooms()
        {
            ZoomForm.Hide();
            if (ZoomCaptured)
            {
                IC.Ink.DeleteStrokes();
                LoadStrokes(ZoomSaveStroke);
                Root.UponAllDrawingUpdate = true;
                Root.FormDisplay.timer1_Tick(null, null);
            }
            ZoomCapturing = false;
            ZoomCaptured = false;
            //if (Root.CanvasCursor == 1)
            SetPenTipCursor();
            SpotLightMode = false;
            btZoom.BackgroundImage = getImgFromDiskOrRes("Zoom");
            Root.UponButtonsUpdate |= 0x2;
        }

        public void StartZoomCapt()
        {
            ZoomForm.Hide();
            ZoomCapturing = true;
            try
            {
                IC.Cursor = cursorred;
            }
            catch
            {
                IC.Cursor = getCursFromDiskOrRes(Root.cursorarrowFileName, System.Windows.Forms.Cursors.NoMove2D);
            }
            btZoom.BackgroundImage = getImgFromDiskOrRes("ZoomWin_act");
        }

        public void ActivateZoomDyn()
        {
            //if (Root.CanvasCursor == 1)
            SetPenTipCursor();
            ZoomForm.Width = (int)(Root.ZoomWidth * Root.ZoomScale);
            ZoomForm.Height = (int)(Root.ZoomHeight * Root.ZoomScale);
            ZoomForm.Show();
            btZoom.BackgroundImage = getImgFromDiskOrRes("Zoom_act");
        }

        public void ActivateSpot()
        {
            StopAllZooms();
            SpotLightMode = true;
            btZoom.BackgroundImage = getImgFromDiskOrRes("flashLight");
        }

        private void FormCollection_FormClosing(object sender, FormClosingEventArgs e)
        {
            // check if F4 key is pressed and we assume it's Alt+F4
			short retVal = GetKeyState(0x73);
			if ((retVal & 0x8000) == 0x8000 && (LastF4Status & 0x8000) == 0x0000)
			{
				e.Cancel = true;

				// the following block is copyed from tiSlide_Tick() where we check whether ESC is pressed
				if (Root.Snapping > 0)
				{
					ExitSnapping(false);
                    Root.VideoRecordWindowInProgress = false;
				}
				else if (Root.gpPenWidthVisible)
				{
					Root.gpPenWidthVisible = false;
					Root.UponSubPanelUpdate = true;
				}
				else if (Root.Snapping == 0)
					RetreatAndExit();
			}

            LastF4Status = retVal;
        }

        // active (-1 == none)
        // strings [inactive,active,...] ; empty string = button non visible
        // strings TextHints
        // lambda fonctions when clicking

        int subTools_activeTool = -1;
        string subTools_title;
        string[] subTools_icons=null;
        Func<int, bool>[] subTools_actions=null;

        const int ACTIVE_SUBTOOL_BORDERSIZE=3;

        public void CustomizeAndOpenSubTools(int active, string title, string [] icons, string TextHintsStr, Func<int,bool> [] clickFuncts)
        {
            if (title != "" && gpSubTools.Visible && title == subTools_title ) // already configured
                return;

            int dim = (int)Math.Round(Screen.PrimaryScreen.Bounds.Height * Root.ToolbarHeight);
            int dim2s = (int)(dim * SmallButtonNext);
            int dim3 = (int)(dim * InterButtonGap);

            subTools_title = title;
            subTools_activeTool = active;
            subTools_icons = icons;
            subTools_actions = clickFuncts;
            string[] TextHints = TextHintsStr.Split('\n');
            for(int i=0 ; i<Btn_SubTools.Length ; i++)
            {
                if (i <= icons.GetLength(0) - 1)
                {
                    Btn_SubTools[i].Visible = true;
                    Btn_SubTools[i].BackgroundImage = getImgFromDiskOrRes(icons[i], null, false);   // options plain; the chosen one gets a border
                    Btn_SubTools[i].FlatAppearance.BorderSize = i == active ? ACTIVE_SUBTOOL_BORDERSIZE : 0;
                    try
                    {
                        toolTip.SetToolTip(Btn_SubTools[i], TextHints[i]);
                    }
                    catch
                    {
                        toolTip.SetToolTip(Btn_SubTools[i], "");
                    }
                }
                else
                {
                    Btn_SubTools[i].Visible = false;
                }
                if (i == icons.GetLength(0)-1)
                {
                    int o = Root.ToolbarOrientation <= Orientation.Horizontal ? Orientation.toLeft : Orientation.toUp;
                    SetButtonPosition(Btn_SubTools[i], Btn_SubToolClose, dim3,o);
                    SetSmallButtonNext(Btn_SubToolClose, Btn_SubToolPin, dim2s,o);
                    if (Root.ToolbarOrientation <= Orientation.Horizontal)
                        gpSubTools.Width = Btn_SubToolClose.Right;
                    else
                        gpSubTools.Height = Btn_SubToolClose.Bottom;
                }
            }
            if(!gpSubTools.Visible)
            {
                SetSubBarPosition(gpSubTools, btHand);
            }
            gpSubTools.Visible = Root.SubToolsEnabled;
            Root.UponAllDrawingUpdate = true;
            Root.UponButtonsUpdate |= 0x7;
            Task.Run(() => { for (int i = 1; i <= 10; i++)
                             {
                                ColorMatrix cm = new ColorMatrix();
                                cm.Matrix00 = 1f; cm.Matrix11 = 1f; cm.Matrix22 = 1f;
                                cm.Matrix33 = i *Root.ToolbarBGColor[0] / 2550f;
                                try{ Root.FormDisplay.iaSubToolsTransparency.SetColorMatrix(cm); }catch { };
                                Root.UponAllDrawingUpdate = true;
                                Thread.Sleep(30);
                             }
            });
        }

        public void changeActiveTool(int active = -1,bool click=false,int visibility=0)     // visibility = -1 = force off ; 0 = auto ; 1 = force on
        {
            if (click)
                SubTool_Click(Btn_SubTools[active], null);
                // active buttons will be set through the click and will keep previous active state
            else
            {
                if (subTools_activeTool >= 0) Btn_SubTools[subTools_activeTool].FlatAppearance.BorderSize = 0;
                subTools_activeTool = active;
                if (subTools_activeTool >= 0) Btn_SubTools[subTools_activeTool].FlatAppearance.BorderSize = ACTIVE_SUBTOOL_BORDERSIZE;
            }
            if (visibility == -1)
                gpSubTools.Visible = false;
            else if (visibility == 1)
                gpSubTools.Visible = true;
            Root.UponButtonsUpdate |= 0x2;
        }

        private void SubTool_Click(object sender, EventArgs e)
        {
            bool First = subTools_activeTool == -1;
            if (gpSubTools_MouseOn == 2)
            {
                gpSubTools_MouseOn = 0;
                return;
            }
            Console.WriteLine("SubTool_Click");
            changeActiveTool((int)(((Button)sender).Tag),false);
            subTools_actions[(int)(((Button)sender).Tag)]((int)(((Button)sender).Tag));
            // close if not pinned
            if (!First && (int)(Btn_SubToolPin.Tag) != 1)
            {
                gpSubTools.Visible = false;
            }
            //Root.UponAllDrawingUpdate = true;
            Root.UponButtonsUpdate |= 0x2;
        }

        private void gpSubTools_MouseDown(object sender, MouseEventArgs e)
        {
            gpSubTools_MouseOn = 1;
            HitMovingToolbareXY.X = e.X;
            HitMovingToolbareXY.Y = e.Y;
        }

        private void gpSubTools_MouseMove(object sender, MouseEventArgs e)
        {
            //Console.WriteLine(e.X.ToString() + " ; " + e.Y.ToString() + " - " + HitMovingToolbareXY.X.ToString() + " ; " + HitMovingToolbareXY.Y.ToString() + " / "+ gpSubTools_MouseOn.ToString());
            if (gpSubTools_MouseOn == 1)
            {
                if (Math.Abs(e.X - HitMovingToolbareXY.X) > 20 || Math.Abs(e.Y - HitMovingToolbareXY.Y) > 20)
                    gpSubTools_MouseOn = 2;
            }
            else if (gpSubTools_MouseOn == 2)
            {
                if (e.X != HitMovingToolbareXY.X || e.Y != HitMovingToolbareXY.Y)
                {
                    int newleft = gpSubTools.Left + e.X - HitMovingToolbareXY.X;
                    int newtop = gpSubTools.Top + e.Y - HitMovingToolbareXY.Y;

                    if ( IsInsideVisibleScreen(newleft, newtop) && IsInsideVisibleScreen(newleft + gpSubTools.Width, newtop) &&
                         IsInsideVisibleScreen(newleft, newtop + gpSubTools.Height) && IsInsideVisibleScreen(newleft + gpSubTools.Width, newtop + gpSubTools.Height))
                    {
                        HitMovingToolbareXY.X = e.X - newleft + gpSubTools.Left;
                        HitMovingToolbareXY.Y = e.Y - newtop + gpSubTools.Top;
                        gpSubTools.Left = newleft;
                        gpSubTools.Top = newtop;
                        Root.UponAllDrawingUpdate = true;
                        Root.UponButtonsUpdate |= 0x5;
                    }
                }
            }
        }

        private void gpSubTools_MouseUp(object sender, MouseEventArgs e)
        {
            gpSubTools_MouseOn = 0;
        }

        private void Btn_SubToolClose_Click(object sender, EventArgs e)
        {
            gpSubTools.Visible = false;
            Root.UponAllDrawingUpdate = true;
            Root.UponButtonsUpdate |= 0x5;
        }

        private void BtnPin_Click(object sender, EventArgs e)
        {
            if((int)(Btn_SubToolPin.Tag) != 1 )
            {
                Btn_SubToolPin.Tag = 1;
                Btn_SubToolPin.BackgroundImage?.Dispose();
                Btn_SubToolPin.BackgroundImage = getImgFromDiskOrRes("pinned");
            }
            else
            {
                Btn_SubToolPin.Tag = 0;
                Btn_SubToolPin.BackgroundImage?.Dispose();
                Btn_SubToolPin.BackgroundImage = getImgFromDiskOrRes("unpinned");
            }
            Root.UponButtonsUpdate |= 0x2;
        }

        public void RestorePolylineData(Stroke st)
        {
            if (!Poly.Started)
                return;
            Point pt = st.GetPoint(st.GetPoints().Length - 1);
            IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
            Poly.Resume(st, pt.X, pt.Y);
        }

        public void AllowInteractions(bool enter)
        {
            if (enter)
            {
                if (IC.Enabled)
                {
                    tiSlide.Stop();
                    IC.Enabled = false;
                }
            }
            else
            {
                if (!IC.Enabled)
                {
                    IC.Enabled = true;
                    tiSlide.Start();
                    Select();
                }
            }
        }

        public void SaveStrokes(string fn= "ppinkSav.txt")
        {
            string outp = "";
            int l;
            DrawingAttributes da;
            using (FileStream fileout = File.Create(fn, 10, FileOptions.Asynchronous))
            {
                void writeUtf(string st)
                {
                    byte[] by = Encoding.UTF8.GetBytes(st);
                    fileout.Write(by, 0, by.Length);
                }
                writeUtf("# ppInk Stroke restoration\n");
                writeUtf("# gOneStrokeCanvus : ");
                writeUtf("# "+Root.FormDisplay.gOneStrokeCanvus.DpiX.ToString()+"; "+ Root.FormDisplay.gOneStrokeCanvus.DpiY.ToString()+"/"+
                         Root.FormDisplay.gOneStrokeCanvus.PageScale.ToString()+"-"+ Root.FormDisplay.gOneStrokeCanvus.PageUnit.ToString()+"/"+
                         Root.FormDisplay.gOneStrokeCanvus.RenderingOrigin.ToString()+"\n");
                Point pt;
                pt = new Point(0, 0);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus,ref pt);
                writeUtf("#P2IS 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(1920, 1080);
                IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#P2IS 1920,1080 -> " + pt.ToString() + "\n");
                
                pt = new Point(0, 0);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(10000, 20000);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 10000,20000 -> " + pt.ToString() + "\n");

                pt = new Point(20000, 10000);
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref pt);
                writeUtf("#IS2P 20000,10000 -> " + pt.ToString() + "\n");

                System.Windows.Forms.Control II = FromHandle(IC.Handle);
                writeUtf("# IC.Handle : ");

                pt = new Point(0, 0);
                IC.Renderer.PixelToInkSpace(IC.Handle, ref pt);
                writeUtf("#P2IS 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(1920, 1080);
                IC.Renderer.PixelToInkSpace(IC.Handle, ref pt);
                writeUtf("#P2IS 1920,1080 -> " + pt.ToString() + "\n");

                pt = new Point(0, 0);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 0,0 -> " + pt.ToString() + "\n");

                pt = new Point(10000, 20000);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 10000,20000 -> " + pt.ToString() + "\n");

                pt = new Point(20000, 10000);
                IC.Renderer.InkSpaceToPixel(IC.Handle, ref pt);
                writeUtf("#IS2P 20000,10000 -> " + pt.ToString() + "\n");

                foreach (Stroke st in Root.FormCollection.IC.Ink.Strokes)
                {
                    l = st.GetPoints().Length;
                    writeUtf("ID = " + st.Id.ToString() + "\nguid(" + l.ToString() + ") =");
                    outp = "";
                    foreach(Guid g in st.PacketDescription)
                    {
                        TabletPropertyMetrics m = st.GetPacketDescriptionPropertyMetrics(g);
                        outp += string.Format(CultureInfo.InvariantCulture,";{0},{1},{2},{3},{4}",g,m.Minimum,m.Resolution,m.Maximum,m.Units);
                    }
                    writeUtf(outp.Substring(1));
                    writeUtf("\n");
                    /*outp = "";                    
                    for (int i = 0; i < l; i++)
                    {
                        p = st.GetPoint(i);
                        outp += p.X + "," + p.Y + ";";
                    }
                    writeUtf(outp + "\n");*/
                    foreach (int i in st.GetPacketData())
                    {
                        writeUtf(";" + i.ToString());
                    }
                    writeUtf("\n");
                    Rectangle r=st.GetBoundingBox();
                    outp = "# boxed in " + r.Location.ToString() + " - " + r.Size.ToString()+"\n";
                    writeUtf(outp);
                    da = st.DrawingAttributes;
                    writeUtf("DA = Color [A=255, R=" + da.Color.R.ToString() + ", G=" + da.Color.G.ToString() + ", B=" + da.Color.B.ToString() + "] T=" + da.Transparency 
                             + (da.FitToCurve ? ", Fit, W=" : ", NotFit, W=") + da.Width.ToString() + ", S="+Root.LineStyleToString(da.ExtendedProperties)+"\n");
                    outp = "";
                    foreach (ExtendedProperty pr in st.ExtendedProperties)
                    {
                        //outp += pr.Id.ToString() + " (" + pr.Data.GetType() + ") :" + Encoding.UTF8.GetString(Encoding.Default.GetBytes(pr.Data.ToString())).Replace('\n','\r') + "\n";
                        if(pr.Id == Root.LISTOFPOINTS_GUID)
                        {
                            outp += pr.Id.ToString() + "%List:" + string.Join(";", StoredPatternPoints[(int)pr.Data])+"\n";                            
                        }
                        else
                            outp += pr.Id.ToString() + "%" + pr.Data.GetType() + ":" + pr.Data.ToString().Replace("\r", "").Replace('\n', '\a') + "\n";
                    }
                    outp += "}\n";
                    writeUtf(outp);
                }
            }
        }

        private TabletPropertyMetricUnit TabletPropertyMetricUnitFromString(string s)
        {
            if (s[0] == 'C')
                return TabletPropertyMetricUnit.Centimeters;
            else if (s[0] == 'D')
                return TabletPropertyMetricUnit.Degrees;
            else if (s[0] == 'G')
                return TabletPropertyMetricUnit.Grams;
            else if (s[0] == 'I')
                return TabletPropertyMetricUnit.Inches;
            else if (s[0] == 'P')
                return TabletPropertyMetricUnit.Pounds;
            else if (s[0] == 'R')
                return TabletPropertyMetricUnit.Radians;
            else if (s[0] == 'S')
                return TabletPropertyMetricUnit.Seconds;
            else
                return TabletPropertyMetricUnit.Default;
        }

        public void LoadStrokes(string fn = "ppinkSav.txt")
        {
            if (!File.Exists(fn))
                return;
            using (StreamReader fileout = new StreamReader(fn, System.Text.Encoding.UTF8))
            {
                int j, l;
                Stroke stk=null;
                string st;
                    
                st = fileout.ReadLine();
                if (!st.StartsWith("# ppInk"))
                    return;
                do
                {
                    st = fileout.ReadLine();
                }
                while (st !=null && st.StartsWith("#"));
                while (st !=null && st.StartsWith("ID"))
                {
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    //                    writeUtf("ID " + st.Id.ToString() + "; guid(" + l.ToString() + ") = ");                    
                    if (!st.StartsWith("guid"))
                        return;
                    j = st.IndexOf("=");                  
                    TabletPropertyDescriptionCollection td = new TabletPropertyDescriptionCollection();
                    foreach(string s in st.Substring(j + 1).Split(';'))
                    {//CultureInfo.InvariantCulture,";{0},{1},{2},{3},{4}",g,m.Minimum,m.Resolution,m.Maximum,m.Units
                        string[] sa = s.Split(',');
                        Guid g = Guid.Parse(sa[0]);
                        TabletPropertyMetrics m = new TabletPropertyMetrics()
                        {
                            Minimum = int.Parse(sa[1]),
                            Resolution = float.Parse(sa[2], CultureInfo.InvariantCulture),
                            Maximum = int.Parse(sa[3]),
                            Units = TabletPropertyMetricUnitFromString(sa[4])
                        };
                        td.Add(new TabletPropertyDescription(g, m));
                    }
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    if(!st.StartsWith(";"))
                        return;
                    int[] a = Array.ConvertAll(st.Substring(1).Split(';'), int.Parse);
                    stk = IC.Ink.CreateStroke(a, td);

                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));

                    if (!st.StartsWith("DA"))
                        return;
                    j = st.IndexOf("R=")+2;
                    l = st.IndexOf(",", j);
                    int R = int.Parse(st.Substring(j, l - j));
                    j = st.IndexOf("G=") + 2;
                    l = st.IndexOf(",", j);
                    int G = int.Parse(st.Substring(j, l - j));
                    j = st.IndexOf("B=") + 2;
                    l = st.IndexOf("]", j);
                    int B = int.Parse(st.Substring(j, l - j));
                    stk.DrawingAttributes.Color = Color.FromArgb(R, G, B);
                    j = st.IndexOf("T=") + 2;
                    l = st.IndexOf(",", j);
                    stk.DrawingAttributes.Transparency = byte.Parse(st.Substring(j, l - j));
                    stk.DrawingAttributes.FitToCurve = !st.Contains("NotFit");
                    j = st.IndexOf("W=") + 2;
                    l = st.IndexOf(",", j);
                    stk.DrawingAttributes.Width = float.Parse(st.Substring(j, l - j), CultureInfo.InvariantCulture);
                    j = st.IndexOf("S=") + 2;
                    if (j > 0)
                    {
                        l = st.Length;
                        DashStyle ds = Root.LineStyleFromString(st.Substring(j, l - j));
                        if (ds != DashStyle.Custom)
                        {
                            stk.DrawingAttributes.ExtendedProperties.Add(Root.DASHED_LINE_GUID, ds);
                        }
                        //else
                        //    stk.DrawingAttributes.ExtendedProperties.Unset(Root.DASHED_LINE_GUID);
                    }
                    //else
                    //    stk.DrawingAttributes.ExtendedProperties.Unset(Root.DASHED_LINE_GUID);
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st.StartsWith("#"));
                    Guid guid;
                    while(st != "}")
                    {
                        j = st.IndexOf('%');
                        guid = new Guid(st.Substring(0, j));
                        j++;
                        l = st.IndexOf(':', j);
                        string st1 = st.Substring(j, l - j);
                        string st2 = st.Substring(l + 1);
                        object obj = null;
                        if (guid == Root.LISTOFPOINTS_GUID)
                        {
                            st2=st2.Replace("{X=", "").Replace(",Y=", ",").Replace("}", "");
                            ListPoint pts = new ListPoint();
                            foreach(String s1 in st2.Split(';'))
                            {
                                if (s1 == "") continue;
                                String[] ss1 = s1.Split(',');
                                pts.Add(new Point(int.Parse(ss1[0]), int.Parse(ss1[1])));
                            }
                            StoredPatternPoints.Add(pts);
                            obj = StoredPatternPoints.Count-1;
                        }
                        else
                        {
                            if (st.Contains("Int"))
                                try
                                {
                                    obj = int.Parse(st2);
                                }
                                catch
                                {
                                    obj = Int64.Parse(st2); // for Fading...
                                }
                            else if (st.Contains("Bool"))
                                obj = bool.Parse(st2);
                            else if (st.Contains("Single"))
                                obj = float.Parse(st2, CultureInfo.InvariantCulture);
                            else if (st.Contains("Double"))
                                obj = double.Parse(st2, CultureInfo.InvariantCulture);
                            else if (st.Contains("String"))
                                obj = st2.Replace('\a', '\n');
                            if (guid == Root.IMAGE_GUID && !ClipartsDlg.Originals.ContainsKey(st2))
                            {
                                try { ClipartsDlg.LoadImage(st2); } catch { }
                            }
                            if (guid == Root.ANIMATIONFRAMEIMG_GUID)
                            {
                                AnimationStructure ani = buildAni(stk.Info().ImageFile);
                                Animations.Add(AniPoolIdx, ani);
                                stk.Info().AnimationFrame = AniPoolIdx;
                                AniPoolIdx++;
                            }
                        }
                        stk.ExtendedProperties.Add(guid, obj);
                        do
                        {
                            st = fileout.ReadLine();
                        }
                        while (st.StartsWith("#"));
                    }
                    if (stk.Info().HasArrowStart)
                    {
                        double theta = Math.Atan2(stk.Info().ArrowEndY - stk.Info().ArrowStartY,
                                                  stk.Info().ArrowEndX - stk.Info().ArrowStartX);
                        Bitmap bmp = PrepareArrowBitmap(Root.ArrowHead[Root.CurrentArrow], stk.DrawingAttributes.Color, stk.DrawingAttributes.Transparency,
                                                   Root.HiMetricToPixel(stk.DrawingAttributes.Width), (float)theta, out l);
                        StoredArrowImages.Add(bmp);
                        stk.Info().ArrowStartIndex = StoredArrowImages.Count - 1;
                    }
                    if (stk.Info().HasArrowEnd)
                    {
                        double theta = Math.Atan2(stk.Info().ArrowEndY - stk.Info().ArrowStartY,
                                                  stk.Info().ArrowEndX - stk.Info().ArrowStartX);
                        Bitmap bmp = PrepareArrowBitmap(Root.ArrowTail[Root.CurrentArrow], stk.DrawingAttributes.Color, stk.DrawingAttributes.Transparency,
                                                   Root.HiMetricToPixel(stk.DrawingAttributes.Width), (float)(Math.PI + theta), out l);
                        StoredArrowImages.Add(bmp);
                        stk.Info().ArrowEndIndex = StoredArrowImages.Count - 1;

                    }
                    stk.DrawingAttributes = stk.DrawingAttributes.Clone();
                    IC.Ink.Strokes.Add(stk);
                    do
                    {
                        st = fileout.ReadLine();
                    }
                    while (st!=null && st.StartsWith("#"));
                }
            }
            Root.UponAllDrawingUpdate = true;
        }

        public void btLoad_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdLoadStrokes(lp.Value);
        }

        /// <summary>Command behind btLoad_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdLoadStrokes(bool longPress)
        {
            if (longPress)
            {
                if (SaveStrokeFile == "")
                    SaveStrokeFile = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath + "trunk.strokes.txt"));
                using (OpenFileDialog openFileDialog = new OpenFileDialog())
                {
                    openFileDialog.InitialDirectory = Path.GetDirectoryName(SaveStrokeFile); 
                    openFileDialog.Filter = "strokes files(*.strokes.txt)|*.strokes.txt|All files (*.*)|*.*";
                    openFileDialog.FilterIndex = 1;
                    AllowInteractions(true);
                    DialogResult rst = openFileDialog.ShowDialog();
                    AllowInteractions(false);
                    if ( rst == DialogResult.OK)
                    {
                        SaveStrokeFile = openFileDialog.FileName;
                        toolTip.SetToolTip(this.btLoad, String.Format(Root.Local.LoadStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt","")));
                        toolTip.SetToolTip(this.btSave, String.Format(Root.Local.SaveStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                    }
                    else
                        return;
                }
            }
            if (SaveStrokeFile == "")
                LoadStrokes(Document.AutoSaveFile);
            else
                LoadStrokes(SaveStrokeFile);
            SaveUndoStrokes();
            Root.UponAllDrawingUpdate = true;
        }

        private void btLasso_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdLasso(lp.Value);
        }

        /// <summary>Command behind btLasso_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdLasso(bool longPress)
        {
            StrokesSelection.Clear();
            SelectPen(PenMode.Lasso);

            return;
        }

        public void btSave_Click(object sender, EventArgs e)
        {
            bool? lp = BeginToolbarClick(ref sender);
            if (lp != null)
                CmdSaveStrokes(lp.Value);
        }

        /// <summary>Command behind btSave_Click; longPress = long click, right click or long hotkey press.</summary>
        public void CmdSaveStrokes(bool longPress)
        {
            do
            {
                if ((longPress)|| SaveStrokeFile == "")
                {
                    string sav = SaveStrokeFile;
                    if (SaveStrokeFile == "")
                        SaveStrokeFile = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath))+"Trunk.strokes.txt";
                    using (SaveFileDialog FileDialog = new SaveFileDialog())
                    {
                        FileDialog.InitialDirectory = Path.GetDirectoryName(SaveStrokeFile);
                        FileDialog.Filter = "strokes files(*.strokes.txt)|*.strokes.txt|All files (*.*)|*.*";
                        FileDialog.FilterIndex = 1;
                        AllowInteractions(true);
                        DialogResult rst = FileDialog.ShowDialog();
                        AllowInteractions(false);
                        if (rst == DialogResult.OK)
                        {
                            SaveStrokeFile = FileDialog.FileName;
                            toolTip.SetToolTip(this.btLoad, String.Format(Root.Local.LoadStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                            toolTip.SetToolTip(this.btSave, String.Format(Root.Local.SaveStroke, Path.GetFileName(SaveStrokeFile).Replace(".stroke.txt", "")));
                        }
                        else
                        {
                            SaveStrokeFile = sav;
                            return;
                        }
                    }
                }
            }
            while (!(!File.Exists(SaveStrokeFile) || MessageBox.Show(string.Format(Root.Local.StrokeFileExists, SaveStrokeFile), Root.Local.SaveStroke, MessageBoxButtons.OKCancel) == DialogResult.OK));
            try
            {
                SaveStrokes(SaveStrokeFile);
            }
            catch(Exception ex)
            {
                MessageBox.Show($"error saving into {SaveStrokeFile}");
                string errorMsg = "Silent exception logged \r\n:"+ex.Message + "\r\n\r\nStack Trace:\r\n" + ex.StackTrace + "\r\n\r\n";
                Program.WriteErrorLog(errorMsg);
            };
        }

        private Strokes IsInside(Stroke lasso, float percent = 0)
        {
            try
            {
                Point[] pts;
                Strokes sts = IC.Ink.HitTest(lasso.GetPoints(), percent, out pts);
                return sts;
            }
            catch
            {
                return null;
            }
        }

        public void ModifyStrokesSelection()
        {
            ModifyStrokesSelection(true, ref InprogressSelection, StrokesSelection);
        }

        public void ModifyStrokesSelection(bool AppendToSelection, ref Strokes InprogressSelection, Strokes StrokesSelection)
        {
            if (InprogressSelection == null) return;
            foreach(Stroke st in InprogressSelection)
            {
                if(AppendToSelection)
                    StrokesSelection.Add(st);
                else
                    try
                    {
                        StrokesSelection.Remove(st);
                    }
                    catch { }
            }
            InprogressSelection = null;
        }


        private string GetMainModuleFileName(Process process, int buffer = 1024)
        {
            try
            {
                var fileNameBuilder = new StringBuilder(buffer);
                uint bufferLength = (uint)fileNameBuilder.Capacity + 1;
                return QueryFullProcessImageName(process.Handle, 0, fileNameBuilder, ref bufferLength) ?
                    fileNameBuilder.ToString() :
                    null;

            }
            catch
            {
                return "?????";
            }
        }

        public bool AddM3UEntryInProgress = false;
        public bool AddM3UEntry(string st = null)
        {
            try
            {
                if (Root.CurrentVideoFileName == "")
                    return false;
                int sec;
                if (Root.VideoRecordMode==VideoRecordMode.OBSRec)
                {
                    ObsTimeCode = DateTime.MinValue;
                    int i=100;
                    SendInWs(Root.ObsWs, "GetRecordingStatus", new CancellationToken());
                    Console.WriteLine(DateTime.Now);
                    while(ObsTimeCode== DateTime.MinValue && i-->=0)
                        Task.Delay(50);
                    Console.WriteLine(i.ToString()+" - "+DateTime.Now.ToString());
                    sec = (int)(ObsTimeCode.TimeOfDay.TotalSeconds);
                }
                else
                    sec=(int)((DateTime.Now - Root.CurrentVideoStartTime).TotalSeconds);

                if (st == null)
                {
                    st = Root.ExpandVarCmd(Root.IndexDefaultText, 0, 0, 0, 0);
                    if (Root.NoEditM3UEntry)
                    {
                        Root.trayIcon.ShowBalloonTip(100, "", string.Format(Root.Local.M3UBalloonText, st), ToolTipIcon.Info);
                    }
                    else
                    {
                        AddM3UEntryInProgress = true;
                        bool interact = Root.FormCollection.Visible && Root.PointerMode;
                        if (interact) AllowInteractions(false);
                        Screen scr = Screen.FromPoint(MousePosition);
                        FormInput inp = new FormInput(Root.Local.M3UTextCaption, Root.Local.M3UTextLabel, Root.ExpandVarCmd(Root.IndexDefaultText, 0, 0, 0, 0), false, Root, null, false);
                        inp.Top = ((int)(scr.Bounds.Top + scr.Bounds.Bottom - inp.Height) / 2);//System.Windows.SystemParameters.PrimaryScreenHeight)-inp.Height) / 2;
                        inp.Left = ((int)(scr.Bounds.Left + scr.Bounds.Right - inp.Width) / 2);// System.Windows.SystemParameters.PrimaryScreenWidth) - inp.Width) / 2;
                        DialogResult ret = inp.ShowDialog();  // cancellation process is within the cancel button
                        AddM3UEntryInProgress = false;
                        if (interact)
                        {
                            TextEdited = true;
                            AllowInteractions(false);
                        }
                        if (ret == DialogResult.OK)
                            st = inp.InputSL.Text;
                        else
                            return false;
                    }
                }
                
                if (Root.CurrentIndexFileName == "")
                    Root.CurrentIndexFileName = Path.ChangeExtension(Root.CurrentVideoFileName, ".m3u");
                if (!File.Exists(Root.CurrentIndexFileName))
                {
                    File.WriteAllText(Root.CurrentIndexFileName, "#EXTM3U\n\n");
                }
                File.AppendAllText(Root.CurrentIndexFileName, string.Format("#EXTINF:-1,{0}\n#EXTVLCOPT:start-time={1}\n{2}\n\n", st, sec, Root.MakeRelativePath(Root.CurrentIndexFileName, Root.CurrentVideoFileName)));
                if (Root.UndockOnIndexCreate)
                    Root.UnDock();
                return true;
            }
            catch(Exception e)
            {
                Console.WriteLine("!!! @m3u: " + e.Message);
                return false;
            }
        }


        public string GetCaptionOfActiveWindow()
        {
            var strTitle = string.Empty;
            var handle = GetForegroundWindow();
            // Obtain the length of the text   
            var intLength = GetWindowTextLength(handle) + 1;
            var stringBuilder = new StringBuilder(intLength);
            if (GetWindowText(handle, stringBuilder, intLength) > 0)
            {
                strTitle = stringBuilder.ToString();
            }
            uint pid;
            GetWindowThreadProcessId(handle , out pid);
            Process p = Process.GetProcessById((int)pid);
            return GetMainModuleFileName(p)+" / "+strTitle;
        }


        [DllImport("user32.dll")]
		static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
		[DllImport("user32.dll", SetLastError = true)]
		static extern UInt32 GetWindowLong(IntPtr hWnd, int nIndex);
		[DllImport("user32.dll")]
		static extern int SetWindowLong(IntPtr hWnd, int nIndex, UInt32 dwNewLong);

        public void btPagePrev_Click(object sender, EventArgs e)
        {
            btPagePrev.RightToLeft = RightToLeft.No;
            if (BeginToolbarClick(ref sender) != null)
                CmdPagePrev();
        }

        public void CmdPagePrev()
        {
            StopAllZooms();
            Document.PreviousPage();
        }

        public void btPageNext_Click(object sender, EventArgs e)
        {
            btPageNext.RightToLeft = RightToLeft.No;
            if (BeginToolbarClick(ref sender) != null)
                CmdPageNext();
        }

        public void CmdPageNext()
        {
            StopAllZooms();
            Document.NextPage();
        }

        [DllImport("user32.dll")]
		public extern static bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
		[DllImport("user32.dll", SetLastError = false)]
		static extern IntPtr GetDesktopWindow();
		[DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
		private static extern short GetKeyState(int keyCode);

		[DllImport("gdi32.dll")]
		static extern int GetDeviceCaps(IntPtr hdc, int nIndex);
		[DllImport("user32.dll")]
		static extern IntPtr GetDC(IntPtr hWnd);
		[DllImport("user32.dll")]
		static extern bool ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(int hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetKeyboardState(byte[] lpKeyState);
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT attrValue, int attrSize);
        [DllImport("user32.dll")]
        public static extern IntPtr GetWindowThreadProcessId(IntPtr hWnd, out uint ProcessId);
        [DllImport("Kernel32.dll")]
        private static extern bool QueryFullProcessImageName([In] IntPtr hProcess, [In] uint dwFlags, [Out] StringBuilder lpExeName, [In, Out] ref uint lpdwSize);

        // Parcours des fentres
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

        // Récupérer la position globale de la souris
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PtInRect(ref RECT lprc, POINT pt);

        //[DllImport("user32.dll")]
        //private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        //[DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        //private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    }
}
