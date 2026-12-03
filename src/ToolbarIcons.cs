using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace gInk
{
    /// <summary>
    /// Makes the toolbar icons even. The icon files come from many hands: their glyphs fill anywhere from a
    /// third to four fifths of their canvas, so on the bar they looked randomly sized. Every toolbar icon is
    /// cropped to its glyph and refitted into the same box, and every "active" icon is rebuilt the same way:
    /// the plain glyph on a subtle tile with a short accent bar, instead of each file's own yellow tile.
    /// Results are cached by name; callers get their own copy, since some of them dispose the image.
    /// </summary>
    public static class ToolbarIcons
    {
        public const int Size = 128;
        const float Fit = 0.60f;                 // the glyph's longer side, as a share of the icon

        // glyphs that are only thin diagonals look larger than their box: a little smaller
        static readonly Dictionary<string, float> Optical = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            { "exit", 0.85f }, { "tool_line", 0.92f }, { "scale", 0.92f },
        };

        // toolbar icons (the base name, before any _act / fill suffix)
        static readonly HashSet<string> Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tool_hand", "tool_line", "tool_rect", "tool_oval", "tool_numb", "tool_txtL", "tool_txtR", "tool_clipart",
            "tool_mlines", "tool_edit", "eraser", "lasso", "pan", "pan1", "pan_copy", "scale", "rotate", "pointer",
            "Magnetic", "Zoom", "ZoomWin", "penwidth", "visible", "visible_not", "snap", "undo", "garbage", "exit",
            "PagePrev", "PageNext", "save", "open", "VidRecord", "VidStop", "VidPause", "VidBroadcast", "VidDead", "VidUnk", "tool_enAr", "tool_stAr",
        };
        static readonly string[] Suffixes = { "_act", "_filledC", "_filledW", "_filledB", "_out", "_fillC", "_fillW", "_fillB" };

        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// True when name is a toolbar icon this class evens out. selected: the name is a variant the main
        /// toolbar shows only while that tool is selected (_act, or one of the fill variants).
        /// </summary>
        public static bool Handles(string name, out string baseName, out bool selected, out bool lifted)
        {
            baseName = name; selected = false; lifted = false;
            foreach (string s in Suffixes)
                if (name.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                {
                    baseName = name.Substring(0, name.Length - s.Length);
                    selected = true;
                    lifted = s == "_act";   // _act files are a glyph on an old-style tile: use the plain glyph
                    break;
                }
            return Names.Contains(baseName);
        }

        /// <summary>
        /// The evened-out icon for name. loaded is the image as read from disk or resources (it is disposed);
        /// load reads another name (null when it does not exist), for an _act icon whose plain glyph exists.
        /// tileSelected: put selected variants on the active tile (the main toolbar); the sub-toolbars show
        /// their options plain and mark the chosen one with a border.
        /// </summary>
        public static Bitmap Get(string name, Bitmap loaded, Func<string, Bitmap> load, bool tileSelected = true)
        {
            string baseName; bool selected, lifted;
            if (!Handles(name, out baseName, out selected, out lifted)) return loaded;
            string key = name + (tileSelected ? "" : "|plain");
            Bitmap done;
            if (!cache.TryGetValue(key, out done))
            {
                Bitmap glyph = null;
                if (lifted)
                {
                    try { glyph = load(baseName); } catch { glyph = null; }
                    if (glyph == null) glyph = GlyphFromTile(loaded);   // no plain version: lift the glyph off its tile
                }
                using (Bitmap g = Normalize(glyph ?? loaded, Scale(baseName, glyph ?? loaded)))
                    done = selected && tileSelected ? Tile(g) : new Bitmap(g);
                if (glyph != null) glyph.Dispose();
                cache[key] = done;
            }
            loaded.Dispose();
            return new Bitmap(done);
        }

        /// <summary>A generated toolbar glyph (arrow, "more" dots) fitted like the icon files.</summary>
        public static Bitmap Even(Bitmap glyph, bool active = false, float optical = 1f)
        {
            Bitmap n = Normalize(glyph, optical * Flat(glyph));
            glyph.Dispose();
            if (!active) return n;
            Bitmap t = Tile(n);
            n.Dispose();
            return t;
        }

        static float Scale(string baseName, Bitmap glyph)
        {
            float f;
            return (Optical.TryGetValue(baseName, out f) ? f : 1f) * Flat(glyph);
        }

        // a wide, flat glyph (eye, text lines) fitted on its long side looks lighter than a square one of
        // the same box: give it up to 12% more
        static float Flat(Bitmap glyph)
        {
            Rectangle bb = GlyphBounds(glyph);
            if (bb.Width <= 0 || bb.Height <= 0) return 1f;
            float aspect = (float)Math.Min(bb.Width, bb.Height) / Math.Max(bb.Width, bb.Height);
            return 1f + 0.12f * Math.Max(0f, (0.8f - aspect) / 0.8f);
        }

        /// <summary>Crops src to its visible glyph and centres it, Fit of the icon on its longer side.</summary>
        static Bitmap Normalize(Bitmap src, float optical)
        {
            Rectangle bb = GlyphBounds(src);
            Bitmap dst = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
            if (bb.Width <= 0 || bb.Height <= 0) return dst;
            float k = Fit * optical * Size / Math.Max(bb.Width, bb.Height);
            float w = bb.Width * k, h = bb.Height * k;
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);   // no grey fringe from the edge of the crop
                    g.DrawImage(src, new Rectangle((int)Math.Round((Size - w) / 2), (int)Math.Round((Size - h) / 2),
                        (int)Math.Round(w), (int)Math.Round(h)), bb.X, bb.Y, bb.Width, bb.Height, GraphicsUnit.Pixel, ia);
                }
            }
            return dst;
        }

        /// <summary>The active look: a subtle rounded tile behind the glyph, a short accent bar under it.</summary>
        static Bitmap Tile(Bitmap glyph)
        {
            Bitmap dst = new Bitmap(Size, Size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(66, 66, 74)))
                using (GraphicsPath p = Theme.RoundRect(new RectangleF(4, 4, Size - 8, Size - 8), 24))
                    g.FillPath(b, p);
                g.DrawImage(glyph, 0, 0, Size, Size);
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                using (GraphicsPath p = Theme.RoundRect(new RectangleF(Size / 2f - 22, 107, 44, 6), 3))
                    g.FillPath(b, p);
            }
            return dst;
        }

        /// <summary>
        /// From an old-style active icon (dark glyph on a light tile) keeps the glyph only, in the bar's
        /// text colour; the darker a pixel is than the tile, the more opaque it becomes.
        /// </summary>
        static Bitmap GlyphFromTile(Bitmap src)
        {
            int w = src.Width, h = src.Height;
            int[] px = Pixels(src);
            Color probe = Color.FromArgb(px[(h / 2) * w + w / 16 + 1]);
            float tileLum = Lum(probe);
            Color text = Theme.Text;
            for (int i = 0; i < px.Length; i++)
            {
                Color c = Color.FromArgb(px[i]);
                float t = tileLum < 60 ? 0 : Math.Max(0f, Math.Min(1f, (tileLum - Lum(c)) / (tileLum - 30f)));
                int a = (int)(c.A * t);
                px[i] = Color.FromArgb(a, text.R, text.G, text.B).ToArgb();
            }
            return FromPixels(px, w, h);
        }

        static Rectangle GlyphBounds(Bitmap src)
        {
            int w = src.Width, h = src.Height;
            int[] px = Pixels(src);
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (((px[y * w + x] >> 24) & 0xFF) > 24)
                    {
                        if (x < x0) x0 = x; if (x > x1) x1 = x;
                        if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
            return x1 < 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        static int[] Pixels(Bitmap src)
        {
            using (Bitmap b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, src.Width, src.Height);
                BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] px = new int[b.Width * b.Height];
                for (int y = 0; y < b.Height; y++)
                    Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), px, y * b.Width, b.Width);
                b.UnlockBits(d);
                return px;
            }
        }

        static Bitmap FromPixels(int[] px, int w, int h)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++)
                Marshal.Copy(px, y * w, IntPtr.Add(d.Scan0, y * d.Stride), w);
            b.UnlockBits(d);
            return b;
        }

        static float Lum(Color c) { return 0.299f * c.R + 0.587f * c.G + 0.114f * c.B; }
    }
}
