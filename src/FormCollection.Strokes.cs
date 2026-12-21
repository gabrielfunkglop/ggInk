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

    /// <summary>Creates the strokes of every drawing tool: shapes, images, arrows, tags and text.</summary>
    public partial class FormCollection
    {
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
    }
}
