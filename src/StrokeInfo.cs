using System;
using System.Drawing;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>
    /// Typed view of the metadata ppInk keeps on a stroke (text, image, arrow, fill, fading...).
    /// The values still live in Stroke.ExtendedProperties under the GUIDs declared on Root, with the same
    /// stored types as before, so strokes files stay compatible. Reading a value that is not present throws,
    /// as reading ExtendedProperties[guid] does: test the matching Has.../Is... first.
    /// </summary>
    public sealed class StrokeInfo
    {
        private readonly ExtendedProperties p;

        public StrokeInfo(Stroke st) { p = st.ExtendedProperties; }

        public void Clear(Guid id) { if (p.Contains(id)) p.Remove(id); }

        private void SetFlag(Guid id, bool on)
        {
            if (on) p.Add(id, true);
            else Clear(id);
        }

        /// <summary>The Filling kind recorded by the fill flags (Filling.Empty when none).</summary>
        public int Fill
        {
            get
            {
                if (IsFilledBlack) return Filling.BlackFilled;
                if (IsFilledWhite) return Filling.WhiteFilled;
                if (IsFilledOutside) return Filling.Outside;
                if (IsFilledColor) return Filling.PenColorFilled;
                return Filling.Empty;
            }
            set
            {
                IsFilledColor = value == Filling.PenColorFilled;
                IsFilledWhite = value == Filling.WhiteFilled;
                IsFilledBlack = value == Filling.BlackFilled;
                IsFilledOutside = value == Filling.Outside;
            }
        }

        public bool IsDeletion { get { return p.Contains(Root.ISDELETION_GUID); } set { SetFlag(Root.ISDELETION_GUID, value); } }
        public bool IsStroke { get { return p.Contains(Root.ISSTROKE_GUID); } set { SetFlag(Root.ISSTROKE_GUID, value); } }
        public bool IsTag { get { return p.Contains(Root.ISTAG_GUID); } set { SetFlag(Root.ISTAG_GUID, value); } }
        public bool IsLasso { get { return p.Contains(Root.ISLASSO_GUID); } set { SetFlag(Root.ISLASSO_GUID, value); } }
        public bool IsFilledColor { get { return p.Contains(Root.ISFILLEDCOLOR_GUID); } set { SetFlag(Root.ISFILLEDCOLOR_GUID, value); } }
        public bool IsFilledWhite { get { return p.Contains(Root.ISFILLEDWHITE_GUID); } set { SetFlag(Root.ISFILLEDWHITE_GUID, value); } }
        public bool IsFilledBlack { get { return p.Contains(Root.ISFILLEDBLACK_GUID); } set { SetFlag(Root.ISFILLEDBLACK_GUID, value); } }
        public bool IsFilledOutside { get { return p.Contains(Root.ISFILLEDOUTSIDE_GUID); } set { SetFlag(Root.ISFILLEDOUTSIDE_GUID, value); } }
        public bool IsHidden { get { return p.Contains(Root.ISHIDDEN_GUID); } set { SetFlag(Root.ISHIDDEN_GUID, value); } }
        public bool IsBackground { get { return p.Contains(Root.ISBACKGROUND_GUID); } set { SetFlag(Root.ISBACKGROUND_GUID, value); } }
        public bool IsImageOnLine { get { return p.Contains(Root.IMAGE_ON_LINE_GUID); } set { SetFlag(Root.IMAGE_ON_LINE_GUID, value); } }

        public bool HasText { get { return p.Contains(Root.TEXT_GUID); } }
        public string Text { get { return (string)p[Root.TEXT_GUID].Data; } set { p.Add(Root.TEXT_GUID, value); } }
        public double TextX { get { return (double)p[Root.TEXTX_GUID].Data; } set { p.Add(Root.TEXTX_GUID, value); } }
        public double TextY { get { return (double)p[Root.TEXTY_GUID].Data; } set { p.Add(Root.TEXTY_GUID, value); } }
        public StringAlignment TextHAlign { get { return (StringAlignment)p[Root.TEXTHALIGN_GUID].Data; } set { p.Add(Root.TEXTHALIGN_GUID, value); } }
        public StringAlignment TextVAlign { get { return (StringAlignment)p[Root.TEXTVALIGN_GUID].Data; } set { p.Add(Root.TEXTVALIGN_GUID, value); } }
        public bool HasTextFont { get { return p.Contains(Root.TEXTFONT_GUID); } }
        public string TextFont { get { return (string)p[Root.TEXTFONT_GUID].Data; } set { p.Add(Root.TEXTFONT_GUID, value); } }
        public double TextFontSize { get { return (double)p[Root.TEXTFONTSIZE_GUID].Data; } set { p.Add(Root.TEXTFONTSIZE_GUID, value); } }
        public FontStyle TextFontStyle { get { return (FontStyle)p[Root.TEXTFONTSTYLE_GUID].Data; } set { p.Add(Root.TEXTFONTSTYLE_GUID, value); } }
        public bool HasTextSize { get { return p.Contains(Root.TEXTWIDTH_GUID); } }
        public double TextWidth { get { return (double)p[Root.TEXTWIDTH_GUID].Data; } set { p.Add(Root.TEXTWIDTH_GUID, value); } }
        public double TextHeight { get { return (double)p[Root.TEXTHEIGHT_GUID].Data; } set { p.Add(Root.TEXTHEIGHT_GUID, value); } }
        public bool HasImage { get { return p.Contains(Root.IMAGE_GUID); } }
        public string ImageFile { get { return (string)p[Root.IMAGE_GUID].Data; } set { p.Add(Root.IMAGE_GUID, value); } }
        public bool HasImageX { get { return p.Contains(Root.IMAGE_X_GUID); } }
        public double ImageX { get { return (double)p[Root.IMAGE_X_GUID].Data; } set { p.Add(Root.IMAGE_X_GUID, value); } }
        public double ImageY { get { return (double)p[Root.IMAGE_Y_GUID].Data; } set { p.Add(Root.IMAGE_Y_GUID, value); } }
        public double ImageW { get { return (double)p[Root.IMAGE_W_GUID].Data; } set { p.Add(Root.IMAGE_W_GUID, value); } }
        public double ImageH { get { return (double)p[Root.IMAGE_H_GUID].Data; } set { p.Add(Root.IMAGE_H_GUID, value); } }
        public bool HasAnimationFrame { get { return p.Contains(Root.ANIMATIONFRAMEIMG_GUID); } }
        public int AnimationFrame { get { return (int)p[Root.ANIMATIONFRAMEIMG_GUID].Data; } set { p.Add(Root.ANIMATIONFRAMEIMG_GUID, value); } }
        public bool HasRepetitionDistance { get { return p.Contains(Root.REPETITIONDISTANCE_GUID); } }
        public double RepetitionDistance { get { return (double)p[Root.REPETITIONDISTANCE_GUID].Data; } set { p.Add(Root.REPETITIONDISTANCE_GUID, value); } }
        public bool HasPointList { get { return p.Contains(Root.LISTOFPOINTS_GUID); } }
        public int PointListIndex { get { return (int)p[Root.LISTOFPOINTS_GUID].Data; } set { p.Add(Root.LISTOFPOINTS_GUID, value); } }
        public bool HasArrowStart { get { return p.Contains(Root.ARROWSTART_GUID); } }
        public int ArrowStartIndex { get { return (int)p[Root.ARROWSTART_GUID].Data; } set { p.Add(Root.ARROWSTART_GUID, value); } }
        public bool HasArrowStartX { get { return p.Contains(Root.ARROWSTART_X_GUID); } }
        public int ArrowStartX { get { return (int)p[Root.ARROWSTART_X_GUID].Data; } set { p.Add(Root.ARROWSTART_X_GUID, value); } }
        public int ArrowStartY { get { return (int)p[Root.ARROWSTART_Y_GUID].Data; } set { p.Add(Root.ARROWSTART_Y_GUID, value); } }
        public string ArrowStartFile { get { return (string)p[Root.ARROWSTART_FN_GUID].Data; } set { p.Add(Root.ARROWSTART_FN_GUID, value); } }
        public bool HasArrowEnd { get { return p.Contains(Root.ARROWEND_GUID); } }
        public int ArrowEndIndex { get { return (int)p[Root.ARROWEND_GUID].Data; } set { p.Add(Root.ARROWEND_GUID, value); } }
        public bool HasArrowEndX { get { return p.Contains(Root.ARROWEND_X_GUID); } }
        public int ArrowEndX { get { return (int)p[Root.ARROWEND_X_GUID].Data; } set { p.Add(Root.ARROWEND_X_GUID, value); } }
        public int ArrowEndY { get { return (int)p[Root.ARROWEND_Y_GUID].Data; } set { p.Add(Root.ARROWEND_Y_GUID, value); } }
        public string ArrowEndFile { get { return (string)p[Root.ARROWEND_FN_GUID].Data; } set { p.Add(Root.ARROWEND_FN_GUID, value); } }
        public bool IsFading { get { return p.Contains(Root.FADING_PEN); } }
        public long FadeAtTicks { get { return (long)p[Root.FADING_PEN].Data; } set { p.Add(Root.FADING_PEN, value); } }
        public bool HasRotation { get { return p.Contains(Root.ROTATION_GUID); } }
        public double Rotation { get { return (double)p[Root.ROTATION_GUID].Data; } set { p.Add(Root.ROTATION_GUID, value); } }

    }

    public static class StrokeInfoExtensions
    {
        public static StrokeInfo Info(this Stroke st) { return new StrokeInfo(st); }

        /// <summary>Removes the property if present (ExtendedProperties.Remove throws when it is missing).</summary>
        public static void Unset(this ExtendedProperties p, Guid id) { if (p.Contains(id)) p.Remove(id); }
    }
}
