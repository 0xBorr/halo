using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Halo
{
    class PlanInfo { public string Name = "", Path = "", About = "", Author = "", Runs = "", When = ""; public bool On; public int State, Result; public DateTime? Last, Next; public bool Windows { get { return Path.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase); } } }

    // Tasks that Windows starts by the clock or when something happens, through Windows' own Task Scheduler.
    static class Plans
    {
        static dynamic Service() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); s.Connect(); return s; }
        static DateTime? Real(object v) { return v is DateTime && ((DateTime)v).Year > 2000 ? (DateTime?)v : null; }   // 1899 or 1999: never
        static PlanInfo Of(dynamic t) { return new PlanInfo { Name = (string)t.Name, Path = (string)t.Path, On = (bool)t.Enabled, State = (int)t.State, Result = (int)t.LastTaskResult, Last = Real((object)t.LastRunTime), Next = Real((object)t.NextRunTime) }; }
        public static List<PlanInfo> Read()
        {
            dynamic s = Service(); var l = new List<PlanInfo>(); var todo = new Stack<object>(); todo.Push((object)s.GetFolder("\\")); while (todo.Count > 0)
            {
                dynamic f = todo.Pop(); try { dynamic ts = f.GetTasks(1); int n = (int)ts.Count; for (int i = 1; i <= n; i++) try { l.Add(Of(ts.Item(i))); } catch (COMException) { } } catch (COMException) { } catch (UnauthorizedAccessException) { }
                try { dynamic fs = f.GetFolders(0); int n = (int)fs.Count; for (int i = 1; i <= n; i++) todo.Push((object)fs.Item(i)); } catch (COMException) { } catch (UnauthorizedAccessException) { }
            }
            return l;
        }
        // What it does and when, only read for the task you look at.
        public static PlanInfo More(string path)
        {
            dynamic t = Service().GetFolder("\\").GetTask(path); PlanInfo p = Of(t); try
            {
                dynamic d = t.Definition; p.About = d.RegistrationInfo.Description as string ?? ""; p.Author = d.RegistrationInfo.Author as string ?? ""; if (p.About.StartsWith("$(")) p.About = ""; if (p.Author.StartsWith("$(")) p.Author = ""; var runs = new List<string>(); int n = (int)d.Actions.Count; for (int i = 1; i <= n; i++) { dynamic a = d.Actions.Item(i); int kind = (int)a.Type; runs.Add(kind == 0 ? ((a.Path as string ?? "") + " " + (a.Arguments as string ?? "")).Trim() : kind == 5 ? "A part of Windows" : "Something else"); } p.Runs = string.Join("\n", runs.Distinct());
                var when = new List<string>(); n = (int)d.Triggers.Count; for (int i = 1; i <= n; i++) { dynamic g = d.Triggers.Item(i); if ((bool)g.Enabled) when.Add(Trigger((int)g.Type, g.StartBoundary as string)); } p.When = when.Count == 0 ? "Only when something asks for it" : string.Join("\n", when.Distinct());
            }
            catch (COMException e) { Log.Write("task details: 0x" + e.ErrorCode.ToString("X8")); } catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { } return p;
        }
        internal static string Trigger(int type, string from)
        {
            DateTime t; string at = DateTime.TryParse(from, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) ? t.ToString("t") : ""; string by = at == "" ? "" : " at " + at; switch (type) { case 0: return "When something happens in a log"; case 1: return at == "" ? "Once" : "Once, on " + t.ToString("g"); case 2: return "Every day" + by; case 3: return "Every week" + by; case 4: case 5: return "Every month" + by; case 6: return "When the PC has nothing to do"; case 7: return "When it is registered"; case 8: return "When the PC starts"; case 9: return "When somebody signs in"; case 11: return "When the PC is locked or unlocked"; } return "When Windows decides";
        }
        public static string Result(int r, bool ran) { uint u = unchecked((uint)r); return !ran || u == 0x41303 ? "Has not run yet" : r == 0 ? "Went well" : u == 0x41301 ? "Is running" : u == 0x41306 ? "Was stopped" : u == 0x80070002 || u == 2 ? "Its program was not found" : u == 0x80070005 || u == 5 ? "It had no permission" : u == 0x800710E0 ? "Windows refused to start it" : u == 0x41302 ? "Is switched off" : u == 0xC000013A ? "Was closed" : "Ended with code 0x" + u.ToString("X"); }
        public static string State(PlanInfo p) { return !p.On ? "Off" : p.State == 4 ? "Running" : p.State == 2 ? "Waiting its turn" : "On"; }
        // null: it may be switched off. Else why not.
        public static string Keep(string path) { return Regex.IsMatch(path ?? "", @"\A\\Microsoft\\Windows\\(Windows Defender|WindowsUpdate|UpdateOrchestrator|WaaSMedic|InstallService|Servicing|TPM|BitLocker|Certificate|SystemRestore)", RegexOptions.IgnoreCase) ? "This task protects this PC or keeps Windows up to date, so Halo leaves it on." : null; }
        internal static bool Good(string path) { return !string.IsNullOrEmpty(path) && path[0] == '\\' && path.Length < 500 && path.IndexOf("..", StringComparison.Ordinal) < 0; }
        static dynamic Find(string path) { return Service().GetFolder("\\").GetTask(path); }

        // First as yourself: your own tasks need no administrator. 5: Windows wants one.
        static int Try(string path, Action<object> f) { if (!Good(path)) return ToolWork.Refused; try { f((object)Find(path)); return 0; } catch (UnauthorizedAccessException) { return 5; } catch (System.IO.FileNotFoundException) { return ToolWork.NotFound; } catch (COMException e) { return (e.ErrorCode & 0x7FFF0000) == 0x70000 ? e.ErrorCode & 0xFFFF : 1; } }
        public static int Switch(string path, bool on) { if (!on && Keep(path) != null) return ToolWork.Refused; return Try(path, o => { dynamic t = o; t.Enabled = on; }); }
        public static int Run(string path) { return Try(path, o => { dynamic t = o; t.Run(null); }); }
        // Not on the UI thread.
        public static int Do(string verb, string path) { if (App.Preview) return ToolWork.Refused; int r = verb == "task-run" ? Run(path) : Switch(path, verb == "task-on"); return r == 5 && !Tools.Admin ? ToolWork.Do(verb, path) : r; }
    }
}
