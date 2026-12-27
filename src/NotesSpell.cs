using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;

namespace Halo
{
    // The spelling checker of Windows itself (since Windows 8), the one that browsers use too. It knows every language that is installed in Windows, and the text stays on this PC.
    // One background thread owns it; the thread ends by itself after a quiet while.
    static class Spelling
    {
        [ComImport, Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC")] class Factory { }
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory { [PreserveSig] int Languages(out IEnumString l); [PreserveSig] int IsSupported([MarshalAs(UnmanagedType.LPWStr)] string tag, [MarshalAs(UnmanagedType.Bool)] out bool yes); [PreserveSig] int Create([MarshalAs(UnmanagedType.LPWStr)] string tag, out IChecker c); }
        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IChecker { [PreserveSig] int Tag([MarshalAs(UnmanagedType.LPWStr)] out string tag); [PreserveSig] int Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IErrors e); [PreserveSig] int Suggest([MarshalAs(UnmanagedType.LPWStr)] string word, out IEnumString l); [PreserveSig] int Add([MarshalAs(UnmanagedType.LPWStr)] string word); [PreserveSig] int Ignore([MarshalAs(UnmanagedType.LPWStr)] string word); }
        [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IErrors { [PreserveSig] int Next(out IError e); }
        [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IError { [PreserveSig] int Start(out uint at); [PreserveSig] int Length(out uint n); [PreserveSig] int Action(out int kind); }

        // What the background thread can do. Languages that Windows does not have are left out by itself.
        internal class Engine
        {
            IFactory f; bool tried; List<string> have; readonly Dictionary<string, IChecker> open = new Dictionary<string, IChecker>();
            static List<string> Read(IEnumString e) { var l = new List<string>(); if (e == null) return l; var s = new string[1]; while (l.Count < 400 && e.Next(1, s, IntPtr.Zero) == 0) if (s[0] != null) l.Add(s[0]); Marshal.ReleaseComObject(e); return l; }
            public List<string> Languages { get { if (have != null) return have; if (!tried) { tried = true; try { f = (IFactory)new Factory(); } catch (Exception e) { Log.Write("spelling: " + e.Message); } } IEnumString l; return have = f != null && f.Languages(out l) == 0 ? Read(l) : new List<string>(); } }
            IEnumerable<IChecker> Of(List<string> want) { foreach (string t in NoteText.Fit(want, Languages, 4)) { IChecker c; if (!open.TryGetValue(t, out c)) { if (f.Create(t, out c) != 0) c = null; open[t] = c; } if (c != null) yield return c; } }
            public List<int[]> Check(string text, List<string> want)
            {
                var all = new List<List<int[]>>(); foreach (IChecker c in Of(want))
                {
                    var l = new List<int[]>(); IErrors e; if (c.Check(text, out e) != 0 || e == null) continue; IError x; while (l.Count < 3000 && e.Next(out x) == 0 && x != null) { uint a, n; int kind; x.Start(out a); x.Length(out n); x.Action(out kind); Marshal.ReleaseComObject(x); if (kind != 3 && !NoteText.NoWord(text, (int)a, (int)n)) l.Add(new[] { (int)a, (int)n }); }   // 3: the same word twice
                    Marshal.ReleaseComObject(e); all.Add(l); if (l.Count == 0) break;   // one language that knows everything is enough
                }
                return NoteText.Common(all.OrderBy(l => l.Count).ToList());
            }
            public List<string> Suggest(string word, List<string> want, int most)
            {   // the best of every language in turn
                var each = new List<List<string>>(); foreach (IChecker c in Of(want)) { IEnumString l; if (c.Suggest(word, out l) == 0) each.Add(Read(l)); } var o = new List<string>(); for (int i = 0; i < 10 && o.Count < most; i++) foreach (var l in each) if (i < l.Count && o.Count < most && !o.Contains(l[i])) o.Add(l[i]); return o;
            }
            public void Learn(string word, List<string> want, bool forGood) { foreach (IChecker c in Of(want)) if (forGood) c.Add(word); else c.Ignore(word); }
            internal void Close() { foreach (IChecker c in open.Values) if (c != null) Marshal.ReleaseComObject(c); open.Clear(); if (f != null) Marshal.ReleaseComObject(f); f = null; }
        }

        static readonly Queue<Action<Engine>> jobs = new Queue<Action<Engine>>(); static bool alive;
        public static void Do(Action<Engine> job)
        {
            lock (jobs) { jobs.Enqueue(job); if (alive) { Monitor.Pulse(jobs); return; } alive = true; } var t = new Thread(Loop) { IsBackground = true, Name = "spelling", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static void Loop()
        {
            var e = new Engine(); while (true)
            {
                Action<Engine> j; lock (jobs) { while (jobs.Count == 0) if (!Monitor.Wait(jobs, 30000) && jobs.Count == 0) { alive = false; break; } if (!alive) break; j = jobs.Dequeue(); }
                try { j(e); } catch (Exception x) { Log.Write("spelling: " + x.Message); }
            }
            try { e.Close(); } catch (Exception x) { Log.Write("spelling: " + x.Message); }
        }
        // What this PC speaks: the language of Windows, the region, and the keyboards. UI thread.
        public static List<string> Here()
        {
            var l = new List<string> { System.Globalization.CultureInfo.CurrentUICulture.Name, System.Globalization.CultureInfo.CurrentCulture.Name }; try { foreach (System.Globalization.CultureInfo c in System.Windows.Input.InputLanguageManager.Current.AvailableInputLanguages) l.Add(c.Name); } catch (Exception) { } return l.Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        }
        public static List<string> Wanted { get { var n = Config.Now.Notes; return n.Languages.Count > 0 ? n.Languages.ToList() : Here(); } }
    }
}
