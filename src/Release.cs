using System; using System.IO; using System.Linq; using System.Net; using System.Security.Cryptography; using System.Text; using System.Threading.Tasks;
namespace Halo
{
    // New versions of Halo itself. The maker puts two files online: halo-update.txt and HaloSetup.exe. The first line of the text is a signature made with
    // the maker's own key, over everything below it: number, address of the program, its SHA-256, then what is new. Nothing without that signature is used.
    public static class Release
    {
        public const int Number = 19;          // raise it for every version that goes online, together with Changes.cs
        public const string Feed = "https://raw.githubusercontent.com/0xBorr/halo/main/halo-update.txt";        // empty: this version cannot look
        const string Key = "<RSAKeyValue><Modulus>p4GTygVXQfcn9XPDEGgjcpjsvkxujgvY+zyY2Z39/2I+BOzqNEogZjRO2RXi3fWFWbmOYaKuLKfs5kG/xjCAt5tRz/oKeOW/XT897KEGydyKAA7WP0y38rb0O66JacLs448ktCSadl9bWH12wJVEVmz9JUSqPl52ZTIpFK4PqYvIcVTf5AiNKqf1c4a5gzAeOSFdlZK4Kz4LgpISSbbS0G3U9CQNOW8jJ/tENK+bz1PGichvNsT7WZnd82J5BG76POiLV+5EWAzo9/MaRuz3x2IvFucTINwsGyLoAVczvzhNTBn989EQt/PrwwgVnRLZgWihTxAEF41jvny87LSSLAfoMXeM9qWDr9GQ8QxovrSJap+0gxVmZaad4BU8yQtDRsLkpcTtJGzAAPf7lmgbnbandh3MY3lNppCvMck0BmhrvhHgt+8gYQ/OV1OSIraOzTK4llGvH/qjR5uSNOyU1XKq7un5eWwL6ITEnarKZy9ctMaROAvn5TjCvhV9gEWp</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        public class News { public int Number; public string Url, Sum, When = ""; public string[] What = new string[0]; }

        public static News Read(string text) { return Read(text, Key); }
        internal static News Read(string text, string key)   // null: not from the maker, or damaged
        {
            try
            {
                text = (text ?? "").Replace("\r\n", "\n").TrimStart('\uFEFF'); int cut = text.IndexOf('\n'); if (cut < 0) return null; string body = text.Substring(cut + 1);
                using (var r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.FromXmlString(key); using (var h = SHA256.Create()) if (!r.VerifyHash(h.ComputeHash(Encoding.UTF8.GetBytes(body)), CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(text.Substring(0, cut).Trim()))) return null; }
                string[] l = body.Split('\n'); int n; if (l.Length < 3 || !int.TryParse(l[0], out n) || !l[1].StartsWith("https://", StringComparison.Ordinal) || l[2].Trim().Length != 64) return null;
                return new News { Number = n, Url = l[1].Trim(), Sum = l[2].Trim().ToUpperInvariant(), What = l.Skip(3).Select(x => x.Trim()).Where(x => x != "").Take(30).ToArray() };
            }
            catch (Exception) { return null; }
        }
        static byte[] Get(string url, int most)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = 15000; q.ReadWriteTimeout = 15000; q.UserAgent = "Halo";
            using (var a = q.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) { if (a.ResponseUri.Scheme != "https") throw new IOException("not a safe address"); var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > most) throw new IOException("too large"); } return m.ToArray(); }
        }
        // The newer version, or null when this one is the newest. Throws when nobody answers.
        public static News Look() { if (Feed == "") return null; News n = Read(Encoding.UTF8.GetString(Get(Feed + "?" + DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute, 100000))); if (n == null) throw new IOException("the answer is not from the maker of Halo"); return n.Number > Number ? n : null; }
        public static void Fetch(News n)   // downloads, checks and starts the new version; that one closes this one
        {
            byte[] d = null; for (int i = 0; ; i++)
            {
                try { d = Get(n.Url, 60 << 20); string sum; using (var h = SHA256.Create()) sum = BitConverter.ToString(h.ComputeHash(d)).Replace("-", ""); if (sum == n.Sum) break; Log.Write("halo update: version " + n.Number + " is not the file that Halo knew"); } catch (WebException e) { Log.Write("halo update: " + e.Message); if (i > 0) throw; }
                if (i > 0) throw new IOException("the download is not what the maker signed"); News again = Look(); if (again == null) throw new IOException("there is no newer version any more"); n = Known = again;   // what Halo remembered can be hours old: ask once more, then try again
            }
            Log.Write("halo update: version " + n.Number + " is downloaded");
            string dir = Path.Combine(Path.GetTempPath(), "Halo update " + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(dir); string f = Path.Combine(dir, "HaloSetup.exe"); File.WriteAllBytes(f, d); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "--update \"" + Config.Dir.TrimEnd('\\') + "\"") { UseShellExecute = false });
        }

        // Newest first: the one that is waiting (if any), then everything up to the version that runs now.
        public static System.Collections.Generic.IList<News> History { get { var l = Changes.All.ToList(); News k = Known; if (k != null && k.Number > Number) l.Insert(0, k); return l; } }
        static System.Windows.Threading.DispatcherTimer later; static void Later(News n) { if (later != null) later.Stop(); later = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(3) }; later.Tick += delegate { later.Stop(); Tell(Known != null && Known.Number > n.Number ? Known : n); }; later.Start(); }
        // One notification for every new version, not one every time Halo looks. A click opens the Updates page.
        static void Tell(News n)
        {
            var u = Config.Now.Updates; if (!u.Tell || u.Told >= n.Number) return; if (Config.Now.Quiet) { Later(n); return; }   // do not disturb: a little later
            if (Toast.Own(new Note { App = "Halo", Title = "A new version of Halo is ready", Text = "Version " + n.Number + ". Click to see what is new and to install it", At = DateTime.Now, Go = () => SettingsHub.Open("update") })) { u.Told = n.Number; Config.Save(); } else Later(n);   // a game, a film or the open bell: a little later
        }
        // Once after an update: what this version is, with one click to everything that changed.
        internal static void Fresh()
        {
            var u = Config.Now.Updates; if (u.Ran > Number) { u.Ran = Number; u.Told = Math.Min(u.Told, Number); u.SeenHalo = Math.Min(u.SeenHalo, Number); Config.Save(); return; }   // a trial version with a higher number ran here: forget that number, or the real one would never be announced
            if (u.Ran == Number) return; bool first = u.Ran == 0 && !System.IO.File.Exists(Path.Combine(Config.Dir, "halo.json.day")); u.Ran = Number; Config.Save(); if (first || !u.Tell) return;
            Toast.Own(new Note { App = "Halo", Title = "Halo is now version " + Number, Text = "Click to see what changed", At = DateTime.Now, Go = () => SettingsHub.Open("update") });
        }
        public static News Known;   // found by itself, shown on the Updates page
        public static void Begin() { if (Feed == "" || App.Preview) return; Round(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(1) }; t.Tick += delegate { Round(); }; t.Start(); }
        static void Round() { var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; Task.Run(() => { try { News n = Look(); bool fresh = n != null && (Known == null || Known.Number < n.Number); Known = n; ui.BeginInvoke(new Action(NewTag.Say)); if (fresh) Log.Write("halo update: version " + n.Number + " is ready"); if (n != null) ui.BeginInvoke(new Action(delegate { Tell(n); })); } catch (Exception e) { Log.Write("halo update: " + e.Message); } }); }
    }
}
