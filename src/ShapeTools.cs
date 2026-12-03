using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>The two points a shape is built from, after the tool's drag rules are applied.</summary>
    public struct ShapeSpan
    {
        public int X0, Y0, X1, Y1;
        public ShapeSpan(int x0, int y0, int x1, int y1) { X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; }
    }

    /// <summary>
    /// A two-point shape tool. Its drag rule (<see cref="Span"/>) is written once and used both for the live preview
    /// drawn by FormDisplay and for the stroke committed by FormCollection, so the preview matches the result by
    /// construction.
    /// </summary>
    public abstract class ShapeTool
    {
        /// <summary>Whether this tool handles <paramref name="tool"/> (a Tools constant).</summary>
        public abstract bool Handles(int tool);

        /// <summary>
        /// Converts the drag from (x0,y0) to (x,y) into the shape's two points. <paramref name="alternate"/> is the
        /// right mouse button (or pen barrel button).
        /// </summary>
        public abstract ShapeSpan Span(int tool, int x0, int y0, int x, int y, bool alternate);

        public abstract void Draw(FormDisplay display, Graphics g, ShapeSpan s, DrawingAttributes da, DashStyle ds);
        public abstract Stroke Add(FormCollection form, ShapeSpan s, int filling);

        public void Preview(FormDisplay display, Graphics g, int tool, int x0, int y0, int x, int y, bool alternate, DrawingAttributes da, DashStyle ds)
        {
            Draw(display, g, Span(tool, x0, y0, x, y, alternate), da, ds);
        }

        public Stroke Commit(FormCollection form, int tool, int x0, int y0, int x, int y, bool alternate, int filling)
        {
            return Add(form, Span(tool, x0, y0, x, y, alternate), filling);
        }

        // ---------------- registry ----------------

        static readonly ShapeTool[] all = { new LineShape(), new RectShape(), new OvalShape(), new ArrowShape() };

        /// <summary>The shape tool for <paramref name="tool"/>, or null if it is not a simple two-point shape.</summary>
        public static ShapeTool For(int tool)
        {
            foreach (ShapeTool t in all)
                if (t.Handles(tool))
                    return t;
            return null;
        }

        public static bool IsAlternateButton(MouseButtons b) { return b == MouseButtons.Right || (int)b == 2; }
    }

    /// <summary>Straight line from press to release.</summary>
    public class LineShape : ShapeTool
    {
        public override bool Handles(int tool) { return tool == Tools.Line; }
        public override ShapeSpan Span(int tool, int x0, int y0, int x, int y, bool alternate) { return new ShapeSpan(x0, y0, x, y); }
        public override void Draw(FormDisplay d, Graphics g, ShapeSpan s, DrawingAttributes da, DashStyle ds) { d.DrawLineOnGraphic(g, s.X0, s.Y0, s.X1, s.Y1, da, ds); }
        public override Stroke Add(FormCollection f, ShapeSpan s, int filling) { return f.AddLineStroke(s.X0, s.Y0, s.X1, s.Y1); }
    }

    /// <summary>Rectangle between two corners; with the alternate button the press point is the centre.</summary>
    public class RectShape : ShapeTool
    {
        public override bool Handles(int tool) { return tool == Tools.Rect; }
        public override ShapeSpan Span(int tool, int x0, int y0, int x, int y, bool alternate)
        {
            return alternate ? new ShapeSpan(2 * x0 - x, 2 * y0 - y, x, y) : new ShapeSpan(x0, y0, x, y);
        }
        public override void Draw(FormDisplay d, Graphics g, ShapeSpan s, DrawingAttributes da, DashStyle ds) { d.DrawRectOnGraphic(g, s.X0, s.Y0, s.X1, s.Y1, da, ds); }
        public override Stroke Add(FormCollection f, ShapeSpan s, int filling) { return f.AddRectStroke(s.X0, s.Y0, s.X1, s.Y1, filling); }
    }

    /// <summary>
    /// Ellipse given by its centre and a corner of its bounding box: by default inscribed in the dragged rectangle,
    /// with the alternate button centred on the press point.
    /// </summary>
    public class OvalShape : ShapeTool
    {
        public override bool Handles(int tool) { return tool == Tools.Oval; }
        public override ShapeSpan Span(int tool, int x0, int y0, int x, int y, bool alternate)
        {
            return alternate ? new ShapeSpan(x0, y0, x, y) : new ShapeSpan((x0 + x) / 2, (y0 + y) / 2, x, y);
        }
        public override void Draw(FormDisplay d, Graphics g, ShapeSpan s, DrawingAttributes da, DashStyle ds) { d.DrawEllipseOnGraphic(g, s.X0, s.Y0, s.X1, s.Y1, da, ds); }
        public override Stroke Add(FormCollection f, ShapeSpan s, int filling) { return f.AddEllipseStroke(s.X0, s.Y0, s.X1, s.Y1, filling); }
    }

    /// <summary>Arrow whose head is at the release point (EndArrow) or the press point (StartArrow); the alternate button flips it.</summary>
    public class ArrowShape : ShapeTool
    {
        public override bool Handles(int tool) { return ToolState.IsArrow(tool); }
        public override ShapeSpan Span(int tool, int x0, int y0, int x, int y, bool alternate)
        {
            return (alternate ^ (tool == Tools.StartArrow)) ? new ShapeSpan(x, y, x0, y0) : new ShapeSpan(x0, y0, x, y);
        }
        public override void Draw(FormDisplay d, Graphics g, ShapeSpan s, DrawingAttributes da, DashStyle ds) { d.DrawArrowOnGraphic(g, s.X0, s.Y0, s.X1, s.Y1, da, ds); }
        public override Stroke Add(FormCollection f, ShapeSpan s, int filling) { return f.AddArrowStroke(s.X0, s.Y0, s.X1, s.Y1); }
    }
}
