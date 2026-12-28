using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Halo
{
    public enum FileOp { Copy, Move, Recycle, Delete, Rename, Folder, File, Restore }
    public class FileJob
    {
        public FileOp Op; public List<string> From = new List<string>(); public string To, Name; public bool KeepBoth, Undoing; public RECT Near; public Action<FileResult> Done;
        internal List<string[]> Pairs;   // when putting things back: where it is now, where it was
    }
    public class FileUndo { public FileOp Op; public string Text; public List<string[]> Pairs = new List<string[]>(); }   // pairs: where it is now, where it was (null = it was new)
    public class FileResult { public bool Ok, Aborted; public string Error; public List<string> Made = new List<string>(); public FileUndo Undo; }

    // Everything that changes files goes through Windows' own copy engine (IFileOperation): its conflict, error and administrator questions, and the Recycle Bin.
    // Halo itself never deletes, moves or overwrites anything.
    public static class FileOps
    {
        const uint Quiet = 0x4 | 0x10 | 0x400, RenameOnCollision = 0x8, AllowUndo = 0x40, NoMkdirQuestion = 0x200, WarnIfPermanent = 0x4000, Elevate = 0x40000, ToBin = 0x80000, AddUndo = 0x20000000;
        public static string Fence; public static bool Silent; public static List<string[]> Trace;       // tests only: nothing outside this folder may be touched, no dialogs
        static int running; static readonly List<FileUndo> undo = new List<FileUndo>(); static readonly ManualResetEvent idle = new ManualResetEvent(true); static readonly object gate = new object();
        public static bool Busy { get { return running > 0; } }
        public static FileUndo LastUndo { get { lock (undo) return undo.Count == 0 ? null : undo[undo.Count - 1]; } }
        // Called when Halo is about to end: a copy or move that is still going is allowed to finish (Windows shows its progress window).
        public static void Finish() { idle.WaitOne(); }

        class Refuse : Exception { public Refuse(string s) : base(s) { } }

        public static void Run(FileJob j)
        {
            lock (gate) { running++; idle.Reset(); }
            var app = Application.Current; Dispatcher ui = app == null ? null : app.Dispatcher;
            var t = new Thread(delegate()
            {
                FileResult r;
                try { Fp.Quiet(); r = Do(j); }
                catch (Refuse e) { r = new FileResult { Error = e.Message }; }
                catch (Exception e) { Log.Write("file operation " + j.Op + ": " + e); r = new FileResult { Error = "Windows could not do this: " + e.Message }; }
                if (r.Undo != null && r.Undo.Pairs.Count > 0 && !j.Undoing) lock (undo) { undo.Add(r.Undo); if (undo.Count > 30) undo.RemoveAt(0); } else r.Undo = null;
                lock (gate) { if (--running == 0) idle.Set(); }
                if (j.Done != null && ui != null) ui.BeginInvoke(new Action(delegate { try { j.Done(r); } catch (Exception e) { Log.Write("after file operation: " + e.Message); } }));
            }) { IsBackground = true, Name = "file operation" };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        static readonly string[] keep = Kept();
        static string[] Kept()
        {
            return new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData }
                .Select(f => { try { return Environment.GetFolderPath(f); } catch { return ""; } }).Where(s => s != "").ToArray();
        }
        static void Check(string p, bool changes)
        {
            if (App.Preview && Fence == null || Fence != null && (!Fp.Under(p, Fence) || changes && Fp.Same(p, Fence))) throw new Refuse("Test mode: outside the test folder.");
            if (Fp.Odd(p)) throw new Refuse("\u201C" + Fp.Name(p) + "\u201D has a dot or space at the end of its name or folder. Windows can't handle that safely, so Halo leaves it alone.");
            if (!changes) return; if (Fp.Parent(p) == null) throw new Refuse("A whole drive can't be moved, renamed or deleted here.");
            foreach (string k in keep) if (Fp.Under(k, p)) throw new Refuse("\u201C" + Fp.Name(p) + "\u201D belongs to Windows and is left alone.");
        }
        // The shell object for exactly this path. If Windows understood the name differently, nothing is done.
        static Sh.IShellItem Item(string p)
        {
            uint a = Fp.Attr(p); if (a == Fp.None) throw new Refuse("\u201C" + Fp.Name(p) + "\u201D isn't there any more.");
            object o; int hr = Sh.SHCreateItemFromParsingName(p, IntPtr.Zero, typeof(Sh.IShellItem).GUID, out o); if (hr != 0) throw new Refuse(p.Length > 255 ? "The path is too long for Windows to handle here. Shorten a folder name first." : "Windows can't open \u201C" + Fp.Name(p) + "\u201D (0x" + hr.ToString("X8") + ").");
            var i = (Sh.IShellItem)o; if (!Fp.Same(Sh.PathOf(i), p)) { Sh.Free(i); if (p.Length > 247) throw new Refuse("The path is too long for Windows to handle here. Shorten a folder name first."); throw new Refuse("Windows reads the name \u201C" + Fp.Name(p) + "\u201D differently, so Halo leaves it alone."); } return i;
        }

        class Sink : Sh.ISink
        {
            public readonly List<string[]> Did = new List<string[]>();   // what, was, is now (null = nothing there), code
            void Note(string what, Sh.IShellItem was, Sh.IShellItem now, int hr) { try { if (hr >= 0) Did.Add(new[] { what, Sh.PathOf(was), Sh.PathOf(now) ?? Sh.PathOf(now, 0x80028000) }); } catch { } }
            public int StartOperations() { return 0; } public int FinishOperations(int hr) { return 0; }
            public int PreRenameItem(uint f, Sh.IShellItem i, IntPtr n) { return 0; } public int PostRenameItem(uint f, Sh.IShellItem i, IntPtr n, int hr, Sh.IShellItem m) { Note("rename", i, m, hr); return 0; }
            public int PreMoveItem(uint f, Sh.IShellItem i, Sh.IShellItem t, IntPtr n) { return 0; } public int PostMoveItem(uint f, Sh.IShellItem i, Sh.IShellItem t, IntPtr n, int hr, Sh.IShellItem m) { Note("move", i, m, hr); return 0; }
            public int PreCopyItem(uint f, Sh.IShellItem i, Sh.IShellItem t, IntPtr n) { return 0; } public int PostCopyItem(uint f, Sh.IShellItem i, Sh.IShellItem t, IntPtr n, int hr, Sh.IShellItem m) { Note("copy", i, m, hr); return 0; }
            public int PreDeleteItem(uint f, Sh.IShellItem i) { return 0; } public int PostDeleteItem(uint f, Sh.IShellItem i, int hr, Sh.IShellItem m) { Note("delete", i, m, hr); return 0; }
            public int PreNewItem(uint f, Sh.IShellItem t, IntPtr n) { return 0; } public int PostNewItem(uint f, Sh.IShellItem t, IntPtr n, IntPtr x, uint a, int hr, Sh.IShellItem m) { Note("new", null, m, hr); return 0; }
            public int UpdateProgress(uint a, uint b) { return 0; } public int ResetTimer() { return 0; } public int PauseTimer() { return 0; } public int ResumeTimer() { return 0; }
        }

        static FileResult Do(FileJob j)
        {
            if (j.Op == FileOp.Restore) return PutBackFromBin(j);
            var r = new FileResult(); var op = (Sh.IFileOperation)new Sh.FileOperation(); var sink = new Sink(); uint cookie = 0; IntPtr near = IntPtr.Zero; var hold = new List<object> { op }; bool clash = false; var mine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint f = NoMkdirQuestion | Elevate; if (j.Op != FileOp.Delete) f |= AllowUndo | (j.Undoing ? 0 : AddUndo);
                if (j.Op == FileOp.Recycle) f |= ToBin | WarnIfPermanent; if (j.KeepBoth || j.Op == FileOp.Folder || j.Op == FileOp.File) f |= RenameOnCollision; if (Silent) f |= Quiet;
                Ok(op.SetOperationFlags(f)); Ok(op.Advise(sink, out cookie));
                if (!Silent && j.Near.W > 0) { near = Sh.CreateWindowExW(0x08000080, "Static", "Halo", 0x90000000, (j.Near.L + j.Near.R) / 2, (j.Near.T + j.Near.B) / 2, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (near != IntPtr.Zero) op.SetOwnerWindow(near); }   // an owner on this thread, so that dialogs open over the right window and Halo never waits for them

                if (j.Pairs != null)
                    foreach (string[] p in j.Pairs)
                    {
                        Check(p[0], true); Check(p[1], false); if (Fp.Exists(p[1])) throw new Refuse("There is already something called \u201C" + Fp.Name(p[1]) + "\u201D in the old place, so this can't be undone."); mine.Add(p[0]);
                        var i = Item(p[0]); hold.Add(i); string dir = Fp.Parent(p[1]); if (Fp.Same(dir, Fp.Parent(p[0]))) Ok(op.RenameItem(i, Fp.Name(p[1]), null)); else { var d = Item(dir); hold.Add(d); Ok(op.MoveItem(i, d, Fp.Name(p[1]), null)); }
                    }
                else if (j.Op == FileOp.Folder || j.Op == FileOp.File)
                {
                    Check(j.To, false); string bad = BadName(j.Name); if (bad != null) throw new Refuse(bad); var d = Item(j.To); hold.Add(d); Ok(op.NewItem(d, j.Op == FileOp.Folder ? 0x10u : 0x80u, j.Name, null, null));
                }
                else
                {
                    Sh.IShellItem d = null; if (j.Op == FileOp.Copy || j.Op == FileOp.Move) { Check(j.To, false); d = Item(j.To); hold.Add(d); if ((Fp.Attr(j.To) & 0x10) == 0) throw new Refuse("\u201C" + Fp.Name(j.To) + "\u201D is not a folder."); }
                    foreach (string p in j.From.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        Check(p, j.Op != FileOp.Copy); if (d != null && Fp.Under(j.To, p)) throw new Refuse("A folder can't be put inside itself."); if (j.Op == FileOp.Move && Fp.Same(Fp.Parent(p), j.To)) continue;
                        var i = Item(p); hold.Add(i); mine.Add(p);
                        if (j.Op == FileOp.Rename)
                        {
                            string bad = BadName(j.Name); if (bad != null) throw new Refuse(bad); string to = Fp.Join(Fp.Parent(p), j.Name); clash |= !Fp.Same(to, p) && Fp.Exists(to); Ok(op.RenameItem(i, j.Name, null)); break;
                        }
                        if (d != null && !j.KeepBoth) clash |= Fp.Exists(Fp.Join(j.To, Fp.Name(p)));
                        Ok(j.Op == FileOp.Copy ? op.CopyItem(i, d, null, null) : j.Op == FileOp.Move ? op.MoveItem(i, d, null, null) : op.DeleteItem(i, null));
                    }
                    if (mine.Count == 0) { r.Ok = true; return r; }
                }
                int hr = op.PerformOperations(); bool any; op.GetAnyOperationsAborted(out any); r.Aborted = any || hr == unchecked((int)0x80270000) || hr == unchecked((int)0x800704C7); r.Ok = hr >= 0 && !any;
                if (hr < 0 && !r.Aborted) { r.Error = "Windows could not finish this (0x" + hr.ToString("X8") + ")."; Log.Write("file operation " + j.Op + " 0x" + hr.ToString("X8")); }

                // What really happened, as Windows reported it. When something with the same name was already there (replaced or merged), going back is not offered: it could not bring that back.
                var u = new FileUndo { Op = j.Op };
                foreach (string[] x in sink.Did)
                {
                    if (x[0] != "new" && (x[1] == null || !mine.Contains(x[1]))) continue; if (x[2] != null && x[0] != "delete") r.Made.Add(x[2]); if (clash) continue;
                    if (j.Op == FileOp.Delete || x[2] == null || x[0] == "copy" && Fp.Same(x[1], x[2])) continue; u.Pairs.Add(new[] { x[2], x[0] == "copy" || x[0] == "new" ? null : x[1] });
                }
                r.Undo = u; if (Trace != null && j.Op == FileOp.Recycle) lock (Trace) Trace.AddRange(u.Pairs); return r;
            }
            finally
            {
                if (cookie != 0) try { op.Unadvise(cookie); } catch { } for (int k = hold.Count - 1; k >= 0; k--) Sh.Free(hold[k]); if (near != IntPtr.Zero) Sh.DestroyWindow(near); GC.KeepAlive(sink);
            }
        }
        static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

        public static string BadName(string n)
        {
            if (n == null || n.Trim() == "") return "A name can't be empty."; if (n.IndexOfAny("\\/:*?\"<>|".ToCharArray()) >= 0 || n.Any(c => c < 32)) return "A name can't contain  \\ / : * ? \" < > |"; if (n.EndsWith(".") || n.EndsWith(" ")) return "A name can't end with a dot or space."; if (n.Length > 250) return "That name is too long.";
            string b = n.Split('.')[0].Trim().ToUpperInvariant(); if (b == "CON" || b == "PRN" || b == "AUX" || b == "NUL" || b.Length == 4 && (b.StartsWith("COM") || b.StartsWith("LPT")) && b[3] >= '1' && b[3] <= '9') return "\u201C" + n + "\u201D is a name Windows keeps for itself."; return null;
        }

        // ---- undo: always a new, ordinary shell operation. New things go to the Recycle Bin, moved things go back, deleted things are restored by the bin itself.
        public static bool Undo(RECT near, Action<FileResult, FileUndo> done)
        {
            FileUndo u; lock (undo) { if (undo.Count == 0) return false; u = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); }
            var j = new FileJob { Undoing = true, Near = near, Done = r => { if (done != null) done(r, u); } };
            if (u.Op == FileOp.Recycle) { j.Op = FileOp.Restore; j.Pairs = u.Pairs; } else if (u.Pairs[0][1] == null) { j.Op = FileOp.Recycle; j.From = u.Pairs.Select(p => p[0]).ToList(); } else { j.Op = FileOp.Move; j.Pairs = u.Pairs; }
            Run(j); return true;
        }
        static FileResult PutBackFromBin(FileJob j)
        {
            var r = new FileResult(); var want = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (string[] p in j.Pairs) { Check(p[1], false); if (Fp.Exists(p[1])) throw new Refuse("There is already something called \u201C" + Fp.Name(p[1]) + "\u201D in the old place. Open the Recycle Bin to decide."); want[p[0]] = p[1]; }
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var found = new List<object>();
            foreach (dynamic i in sh.NameSpace(10).Items()) if (want.ContainsKey((string)i.Path)) found.Add(i);
            foreach (dynamic i in found) { string p = (string)i.Path; i.InvokeVerb("undelete"); r.Made.Add(want[p]); }
            var until = DateTime.UtcNow.AddSeconds(4); while (r.Made.Any(p => !Fp.Exists(p)) && DateTime.UtcNow < until) Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { Thread.Sleep(15); }), DispatcherPriority.Background);
            r.Made.RemoveAll(p => !Fp.Exists(p)); r.Ok = r.Made.Count == want.Count; if (!r.Ok) r.Error = "Not everything could be restored. Look in the Recycle Bin."; return r;
        }
    }

    // Programs, terminals and Windows' own dialogs, always started from a background thread so a slow drive never holds up the window.
    public static class FileRun
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OPENAS { public string File, Class; public uint Flags; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHOpenWithDialog(IntPtr h, ref OPENAS i);
        public static void Worker(Action a, Action<string> fail)
        {
            var app = Application.Current; var t = new Thread(delegate()
            {
                try { Fp.Quiet(); a(); }
                catch (Exception e) { var w = e as System.ComponentModel.Win32Exception; if (w != null && w.NativeErrorCode == 1223) return; string m = w != null && w.NativeErrorCode == 1155 ? "No program is set up for this kind of file. Try \u201COpen with\u201D." : e.Message; if (fail != null && app != null) app.Dispatcher.BeginInvoke(new Action(delegate { fail(m); })); }
            }) { IsBackground = true, Name = "file worker" };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static void Start(string file, string args, string dir, string verb) { if (App.Preview) return; if (string.IsNullOrEmpty(args) && string.IsNullOrEmpty(verb) && (DeskWindow.Picture(file) || DeskWindow.TextFile(file, false))) return; using (Process.Start(new ProcessStartInfo(file, args ?? "") { UseShellExecute = true, WorkingDirectory = dir ?? "", Verb = verb ?? "" })) { } }
        // A shortcut or file: opens it, unless it leads to a folder, then go is called with that folder (on the UI thread).
        public static void Open(FileItem i, bool admin, Action<string> go, Action<string> fail)
        {
            string p = i.Path, dir = i.Dir; bool lnk = i.Ext == ".lnk"; var ui = Application.Current.Dispatcher;
            Worker(delegate
            {
                if (Fp.Odd(p)) throw new Exception("Windows can't open names that end with a dot or space.");
                if (lnk && !admin) { string t = Sh.Target(p); if (t != null) { uint a = Fp.Attr(t); if (a != Fp.None && (a & 0x10) != 0) { ui.BeginInvoke(new Action(delegate { go(t); })); return; } } }
                Start(p, null, dir, admin ? "runas" : null); FileRecent.Note(p);
            }, fail);
        }
        public static void OpenWith(string p, Action<string> fail) { if (App.Preview) return; Worker(delegate { var o = new OPENAS { File = p, Flags = 5 }; SHOpenWithDialog(IntPtr.Zero, ref o); }, fail); }
        public static void Terminal(string dir, Action<string> fail) { HaloTerm.Open(dir, false, fail); }
        public static void Reveal(string p, bool select, Action<string> fail) { Worker(delegate { if (App.Preview) return; using (Process.Start(new ProcessStartInfo("explorer.exe", (select ? "/select," : "") + "\"" + p + "\"") { UseShellExecute = false })) { } }, fail); }
    }

    // Windows' own right-click menu and Properties run other companies' code. They get a short-lived copy of Halo.exe to run in,
    // so if one of them crashes or hangs, Halo itself keeps working.
    public static class ShellHost
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr bc, out IntPtr id, uint a, out uint b);
        [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] ids, [MarshalAs(UnmanagedType.Interface)] out IShellItemArray a);
        [DllImport("shell32.dll")] static extern void ILFree(IntPtr p);
        [DllImport("shell32.dll")] static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string id);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu(); [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m); [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);
        [DllImport("ole32.dll")] static extern int OleInitialize(IntPtr p); [DllImport("ole32.dll")] static extern int OleFlushClipboard();
        [DllImport("uxtheme.dll", EntryPoint = "#135")] static extern int SetPreferredAppMode(int m);
        [DllImport("shcore.dll")] static extern int SHCreateThreadRef(IntPtr count, [MarshalAs(UnmanagedType.IUnknown)] out object o); [DllImport("shcore.dll")] static extern int SHSetThreadRef([MarshalAs(UnmanagedType.IUnknown)] object o); [DllImport("shcore.dll")] static extern void SetProcessReference([MarshalAs(UnmanagedType.IUnknown)] object o);
        [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemArray { [PreserveSig] int BindToHandler(IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid h, [MarshalAs(UnmanagedType.LPStruct)] Guid g, out IntPtr o); }
        [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu { [PreserveSig] int QueryContextMenu(IntPtr m, uint at, uint first, uint last, uint f); [PreserveSig] int InvokeCommand(ref INVOKE i); [PreserveSig] int GetCommandString(UIntPtr id, uint kind, IntPtr r, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] byte[] s, uint n); }
        [ComImport, Guid("000214f4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu2 { void a(); void b(); void c(); [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); }
        [ComImport, Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IContextMenu3 { void a(); void b(); void c(); void d(); [PreserveSig] int HandleMenuMsg2(uint m, IntPtr w, IntPtr l, out IntPtr r); }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct INVOKE { public int cb; public uint Mask; public IntPtr H, Verb; [MarshalAs(UnmanagedType.LPStr)] public string Args, Dir; public int Show; public uint Hot; public IntPtr Icon; [MarshalAs(UnmanagedType.LPStr)] public string Title; public IntPtr VerbW; [MarshalAs(UnmanagedType.LPWStr)] public string ArgsW, DirW, TitleW; public POINT At; }
        static readonly Guid FileMenu = new Guid("3981e225-f559-11d3-8e3a-00c04f6837d5"), BackMenu = new Guid("3981e226-f559-11d3-8e3a-00c04f6837d5");
        public const int Nothing = 0, Failed = 1, OpenFolder = 3;

        // ---- Halo's side
        public static void Menu(string dir, List<string> names, int x, int y, bool extended, Action<int> done) { ShellMenu.Show(dir, names, x, y, extended, done); }
        internal static void Plain(string dir, List<string> names, int x, int y, bool extended, Action<int> done) { Launch("menu " + x + " " + y + (extended ? " all" : ""), dir, names, done); }
        public static void Properties(string dir, List<string> names, Action<int> done) { bool own = false; try { own = PropsApp.Open(dir, names); } catch (Exception e) { Log.Write("properties: " + e); } if (own) done(Nothing); else PlainProperties(dir, names, done); }
        internal static void PlainProperties(string dir, List<string> names, Action<int> done) { Launch("properties", dir, names, done); }
        static void Launch(string what, string dir, List<string> names, Action<int> done)
        {
            if (App.Preview) return; string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            FileRun.Worker(delegate
            {
                int code = Failed;
                using (var p = Process.Start(new ProcessStartInfo(exe, "--shell " + what) { UseShellExecute = false, RedirectStandardInput = true }))
                {
                    Sh.AllowSetForegroundWindow(p.Id); using (var s = p.StandardInput.BaseStream) { byte[] b = Encoding.UTF8.GetBytes(dir + "\n" + string.Join("\n", names)); s.Write(b, 0, b.Length); }
                    p.WaitForExit(); code = p.ExitCode;
                }
                Application.Current.Dispatcher.BeginInvoke(new Action(delegate { done(code); }));
            }, m => done(Failed));
        }

        // ---- the separate process: Halo.exe --shell menu <x> <y> [all]   or   --shell properties. The paths come over standard input.
        public static int Serve(string[] a)
        {
            int code = Failed; var t = new Thread(delegate() { try { code = Host(a, Console.OpenStandardInput()); } catch (Exception e) { Log.Write("windows menu: " + e.Message); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return code;
        }
        // The commands Windows offers for these items; used by the test to see that the plumbing works without showing anything.
        public static int Probe(string dir, List<string> names) { IntPtr m = CreatePopupMenu(); object o = null; try { IContextMenu c = Get(dir, names, IntPtr.Zero, out o); if (c == null) return -1; int hr = c.QueryContextMenu(m, 0, 1, 0x7000, 4); return hr < 0 ? -2 : GetMenuItemCount(m); } finally { DestroyMenu(m); Sh.Free(o); } }
        static IContextMenu Get(string dir, List<string> names, IntPtr h, out object o)
        {
            o = null; IntPtr p = IntPtr.Zero; Guid want = typeof(IContextMenu).GUID;
            if (names.Count == 0) { object f; if (Sh.SHCreateItemFromParsingName(dir, IntPtr.Zero, typeof(Sh.IShellItem).GUID, out f) != 0) return null; if (((Sh.IShellItem)f).BindToHandler(IntPtr.Zero, BackMenu, want, out p) != 0) return null; }
            else
            {
                var ids = new List<IntPtr>(); try { foreach (string n in names) { IntPtr id; uint x; string full = Fp.Join(dir, n); if (Fp.Odd(full)) return null; if (SHParseDisplayName(full, IntPtr.Zero, out id, 0, out x) != 0) return null; ids.Add(id); } IShellItemArray arr; if (SHCreateShellItemArrayFromIDLists((uint)ids.Count, ids.ToArray(), out arr) != 0) return null; if (arr.BindToHandler(IntPtr.Zero, FileMenu, want, out p) != 0) return null; }
                finally { foreach (IntPtr id in ids) ILFree(id); }
            }
            o = Marshal.GetObjectForIUnknown(p); Marshal.Release(p); return (IContextMenu)o;
        }
        static int Host(string[] a, Stream input)
        {
            OleInitialize(IntPtr.Zero); Fp.Quiet(); try { SetPreferredAppMode(2); } catch { }
            bool list = a[1] == "list"; string all; StreamReader ear = null; if (list) { ear = new StreamReader(input, Encoding.UTF8); all = Encoding.UTF8.GetString(Convert.FromBase64String(ear.ReadLine() ?? "")); } else using (var r = new StreamReader(input, Encoding.UTF8)) all = r.ReadToEnd(); var l = all.Split('\n').ToList(); string dir = l[0]; l.RemoveAt(0); l.RemoveAll(x => x == "");
            bool menu = a[1] == "menu" || list; int px = menu ? int.Parse(a[2]) : 0, py = menu ? int.Parse(a[3]) : 0; if (!menu && l.Count == 0) { string up = Fp.Parent(dir); if (up == null) { l.Add(""); } else { l.Add(Fp.Name(dir)); dir = up; } }
            object o = null, tref = null; IntPtr refs = Marshal.AllocHGlobal(4), m = IntPtr.Zero; Marshal.WriteInt32(refs, 0); SHCreateThreadRef(refs, out tref);   // Windows keeps this address, so it is a place that never moves. It lives as long as this short process
             SHSetThreadRef(tref); SetProcessReference(tref);
            var src = new HwndSource(new HwndSourceParameters("Halo menu") { Width = 0, Height = 0, PositionX = px, PositionY = py, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
            try
            {
                IContextMenu c = Get(dir, l, src.Handle, out o); if (c == null) return Failed; m = CreatePopupMenu(); if (c.QueryContextMenu(m, 0, 1, 0x7000, a.Contains("all") ? 0x104u : menu ? 4u : 0u) < 0) return Failed;
                var c2 = o as IContextMenu2; var c3 = o as IContextMenu3;
                src.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr lp, ref bool done)
                {
                    if (msg != 0x117 && msg != 0x2B && msg != 0x2C && msg != 0x120) return IntPtr.Zero;
                    IntPtr res = IntPtr.Zero; if (c3 != null) { if (c3.HandleMenuMsg2((uint)msg, w, lp, out res) == 0) done = true; } else if (c2 != null && msg != 0x120 && c2.HandleMenuMsg((uint)msg, w, lp) == 0) { done = true; res = msg == 0x117 ? IntPtr.Zero : new IntPtr(1); } return res;
                });
                var i = new INVOKE { cb = Marshal.SizeOf(typeof(INVOKE)), Mask = 0x4000 | 0x20000000, H = src.Handle, Show = 1, DirW = l.Count == 0 || l[0] == "" ? null : dir, At = new POINT { X = px, Y = py } }; IntPtr v1 = IntPtr.Zero, v2 = IntPtr.Zero;
                if (menu)
                {
                    Func<int, string> named = k => { var s = new byte[520]; try { return c.GetCommandString(new UIntPtr((uint)(k - 1)), 4, IntPtr.Zero, s, 260) == 0 ? Encoding.Unicode.GetString(s).Split('\0')[0].ToLowerInvariant() : ""; } catch (Exception) { return ""; } }; int id;
                    if (list)
                    {   // hand the commands over, then wait for the choice
                        IntPtr res; var rows = ShellMenu.Read(m, (sub, at) => { if (c3 != null) c3.HandleMenuMsg2(0x117, sub, new IntPtr(at), out res); else if (c2 != null) c2.HandleMenuMsg(0x117, sub, new IntPtr(at)); }, named, 2);
                        using (var o1 = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))) { o1.WriteLine(ShellMenu.Pack(rows)); o1.Flush(); }
                        string got = null; bool there = false; new Thread(delegate() { try { got = ear.ReadLine(); } catch (Exception) { } there = true; }) { IsBackground = true }.Start(); var wait = new DispatcherFrame(); int from = Environment.TickCount; var look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) }; look.Tick += delegate { if (there || unchecked(Environment.TickCount - from) > 300000) wait.Continue = false; }; look.Start(); Dispatcher.PushFrame(wait); look.Stop();
                        if (!int.TryParse(got, out id) || id <= 0) return Nothing;
                    }
                    else { N.ShowWindow(src.Handle, 8); N.SetForegroundWindow(src.Handle); id = TrackPopupMenuEx(m, 0x100 | 0x2, px, py, src.Handle, IntPtr.Zero); N.PostMessage(src.Handle, 0, IntPtr.Zero, IntPtr.Zero); N.ShowWindow(src.Handle, 0); if (id <= 0) return Nothing; }
                    string verb = named(id);
                    if (verb == "open" && l.Count == 1 && (Fp.Attr(Fp.Join(dir, l[0])) & 0x10) != 0) return OpenFolder; i.Verb = i.VerbW = new IntPtr(id - 1);
                }
                else { v1 = Marshal.StringToHGlobalAnsi("properties"); v2 = Marshal.StringToHGlobalUni("properties"); i.Verb = v1; i.VerbW = v2; }
                int before = Math.Max(1, Marshal.ReadInt32(refs)), hr = c.InvokeCommand(ref i);   // before: what the menus of other programs hold on to by themselves
                // Stay as long as the command still has windows open or work to do.
                var frame = new DispatcherFrame(); int start = Environment.TickCount, calm = 0; bool told = false; var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                tick.Tick += delegate { int now = Marshal.ReadInt32(refs); string seen = Visible(); bool busy = now > before || seen != null; if (busy && !told && Environment.TickCount - start > 6000) { told = true; Log.Write("windows menu: still busy, " + now + " of " + before + " " + (seen ?? "no window")); } calm = busy ? 0 : calm + 1; if (calm > 8 && Environment.TickCount - start > 1500) frame.Continue = false; }; tick.Start(); Dispatcher.PushFrame(frame); tick.Stop();
                OleFlushClipboard(); return hr < 0 && hr != unchecked((int)0x800704C7) ? Failed : Nothing;
            }
            finally { if (m != IntPtr.Zero) DestroyMenu(m); Sh.Free(o); src.Dispose(); }
        }
        static string Visible() { string any = null; int pid = Process.GetCurrentProcess().Id; N.EnumWindows(delegate(IntPtr h, IntPtr l) { if (N.Pid(h) == pid && N.IsWindowVisible(h) && N.Class(h) != "tooltips_class32") { any = N.Class(h); return false; } return true; }, IntPtr.Zero); return any; }
    }
}
