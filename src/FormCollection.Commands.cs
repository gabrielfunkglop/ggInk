using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// The toolbar's command surface: one public method per action, each taking an explicit longPress where the
    /// button has a long-press behaviour. Toolbar clicks, hotkeys (HotkeyMap) and the REST API all end up here
    /// through AppCommands, so none of them needs to fake click arguments or timestamps.
    /// </summary>
    public partial class FormCollection
    {
        public void CmdEraser() { SelectPen(PenMode.Eraser); FromHandToLineOnShift = false; }
        public void CmdInkVisible() { btInkVisible_Click(null, null); }
        public void CmdUndo() { btUndo_Click(null, null); }   // also undoes a selection in progress
        public void CmdRedo() { Root.RedoInk(); }
        public void CmdPan() { btPan_Click(null, null); FromHandToLineOnShift = false; }
        public void CmdScaleRotate() { btScaleRot_Click(Root.ToolSelected != Tools.Scale ? 0 : 1, null); FromHandToLineOnShift = false; }
        public void CmdMagnet() { btMagn_Click(null, null); }
        public void CmdZoom() { btZoom_click(null, null); }
        public void CmdFadingToggle() { FadingToggle(Root.CurrentPen); }
        public void CmdPenWidthStep(int direction) { PenWidth_Change(direction * Root.PenWidth_Delta); FromHandToLineOnShift = false; }
        public void CmdColorPickupToggle() { StartStopPickUpColor(Root.ColorPickerMode ? 0 : 1); FromHandToLineOnShift = false; }
        public void CmdEditCurrentPen() { if (Root.CurrentPen >= 0) btColor_LongClick(btPen[Root.CurrentPen]); FromHandToLineOnShift = false; }
        public void CmdNextLineStyle() { if (Root.CurrentPen >= 0) SelectNextLineStyle(btPen[Root.CurrentPen]); FromHandToLineOnShift = false; }

        /// <summary>Redraws the toolbar icon of pen <paramref name="pen"/> from its current attributes.</summary>
        public void RefreshPenIcon(int pen)
        {
            btPen[pen].BackgroundImage = buildPenIcon(Root.PenAttr[pen].Color, Root.PenAttr[pen].Transparency, pen == Root.CurrentPen,
                Root.PenAttr[pen].ExtendedProperties.Contains(Root.FADING_PEN), Root.LineStyleToString(Root.PenAttr[pen].ExtendedProperties));
        }

        /// <summary>Tool buttons by name, as the toolbar and hotkeys address them.</summary>
        public Button ToolButton(string name)
        {
            switch (name)
            {
                case "Hand": return btHand;
                case "Line": return btLine;
                case "Rect": return btRect;
                case "Oval": return btOval;
                case "Arrow": return btArrow;
                case "Numb": return btNumb;
                case "Text": return btText;
                case "Edit": return btEdit;
                case "ClipArt": return btClipArt;
                case "Clip1": return btClip1;
                case "Clip2": return btClip2;
                case "Clip3": return btClip3;
                default: throw new ArgumentException("unknown tool button " + name);
            }
        }

        public void CmdToolButton(string name, bool longPress)
        {
            CmdTool(ToolButton(name), longPress);
            if (name != "Hand" && name != "Line" && name != "Edit")
                FromHandToLineOnShift = false;
        }

        // ---------------- hotkeys ----------------

        HotkeyDetector hotkeyDetector;
        Dictionary<HotkeyId, Action<bool>> hotkeyActions;

        /// <summary>Polls every named hotkey of HotkeyMap once and runs the commands that fire.</summary>
        void PollHotkeys(Modifiers m)
        {
            if (hotkeyDetector == null)
            {
                hotkeyDetector = new HotkeyDetector(k => (GetKeyState(k) & 0x8000) == 0x8000, () => DateTime.Now, () => Root.LongHKPressDelay);
                hotkeyActions = Root.Commands.HotkeyActions();
            }
            foreach (HotkeyDef def in HotkeyMap.All)
            {
                if (!def.Polled)
                    continue;
                bool? fired = hotkeyDetector.Poll(def, Root.Hotkeys[def.Id], m);
                Action<bool> action;
                if (fired.HasValue && hotkeyActions.TryGetValue(def.Id, out action))
                    action(fired.Value);
            }
        }
    }
}
