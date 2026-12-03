using System;

namespace gInk
{
    /// <summary>
    /// Pseudo pen numbers: SelectPen and Root.CurrentPen use negative values for the modes that replace the pen.
    /// Real pens are 0..Root.MaxPenCount-1.
    /// </summary>
    public static class PenMode
    {
        public const int Eraser = -1;
        public const int Pointer = -2;
        public const int Pan = -3;
        public const int Lasso = -4;
        public static bool IsRealPen(int pen) { return pen >= 0; }
    }

    /// <summary>The outcome of asking for a tool: what is actually selected, and the follow-ups it implies.</summary>
    public struct ToolSelection
    {
        public int Tool;
        public int Filling;
        /// <summary>The arrow tool was re-selected: move to the next arrow head/tail pair.</summary>
        public bool AdvanceArrow;
        /// <summary>A polyline starts: forget the previous polyline's last point.</summary>
        public bool ResetPolyLine;
    }

    /// <summary>
    /// What is selected on the toolbar: the drawing tool, its filling, and the tool/pen saved while Alt is held
    /// (Alt-as-temporary-command). The rules for re-pressing a tool button (cycling fillings, Line↔Poly,
    /// left↔right text, next arrow) live in <see cref="Resolve"/>, a pure function. The toolbar observes
    /// <see cref="Changed"/> to redraw its icons.
    /// </summary>
    public class ToolState
    {
        public int Tool = Tools.Hand;
        public int Filling = gInk.Filling.Empty;

        /// <summary>Current pen (0..MaxPenCount-1) or a PenMode value while a mode replaces the pen.</summary>
        public int CurrentPen = 1;
        public int LastPen = 1;

        // modes that replace drawing; at most one of eraser/pointer/pan/lasso is on at a time (see SelectPen)
        public bool EraserMode;
        public bool PointerMode;
        public bool PanMode;
        public bool LassoMode;
        /// <summary>Colour pick-up is layered on top of the current tool.</summary>
        public bool ColorPickerMode;

        /// <summary>True when a real pen is drawing (no eraser, pointer, pan or lasso).</summary>
        public bool IsInking { get { return !EraserMode && !PointerMode && !PanMode && !LassoMode; } }

        // Alt-as-temporary-command: what to go back to when Alt is released
        public int SavedTool = Tools.Invalid;
        public int SavedFilling = -1;
        public int SavedPen = -1;

        public event Action Changed;

        // ---- tool groups ----
        static readonly int[] CyclingFillTools = { Tools.Hand, Tools.Line, Tools.Poly, Tools.Rect, Tools.Oval, Tools.NumberTag };
        public static bool CyclesFilling(int tool) { return Array.IndexOf(CyclingFillTools, tool) >= 0; }
        public static bool IsArrow(int tool) { return tool == Tools.StartArrow || tool == Tools.EndArrow; }
        public static bool IsText(int tool) { return tool == Tools.txtLeftAligned || tool == Tools.txtRightAligned; }
        public static bool IsLine(int tool) { return tool == Tools.Line || tool == Tools.Poly; }
        /// <summary>Tools that act on the current selection rather than drawing (they keep the selection).</summary>
        public static bool IsSelectionTool(int tool)
        {
            return tool == Tools.Move || tool == Tools.Copy || tool == Tools.Scale || tool == Tools.Rotate || tool == Tools.Edit || tool == Tools.Invalid;
        }

        /// <summary>
        /// The selection that results from asking for <paramref name="tool"/> (and <paramref name="filling"/>, or -1 for
        /// "cycle / default") while <paramref name="curTool"/>/<paramref name="curFilling"/> is selected.
        /// </summary>
        public static ToolSelection Resolve(int curTool, int curFilling, int tool, int filling)
        {
            var r = new ToolSelection { Tool = tool };

            if (filling >= gInk.Filling.Empty)
                r.Filling = filling;
            else if (CyclesFilling(tool) && tool == curTool)
                r.Filling = (curFilling + 1) % gInk.Filling.Modulo;
            else
                r.Filling = gInk.Filling.Empty;

            if (IsLine(tool))
            {
                if (filling >= gInk.Filling.Empty)
                { }  // explicit request: keep tool and filling as asked
                else if (curTool == Tools.Line)
                {
                    r.Tool = Tools.Poly;
                    r.Filling = gInk.Filling.Empty;
                    r.ResetPolyLine = true;
                }
                else if (curTool != Tools.Poly || r.Filling == gInk.Filling.Empty || r.Filling > gInk.Filling.BlackFilled)
                {
                    r.Tool = Tools.Line;
                    r.Filling = gInk.Filling.Empty;
                }
                else
                {
                    r.Tool = Tools.Poly;
                    r.ResetPolyLine = true;
                }
            }
            else if (IsArrow(tool))
                r.AdvanceArrow = IsArrow(curTool);
            else if (tool == Tools.NumberTag)
            {
                if (r.Filling == gInk.Filling.Outside)
                    r.Filling = gInk.Filling.WhiteFilled;
            }
            else if (IsText(tool))
                r.Tool = (tool == Tools.txtRightAligned || curTool == Tools.txtLeftAligned) ? Tools.txtRightAligned : Tools.txtLeftAligned;

            return r;
        }

        // ---- Alt-as-temporary-command ----
        public bool HasSavedTool { get { return SavedTool > Tools.Invalid; } }

        /// <summary>Remembers the current tool (and, for Move/Copy, the pen) so releasing Alt can restore them.</summary>
        public void SaveForTemporary(int requestedTool, int lastPen)
        {
            if (HasSavedTool)
                return;
            SavedTool = Tool;
            SavedFilling = Filling;
            if ((requestedTool == Tools.Move || requestedTool == Tools.Copy) && SavedPen < 0)
                SavedPen = lastPen;
        }

        public void ClearSavedTool()
        {
            SavedTool = Tools.Invalid;
            SavedFilling = -1;
        }

        public void SetFilling(int filling) { Filling = filling; }

        public void Commit(int tool)
        {
            Tool = tool;
            var h = Changed;
            if (h != null) h();
        }
    }
}
