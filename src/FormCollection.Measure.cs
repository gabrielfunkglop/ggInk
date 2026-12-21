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

    /// <summary>Moves strokes with their attached data, and measures them.</summary>
    public partial class FormCollection
    {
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
    }
}
