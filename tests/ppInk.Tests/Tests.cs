using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace gInk.Tests
{
    public static class Tests
    {
        // ---------------- IniFile ----------------

        public static void Ini_comments_and_blank_lines_are_skipped()
        {
            var text = "# comment\n- dash\n[section]\n\nKey = Value \n  noequals\n";
            var pairs = IniFile.ReadPairs(new StringReader(text)).ToList();
            Assert.Equal(1, pairs.Count, "pair count");
            Assert.Equal("KEY", pairs[0].Key);
            Assert.Equal("Value", pairs[0].Value);
        }

        public static void Ini_can_keep_key_case_for_language_files()
        {
            var pairs = IniFile.ReadPairs(new StringReader("ButtonNamePen0 = Red"), upperKey: false).ToList();
            Assert.Equal("ButtonNamePen0", pairs[0].Key);
        }

        public static void Ini_rewrite_keeps_unknown_lines_and_values_containing_equals()
        {
            var lines = new[] { "# header", "A = 1", "B = x=y", "C = 3" };
            var outp = IniFile.Rewrite(lines, k => k == "A" ? "10" : k == "B" ? "never" : null);
            Assert.Equal("# header", outp[0]);
            Assert.Equal("A = 10", outp[1]);
            Assert.Equal("B = x=y", outp[2], "value with '=' is left alone");
            Assert.Equal("C = 3", outp[3], "unknown key untouched");
        }

        // ---------------- Settings ----------------

        static Settings Sample(Dictionary<string, object> store)
        {
            store["flag"] = true; store["n"] = 5; store["f"] = 1.5f;
            var s = new Settings(20);
            s.Bool("FLAG", () => (bool)store["flag"], v => store["flag"] = v);
            s.Int("N", () => (int)store["n"], v => store["n"] = v, 0, 10);
            s.Float("F", () => (float)store["f"], v => store["f"] = v);
            s.ReadOnly("RO", v => store["ro"] = v);
            s.Add(new PenSetting("WIDTH", (pen, v) => store["w" + pen] = v, pen => "W" + pen));
            return s;
        }

        public static void Settings_read_and_write_use_the_same_key()
        {
            var store = new Dictionary<string, object>();
            var s = Sample(store);
            s.Load(new StringReader("flag = off\nN = 7\nF = 2,5\nRO = hello\nPEN12_WIDTH = 300"));
            Assert.Equal(false, store["flag"]);
            Assert.Equal(7, store["n"]);
            Assert.Equal(2.5f, store["f"], "comma decimal accepted");
            Assert.Equal("hello", store["ro"]);
            Assert.Equal("300", store["w12"], "pen keys with two digits");

            var saved = s.Save(new[] { "FLAG = True", "N = 1", "F = 0", "RO = x", "PEN3_WIDTH = 1" });
            Assert.Equal("FLAG = False", saved[0]);
            Assert.Equal("N = 7", saved[1]);
            Assert.Equal("F = 2.5", saved[2], "invariant culture on save");
            Assert.Equal("RO = x", saved[3], "read-only keys are not rewritten");
            Assert.Equal("PEN3_WIDTH = W3", saved[4]);
        }

        public static void Settings_ignore_out_of_range_and_garbage()
        {
            var store = new Dictionary<string, object>();
            var s = Sample(store);
            s.Load(new StringReader("N = 99\nFLAG = maybe\nPEN25_WIDTH = 1\nPENWIDTH_DELTA = 3"));
            Assert.Equal(5, store["n"], "out of range ignored");
            Assert.Equal(true, store["flag"], "unrecognised boolean leaves value");
            Assert.True(!store.ContainsKey("w25"), "pen index beyond pen count ignored");
            Assert.True(!store.ContainsKey("w0"), "PENWIDTH_DELTA is not pen 0");
        }

        public static void Settings_multi_line_keys_get_the_value_once()
        {
            var s = new Settings(20);
            s.Custom("ARROW_HEAD", v => { }, () => "a;b");
            var saved = s.Save(new[] { "ARROW_HEAD = x", "ARROW_HEAD = y" });
            Assert.Equal("ARROW_HEAD = a;b", saved[0]);
            Assert.Equal("ARROW_HEAD =  ", saved[1]);
        }

        public static void Hotkey_table_has_unique_keys()
        {
            var keys = HotkeyMap.All.Where(d => d.IniKey != null).Select(d => d.IniKey).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count(), "duplicate hotkey ini key");
            var ids = HotkeyMap.All.Select(d => d.Id).ToList();
            Assert.Equal(Enum.GetValues(typeof(HotkeyId)).Length, ids.Distinct().Count(), "every HotkeyId has exactly one row");
            Assert.Equal(ids.Count, ids.Distinct().Count(), "duplicate HotkeyId row");
        }

        public static void Hotkey_table_boxes_exist_in_options_dialog()
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var boxes = HotkeyMap.All.Where(d => d.OptionsBox != null).Select(d => d.OptionsBox).ToList();
            Assert.Equal(boxes.Count, boxes.Distinct().Count(), "two hotkeys share an Options box");
            foreach (string box in boxes)
            {
                var field = typeof(FormOptions).GetField(box, flags);
                Assert.True(field != null && field.FieldType == typeof(HotkeyInputBox), "no HotkeyInputBox named " + box);
            }
        }

        public static void Colours_survive_save_and_load()
        {
            System.Drawing.Color c, read = System.Drawing.Color.FromArgb(128, 10, 20, 30);
            var s = new Settings(20);
            s.Custom("C", p => { if (Settings.TryColor(p, out c)) read = c; }, () => Settings.ArgbString(read));
            var saved = s.Save(new[] { "C = 0,255,255,255" });
            Assert.Equal("C = 128,10,20,30", saved[0]);
            read = System.Drawing.Color.Transparent;
            s.Load(new StringReader(saved[0]));
            Assert.Equal(System.Drawing.Color.FromArgb(128, 10, 20, 30).ToArgb(), read.ToArgb());
        }

        public static void Colours_accept_names_and_refuse_garbage()
        {
            System.Drawing.Color c;
            Assert.True(Settings.TryColor("Red", out c) && c.R == 255 && c.A == 255, "name");
            Assert.True(Settings.TryColor("#102030", out c) && c.B == 0x30, "html");
            Assert.True(!Settings.TryColor("", out c), "empty");
            Assert.True(!Settings.TryColor("255,300,0,0", out c), "component out of range");
            Assert.True(!Settings.TryColor("not a colour", out c), "garbage");
        }

        // ---------------- shipped files ----------------

        static string Dist(string file) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "ppInk", file); }

        static Dictionary<string, string> Pairs(string file, bool upperKey)
        {
            var d = new Dictionary<string, string>();
            using (var r = new StreamReader(file, System.Text.Encoding.UTF8))
                foreach (var kv in IniFile.ReadPairs(r, upperKey))
                    d[kv.Key] = kv.Value;
            return d;
        }

        public static void Shipped_ini_files_hold_the_default_colours()
        {
            // saving only rewrites lines that exist, so a key missing from the shipped files is never kept
            foreach (string f in new[] { "config.ini", "defaults.ini" })
                foreach (string k in new[] { "TEXT_DEFAULT_COLOR", "NUMBER_DEFAULT_COLOR" })
                {
                    System.Drawing.Color c;
                    string v;
                    Assert.True(Pairs(Dist(f), true).TryGetValue(k, out v) && Settings.TryColor(v, out c), k + " in " + f);
                }
        }

        public static void Language_files_match_the_english_one()
        {
            var en = Pairs(Dist("lang/en-us.txt"), false);
            var problems = new List<string>();
            foreach (string f in Directory.GetFiles(Dist("lang"), "*.txt"))
                foreach (var kv in Pairs(f, false))
                {
                    string e, name = Path.GetFileName(f) + ":" + kv.Key;
                    if (!kv.Key.StartsWith("ButtonNamePen") && kv.Key != "LanguageName" && typeof(Local).GetField(kv.Key) == null)
                        problems.Add(name + " is not used");
                    if (!en.TryGetValue(kv.Key, out e))
                        continue;
                    for (int i = 0; i < 4; i++)
                        if (e.Contains("{" + i) != kv.Value.Contains("{" + i))
                            problems.Add(name + " placeholder {" + i + "}");
                    // these are split into the items of a list: the count matters
                    if (kv.Key.EndsWith("Hints") || kv.Key == "UiSizes" || kv.Key == "OptionsZoomEnabled" || kv.Key == "OptionsHotKeySnapInPointerKeys")
                        if (Count(e, "\\n") != Count(kv.Value, "\\n")) problems.Add(name + " line count");
                    if (kv.Key == "TextFramingText" || kv.Key.StartsWith("List"))
                        if (Count(e, ";") != Count(kv.Value, ";")) problems.Add(name + " item count");
                }
            Assert.True(problems.Count == 0, string.Join("; ", problems));
        }

        static int Count(string s, string what) { return s.Split(new[] { what }, StringSplitOptions.None).Length - 1; }

        // ---------------- HotkeyDetector ----------------

        class FakeKeys
        {
            public HashSet<int> Down = new HashSet<int>();
            public DateTime Now = new DateTime(2026, 1, 1);
        }

        static HotkeyDetector Detector(FakeKeys k) { return new HotkeyDetector(key => k.Down.Contains(key), () => k.Now, () => 1.0); }

        public static void Press_hotkey_fires_once_per_press()
        {
            var k = new FakeKeys();
            var d = Detector(k);
            var def = new HotkeyDef(HotkeyId.Undo, "T", null);
            var hk = new Hotkey { Key = 65 };
            var m = new Modifiers();
            Assert.Equal(null, d.Poll(def, hk, m), "idle");
            k.Down.Add(65);
            Assert.Equal((bool?)false, d.Poll(def, hk, m), "press");
            Assert.Equal(null, d.Poll(def, hk, m), "held");
            k.Down.Clear();
            Assert.Equal(null, d.Poll(def, hk, m), "release");
        }

        public static void Press_hotkey_requires_modifiers()
        {
            var k = new FakeKeys();
            var d = Detector(k);
            var def = new HotkeyDef(HotkeyId.Undo, "T", null);
            var hk = new Hotkey { Key = 65, Control = true };
            k.Down.Add(65);
            Assert.Equal(null, d.Poll(def, hk, new Modifiers()), "no ctrl");
            k.Down.Clear(); d.Poll(def, hk, new Modifiers());
            k.Down.Add(65);
            Assert.Equal((bool?)false, d.Poll(def, hk, new Modifiers { Control = true }), "ctrl");
        }

        public static void Tap_or_hold_distinguishes_short_and_long()
        {
            var k = new FakeKeys();
            var d = Detector(k);
            var def = new HotkeyDef(HotkeyId.Clear, "T", null, HotkeyTrigger.TapOrHold);
            var hk = new Hotkey { Key = 65 };
            var m = new Modifiers();

            k.Down.Add(65);
            Assert.Equal(null, d.Poll(def, hk, m), "press starts timer");
            k.Now = k.Now.AddSeconds(0.5); k.Down.Clear();
            Assert.Equal((bool?)false, d.Poll(def, hk, m), "quick release = short");

            k.Down.Add(65); d.Poll(def, hk, m);
            k.Now = k.Now.AddSeconds(1.5);
            Assert.Equal((bool?)true, d.Poll(def, hk, m), "held past delay = long");
            k.Now = k.Now.AddSeconds(1.5);
            Assert.Equal(null, d.Poll(def, hk, m), "long fires once");
            k.Down.Clear();
            Assert.Equal(null, d.Poll(def, hk, m), "release after long fires nothing");
        }

        // ---------------- ToolState ----------------

        public static void Repressing_a_shape_cycles_its_filling()
        {
            var r = ToolState.Resolve(Tools.Rect, Filling.Empty, Tools.Rect, -1);
            Assert.Equal(Filling.PenColorFilled, r.Filling);
            r = ToolState.Resolve(Tools.Rect, Filling.BlackFilled, Tools.Rect, -1);
            Assert.Equal(Filling.Empty, r.Filling, "wraps");
            r = ToolState.Resolve(Tools.Hand, Filling.WhiteFilled, Tools.Rect, -1);
            Assert.Equal(Filling.Empty, r.Filling, "other tool starts empty");
        }

        public static void Line_button_toggles_to_polyline()
        {
            var r = ToolState.Resolve(Tools.Line, Filling.Empty, Tools.Line, -1);
            Assert.Equal(Tools.Poly, r.Tool);
            Assert.True(r.ResetPolyLine, "polyline reset");
            r = ToolState.Resolve(Tools.Poly, Filling.Empty, Tools.Line, -1);
            Assert.Equal(Tools.Line, r.Tool, "back to line");
            r = ToolState.Resolve(Tools.Poly, Filling.PenColorFilled, Tools.Poly, -1);
            Assert.Equal(Tools.Poly, r.Tool);
            Assert.Equal(Filling.Outside, r.Filling, "poly cycles fillings");
        }

        public static void Text_and_arrow_cycle()
        {
            Assert.Equal(Tools.txtRightAligned, ToolState.Resolve(Tools.txtLeftAligned, 0, Tools.txtLeftAligned, -1).Tool);
            Assert.Equal(Tools.txtLeftAligned, ToolState.Resolve(Tools.txtRightAligned, 0, Tools.txtLeftAligned, -1).Tool);
            Assert.True(ToolState.Resolve(Tools.EndArrow, 0, Tools.EndArrow, -1).AdvanceArrow, "re-press advances arrow");
            Assert.True(!ToolState.Resolve(Tools.Hand, 0, Tools.EndArrow, -1).AdvanceArrow, "first press keeps arrow");
        }

        public static void Number_tag_has_no_outside_filling()
        {
            Assert.Equal(Filling.WhiteFilled, ToolState.Resolve(Tools.NumberTag, Filling.PenColorFilled, Tools.NumberTag, -1).Filling);
        }

        public static void Temporary_save_is_taken_once()
        {
            var ts = new ToolState { Tool = Tools.Rect, Filling = Filling.WhiteFilled };
            ts.SaveForTemporary(Tools.Move, lastPen: 3);
            ts.Tool = Tools.Move;
            ts.SaveForTemporary(Tools.Hand, lastPen: 5);
            Assert.Equal(Tools.Rect, ts.SavedTool);
            Assert.Equal(Filling.WhiteFilled, ts.SavedFilling);
            Assert.Equal(3, ts.SavedPen);
        }

        // ---------------- UndoHistory ----------------

        public static void Undo_redo_walks_the_ring()
        {
            var h = new UndoHistory<string>(4, "a");
            h.Checkpoint("b"); h.Checkpoint("c");
            string s;
            Assert.True(h.TryUndo(out s) && s == "b", "undo to b");
            Assert.True(h.TryUndo(out s) && s == "a", "undo to a");
            Assert.True(!h.TryUndo(out s), "nothing before a");
            Assert.True(h.TryRedo(out s) && s == "b", "redo to b");
            h.Checkpoint("d");
            Assert.True(!h.CanRedo, "checkpoint drops redo");
        }

        public static void Undo_history_is_bounded_by_capacity()
        {
            var h = new UndoHistory<int>(3, 0);
            for (int i = 1; i <= 10; i++) h.Checkpoint(i);
            int s, n = 0;
            while (h.TryUndo(out s)) n++;
            Assert.Equal(2, n, "capacity-1 undo steps");
            Assert.Equal(8, h.Current);
        }

        // ---------------- InkDocument (pages) ----------------

        /// <summary>A document whose files are Ink kept in memory, with a marker file on disk.</summary>
        class PageRig : IDisposable
        {
            public readonly Microsoft.Ink.Ink Ink = new Microsoft.Ink.Ink();
            public readonly string Dir = Path.Combine(Path.GetTempPath(), "ggInkTests" + Guid.NewGuid().ToString("N")) + Path.DirectorySeparatorChar;
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            public readonly List<string> Errors = new List<string>();
            public bool FailSave;
            public readonly InkDocument Doc;

            public PageRig()
            {
                Doc = new InkDocument(() => Ink)
                {
                    SaveFile = f => { if (FailSave) throw new IOException("disk full"); Files[f] = Ink.Save(); File.WriteAllText(f, "x"); },
                    LoadFile = f =>
                    {
                        var i = new Microsoft.Ink.Ink();
                        i.Load(Files[f]);
                        if (i.Strokes.Count > 0) Ink.AddStrokesAtRectangle(i.Strokes, i.Strokes.GetBoundingBox());
                    },
                    ClearBoard = () => Ink.DeleteStrokes(),
                    StrokesFolder = () => Dir,
                    SaveFailed = f => Errors.Add("save"),
                    LoadFailed = f => Errors.Add("load"),
                };
                Doc.Reset();
            }

            public void Draw(int x)
            {
                Ink.CreateStroke(new[] { new System.Drawing.Point(x, 0), new System.Drawing.Point(x + 500, 500) });
                Doc.Checkpoint();
            }

            public void Dispose() { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); }
        }

        public static void Pages_keep_their_strokes()
        {
            using (var r = new PageRig())
            {
                r.Draw(0); r.Draw(1000);
                Assert.True(r.Doc.NextPage(), "next");      // also creates the missing folder
                Assert.Equal(0, r.Ink.Strokes.Count, "new page is blank");
                r.Draw(0);
                Assert.True(r.Doc.PreviousPage(), "previous");
                Assert.Equal(2, r.Ink.Strokes.Count, "first page is back");
                Assert.Equal(0, r.Errors.Count, "no error");
            }
        }

        public static void Page_that_can_not_be_saved_is_not_left()
        {
            using (var r = new PageRig { FailSave = true })
            {
                r.Draw(0);
                Assert.True(!r.Doc.NextPage(), "refused");
                Assert.Equal(1, r.Ink.Strokes.Count, "strokes kept");
                Assert.Equal(0, r.Doc.PageIndex);
                Assert.Equal(1, r.Doc.PageCount);
                Assert.Equal("save", string.Join(",", r.Errors));
            }
        }

        public static void Page_whose_file_is_lost_comes_back_from_memory()
        {
            using (var r = new PageRig())
            {
                r.Draw(0);
                r.Doc.NextPage();
                File.Delete(r.Doc.PageFile(0));
                Assert.True(r.Doc.PreviousPage(), "previous");
                Assert.Equal(1, r.Ink.Strokes.Count, "strokes restored");
                Assert.Equal("load", string.Join(",", r.Errors));
            }
        }

        // ---------------- ShapeTool ----------------

        public static void Shape_spans_match_drag_rules()
        {
            var rect = ShapeTool.For(Tools.Rect);
            var s = rect.Span(Tools.Rect, 10, 10, 20, 30, alternate: true);
            Assert.Equal(0, s.X0, "centred rect x"); Assert.Equal(-10, s.Y0, "centred rect y");
            var oval = ShapeTool.For(Tools.Oval).Span(Tools.Oval, 0, 0, 20, 10, alternate: false);
            Assert.Equal(10, oval.X0, "oval centre"); Assert.Equal(5, oval.Y0);
            var arrow = ShapeTool.For(Tools.StartArrow).Span(Tools.StartArrow, 1, 2, 3, 4, alternate: false);
            Assert.Equal(3, arrow.X0, "start arrow head at press point");
            Assert.True(ShapeTool.For(Tools.Hand) == null, "freehand is not a shape tool");
        }

        // ---------------- Click tools ----------------

        public static void Polyline_starts_extends_and_closes_on_last_point()
        {
            var poly = new PolyLineTool();
            Assert.Equal(PolyStep.Start, poly.Next(0, 0, 10));
            Assert.True(poly.Accepts(true, 0, 0, 10), "a tap may start a line, even at (0,0)");
            poly.Resume(null, 50, 50);
            Assert.True(!poly.Started, "resume does nothing when no line is under way");
        }

        public static void Polyline_decisions_after_start()
        {
            var poly = new PolyLineTool();
            var st = NewStroke(new Microsoft.Ink.Ink());
            poly.Anchor(st, 100, 100);
            Assert.Equal(PolyStep.Close, poly.Next(103, 104, 10));
            Assert.Equal(PolyStep.Extend, poly.Next(200, 100, 10));
            Assert.True(!poly.Accepts(true, 200, 100, 10), "a tap away from the last point is not a click");
            Assert.True(poly.Accepts(false, 200, 100, 10), "a drag always is");
            poly.Reset();
            Assert.True(!poly.Started && poly.InProgress == null, "reset");
        }

        public static void Clipart_click_uses_natural_size()
        {
            var s = ClipArtTool.Frame(5, 5, 5, 5, 40, 20, true, false, 0.5);
            Assert.Equal(new ShapeSpan(5, 5, 45, 25), s);
            s = ClipArtTool.Frame(5, 5, 50, 50, 40, 20, true, true, 0.5);
            Assert.Equal(new ShapeSpan(30, 40, 70, 60), s, "alternate button centres on the press point");
        }

        public static void Clipart_drag_snaps_to_aspect_ratio()
        {
            // narrow drag: width follows height
            var s = ClipArtTool.Frame(0, 0, 10, 100, 40, 20, false, false, 0.5);
            Assert.Equal(new ShapeSpan(0, 0, 200, 100), s);
            // square-ish drag is kept as dragged
            s = ClipArtTool.Frame(0, 0, 80, 60, 40, 20, false, false, 0.5);
            Assert.Equal(new ShapeSpan(0, 0, 80, 60), s);
            s = ClipArtTool.Frame(100, 100, 180, 160, 40, 20, false, true, 0.5);
            Assert.Equal(new ShapeSpan(60, 70, 180, 160), s, "alternate: press point is the centre");
        }

        public static void Pattern_spacing_has_a_floor_of_half_the_image()
        {
            Assert.Equal(5.0, PatternLineTool.SpacingFor(new System.Drawing.Point(3, 4), new System.Drawing.Point(2, 2)));
            Assert.Equal(10.0, PatternLineTool.SpacingFor(new System.Drawing.Point(1, 0), new System.Drawing.Point(20, 40)));
        }

        public static void Number_tag_text_formats()
        {
            Assert.Equal("3", TextTool.TagText("{0}", 3));
            Assert.Equal("C-c", TextTool.TagText("{1}-{2}", 3));
            Assert.Equal("A", TextTool.TagText("{1}", 27), "letters wrap after Z");
        }

        // ---------------- StrokeInfo ----------------

        static Microsoft.Ink.Stroke NewStroke(Microsoft.Ink.Ink ink)
        {
            return ink.CreateStroke(new[] { new System.Drawing.Point(0, 0), new System.Drawing.Point(100, 100) });
        }

        public static void StrokeInfo_fill_sets_exactly_one_flag()
        {
            var info = NewStroke(new Microsoft.Ink.Ink()).Info();
            Assert.Equal(Filling.Empty, info.Fill, "no flags");
            info.Fill = Filling.WhiteFilled;
            Assert.Equal(Filling.WhiteFilled, info.Fill);
            info.Fill = Filling.Outside;
            Assert.Equal(Filling.Outside, info.Fill);
            Assert.True(!info.IsFilledWhite, "previous fill flag cleared");
            info.Fill = Filling.Empty;
            Assert.True(!info.IsFilledOutside && !info.IsFilledColor && !info.IsFilledBlack, "all cleared");
        }

        public static void StrokeInfo_values_keep_their_stored_types()
        {
            var st = NewStroke(new Microsoft.Ink.Ink());
            var info = st.Info();
            info.TextX = 12.5;
            info.ArrowStartX = 7;
            info.TextHAlign = System.Drawing.StringAlignment.Far;
            info.FadeAtTicks = 42L;
            // the raw properties are what strokes files contain: types must not drift
            Assert.True(st.ExtendedProperties[Root.TEXTX_GUID].Data is double, "TextX stored as double");
            Assert.True(st.ExtendedProperties[Root.ARROWSTART_X_GUID].Data is int, "ArrowStartX stored as int");
            Assert.True(st.ExtendedProperties[Root.FADING_PEN].Data is long, "fade time stored as ticks");
            Assert.Equal(System.Drawing.StringAlignment.Far, info.TextHAlign);
            info.TextX = 3.0;   // setting again overwrites
            Assert.Equal(3.0, info.TextX);
        }

        public static void StrokeInfo_flags_and_clear()
        {
            var info = NewStroke(new Microsoft.Ink.Ink()).Info();
            Assert.True(!info.IsTag && !info.HasText, "fresh stroke has nothing");
            info.IsTag = true;
            info.Text = "hello";
            Assert.True(info.IsTag && info.HasText, "set");
            info.IsTag = false;
            info.IsTag = false;     // clearing twice must not throw
            info.Clear(Root.TEXT_GUID);
            info.Clear(Root.TEXT_GUID);
            Assert.True(!info.IsTag && !info.HasText, "cleared");
        }

        public static void StrokeInfo_survives_ink_save_and_load()
        {
            var ink = new Microsoft.Ink.Ink();
            var info = NewStroke(ink).Info();
            info.Text = "tag";
            info.TextFontSize = 18.0;
            info.TextFontStyle = System.Drawing.FontStyle.Bold;
            info.IsTag = true;
            var loaded = new Microsoft.Ink.Ink();
            loaded.Load(ink.Save(Microsoft.Ink.PersistenceFormat.InkSerializedFormat));
            var back = loaded.Strokes[0].Info();
            Assert.Equal("tag", back.Text);
            Assert.Equal(18.0, back.TextFontSize);
            Assert.True(back.IsTag, "flag survives");
        }
    }
}
