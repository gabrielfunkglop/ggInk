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

    /// <summary>Finds strokes near the pen, applies the magnet, and scales or rotates strokes.</summary>
    public partial class FormCollection
    {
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
    }
}
