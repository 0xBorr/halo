using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Halo
{
    // A thin bar that says how far something is.
    class PageBar : FrameworkElement
    {
        double part; bool poor; public PageBar(double p, bool bad) { part = p; poor = bad; Height = 6; }
        public void Show(double p, bool bad) { part = p; poor = bad; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d) { double w = ActualWidth; if (w < 8) return; d.DrawRoundedRectangle(SetPaint.Well, null, new Rect(0, 0, w, 6), 3, 3); if (part > 0) d.DrawRoundedRectangle(poor ? SetPaint.Danger : SetPaint.Accent, null, new Rect(0, 0, Math.Max(6, w * Ui.Clamp(part, 0, 1)), 6), 3, 3); }
    }

    // Windows' own store of facts (WMI), always away from the UI thread and never for longer than asked: on some PCs it does not answer at all.
    static class Wmi
    {
        public class Row : Dictionary<string, object>
        {
            public Row() : base(StringComparer.OrdinalIgnoreCase) { }
            public string Text(string n) { object v; return TryGetValue(n, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture).Trim() : ""; }
            public long Num(string n) { return Num(n, -1); }
            public long Num(string n, long none) { long r; bool b; string s = Text(n); return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : bool.TryParse(s, out b) ? (b ? 1 : 0) : none; }
            public bool? Yes(string n) { bool b; return bool.TryParse(Text(n), out b) ? b : (bool?)null; }
            public DateTime? When(string n) { return Date(Text(n)); }
            public List<string> List(string n) { object v; if (!TryGetValue(n, out v) || v == null) return new List<string>(); var a = v as System.Collections.IEnumerable; return a == null || v is string ? new List<string> { Text(n) } : a.Cast<object>().Where(x => x != null).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).ToList(); }
        }
        // 20261227101500.000000+060, in the time of this PC. Windows writes "never" as a year long ago.
        internal static DateTime? Date(string s)
        {
            DateTime d; int off; if (s == null || s.Length < 25 || !DateTime.TryParseExact(s.Substring(0, 14), "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) || !int.TryParse(s.Substring(21, 4), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out off) || d.Year < 2002) return null;
            return DateTime.SpecifyKind(d.AddMinutes(-off), DateTimeKind.Utc).ToLocalTime();
        }
        internal static object Open(string space) { return Marshal.BindToMoniker("winmgmts:{impersonationLevel=impersonate,authenticationLevel=pktPrivacy}!\\\\.\\" + space); }
        internal static Row Of(object o) { var r = new Row(); foreach (dynamic p in ((dynamic)o).Properties_) r[(string)p.Name] = (object)p.Value; return r; }
        // Some places (security, drives, device guard) only answer when the conversation is sealed. The script objects of Windows fail there with "unspecified error"; .NET's own reader can seal it.
        static List<Row> Now(string space, string query)
        {
            var l = new List<Row>(); var how = new System.Management.ConnectionOptions { Impersonation = System.Management.ImpersonationLevel.Impersonate, Authentication = System.Management.AuthenticationLevel.PacketPrivacy }; var at = new System.Management.ManagementScope("\\\\.\\" + space, how); at.Connect();
            using (var q = new System.Management.ManagementObjectSearcher(at, new System.Management.ObjectQuery(query), new System.Management.EnumerationOptions { ReturnImmediately = true, Rewindable = false })) using (var all = q.Get()) foreach (System.Management.ManagementBaseObject o in all) using (o) { var r = new Row(); foreach (System.Management.PropertyData p in o.Properties) r[p.Name] = p.Value; l.Add(r); }
            return l;
        }
        // Throws when Windows refuses or does not answer in time.
        public static List<Row> Read(string space, string query, int ms) { return Within(() => Now(space, query), ms); }
        public static T Within<T>(Func<T> f, int ms)
        {
            var t = Task.Factory.StartNew(f, System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); try { if (!t.Wait(ms)) { t.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); throw new TimeoutException("no answer in time"); } } catch (AggregateException e) { throw e.GetBaseException(); }
            return t.Result;
        }
        public static List<Row> Try(string space, string query, int ms) { try { return Read(space, query, ms); } catch (Exception e) { Log.Write("wmi " + space + ": " + e.Message); return new List<Row>(); } }
        public static bool Refused(Exception e) { int h = Marshal.GetHRForException(e); return e is UnauthorizedAccessException || h == unchecked((int)0x80041003) || h == unchecked((int)0x80070005); }
    }

    static class Com   // properties that need an argument, which C# cannot write for late-bound objects
    {
        public static object Get(object o, string name, params object[] a) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, a, CultureInfo.InvariantCulture); }
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder b, int n, IntPtr x);
        // "@FirewallAPI.dll,-28502" becomes the words in the language of this Windows.
        public static string Words(string s, string otherwise) { if (string.IsNullOrEmpty(s)) return otherwise; if (s[0] != '@') return s; try { var b = new StringBuilder(1024); return SHLoadIndirectString(s, b, b.Capacity, IntPtr.Zero) == 0 && b.Length > 0 ? b.ToString() : otherwise; } catch (Exception) { return otherwise; } }
    }

    // Windows' own window for choosing a folder.
    static class FolderAsk
    {
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner); void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise(); void SetOptions(uint o); void GetOptions(out uint o); void SetDefaultFolder(); void SetFolder(); void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel(); void SetFileNameLabel(); void GetResult(out IItem i);
        }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IItem { void BindToHandler(); void GetParent(); void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialog { }
        public static string Pick(FrameworkElement near, string title)   // null: nothing chosen
        {
            if (App.Preview) return null; var d = (IFileDialog)new Dialog(); try
            {
                uint o; d.GetOptions(out o); d.SetOptions(o | 0x20 | 0x40); d.SetTitle(title); Window w = Window.GetWindow(near); if (d.Show(w == null ? IntPtr.Zero : new WindowInteropHelper(w).Handle) != 0) return null; IItem i; d.GetResult(out i); string s; i.GetDisplayName(0x80058000, out s); return s;
            }
            catch (Exception e) { Log.Write("choosing a folder: " + e.Message); return null; }
            finally { Marshal.ReleaseComObject(d); }
        }
    }
}
