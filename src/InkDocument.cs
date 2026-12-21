using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>
    /// A fixed-size ring of snapshots with undo/redo. Taking a checkpoint drops the redo branch; when full,
    /// the oldest snapshot is overwritten. Generic so the ring logic can be tested without ink.
    /// </summary>
    public class UndoHistory<T>
    {
        readonly T[] slots;
        int current;        // slot holding the present state
        int undoDepth, redoDepth;

        public UndoHistory(int capacity, T initial)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException("capacity");
            slots = new T[capacity];
            Reset(initial);
        }

        public int Capacity { get { return slots.Length; } }
        public bool CanUndo { get { return undoDepth > 0; } }
        public bool CanRedo { get { return redoDepth > 0; } }
        public T Current { get { return slots[current]; } }

        public void Reset(T present)
        {
            Array.Clear(slots, 0, slots.Length);
            current = 0;
            slots[0] = present;
            undoDepth = redoDepth = 0;
        }

        /// <summary>Records <paramref name="present"/> as the new present state.</summary>
        public void Checkpoint(T present)
        {
            redoDepth = 0;
            if (undoDepth < slots.Length - 1)
                undoDepth++;
            current = (current + 1) % slots.Length;
            slots[current] = present;
        }

        /// <summary>Steps back; returns the state to restore, or false if there is nothing to undo.</summary>
        public bool TryUndo(out T state)
        {
            state = default(T);
            if (undoDepth <= 0) return false;
            current = (current - 1 + slots.Length) % slots.Length;
            undoDepth--;
            redoDepth++;
            state = slots[current];
            return true;
        }

        public bool TryRedo(out T state)
        {
            state = default(T);
            if (redoDepth <= 0) return false;
            current = (current + 1) % slots.Length;
            undoDepth++;
            redoDepth--;
            state = slots[current];
            return true;
        }
    }

    /// <summary>
    /// The strokes being drawn: their undo history, the page they belong to, and where they are saved.
    /// Each page keeps its own undo history, so undo never brings back another page's strokes.
    /// The live <see cref="Ink"/> belongs to the InkCollector; the document reads and replaces its strokes.
    /// File I/O of the strokes format stays with the caller and is injected as delegates.
    /// </summary>
    public class InkDocument
    {
        public const int UndoLevels = 8;

        readonly Func<Ink> liveInk;
        readonly Dictionary<int, UndoHistory<Ink>> histories = new Dictionary<int, UndoHistory<Ink>>();

        public Action<string> SaveFile;     // writes the live strokes to a strokes file
        public Action<string> LoadFile;     // adds a strokes file's strokes to the live ink
        public Action ClearBoard;           // clears the live strokes and resets the background
        public Func<string> StrokesFolder;  // where pages and the autosave go
        public Action<string> SaveFailed;   // tells the user a page file could not be written (the page is kept)
        public Action<string> LoadFailed;   // tells the user a page file could not be read

        public event Action Changed;

        public int PageIndex { get; private set; }
        public int PageCount { get; private set; }

        public InkDocument(Func<Ink> liveInk)
        {
            this.liveInk = liveInk;
            PageCount = 1;
        }

        UndoHistory<Ink> History
        {
            get
            {
                UndoHistory<Ink> h;
                if (!histories.TryGetValue(PageIndex, out h))
                    histories[PageIndex] = h = new UndoHistory<Ink>(UndoLevels, Snapshot());
                return h;
            }
        }

        public bool CanUndo { get { return History.CanUndo; } }
        public bool CanRedo { get { return History.CanRedo; } }

        Ink Snapshot()
        {
            var copy = new Ink();
            Ink ink = liveInk();
            if (ink != null && ink.Strokes.Count > 0)
            {
                System.Drawing.Rectangle r = ink.Strokes.GetBoundingBox();
                if (r.Width > 0)
                    copy.AddStrokesAtRectangle(ink.Strokes, r);
            }
            return copy;
        }

        void Restore(Ink state)
        {
            Ink ink = liveInk();
            ink.DeleteStrokes();
            if (state != null && state.Strokes.Count > 0)
                ink.AddStrokesAtRectangle(state.Strokes, state.Strokes.GetBoundingBox());
        }

        void RaiseChanged() { var h = Changed; if (h != null) h(); }

        /// <summary>Forgets all history and pages: the present strokes become page 1's only state.</summary>
        public void Reset()
        {
            histories.Clear();
            PageIndex = 0;
            PageCount = 1;
            histories[0] = new UndoHistory<Ink>(UndoLevels, Snapshot());
        }

        bool switchingPage;

        /// <summary>Records the present strokes as an undo step of the current page.</summary>
        public void Checkpoint()
        {
            if (!switchingPage)
                History.Checkpoint(Snapshot());
        }

        public bool Undo()
        {
            Ink state;
            if (!History.TryUndo(out state)) return false;
            Restore(state);
            RaiseChanged();
            return true;
        }

        public bool Redo()
        {
            Ink state;
            if (!History.TryRedo(out state)) return false;
            Restore(state);
            RaiseChanged();
            return true;
        }

        // ---------------- pages ----------------

        string Folder { get { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(StrokesFolder())); } }
        public string PageFile(int index) { return Folder + "Page" + index + ".strokes.txt"; }
        public string AutoSaveFile { get { return Folder + "AutoSave.strokes.txt"; } }

        public bool PreviousPage()
        {
            if (PageIndex <= 0) return false;
            return GoToPage(PageIndex - 1);
        }

        /// <summary>Moves to the next page, creating a blank one after the last. False when the present page can not be saved.</summary>
        public bool NextPage() { return GoToPage(PageIndex + 1); }

        bool GoToPage(int index)
        {
            // leaving the page clears the board, so stay on it when its strokes could not be written
            string leaving = null;
            if (!Try(() =>
                {
                    leaving = PageFile(PageIndex);
                    Directory.CreateDirectory(Folder);
                    SaveFile(leaving);
                }))
            {
                if (SaveFailed != null) SaveFailed(leaving ?? StrokesFolder());
                return false;
            }
            bool existing = index < PageCount;
            UndoHistory<Ink> h;
            histories.TryGetValue(index, out h);
            string unreadable = null;
            switchingPage = true;
            try
            {
                PageIndex = index;
                ClearBoard();
                if (existing)
                {
                    string file = PageFile(PageIndex);
                    if (!Try(() =>
                        {
                            if (!File.Exists(file)) throw new FileNotFoundException("page file missing", file);
                            LoadFile(file);
                        }))
                    {
                        unreadable = file;
                        if (h != null) Restore(h.Current);      // the page as it was left, still in memory
                    }
                }
                else
                    PageCount = index + 1;
            }
            finally { switchingPage = false; }
            // the page as shown is its present state; a page seen before keeps its own earlier history
            if (h != null)
                h.Checkpoint(Snapshot());
            else
                histories[PageIndex] = new UndoHistory<Ink>(UndoLevels, Snapshot());
            RaiseChanged();
            if (unreadable != null && LoadFailed != null) LoadFailed(unreadable);
            return true;
        }

        /// <summary>Saves the strokes to the autosave file, if there are any. Returns false on failure.</summary>
        public bool AutoSave()
        {
            Ink ink = liveInk();
            if (ink == null || ink.Strokes.Count == 0)
                return true;
            Directory.CreateDirectory(Folder);
            SaveFile(AutoSaveFile);
            return true;
        }

        static bool Try(Action a)
        {
            try { a(); return true; }
            catch (Exception ex)
            {
                Program.WriteErrorLog("Silent exception logged \r\n:" + ex.Message + "\r\n\r\nStack Trace:\r\n" + ex.StackTrace + "\r\n\r\n");
                return false;
            }
        }
    }
}
