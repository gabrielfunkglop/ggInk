using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    // Tools that are not a single two-point drag (see ShapeTools.cs): they keep state across clicks or open a dialog.
    // Each one owns its state and the rule it applies; FormCollection's stroke handler only dispatches to them.

    public enum PolyStep { Start, Extend, Close }

    /// <summary>
    /// Polyline: the first drag draws a segment, each later click extends the line from the last point, and a click
    /// back on the last point (within the magnetic radius) ends it.
    /// </summary>
    public sealed class PolyLineTool
    {
        public int LastX { get; private set; } = int.MinValue;
        public int LastY { get; private set; } = int.MinValue;
        /// <summary>The stroke being extended; it is replaced by a new stroke on every extension.</summary>
        public Stroke InProgress { get; private set; }

        public bool Started { get { return LastX != int.MinValue; } }

        public void Reset()
        {
            LastX = int.MinValue; LastY = int.MinValue; InProgress = null;
        }

        /// <summary>After an undo, carry on from <paramref name="st"/> whose last point is (x, y) in pixels; ignored if no line is under way.</summary>
        public void Resume(Stroke st, int x, int y)
        {
            if (Started) Anchor(st, x, y);
        }

        /// <summary>The line now ends at (x, y), in pixels, and <paramref name="st"/> is its stroke.</summary>
        public void Anchor(Stroke st, int x, int y)
        {
            InProgress = st;
            LastX = x; LastY = y;
        }

        public bool NearLast(int x, int y, int radius)
        {
            return Started && Math.Abs((long)y - LastY) + Math.Abs((long)x - LastX) < radius;
        }

        /// <summary>
        /// Whether a finished gesture is a polyline click. A tap (touch with no drag) only counts before the line
        /// starts or on the last point; a drag always counts.
        /// </summary>
        public bool Accepts(bool tap, int x, int y, int radius)
        {
            return !tap || !Started || NearLast(x, y, radius);
        }

        public PolyStep Next(int x, int y, int radius)
        {
            if (!Started) return PolyStep.Start;
            return NearLast(x, y, radius) ? PolyStep.Close : PolyStep.Extend;
        }

        public void Click(FormCollection f, int x0, int y0, int x, int y, int filling, int radius)
        {
            switch (Next(x, y, radius))
            {
                case PolyStep.Start:
                    Anchor(f.AddLineStroke(x0, y0, x, y), x, y);
                    break;
                case PolyStep.Close:
                    Reset();
                    break;
                case PolyStep.Extend:
                    Anchor(f.ExtendPolyLineStroke(InProgress, x, y, filling), x, y);
                    break;
            }
        }
    }

    /// <summary>Clip-art stamps, and the first (sizing) step of the pattern tool, which uses the same rule.</summary>
    public static class ClipArtTool
    {
        /// <summary>
        /// The frame a stamp of natural size <paramref name="w"/> x <paramref name="h"/> is placed in. A click gives the
        /// natural size at the press point (centred on it with the alternate button). A drag gives the dragged frame,
        /// snapped to the natural aspect ratio when one side is under <paramref name="ratio"/> times the other; with
        /// the alternate button the press point is the centre.
        /// </summary>
        public static ShapeSpan Frame(int x0, int y0, int x, int y, int w, int h, bool click, bool alternate, double ratio)
        {
            if (click)
            {
                x0 = x - (alternate ? w / 2 : 0);
                y0 = y - (alternate ? h / 2 : 0);
                return new ShapeSpan(x0, y0, x0 + w, y0 + h);
            }
            if (Math.Abs((double)(x - x0) / (y - y0)) < ratio)
                x = (int)(x0 + (double)(y - y0) / h * w);
            else if (Math.Abs((double)(y - y0) / (x - x0)) < ratio)
                y = (int)(y0 + (double)(x - x0) / w * h);
            if (alternate)
            {
                x0 -= (x - x0) / 2;
                y0 -= (y - y0) / 2;
            }
            return new ShapeSpan(x0, y0, x, y);
        }

        /// <summary>Places the current stamp (clip-art tool) or takes the pattern size (pattern tool, step 0).</summary>
        public static void Commit(FormCollection f, Root root, bool tap, bool alternate)
        {
            ClipArtData stamp = root.ImageStamp;
            int w = stamp.X > 0 ? stamp.X : f.ClipartsDlg.ImgSizes[f.ClipartsDlg.ImageListViewer.LargeImageList.Images.IndexOfKey(stamp.ImageStamp)].X;
            int h = stamp.Y > 0 ? stamp.Y : f.ClipartsDlg.ImgSizes[f.ClipartsDlg.ImageListViewer.LargeImageList.Images.IndexOfKey(stamp.ImageStamp)].Y;
            bool click = tap || (root.CursorX0 == root.CursorX && root.CursorY0 == root.CursorY) || root.CursorX0 == int.MinValue;
            ShapeSpan s = Frame(root.CursorX0, root.CursorY0, root.CursorX, root.CursorY, w, h, click, alternate, root.StampScaleRatio);
            root.CursorX0 = s.X0; root.CursorY0 = s.Y0; root.CursorX = s.X1; root.CursorY = s.Y1;

            if (root.ToolSelected == Tools.ClipArt)
                f.AddImageStroke(s.X0, s.Y0, s.X1, s.Y1, stamp.ImageStamp);
            else
                f.Pattern.TakeSize(stamp, Math.Abs(s.X1 - s.X0), Math.Abs(s.Y1 - s.Y0));
        }
    }

    /// <summary>
    /// Pattern on a stroke, in three steps: 0 drag the size of one image, 1 drag the spacing, 2 draw the stroke the
    /// images are repeated along. A stamp that remembers its size and spacing starts at a later step.
    /// </summary>
    public sealed class PatternLineTool
    {
        public const int Inactive = -1, GetSize = 0, GetDistance = 1, GetStroke = 2;

        public int Step = Inactive;
        public Bitmap Image;
        public bool RotatingOnLine;
        /// <summary>Spacing between images, in ink units.</summary>
        public double Distance = double.MaxValue;
        /// <summary>The stroke being drawn in step 2, and the image positions computed along it so far.</summary>
        public Stroke Line;
        public List<Point> Points = new List<Point>();
        public int LastPtIndex = -1;
        public double LastPtRemain = 0;

        public static bool RotatesOnLine(string imageFile) { return Path.GetFileName(imageFile).StartsWith("~"); }

        public void Reset()
        {
            Step = Inactive;
            Line = null;
            LastPtIndex = -1;
            LastPtRemain = 0;
        }

        /// <summary>Selecting the tool: starts at the first step the stamp has no stored value for.</summary>
        public void Begin(ClipArtData stamp)
        {
            if (stamp.Wstored > 0)
            {
                stamp.X = stamp.Wstored;
                stamp.Y = stamp.Hstored;
                if (stamp.Distance > 0)
                {
                    Distance = stamp.Distance;
                    Step = GetStroke;
                }
                else
                    Step = GetDistance;
            }
            else
                Step = GetSize;

            Points.Clear();
            Line = null;
            LastPtIndex = -1;
            LastPtRemain = 0;
            Image?.Dispose();
            Image = new Bitmap(stamp.ImageStamp);
        }

        /// <summary>Step 0 done: the image size is known.</summary>
        public void TakeSize(ClipArtData stamp, int w, int h)
        {
            stamp.X = w;
            stamp.Y = h;
            if (stamp.Store)
            {
                stamp.Wstored = w;
                stamp.Hstored = h;
            }
            Step = GetDistance;
            Image?.Dispose();
            Image = new Bitmap(stamp.ImageStamp);
            RotatingOnLine = RotatesOnLine(stamp.ImageStamp);
            Points.Clear();
        }

        /// <summary>
        /// Step 1 done: the spacing is the dragged distance, but never under half the image's smaller side.
        /// Both values are in ink units.
        /// </summary>
        public static double SpacingFor(Point drag, Point imageSize)
        {
            return Math.Max(Math.Sqrt((double)drag.X * drag.X + (double)drag.Y * drag.Y), 0.5 * Math.Min(imageSize.X, imageSize.Y));
        }

        public void TakeDistance(FormCollection f, Root root)
        {
            Point drag = new Point(root.CursorX0 - root.CursorX, root.CursorY0 - root.CursorY);
            f.IC.Renderer.PixelToInkSpace(root.FormDisplay.gOneStrokeCanvus, ref drag);
            Point size = new Point(root.ImageStamp.X, root.ImageStamp.Y);
            f.IC.Renderer.PixelToInkSpace(root.FormDisplay.gOneStrokeCanvus, ref size);
            Distance = SpacingFor(drag, size);
            if (root.ImageStamp.Store)
                root.ImageStamp.Distance = Distance;
            Step = GetStroke;
            f.SetCanvasCursor(f.cursorred, root.cursorredFileName, System.Windows.Forms.Cursors.NoMove2D);
        }

        /// <summary>Step 2, pen down: the images will follow this stroke.</summary>
        public void StartLine(Stroke st)
        {
            Line = st;
            LastPtIndex = 0;
            LastPtRemain = 0;
        }

        /// <summary>Step 2, pen up: turns the drawn stroke into the pattern stroke (or drops it if no image fitted).</summary>
        public void Finish(FormCollection f, Root root, Stroke st)
        {
            if (Points.Count == 0)
                f.IC.Ink.DeleteStroke(st);
            else
            {
                StrokeInfo info = st.Info();
                info.IsHidden = false;
                st.DrawingAttributes.Transparency = 255;
                info.IsStroke = true;               // a stroke with no visible line: after an edit the line can be made visible
                info.ImageFile = root.ImageStamp.ImageStamp;
                info.ImageX = (double)root.CursorX0;
                info.ImageY = (double)root.CursorY0;
                info.ImageW = (double)root.ImageStamp.X;
                info.ImageH = (double)root.ImageStamp.Y;
                double angle = 0;
                if (RotatesOnLine(root.ImageStamp.ImageStamp))
                {
                    angle = 180.0 / Math.PI * Math.Atan2(Points[1].Y - Points[0].Y, Points[1].X - Points[0].X);
                    if (angle == 0) angle = 1;
                    info.IsImageOnLine = true;
                }
                info.Rotation = angle;
                if (info.IsFading)
                    f.FadingList.Add(st);
                info.RepetitionDistance = Distance;
                f.StoredPatternPoints.Add(new List<Point>(Points));
                info.PointListIndex = f.StoredPatternPoints.Count - 1;
                if (f.ClipartsDlg.Animations.ContainsKey(root.ImageStamp.ImageStamp))
                {
                    f.Animations.Add(f.AniPoolIdx, f.buildAni(root.ImageStamp.ImageStamp));
                    info.AnimationFrame = f.AniPoolIdx;
                    f.AniPoolIdx++;
                }
                root.ImageStamp.Store = false;
            }
            Line = null;
            Points.Clear();
        }
    }

    /// <summary>Text boxes and numbered tags, placed with a click.</summary>
    public static class TextTool
    {
        public static bool Handles(int tool) { return tool == Tools.txtLeftAligned || tool == Tools.txtRightAligned; }

        /// <summary>A tag showing the next number (and letter forms of it) in Root.TagFormatting.</summary>
        public static string TagText(string format, int n)
        {
            return String.Format(format, n, (Char)(65 + (n - 1) % 26), (Char)(97 + (n - 1) % 26));
        }

        public static void PlaceNumberTag(FormCollection f, Root root, int x, int y)
        {
            f.AddNumberTagStroke(x, y, x, y, TagText(root.TagFormatting, root.TagNumbering));
            root.TagNumbering++;
        }

        /// <summary>Adds a text box and opens the text dialog on it; cancelling removes it.</summary>
        public static void PlaceText(FormCollection f, Root root, int x, int y, int tool)
        {
            Stroke st = f.AddTextStroke(x, y, x, y, root.Local.ShortTxt(root.Local.ButtonNameText),
                                        tool == Tools.txtLeftAligned ? StringAlignment.Near : StringAlignment.Far);
            root.FormDisplay.DrawStrokes();
            root.FormDisplay.UpdateFormDisplay(true);
            if (f.ModifyTextInStroke(st, st.Info().Text, root.TextDlgHiddenOpacity <= 1.0) == DialogResult.Cancel)
                f.IC.Ink.DeleteStroke(st);
            else
                f.ComputeTextBoxSize(ref st);
        }
    }
}
