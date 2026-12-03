using System;
using System.Collections.Generic;

namespace gInk
{
    /// <summary>
    /// The operations ppInk offers, independent of how they are triggered. The toolbar buttons, the hotkeys
    /// (via <see cref="HotkeyActions"/>) and the REST API are three adapters over this one interface.
    /// </summary>
    public class AppCommands
    {
        readonly Root root;
        FormCollection Form { get { return root.FormCollection; } }

        public AppCommands(Root root) { this.root = root; }

        /// <summary>True while the inking overlay is up (commands that act on strokes need it).</summary>
        public bool IsInking { get { return root.FormDisplay != null && root.FormCollection != null && (root.FormDisplay.Visible || root.FormCollection.Visible); } }

        // ---- board ----
        /// <summary>Short: erase all strokes. Long: choose a background board first.</summary>
        public void Clear(bool longPress = false) { Form.CmdClear(longPress); }
        public void Undo() { Form.CmdUndo(); }
        public void Redo() { Form.CmdRedo(); }
        public void ToggleInkVisible() { Form.CmdInkVisible(); }
        public void PagePrevious() { Form.CmdPagePrev(); }
        public void PageNext() { Form.CmdPageNext(); }
        /// <summary>Short: save to the current file. Long: ask for a file name.</summary>
        public void SaveStrokes(bool longPress = false) { Form.CmdSaveStrokes(longPress); }
        /// <summary>Short: reload the current file. Long: ask for a file.</summary>
        public void LoadStrokes(bool longPress = false) { Form.CmdLoadStrokes(longPress); }

        // ---- modes ----
        /// <summary>Short: toggle pointer mode. Long: window (inking area) mode.</summary>
        public void Pointer(bool longPress = false) { Form.CmdPointer(longPress); }
        public void Eraser() { Form.CmdEraser(); }
        public void Pan() { Form.CmdPan(); }
        public void ScaleRotate() { Form.CmdScaleRotate(); }
        public void Lasso() { Form.CmdLasso(false); }
        public void Magnet() { Form.CmdMagnet(); }
        public void Zoom() { Form.CmdZoom(); }
        public void ColorPickupToggle() { Form.CmdColorPickupToggle(); }
        /// <summary>Short: dock / undock. Long while recording: add an M3U index entry.</summary>
        public void Dock(bool longPress = false) { Form.CmdDock(longPress); }
        /// <summary>Short: full snapshot flow. Long: snapshot and keep drawing (swapped by SWAP_SNAPSHOT_BEHAVIORS).</summary>
        public void Snapshot(bool longPress = false) { Form.CmdSnapshot(longPress); }
        /// <summary>Short: pause/resume. Long: start/stop.</summary>
        public void Video(bool longPress = false) { Form.CmdVideo(longPress); }

        // ---- tools and pens ----
        /// <summary>Acts as the named tool button (Hand, Line, Rect, Oval, Arrow, Numb, Text, Edit, ClipArt, Clip1-3).</summary>
        public void ToolButton(string name, bool longPress = false) { Form.CmdToolButton(name, longPress); }
        public void SelectTool(int tool, int filling = -1) { Form.SelectTool(tool, filling); }
        /// <summary>Acts as the pen button at index <paramref name="displayedPen"/> of the toolbar.</summary>
        public void PenButton(int displayedPen, bool longPress = false) { Form.CmdPen(Form.btPen[displayedPen], longPress); }
        public void EditPen(int pen) { Form.btColor_LongClick(Form.btPen[pen]); }
        public void EditCurrentPen() { Form.CmdEditCurrentPen(); }
        public void NextLineStyle() { Form.CmdNextLineStyle(); }
        public void PenWidthStep(int direction) { Form.CmdPenWidthStep(direction); }
        public void FadingToggle() { Form.CmdFadingToggle(); }

        /// <summary>What each polled hotkey of <see cref="HotkeyMap"/> does; the bool is "long press".</summary>
        public Dictionary<HotkeyId, Action<bool>> HotkeyActions()
        {
            return new Dictionary<HotkeyId, Action<bool>>
            {
                { HotkeyId.FadingToggle,   l => FadingToggle() },
                { HotkeyId.Eraser,         l => Eraser() },
                { HotkeyId.InkVisible,     l => ToggleInkVisible() },
                { HotkeyId.Undo,           l => Undo() },
                { HotkeyId.Redo,           l => Redo() },
                { HotkeyId.Pointer,        l => Pointer(l) },
                { HotkeyId.Pan,            l => Pan() },
                { HotkeyId.ScaleRotate,   l => ScaleRotate() },
                { HotkeyId.Clear,          l => Clear(l) },
                { HotkeyId.Video,       l => Video(false) },
                { HotkeyId.DockUndock,     l => Dock(false) },
                // Alt + snapshot hotkey = long snapshot, unless Alt is part of the hotkey itself
                { HotkeyId.Snap,       l => Snapshot(root.FormCollection.AltIsDown && !root.Hotkeys[HotkeyId.Snap].Alt) },
                { HotkeyId.Hand,           l => ToolButton("Hand") },
                { HotkeyId.Line,           l => ToolButton("Line") },
                { HotkeyId.Rect,           l => ToolButton("Rect") },
                { HotkeyId.Oval,           l => ToolButton("Oval") },
                { HotkeyId.Arrow,          l => ToolButton("Arrow", l) },
                { HotkeyId.Numb,       l => ToolButton("Numb") },
                { HotkeyId.Text,           l => ToolButton("Text") },
                { HotkeyId.Edit,           l => ToolButton("Edit") },
                { HotkeyId.Move,           l => Pan() },
                { HotkeyId.Magnet,         l => Magnet() },
                { HotkeyId.Zoom,           l => Zoom() },
                { HotkeyId.ClipArt,        l => ToolButton("ClipArt") },
                { HotkeyId.ClipArt1,       l => ToolButton("Clip1") },
                { HotkeyId.ClipArt2,       l => ToolButton("Clip2") },
                { HotkeyId.ClipArt3,       l => ToolButton("Clip3") },
                { HotkeyId.PenWidthPlus,  l => PenWidthStep(+1) },
                { HotkeyId.PenWidthMinus, l => PenWidthStep(-1) },
                { HotkeyId.ColorPickup,    l => ColorPickupToggle() },
                { HotkeyId.Lasso,          l => Lasso() },
                { HotkeyId.ColorEdit,      l => EditCurrentPen() },
                { HotkeyId.LineStyle,      l => NextLineStyle() },
                { HotkeyId.PagePrev,       l => PagePrevious() },
                { HotkeyId.PageNext,       l => PageNext() },
                { HotkeyId.LoadStrokes,    l => LoadStrokes(l) },
                { HotkeyId.SaveStrokes,    l => SaveStrokes(l) },
            };
        }
    }
}
