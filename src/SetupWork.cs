using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Text.RegularExpressions; using System.Threading;
namespace Halo
{
    public enum SetupState { Waiting, Downloading, Working, Done, Failed, Cancelled }
    public class SetupJob
    {
        public string Key, Name, Verb = "Installing"; public SetupApp App; public Func<SetupJob, string> Body;   // Body: null = good, otherwise a short plain reason
        public volatile SetupState State = SetupState.Waiting; public volatile int Percent = -1; public volatile string Why, Note; public volatile bool Stop;
        public bool Over { get { return State == SetupState.Done || State == SetupState.Failed || State == SetupState.Cancelled; } }
        public string Say
        {
            get
            {
                switch (State)
                {
                    case SetupState.Waiting: return "Waiting for its turn"; case SetupState.Downloading: return Percent >= 0 ? "Downloading, " + Percent + "%" : "Downloading"; case SetupState.Done: return Note ?? Why ?? (Verb == "Removing" ? "Removed" : "Ready"); case SetupState.Cancelled: return "Stopped"; case SetupState.Failed: return Why ?? "It did not work";
                    default: return Stop ? "Finishing this one first, so nothing is left half done" : Verb;
                }
            }
        }
    }

    // How a program is run. Replaced in the tests.
    public interface ISetupRunner { bool Here { get; } int Run(string args, Action<string> line, Func<bool> kill); }

    // Everything that takes long goes through here, one at a time, on one thread that ends when there is nothing left.
    public class SetupQueue
    {
        public static readonly SetupQueue Main = new SetupQueue(new WinGet()) { Lanes = 2 };
        readonly object gate = new object(); readonly List<SetupJob> jobs = new List<SetupJob>(); int apps, bodies; DateTime began; double worked; public int Lanes = 1; public readonly ISetupRunner Runner; public event Action Changed;   // any thread
        public SetupQueue(ISetupRunner r) { Runner = r; }
        public List<SetupJob> Jobs { get { lock (gate) return jobs.ToList(); } }
        public bool Busy { get { lock (gate) return jobs.Any(j => !j.Over); } }
        internal void Tell() { Action a = Changed; if (a != null) try { a(); } catch (Exception e) { Log.Write("setup: " + e.Message); } }
        public void Add(IEnumerable<SetupJob> l) { lock (gate) foreach (SetupJob j in l) { SetupJob old = jobs.Find(x => x.Key == j.Key); if (old != null && old.State != SetupState.Failed && old.State != SetupState.Cancelled) continue; if (old != null) jobs.Remove(old); jobs.Add(j); } Wake(); }
        public void Install(IEnumerable<SetupApp> l) { Add(l.Select(a => new SetupJob { Key = "app:" + a.Id, Name = a.Name, App = a })); }
        public double Seconds { get { lock (gate) return worked + (apps + bodies > 0 ? (DateTime.Now - began).TotalSeconds : 0); } }
        // With one lane all goes in turn. With two, a second app is downloaded while the first one installs (winget itself lets only one installer work at a time), and Windows apps are removed beside it.
        void Wake()
        {
            lock (gate)
            {
                Func<bool, int> wait = b => jobs.Count(j => j.State == SetupState.Waiting && (Lanes < 2 || (j.Body != null) == b)); if (apps + bodies == 0) began = DateTime.Now; int more = Math.Min(Lanes - apps, wait(false)); for (int i = 0; i < more; i++) { apps++; new Thread(() => Loop(false)) { IsBackground = true, Name = "setup queue" }.Start(); }
                if (Lanes > 1 && bodies == 0 && wait(true) > 0) { bodies++; new Thread(() => Loop(true)) { IsBackground = true, Name = "setup queue 2" }.Start(); }
            }
            Tell();
        }
        // What still waits or downloads stops at once. An installer that is already working is left to finish.
        public void Cancel(SetupJob j) { lock (gate) { if (j.Over) return; j.Stop = true; if (j.State == SetupState.Waiting) j.State = SetupState.Cancelled; } Tell(); }
        public void CancelAll() { foreach (SetupJob j in Jobs) Cancel(j); }
        public void Retry(SetupJob j) { lock (gate) { if (j.State != SetupState.Failed && j.State != SetupState.Cancelled) return; j.Stop = false; j.Why = null; j.Percent = -1; j.State = SetupState.Waiting; } Wake(); }
        void Loop(bool body)
        {
            while (true)
            {
                SetupJob j; lock (gate) { j = jobs.Find(x => x.State == SetupState.Waiting && (Lanes < 2 || (x.Body != null) == body)); if (j == null) { if (body) bodies--; else apps--; if (apps + bodies == 0) worked += (DateTime.Now - began).TotalSeconds; break; } j.State = SetupState.Working; }
                Tell(); SetupState end; string why = null;
                try { why = j.Body != null ? j.Body(j) : Get(j); end = why == null ? SetupState.Done : j.Stop && why == "stopped" ? SetupState.Cancelled : SetupState.Failed; } catch (Exception e) { Log.Write("setup, " + j.Name + ": " + e.Message); why = "Something went wrong: " + e.Message; end = SetupState.Failed; }
                lock (gate) { if (end != SetupState.Done || why != null) j.Why = why; j.State = end; } Tell();
            }
            Tell();
        }
        string Get(SetupJob j)
        {
            if (!Runner.Here) return "App Installer (winget) is not on this PC"; var p = new WinGetLines(); j.State = SetupState.Downloading; Tell();
            Func<string, int> go = args => Runner.Run(args, s => { if (!p.Read(s)) return; j.Percent = p.Percent; j.State = p.Installing ? SetupState.Working : SetupState.Downloading; Tell(); }, () => j.Stop && !p.Installing); int code = go(WinGet.Args(j.App));
            if (!j.Stop && code == WinGet.Strange) code = go(WinGet.Args(j.App).Replace(WinGet.Still, ""));   // the winget of a PC that was just set up can be too old for this word
            else if (!j.Stop && WinGet.Again(code)) { if (unchecked((uint)code) != 0x8A150102) Runner.Run("source update --name winget", s => { }, () => j.Stop); else Thread.Sleep(5000); if (!j.Stop) { p = new WinGetLines(); code = go(WinGet.Args(j.App)); } }   // on a new PC the list of apps is often not there yet
            if (j.Stop && !p.Installing && code != 0) return "stopped"; string why; bool good = WinGet.Good(code, out why); if (good) { j.Why = why; j.App.Installed = true; return null; } Log.Write("setup, " + j.App.Id + ": winget says 0x" + code.ToString("X8")); return why;
        }
    }

    // Reads what winget prints. Its words are in the language of Windows, so only shapes count: sizes, percentages and addresses.
    class WinGetLines
    {
        static readonly Regex sizes = new Regex(@"(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)\s*/\s*(\d+(?:[.,]\d+)?)\s*(B|KB|MB|GB)", RegexOptions.IgnoreCase), part = new Regex(@"(?<!\d)(\d{1,3})\s?%");
        public int Percent = -1; public bool Installing; bool loading;
        static double Bytes(string n, string u) { double v = double.Parse(n.Replace(',', '.'), CultureInfo.InvariantCulture); switch (u.ToUpperInvariant()) { case "KB": return v * 1024; case "MB": return v * 1048576; case "GB": return v * 1073741824; } return v; }
        public bool Read(string s)   // true when something changed
        {
            s = (s ?? "").Trim(); if (s.Length < 2) return false; int was = Percent; bool then = Installing; Match m = sizes.Match(s);
            if (m.Success) { double all = Bytes(m.Groups[3].Value, m.Groups[4].Value); loading = true; Installing = false; Percent = all <= 0 ? -1 : (int)Ui.Clamp(Math.Floor(100 * Bytes(m.Groups[1].Value, m.Groups[2].Value) / all), 0, 100); }
            else if ((m = part.Match(s)).Success && s.IndexOf("://") < 0) { if (!Installing) { loading = true; Percent = Math.Min(100, int.Parse(m.Groups[1].Value)); } }
            else if (Regex.IsMatch(s, @"^\S+\s+https?://\S+\s*\z")) { loading = true; Installing = false; Percent = -1; }   // "Downloading https://..."; a package that comes along starts again
            else if (loading && Regex.IsMatch(s, @"\p{L}{2}")) { Installing = true; Percent = -1; }                       // words after a download: checked, and now the installer runs
            return was != Percent || then != Installing;
        }
    }

    class WinGet : ISetupRunner
    {
        public const string StorePage = "ms-windows-store://pdp/?ProductId=9NBLGGH4NNS1";   // App Installer, which brings winget
        static string Exe { get { string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft\\WindowsApps\\winget.exe"); return p; } }
        static bool There(string p) { try { var i = new FileInfo(p); return i.Exists || Directory.GetFiles(Path.GetDirectoryName(p), Path.GetFileName(p)).Length > 0; } catch (Exception) { return false; } }
        public bool Here { get { return There(Exe); } }
        // Only names from the list in SetupApps come here, never typed text.
        public static string Args(SetupApp a) { if (!Regex.IsMatch(a.Id, @"^[A-Za-z0-9.+\-_]+\z")) throw new ArgumentException(a.Id); return "install --id " + a.Id + " -e --source " + a.Source + " --silent --accept-package-agreements --accept-source-agreements" + Still; }
        internal const string Still = " --disable-interactivity"; internal const int Strange = unchecked((int)0x8A150002);
        internal static bool Again(int code) { switch (unchecked((uint)code)) { case 0x8A15000F: case 0x8A150044: case 0x8A150045: case 0x8A150102: return true; } return false; }
        // A new Windows account often has App Installer on the disk but not ready for use yet. Slow: not on the UI thread.
        internal static void Wake()
        {
            if (App.Preview || There(Exe)) return; try { var op = new Windows.Management.Deployment.PackageManager().RegisterPackageByFamilyNameAsync("Microsoft.DesktopAppInstaller_8wekyb3d8bbwe", null, Windows.Management.Deployment.DeploymentOptions.None, null, null); for (int i = 0; i < 500 && op.Status == Windows.Foundation.AsyncStatus.Started; i++) Thread.Sleep(80); Log.Write("setup: App Installer was made ready, " + op.Status); } catch (Exception e) { Log.Write("setup, App Installer: " + e.Message); }
        }
        public int Run(string args, Action<string> line, Func<bool> kill)
        {
            if (App.Preview) throw new InvalidOperationException("not in a preview");
            using (var p = Process.Start(new ProcessStartInfo(Exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = true, StandardOutputEncoding = Encoding.UTF8 }))
            {
                p.StandardInput.Close(); var read = new Thread(delegate () { try { Split(p.StandardOutput, line); } catch (Exception) { } }) { IsBackground = true }; read.Start();
                while (!p.WaitForExit(200)) if (kill()) { try { p.Kill(); } catch (Exception) { } p.WaitForExit(3000); return -1; }
                read.Join(1500); return p.ExitCode;
            }
        }
        // winget draws its progress over the same line, with a return and no new line.
        internal static void Split(TextReader r, Action<string> line)
        {
            var b = new StringBuilder(); var c = new char[512]; int n; while ((n = r.Read(c, 0, c.Length)) > 0) for (int i = 0; i < n; i++) if (c[i] == '\r' || c[i] == '\n') { if (b.Length > 0) { line(b.ToString()); b.Clear(); } } else if (b.Length < 4000) b.Append(c[i]);
            if (b.Length > 0) line(b.ToString());
        }
        // The numbers are winget's own, checked with "winget error".
        internal static bool Good(int code, out string why)
        {
            why = null; if (code == 0) return true; switch (unchecked((uint)code))
            {
                case 0x8A150061: case 0x8A15010D: case 0x8A15002B: why = "Was already on this PC"; return true;
                case 0x8A150109: why = "Ready after you restart the PC"; return true;
                case 0x8A150006: why = "Its installer reported a problem, or permission was refused"; break;
                case 0x8A150008: why = "The download failed. Check the internet connection"; break;
                case 0x8A150107: case 0x80072EE7: case 0x80072EFD: case 0x80072EE2: why = "No internet connection"; break;
                case 0x8A15000F: case 0x8A150044: case 0x8A150045: why = "The list of apps could not be reached. Try again later"; break;
                case 0x8A150010: case 0x8A150113: why = "The maker has no version for this PC"; break;
                case 0x8A150011: why = "The file was not the one that was expected, so it was not opened. Try again in a few days"; break;
                case 0x8A150014: why = "No longer offered"; break;
                case 0x8A150019: why = "Needs an administrator"; break;
                case 0x8A150056: why = "Cannot be installed while running as administrator"; break;
                case 0x8A15003A: case 0x8A15010F: why = "Not allowed by the organisation that manages this PC"; break;
                case 0x8A150101: case 0x8A150103: case 0x8A150111: why = "It is open right now. Close it and try again"; break;
                case 0x8A150102: why = "Windows is busy with another installation. Try again in a moment"; break;
                case 0x8A150104: why = "It needs another program that is missing"; break;
                case 0x8A150105: why = "Not enough space on the disk"; break;
                case 0x8A150106: why = "Not enough memory. Close some programs first"; break;
                case 0x8A15010A: why = "Restart the PC first, then try again"; break;
                case 0x8A15010C: why = "Stopped in its own installer"; break;
                default: why = "It did not work (code " + unchecked((uint)code).ToString("X8") + ")"; break;
            }
            return false;
        }
    }
}
