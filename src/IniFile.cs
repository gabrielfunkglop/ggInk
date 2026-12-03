using System;
using System.Collections.Generic;
using System.IO;

namespace gInk
{
    /// <summary>
    /// The one parser for ppInk's "Key = value" files (config.ini, pens.ini, hotkeys.ini, lang/*.txt).
    /// Lines that are empty, have no '=', or start with one of - % ' / ! [ # are comments.
    /// </summary>
    public static class IniFile
    {
        const string CommentStarts = "-%'/![#";

        /// <summary>Splits a line into an upper-cased, trimmed key and a trimmed value. False for comments.</summary>
        public static bool TryParseLine(string line, out string key, out string value)
        {
            return TryParseLine(line, true, out key, out value);
        }

        /// <param name="upperKey">False keeps the key's case (language files map keys to field names).</param>
        public static bool TryParseLine(string line, bool upperKey, out string key, out string value)
        {
            key = value = null;
            if (string.IsNullOrEmpty(line) || CommentStarts.IndexOf(line[0]) >= 0)
                return false;
            int eq = line.IndexOf('=');
            if (eq < 0)
                return false;
            key = line.Substring(0, eq).Trim();
            if (upperKey)
                key = key.ToUpperInvariant();
            value = line.Substring(eq + 1).Trim();
            return true;
        }

        public static IEnumerable<KeyValuePair<string, string>> ReadPairs(TextReader reader, bool upperKey = true)
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string key, value;
                if (TryParseLine(line, upperKey, out key, out value))
                    yield return new KeyValuePair<string, string>(key, value);
            }
        }

        /// <summary>
        /// Rewrites every "Key = value" line for which <paramref name="valueFor"/> returns a non-empty string,
        /// keeping comments, ordering and unknown keys untouched. Lines whose value itself contains '=' are kept
        /// as they are (this was the historical save rule).
        /// </summary>
        public static List<string> Rewrite(IEnumerable<string> lines, Func<string, string> valueFor)
        {
            var output = new List<string>();
            foreach (string line in lines)
            {
                string key, value;
                if (TryParseLine(line, out key, out value) && !value.Contains("="))
                {
                    string newValue = valueFor(key);
                    if (!string.IsNullOrEmpty(newValue))
                    {
                        output.Add(line.Substring(0, line.IndexOf('=')) + "= " + newValue);
                        continue;
                    }
                }
                output.Add(line);
            }
            return output;
        }
    }
}
