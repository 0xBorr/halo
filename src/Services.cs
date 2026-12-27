using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace Halo
{
    public static class Volume
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnum { int a(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice { [PreserveSig] int Activate(ref Guid g, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVol
        {
            int a(); int b(); int c(); int d();
            [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr ctx); int e();
            [PreserveSig] int GetMasterVolumeLevelScalar(out float v); int f(); int g(); int h(); int i();
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr ctx); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
        }
        static T With<T>(Func<IVol, T> f, T none)
        {
            object e = null, o = null; IDevice d = null;
            try
            {
                e = new Enumerator(); if (((IEnum)e).GetDefaultAudioEndpoint(0, 1, out d) != 0 || d == null) return none;
                Guid g = typeof(IVol).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return none; return f((IVol)o);
            }
            catch { return none; }
            finally { foreach (object x in new[] { o, d, e }) if (x != null) Marshal.ReleaseComObject(x); }
        }
        public static int Get() { return With(v => { float f; bool m; v.GetMasterVolumeLevelScalar(out f); v.GetMute(out m); int p = (int)Math.Round(f * 100); return m ? -p - 1 : p; }, 0); }   // negative = muted
        public static void Set(double p) { With(v => { v.SetMasterVolumeLevelScalar((float)Math.Max(0, Math.Min(1, p / 100)), IntPtr.Zero); v.SetMute(false, IntPtr.Zero); return 0; }, 0); }
        public static void Mute() { With(v => { bool m; v.GetMute(out m); v.SetMute(!m, IntPtr.Zero); return 0; }, 0); }
    }

    // Weather from open-meteo.com. Nothing is sent until the user types a city.
    public static class Weather
    {
        public static string Text = ""; public static string Detail = ""; public static event Action Changed;
        static Dictionary<string, object> Fetch(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url); r.Timeout = 10000; r.UserAgent = "desktop-weather";
            using (var x = r.GetResponse()) using (var s = new StreamReader(x.GetResponseStream())) return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(s.ReadToEnd());
        }
        // Cities with this name, the best known first. Not on the UI thread; throws without internet.
        public static List<CityPlace> Find(string city) { return CityAsk.Read(Fetch("https://geocoding-api.open-meteo.com/v1/search?count=6&language=" + CultureInfo.CurrentUICulture.TwoLetterISOLanguageName + "&name=" + Uri.EscapeDataString(city))); }
        public static void Use(CityPlace p) { Config.Now.City = p.Name; Config.Now.Lat = p.Lat; Config.Now.Lon = p.Lon; Config.Save(); Refresh(); }
        public static async Task<bool> SetCity(string city)
        {
            try
            {
                var l = await Task.Run(() => Find(city)); if (l.Count == 0) return false; Use(l[0]); return true;
            }
            catch (Exception e) { Log.Write("weather city: " + e.Message); return false; }
        }
        static int busy; static string last;
        public static async void Refresh()
        {
            if (!Parts.On("weather")) { if (Text != "") { Text = Detail = ""; if (Changed != null) Changed(); } return; }
            if (Config.Now.City == "" || System.Threading.Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                string u = Forecast.Url();
                var j = await Task.Run(() => Fetch(u)).ConfigureAwait(false); var c = (Dictionary<string, object>)j["current"]; var d = (Dictionary<string, object>)j["daily"];
                int k = Convert.ToInt32(c["weather_code"]);
                string n = Forecast.Words(k);
                Text = Math.Round(Convert.ToDouble(c["temperature_2m"])) + "\u00B0 " + n;
                Detail = Config.Now.City + "  \u2191" + Math.Round(Convert.ToDouble(((object[])d["temperature_2m_max"])[0])) + "\u00B0 \u2193" + Math.Round(Convert.ToDouble(((object[])d["temperature_2m_min"])[0])) + "\u00B0  wind " + Math.Round(Convert.ToDouble(c["wind_speed_10m"])) + " km/h";
                Forecast.Take(j, u); var app = System.Windows.Application.Current; if (Changed != null && app != null) { var _ = app.Dispatcher.BeginInvoke(new Action(delegate { if (Changed != null) Changed(); })); }
            }
            catch (Exception e) { Forecast.Failed(); if (e.Message != last) Log.Write("weather: " + (last = e.Message)); }
            finally { busy = 0; }
        }
    }

    public static class Stats
    {
        static long i0, t0;
        public static int Cpu() { long i, k, u; N.GetSystemTimes(out i, out k, out u); long t = k + u; int p = t0 == 0 || t == t0 ? 0 : (int)(100 - 100.0 * (i - i0) / (t - t0)); i0 = i; t0 = t; return Math.Max(0, Math.Min(100, p)); }
        public static string Ram(out int pct) { var m = new N.MEMSTAT { Len = (uint)Marshal.SizeOf(typeof(N.MEMSTAT)) }; N.GlobalMemoryStatusEx(ref m); pct = (int)m.Load; return string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0} GB", (m.Total - m.Avail) / 1073741824.0, m.Total / 1073741824.0); }
    }

    public class AppItem { public string Name, Id; }
    public static class Apps
    {
        public static List<AppItem> All = new List<AppItem>();
        public static void Load()
        {
            var th = new System.Threading.Thread(delegate()
            {
                try
                {
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var l = new List<AppItem>();
                    foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items()) l.Add(new AppItem { Name = (string)i.Name, Id = (string)i.Path });
                    var known = new HashSet<string>(l.Select(a => a.Id), StringComparer.OrdinalIgnoreCase); foreach (AppItem g in Games.Installed()) if (known.Add(g.Id)) l.Add(g); l.AddRange(FilmWeb.Items());
                    All = l.GroupBy(a => a.Name).Select(x => x.First()).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); LoadNote.Done(LoadNote.AppList);
                }
                catch (Exception e) { Log.Write("app list: " + e.Message); LoadNote.Done(LoadNote.AppList); }
            }) { IsBackground = true };
            th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start();
        }
        public static void Open(string target, string args)
        {
            if (target == "shutdown.exe" && Farewell.Go(Farewell.Kind(args))) return;
            string id = target != null && target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? target.Substring(17) : target;
            if (string.IsNullOrEmpty(args) && id != null && (id.Equals("taskmgr", StringComparison.OrdinalIgnoreCase) || id.EndsWith("taskmgr.exe", StringComparison.OrdinalIgnoreCase))) { StartMenu.Used(target); TaskHub.Open(""); return; }
            if (Parts.On("snip") && string.IsNullOrEmpty(args) && id != null && (id.StartsWith("Microsoft.ScreenSketch_", StringComparison.OrdinalIgnoreCase) || id.StartsWith("ms-screenclip:", StringComparison.OrdinalIgnoreCase))) { StartMenu.Used(target); var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) }; wait.Tick += delegate { wait.Stop(); Snip.Open(); }; wait.Start(); return; }   // once Start has folded away
            if (Tools.Take(id, args)) { StartMenu.Used(target); return; }
            if (HaloTerm.Take(id, args)) { StartMenu.Used(target); return; }
            if (string.IsNullOrEmpty(args) && FilmWeb.Is(id)) { StartMenu.Used(target); FilmWeb.Take(id); return; }
            if (string.IsNullOrEmpty(args) && DeskWindow.Take(id)) { StartMenu.Used(target); return; }
            if (string.IsNullOrEmpty(args) && id == "Microsoft.Windows.Explorer") { StartMenu.Used(target); Files.Open(null); return; }
            if (string.IsNullOrEmpty(args) && id != null && id.StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase)) { StartMenu.Used(target); SettingsHub.Open(""); return; }
            StartMenu.Used(target); if (SetRoute.Take(target, args)) return;   // Windows' settings pages that Halo has itself
            Open(target, args, true); }
        // Really Windows' own page, also when Halo has one of the same kind. The only way past SetRoute; nothing here leads back to Halo.
        public static void Windows(string target) { Open(target, null, true); }
        static void Open(string target, string args, bool again)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Games.Address(target), args ?? "") { UseShellExecute = true, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }); }
            catch (Exception e)
            {
                Log.Write("could not open " + target + ": " + e.Message); if (!again) return;
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += delegate { t.Stop(); Open(target, args, false); }; t.Start();
            }
        }
        static readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>();
        public static BitmapSource Icon(string id, string path)
        {
            string k = id + "|" + path; BitmapSource b; if (icons.TryGetValue(k, out b)) return b;
            if (!string.IsNullOrEmpty(id)) b = N.Icon("shell:AppsFolder\\" + id, 96);
            if (b == null && !string.IsNullOrEmpty(path)) b = N.Icon(path, 96);
            if (icons.Count > 150) icons.Clear();
            icons[k] = b; return b;
        }
    }
}
