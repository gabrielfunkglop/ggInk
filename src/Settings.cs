using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>One ini key: how to apply a value read from file, and how to format the current value for saving.</summary>
    public sealed class Setting
    {
        public readonly string Key;
        public readonly Action<string> Read;
        /// <summary>Null when the key is read-only (init-time parameter never rewritten by ppInk).</summary>
        public readonly Func<string> Write;

        public Setting(string key, Action<string> read, Func<string> write)
        {
            Key = key.ToUpperInvariant();
            Read = read;
            Write = write;
        }
    }

    /// <summary>A per-pen key, written in files as PEN&lt;n&gt;_&lt;SUFFIX&gt;.</summary>
    public sealed class PenSetting
    {
        public readonly string Suffix;
        public readonly Action<int, string> Read;
        public readonly Func<int, string> Write;

        public PenSetting(string suffix, Action<int, string> read, Func<int, string> write)
        {
            Suffix = suffix.ToUpperInvariant();
            Read = read;
            Write = write;
        }
    }

    /// <summary>
    /// Every persisted option of ppInk, declared once. Loading and saving both derive from these declarations,
    /// so a key can no longer be read under one name and written under another.
    /// </summary>
    public class Settings
    {
        readonly Dictionary<string, Setting> keys = new Dictionary<string, Setting>();
        readonly Dictionary<string, PenSetting> penKeys = new Dictionary<string, PenSetting>();
        readonly int penCount;
        static readonly Regex PenKey = new Regex(@"^PEN(\d{1,2})_(\w+)$");

        public Settings(int penCount = Root.MaxPenCount)
        {
            this.penCount = penCount;
        }

        public IEnumerable<Setting> All { get { return keys.Values; } }
        public IEnumerable<PenSetting> AllPen { get { return penKeys.Values; } }

        public void Add(Setting s) { keys[s.Key] = s; }
        public void Add(PenSetting s) { penKeys[s.Suffix] = s; }

        public bool Contains(string key) { return keys.ContainsKey(key.ToUpperInvariant()); }

        // ---------------- loading / saving ----------------

        /// <summary>Applies one key/value; returns false for unknown keys.</summary>
        public bool Apply(string key, string value)
        {
            key = key.ToUpperInvariant();
            Setting s;
            if (keys.TryGetValue(key, out s))
            {
                s.Read(value);
                return true;
            }
            int pen;
            PenSetting ps = FindPen(key, out pen);
            if (ps != null)
            {
                ps.Read(pen, value);
                return true;
            }
            return false;
        }

        /// <summary>The value to save for a key, or null if the key is unknown or read-only.</summary>
        public string Format(string key)
        {
            key = key.ToUpperInvariant();
            Setting s;
            if (keys.TryGetValue(key, out s))
                return s.Write == null ? null : s.Write();
            int pen;
            PenSetting ps = FindPen(key, out pen);
            if (ps != null && ps.Write != null)
                return ps.Write(pen);
            return null;
        }

        PenSetting FindPen(string key, out int pen)
        {
            pen = -1;
            Match m = PenKey.Match(key);
            if (!m.Success)
                return null;
            pen = int.Parse(m.Groups[1].Value);
            if (pen < 0 || pen >= penCount)
                return null;
            PenSetting ps;
            return penKeys.TryGetValue(m.Groups[2].Value, out ps) ? ps : null;
        }

        public void Load(TextReader reader)
        {
            foreach (var kv in IniFile.ReadPairs(reader))
                Apply(kv.Key, kv.Value);
        }

        public List<string> Save(IEnumerable<string> lines)
        {
            // list-valued keys (ARROW_HEAD...) may appear several times; only the first occurrence gets the value
            var written = new HashSet<string>();
            return IniFile.Rewrite(lines, key =>
            {
                string v = Format(key);
                if (v == null)
                    return null;
                if (MultiLineKeys.Contains(key) && !written.Add(key))
                    return " ";
                return v;
            });
        }

        public static readonly HashSet<string> MultiLineKeys = new HashSet<string> { "IMAGESTAMP_FILENAMES", "ARROW_HEAD", "ARROW_TAIL" };

        // ---------------- value helpers ----------------

        public static bool IsTrue(string s)
        {
            string u = s.Trim().ToUpperInvariant();
            return u == "TRUE" || u == "1" || u == "ON";
        }

        public static bool IsFalse(string s)
        {
            string u = s.Trim().ToUpperInvariant();
            return u == "FALSE" || u == "0" || u == "OFF";
        }

        public static string FormatBool(bool b) { return b ? "True" : "False"; }

        public static bool TryFloat(string s, out float f)
        {
            return float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f);
        }

        public static string Inv(double d) { return d.ToString(CultureInfo.InvariantCulture); }

        /// <summary>Boolean key: "true/1/on" sets true, "false/0/off" sets false, anything else leaves the value unchanged.</summary>
        public Settings Bool(string key, Func<bool> get, Action<bool> set)
        {
            Add(new Setting(key, p => { if (IsTrue(p)) set(true); else if (IsFalse(p)) set(false); }, () => FormatBool(get())));
            return this;
        }

        public Settings Int(string key, Func<int> get, Action<int> set, int min = int.MinValue, int max = int.MaxValue)
        {
            Add(new Setting(key, p => { int i; if (int.TryParse(p, out i) && i >= min && i <= max) set(i); }, () => get().ToString(CultureInfo.InvariantCulture)));
            return this;
        }

        public Settings Float(string key, Func<float> get, Action<float> set)
        {
            Add(new Setting(key, p => { float f; if (TryFloat(p, out f)) set(f); }, () => Inv(get())));
            return this;
        }

        public Settings Str(string key, Func<string> get, Action<string> set)
        {
            Add(new Setting(key, set, get));
            return this;
        }

        public Settings ReadOnly(string key, Action<string> read)
        {
            Add(new Setting(key, read, null));
            return this;
        }

        public Settings Custom(string key, Action<string> read, Func<string> write)
        {
            Add(new Setting(key, read, write));
            return this;
        }

        /// <summary>Four comma-separated integers, e.g. an ARGB colour or a rectangle.</summary>
        public static bool TryInts(string s, int count, out int[] values)
        {
            values = null;
            string[] tab = s.Split(',');
            if (tab.Length != count)
                return false;
            var v = new int[count];
            for (int i = 0; i < count; i++)
                if (!int.TryParse(tab[i].Trim(), out v[i]))
                    return false;
            values = v;
            return true;
        }

        public static string JoinInts(params int[] v) { return string.Join(",", v); }

        public static Color ArgbFrom(int[] v) { return Color.FromArgb(v[0], v[1], v[2], v[3]); }
        public static string ArgbString(Color c) { return JoinInts(c.A, c.R, c.G, c.B); }

        /// <summary>"A,R,G,B" (what ArgbString writes), or a colour name / #RRGGBB typed by hand.</summary>
        public static bool TryColor(string s, out Color c)
        {
            c = Color.Empty;
            s = s.Trim();
            if (s.Length == 0)
                return false;
            int[] v;
            if (TryInts(s, 4, out v))
            {
                foreach (int i in v)
                    if (i < 0 || i > 255)
                        return false;
                c = ArgbFrom(v);
                return true;
            }
            try { c = ColorTranslator.FromHtml(s); }
            catch { return false; }
            return c.IsKnownColor || s.StartsWith("#");
        }
    }
}
