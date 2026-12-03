using System;
using System.Collections.Generic;
using System.Linq;

namespace gInk
{
    /// <summary>How a held key turns into a command.</summary>
    public enum HotkeyTrigger
    {
        /// <summary>Fires once when the key goes down.</summary>
        Press,
        /// <summary>Fires on release (short) or once the long-press delay passes while held (long).</summary>
        TapOrHold,
    }

    /// <summary>Every named hotkey. Pen hotkeys (PEN&lt;n&gt;_HOTKEY) are per-pen and live in Root.Hotkey_Pens.</summary>
    public enum HotkeyId
    {
        Global, Close, CreateIndex, SnapClose, FadingToggle, Eraser, InkVisible, Undo, Redo, Pointer, Pan, ScaleRotate, Clear, Video, DockUndock, Snap, Hand, Line, Rect, Oval, Arrow, Numb, Text, Edit, Move, Magnet, Zoom, ClipArt, ClipArt1, ClipArt2, ClipArt3, PenWidthPlus, PenWidthMinus, ColorPickup, Lasso, ColorEdit, LineStyle, PagePrev, PageNext, LoadStrokes, SaveStrokes
    }

    /// <summary>One named hotkey: its ini key, Options dialog box, and how it triggers.</summary>
    public sealed class HotkeyDef
    {
        public readonly HotkeyId Id;
        /// <summary>Key in hotkeys.ini; null for hotkeys that are fixed in code.</summary>
        public readonly string IniKey;
        /// <summary>Name of the HotkeyInputBox in the Options dialog; null when it has none.</summary>
        public readonly string OptionsBox;
        public readonly HotkeyTrigger Trigger;
        /// <summary>False for hotkeys not polled by the toolbar (global activation, close, M3U index...).</summary>
        public readonly bool Polled;

        public HotkeyDef(HotkeyId id, string iniKey, string optionsBox, HotkeyTrigger trigger = HotkeyTrigger.Press, bool polled = true)
        {
            Id = id;
            IniKey = iniKey;
            OptionsBox = optionsBox;
            Trigger = trigger;
            Polled = polled;
        }
    }

    /// <summary>The current value of every named hotkey.</summary>
    public class HotkeySet
    {
        readonly Hotkey[] keys;

        public HotkeySet()
        {
            keys = new Hotkey[Enum.GetValues(typeof(HotkeyId)).Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new Hotkey();
        }

        public Hotkey this[HotkeyId id] { get { return keys[(int)id]; } }
    }

    /// <summary>
    /// The table of every named hotkey. Persistence (Settings), the Options dialog and the toolbar's key detector
    /// all iterate it, so adding a hotkey means one row here, one action in AppCommands and, for the dialog,
    /// one HotkeyInputBox.
    /// </summary>
    public static class HotkeyMap
    {
        public static readonly HotkeyDef[] All =
        {
            new HotkeyDef(HotkeyId.Global, "HOTKEY_GLOBAL", "hiGlobal", polled: false),
            new HotkeyDef(HotkeyId.Close, "HOTKEY_CLOSE", "hiClose", polled: false),
            new HotkeyDef(HotkeyId.CreateIndex, "HOTKEY_CREATEINDEX", "hiCreateM3UIndex", polled: false),
            new HotkeyDef(HotkeyId.SnapClose, null, null, polled: false),
            new HotkeyDef(HotkeyId.FadingToggle, "HOTKEY_TOGGLEFADING", "hiFadingToggle"),
            new HotkeyDef(HotkeyId.Eraser, "HOTKEY_ERASER", "hiEraser"),
            new HotkeyDef(HotkeyId.InkVisible, "HOTKEY_INKVISIBLE", "hiInkVisible"),
            new HotkeyDef(HotkeyId.Undo, "HOTKEY_UNDO", "hiUndo"),
            new HotkeyDef(HotkeyId.Redo, "HOTKEY_REDO", "hiRedo"),
            new HotkeyDef(HotkeyId.Pointer, "HOTKEY_POINTER", null, HotkeyTrigger.TapOrHold),
            new HotkeyDef(HotkeyId.Pan, "HOTKEY_PAN", "hiPan"),
            new HotkeyDef(HotkeyId.ScaleRotate, "HOTKEY_SCALE_ROTATE", "hiScaleRotate"),
            new HotkeyDef(HotkeyId.Clear, "HOTKEY_CLEAR", "hiClear", HotkeyTrigger.TapOrHold),
            new HotkeyDef(HotkeyId.Video, "HOTKEY_VIDEOREC", "hiVideo"),
            new HotkeyDef(HotkeyId.DockUndock, "HOTKEY_DOCKUNDOCK", "hiDockUndock"),
            new HotkeyDef(HotkeyId.Snap, "HOTKEY_SNAPSHOT", "hiSnapshot"),
            new HotkeyDef(HotkeyId.Hand, "HOTKEY_HAND", "hiToolHand"),
            new HotkeyDef(HotkeyId.Line, "HOTKEY_LINE", "hiToolLine"),
            new HotkeyDef(HotkeyId.Rect, "HOTKEY_RECT", "hiToolRect"),
            new HotkeyDef(HotkeyId.Oval, "HOTKEY_OVAL", "hiToolOval"),
            new HotkeyDef(HotkeyId.Arrow, "HOTKEY_ARROW", "hiToolArrow", HotkeyTrigger.TapOrHold),
            new HotkeyDef(HotkeyId.Numb, "HOTKEY_NUMBCHIP", "hiToolNumb"),
            new HotkeyDef(HotkeyId.Text, "HOTKEY_TEXT", "HiToolText"),
            new HotkeyDef(HotkeyId.Edit, "HOTKEY_EDIT", "hiToolEdit"),
            new HotkeyDef(HotkeyId.Move, "HOTKEY_MOVE", null),
            new HotkeyDef(HotkeyId.Magnet, "HOTKEY_MAGNET", "hiToolMagnet"),
            new HotkeyDef(HotkeyId.Zoom, "HOTKEY_ZOOM", "hiZoom"),
            new HotkeyDef(HotkeyId.ClipArt, "HOTKEY_CLIPART", "hiToolClipArt"),
            new HotkeyDef(HotkeyId.ClipArt1, "HOTKEY_CLIPART1", "hiToolClipArt1"),
            new HotkeyDef(HotkeyId.ClipArt2, "HOTKEY_CLIPART2", "hiToolClipArt2"),
            new HotkeyDef(HotkeyId.ClipArt3, "HOTKEY_CLIPART3", "hiToolClipArt3"),
            new HotkeyDef(HotkeyId.PenWidthPlus, "HOTKEY_PENWIDTH_PLUS", "hiPenWidthPlus"),
            new HotkeyDef(HotkeyId.PenWidthMinus, "HOTKEY_PENWIDTH_MINUS", "hiPenWidthMinus"),
            new HotkeyDef(HotkeyId.ColorPickup, "HOTKEY_COLORPICKUP", "hiColorPickup"),
            new HotkeyDef(HotkeyId.Lasso, "HOTKEY_LASSO", "hiLasso"),
            new HotkeyDef(HotkeyId.ColorEdit, "HOTKEY_COLOREDIT", "hiColorEdit"),
            new HotkeyDef(HotkeyId.LineStyle, "HOTKEY_LINESTYLE", "hiLineStyle"),
            new HotkeyDef(HotkeyId.PagePrev, "HOTKEY_PREVPAGE", "hiPrevPage"),
            new HotkeyDef(HotkeyId.PageNext, "HOTKEY_NEXTPAGE", "hiNextPage"),
            new HotkeyDef(HotkeyId.LoadStrokes, "HOTKEY_LOADSTROKES", "hiLoadStrokes", HotkeyTrigger.TapOrHold),
            new HotkeyDef(HotkeyId.SaveStrokes, "HOTKEY_SAVESTROKES", "hiSaveStrokes", HotkeyTrigger.TapOrHold),
        };

        public static HotkeyDef Find(HotkeyId id)
        {
            return All.First(d => d.Id == id);
        }
    }

    /// <summary>State of the modifier keys when polling, as the toolbar sees them.</summary>
    public struct Modifiers
    {
        public bool Control;
        /// <summary>-1: ignore Alt (Alt used as temporary-command key); 0: up; 1: down.</summary>
        public int Alt;
        public bool Shift;
        public bool Win;
    }

    /// <summary>
    /// Turns raw key states into hotkey firings (edge detection and long-press), for any set of hotkeys.
    /// The key-state and clock ports make it testable without Win32.
    /// </summary>
    public class HotkeyDetector
    {
        readonly Func<int, bool> isKeyDown;
        readonly Func<DateTime> now;
        readonly Func<double> longPressSeconds;

        class State { public bool Down; public DateTime LongAt = DateTime.MaxValue; }
        readonly Dictionary<HotkeyDef, State> states = new Dictionary<HotkeyDef, State>();

        public HotkeyDetector(Func<int, bool> isKeyDown, Func<DateTime> now, Func<double> longPressSeconds)
        {
            this.isKeyDown = isKeyDown;
            this.now = now;
            this.longPressSeconds = longPressSeconds;
        }

        /// <summary>Polls one hotkey. Returns null when nothing fires, else whether it fired as a long press.</summary>
        public bool? Poll(HotkeyDef def, Hotkey hk, Modifiers m)
        {
            State st;
            if (!states.TryGetValue(def, out st))
                states[def] = st = new State();

            bool pressed = hk.Key != 0 && isKeyDown(hk.Key) && hk.ModifierMatch(m.Control, m.Alt, m.Shift, m.Win);
            bool wasDown = st.Down;
            st.Down = pressed;
            DateTime t = now();

            if (def.Trigger == HotkeyTrigger.Press)
                return (pressed && !wasDown) ? (bool?)false : null;

            // TapOrHold
            if (pressed && !wasDown)
            {
                st.LongAt = t.AddSeconds(longPressSeconds());
                return null;
            }
            if (wasDown && !pressed && st.LongAt != DateTime.MaxValue)
            {
                st.LongAt = DateTime.MaxValue;
                return false;
            }
            if (wasDown && pressed && t >= st.LongAt)
            {
                st.LongAt = DateTime.MaxValue;   // fire long once per hold
                return true;
            }
            return null;
        }
    }
}
