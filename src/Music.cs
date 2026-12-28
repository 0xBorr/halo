using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Halo
{
    // One moment of one song. Never changed after it is published, so every reader sees a consistent picture.
    public class Track
    {
        public string Title = "", Artist = "", Album = "", App = "", AppId = "", Key = "";
        public bool Playing, CanNext, CanPrev, CanSeek, CanShuffle, CanRepeat, Shuffle; public int Repeat;   // 0 off, 1 this song, 2 the list
        public BitmapSource Art, Small;                                                                      // about 200 px, and about 40 px for the bar
        public Color C1 = Tints.A, C2 = Tints.B;                                                             // from the cover, readable on dark
        public double Duration, Base, Rate = 1; public long Stamp;                                           // seconds; Base was true at Stamp
        public double Position
        {
            get { double p = Base + (Playing ? (Stopwatch.GetTimestamp() - Stamp) / (double)Stopwatch.Frequency * Rate : 0); return p < 0 ? 0 : Duration > 0 && p > Duration ? Duration : p; }
        }
        public Track Copy() { return (Track)MemberwiseClone(); }
        internal void Wear(Cover c) { Art = c == null ? null : c.Art; Small = c == null ? null : c.Small; C1 = c == null ? Tints.A : c.C1; C2 = c == null ? Tints.B : c.C2; }
        internal bool Same(Track o)
        {
            return o != null && Key == o.Key && Playing == o.Playing && ReferenceEquals(Art, o.Art) && Album == o.Album && App == o.App && CanNext == o.CanNext && CanPrev == o.CanPrev && CanSeek == o.CanSeek
                && CanShuffle == o.CanShuffle && CanRepeat == o.CanRepeat && Shuffle == o.Shuffle && Repeat == o.Repeat;
        }
    }
    class Cover { public BitmapSource Art, Small; public Color C1 = Tints.A, C2 = Tints.B; public ulong Sum; }

    // Two pleasant colours out of a cover; Halo's own gradient when it is grey.
    static class Tints
    {
        public static readonly Color A = Color.FromRgb(168, 196, 255), B = Color.FromRgb(255, 178, 140);
        public static Color Alpha(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }
        public static Brush Flat(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static Brush Line(Color a, Color b, double angle) { var g = new LinearGradientBrush(a, b, angle); g.Freeze(); return g; }
        public static void Read(BitmapSource s, out Color one, out Color two)
        {
            one = A; two = B; var f = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var px = new byte[w * h * 4]; f.CopyPixels(px, w * 4, 0);
            var weight = new double[24]; var sum = new double[24, 3]; double all = 0; int n = 0;
            for (int y = 0; y < h; y += 4) for (int x = 0; x < w; x += 4)
                {
                    int i = (y * w + x) * 4; double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0, hue, sat, lum; Hsl(r, g, b, out hue, out sat, out lum); n++;
                    double k = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)); if (k < 0.12 || lum < 0.08) continue; k *= k; int c = (int)(hue / 15) % 24;
                    weight[c] += k; sum[c, 0] += r * k; sum[c, 1] += g * k; sum[c, 2] += b * k; all += k;
                }
            if (n == 0 || all / n < 0.004) return; int top = 0, next = -1; for (int i = 1; i < 24; i++) if (weight[i] > weight[top]) top = i;
            for (int i = 0; i < 24; i++) { int d = Math.Abs(i - top); d = Math.Min(d, 24 - d); if (d >= 2 && weight[i] > weight[top] * 0.12 && (next < 0 || weight[i] > weight[next])) next = i; }
            double h1, s1, l1; Hsl(sum[top, 0] / weight[top], sum[top, 1] / weight[top], sum[top, 2] / weight[top], out h1, out s1, out l1); one = Rgb(h1, Ui.Clamp(s1, 0.40, 0.85), Ui.Clamp(l1, 0.70, 0.80));
            if (next < 0) { two = Rgb((h1 + 28) % 360, Ui.Clamp(s1, 0.35, 0.75), 0.80); return; }
            Hsl(sum[next, 0] / weight[next], sum[next, 1] / weight[next], sum[next, 2] / weight[next], out h1, out s1, out l1); two = Rgb(h1, Ui.Clamp(s1, 0.40, 0.85), Ui.Clamp(l1, 0.70, 0.80));
        }
        static void Hsl(double r, double g, double b, out double h, out double s, out double l)
        {
            double a = Math.Max(r, Math.Max(g, b)), i = Math.Min(r, Math.Min(g, b)), d = a - i; l = (a + i) / 2; h = s = 0; if (d < 1e-6) return;
            s = d / (1 - Math.Abs(2 * l - 1)); h = 60 * (a == r ? ((g - b) / d + 6) % 6 : a == g ? (b - r) / d + 2 : (r - g) / d + 4);
        }
        static Color Rgb(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s, m = l - c / 2; Func<double, byte> f = k => { double q = ((h / 60 + k) % 6 + 6) % 6; double v = q < 1 ? q : q < 3 ? 1 : q < 4 ? 4 - q : 0; return (byte)Math.Round(255 * (m + c * v)); };
            return Color.FromRgb(f(2), f(0), f(4));
        }
    }

    // The song that is playing in a music program. Windows tells us when something changes; nothing is polled except a rare check that no message was missed.
    public static class Media
    {
        public static Track Now; public static event Action Changed;      // Changed always comes on the UI thread
        public static int Songs; public static bool Popped;               // counts newly started songs; Popped: the card announces the latest one, so the bar does not
        const int Sessions = 1, Playback = 2, Props = 4, Time = 8, Check = 16;
        static Dispatcher ui; static Manager man; static readonly List<Session> hooked = new List<Session>(); static Session cur, timed; static string curId = "";
        static bool busy, again, started; static int bits, due, hookedAt, errors, empty; static string said; static Cover last; static Action moved, manOff, timeOff; static readonly List<Action> offs = new List<Action>();
        static TimeSpan seenPos, seenEnd; static DateTimeOffset seenAt;
        internal static readonly int[] Heard = new int[4];                // how many messages of each kind came in (for the preview)

        // ---- which programs count
        static readonly string[] Starts = { "brave", "chrome", "chromium", "msedge", "microsoftedge", "firefox", "mozilla", "opera", "vivaldi", "iexplore", "waterfox", "librewolf", "thorium", "floorp", "maxthon", "duckduckgo", "palemoon", "seamonkey" };
        static readonly string[] Whole = { "arc", "zen", "dia", "comet", "whale", "tor", "browser", "crx" };
        static readonly char[] Cuts = " ._-!\\/:|{}()".ToCharArray();
        // True for browsers and for web apps that a browser installed ("Brave._crx_...", "music.youtube.com-1A2B3C4D_...!App").
        public static bool IsBrowser(string id)
        {
            if (string.IsNullOrEmpty(id)) return false; id = id.ToLowerInvariant(); if (id.Contains("browser")) return true;
            foreach (string w in id.Split(Cuts, StringSplitOptions.RemoveEmptyEntries)) if (Array.IndexOf(Whole, w) >= 0 || Array.Exists(Starts, x => w.StartsWith(x, StringComparison.Ordinal))) return true;
            return System.Text.RegularExpressions.Regex.IsMatch(id, @"^[0-9a-f]{16}$|\.[a-z]{2,}-[0-9a-f]{8}_[a-z0-9]{13}!");   // Firefox's own id; web apps from Edge
        }
        public static bool IsMusic(string id)
        {
            if (string.IsNullOrEmpty(id)) return false; var l = Config.Now.MusicApps;
            if (l.Exists(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase))) return true;   // the user wrote exactly this id
            return l.Exists(x => !string.IsNullOrEmpty(x) && id.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0) && !IsBrowser(id);
        }
        static string Id(Session s) { try { return s.SourceAppUserModelId ?? ""; } catch { return ""; } }
        static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        static string NameOf(string id)
        {
            string n; if (names.TryGetValue(id, out n)) return n; var i = Apps.All.Find(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); if (i != null) return names[id] = i.Name;
            n = id; int c = n.LastIndexOf('!'); if (c >= 0 && n.Substring(c + 1).Length > 3) n = n.Substring(c + 1); else if (c >= 0) { n = n.Substring(0, c); c = n.IndexOf('_'); if (c > 0) n = n.Substring(0, c); c = n.LastIndexOf('.'); if (c >= 0) n = n.Substring(c + 1); }
            else { c = n.LastIndexOf('\\'); if (c >= 0) n = n.Substring(c + 1); if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4); }
            return n.Length > 0 ? char.ToUpperInvariant(n[0]) + n.Substring(1) : "Music";
        }

        // ---- messages from Windows, on other threads: note what happened and handle it once on the UI thread
        static readonly Windows.Foundation.TypedEventHandler<Manager, SessionsChangedEventArgs> onSessions = delegate { Heard[0]++; Poke(Sessions); };
        static readonly Windows.Foundation.TypedEventHandler<Session, PlaybackInfoChangedEventArgs> onPlayback = delegate { Heard[1]++; Poke(Playback); };
        static readonly Windows.Foundation.TypedEventHandler<Session, MediaPropertiesChangedEventArgs> onProps = delegate { Heard[2]++; Poke(Props); };
        static readonly Windows.Foundation.TypedEventHandler<Session, TimelinePropertiesChangedEventArgs> onTime = delegate { Heard[3]++; Poke(Time); };
        // csc 4.8 can only write += on these events with one more reference in the build; calling the same two methods by name needs none. Returns what undoes it.
        internal static Action On<T>(T o, string ev, Delegate h)
        {
            object key = typeof(T).GetMethod("add_" + ev).Invoke(o, new object[] { h }); var off = typeof(T).GetMethod("remove_" + ev); return delegate { try { off.Invoke(o, new[] { key }); } catch { } };
        }
        static void Poke(int b)
        {
            int o; do o = bits; while (Interlocked.CompareExchange(ref bits, o | b, o) != o);
            if (o == 0 && ui != null) ui.BeginInvoke(DispatcherPriority.Normal, new Action(Work));
        }
        // Called every second; does something only every 10 s, in case a message was missed or the media service restarted.
        public static void Refresh()
        {
            if (ui == null) ui = Dispatcher.CurrentDispatcher; int n = Environment.TickCount; if (busy || started && n - due < 0) return;
            started = true; due = n + (man == null ? 5000 : 10000); Poke(Check);
        }
        // Progress of the song: only followed while something on screen shows it.
        public static event Action Moved { add { moved += value; Follow(); } remove { moved -= value; Follow(); } }
        static void Follow()
        {
            Session want = moved == null ? null : cur; if (ReferenceEquals(want, timed)) return; timed = want; if (timeOff != null) { timeOff(); timeOff = null; }
            if (want != null) try { timeOff = On(want, "TimelinePropertiesChanged", onTime); if (Now != null && Now.AppId == curId) { var t = Now.Copy(); Clock(t, Now, want); Now = t; } } catch { }
        }

        static async Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var t = new TaskCompletionSource<T>();
            op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> o, Windows.Foundation.AsyncStatus st)
            { try { if (st == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else t.TrySetException(o.ErrorCode ?? new OperationCanceledException()); } catch (Exception e) { t.TrySetException(e); } };
            if (await Task.WhenAny(t.Task, Task.Delay(4000)) != t.Task) { try { op.Cancel(); } catch { } throw new TimeoutException("no answer from the media service"); }
            return await t.Task;
        }

        static void Unhook()
        {
            timed = null; if (timeOff != null) { timeOff(); timeOff = null; } foreach (Action a in offs) a(); offs.Clear(); hooked.Clear();
        }
        static void Hook(bool force)
        {
            var l = man.GetSessions().Where(s => IsMusic(Id(s))).ToList();
            if (!force && Environment.TickCount - hookedAt < 60000 && l.Count == hooked.Count && l.Select(Id).SequenceEqual(hooked.Select(Id))) return;
            Unhook(); hookedAt = Environment.TickCount; foreach (Session s in l) { hooked.Add(s); offs.Add(On(s, "PlaybackInfoChanged", onPlayback)); offs.Add(On(s, "MediaPropertiesChanged", onProps)); }
            cur = hooked.Find(s => Id(s) == curId);
        }
        static int State(Session s)   // 2 playing, 1 paused or stopped, 0 gone
        {
            try { var p = s.GetPlaybackInfo(); if (p == null || p.PlaybackStatus == Status.Closed) return 0; if (p.PlaybackStatus == Status.Playing) return 2; return p.PlaybackStatus == Status.Changing && Now != null && Now.Playing && Id(s) == curId ? 2 : 1; }
            catch { return 0; }
        }
        static Session Pick()   // what plays wins; otherwise stay with the program we were showing
        {
            int c = cur == null ? 0 : State(cur); if (c == 2) return cur; Session rest = c == 1 ? cur : null;
            foreach (Session s in hooked) { if (ReferenceEquals(s, cur)) continue; int k = State(s); if (k == 2) return s; if (k == 1 && rest == null) rest = s; } return rest;
        }

        static async void Work()
        {
            if (busy) { again = true; return; } busy = true;
            try { do { again = false; await Once(Interlocked.Exchange(ref bits, 0)); } while (again); errors = 0; }
            catch (Exception e)
            {
                if (errors++ < 2) Log.Write("media: " + e.Message);
                Unhook(); if (manOff != null) { manOff(); manOff = null; } man = null; cur = null; due = Environment.TickCount + 5000; if (Now != null && errors > 2) Publish(null, false);
            }
            finally { busy = false; }
        }
        static async Task Once(int b)
        {
            if (man == null) { man = await Wait(Manager.RequestAsync()); manOff = On(man, "SessionsChanged", onSessions); b |= Sessions; }
            if ((b & (Sessions | Check)) != 0) Hook((b & Sessions) != 0);
            if (b == Time)   // only the clock moved
            { if (Now == null || cur == null) return; var c = Now.Copy(); Clock(c, Now, cur); Now = c; Raise(moved); return; }
            Session s = Pick(); string id = s == null ? "" : Id(s); bool other = id != curId; cur = s; curId = id; Track t = null, old = Now; GlobalSystemMediaTransportControlsSessionMediaProperties p = null;
            if (s != null)
            {
                if (!other && old != null && (b & ~(Playback | Time)) == 0) t = old.Copy();   // paused or resumed: the song itself is known
                else
                {
                    p = await Wait(s.TryGetMediaPropertiesAsync());
                    if (p != null && !string.IsNullOrEmpty(p.Title)) { t = new Track { Title = p.Title, Artist = p.Artist ?? "", Album = p.AlbumTitle ?? "", AppId = id, App = NameOf(id) }; t.Key = id + "|" + t.Title + "|" + t.Artist; }
                }
            }
            if (t == null)
            {
                // Players are empty for a moment between songs: wait a little before calling it silence.
                if (old != null && empty++ < 3) { Later(500); return; } empty = 0; Follow(); Publish(null, s == null); return;
            }
            empty = 0; var i = s.GetPlaybackInfo(); if (i == null) return; var k = i.Controls;
            t.Playing = State(s) == 2; t.CanNext = k.IsNextEnabled; t.CanPrev = k.IsPreviousEnabled; t.CanSeek = k.IsPlaybackPositionEnabled; t.CanShuffle = k.IsShuffleEnabled; t.CanRepeat = k.IsRepeatEnabled;
            t.Shuffle = i.IsShuffleActive ?? false; t.Rate = i.PlaybackRate ?? 1; if (t.Rate <= 0 || t.Rate > 8) t.Rate = 1; var r = i.AutoRepeatMode; t.Repeat = r == null ? 0 : (int)r.Value; wish.Fix(t, Environment.TickCount);
            Clock(t, old, s); bool fresh = old == null || old.Key != t.Key; if (!fresh) { t.Art = old.Art; t.Small = old.Small; t.C1 = old.C1; t.C2 = old.C2; }
            if (p != null && p.Thumbnail != null && (fresh || t.Art == null || (b & Props) != 0))
            {
                var job = Fetch(p.Thumbnail); if (fresh) await Task.WhenAny(job, Task.Delay(300));   // usually ready in time, so title and cover arrive together
                if (job.IsCompleted) { if (job.Result != null) t.Wear(job.Result); } else Late(job, t.Key);
            }
            Publish(t, true); Follow();
        }
        static async void Later(int ms) { await Task.Delay(ms); Poke(Props); }
        static async void Late(Task<Cover> job, string key) { Cover c = await job; if (c == null || Now == null || Now.Key != key || ReferenceEquals(Now.Art, c.Art)) return; var t = Now.Copy(); t.Wear(c); Publish(t, true); }

        // The position as the player last told it, carried forward by our own clock. Some players repeat an old message: those keep running from where we were.
        static void Clock(Track t, Track old, Session s)
        {
            t.Stamp = Stopwatch.GetTimestamp(); bool same = old != null && old.Key == t.Key; double len = 0, pos = 0, age = 0; bool seen = false;
            try
            {
                var l = s.GetTimelineProperties(); if (l == null) { t.Duration = t.Base = 0; return; }
                seen = l.LastUpdatedTime == seenAt && l.Position == seenPos && l.EndTime == seenEnd; seenAt = l.LastUpdatedTime; seenPos = l.Position; seenEnd = l.EndTime;
                len = Math.Max(0, (l.EndTime - l.StartTime).TotalSeconds); pos = Math.Max(0, (l.Position - l.StartTime).TotalSeconds); age = (DateTimeOffset.Now - l.LastUpdatedTime).TotalSeconds; if (age < 0 || age > 86400) age = 0;
            }
            catch { return; }
            if (seen && same) { t.Duration = old.Duration; t.Base = old.Position; return; }
            if (seen && old != null && (age > 3 || pos > 8)) { t.Duration = t.Base = 0; return; }   // still the previous song's times
            t.Duration = len; t.Base = pos + (t.Playing ? age * t.Rate : 0);
        }

        static void Publish(Track t, bool settled)
        {
            Track o = Now; Now = t; Popped = Popped && t != null;
            if (t == null) { if (said == null && settled) said = ""; if (o == null) return; }
            else if (said == null) said = t.Key;   // was already there when Halo started
            else if (t.Playing && t.Key != said) { if ((DateTime.Now - skipped).TotalSeconds > 4) Way = 1; said = t.Key; Songs++; Popped = SongPopup.Offer(t); }
            else if (t.Same(o)) { Raise(moved); return; }
            Raise(Changed);
        }
        static void Raise(Action a) { if (a == null) return; foreach (Action x in a.GetInvocationList()) try { x(); } catch (Exception e) { if (errors++ < 5) Log.Write("media view: " + e); } }

        // ---- the cover: read once per song, on a thread of its own that ends right after
        static async Task<Cover> Fetch(Windows.Storage.Streams.IRandomAccessStreamReference f)
        {
            try
            {
                byte[] raw; using (var r = await Wait(f.OpenReadAsync())) using (var d = new Windows.Storage.Streams.DataReader(r))
                { if (r.Size == 0 || r.Size > 8000000) return null; await Wait(d.LoadAsync((uint)r.Size)); raw = new byte[d.UnconsumedBufferLength]; d.ReadBytes(raw); }
                ulong sum = 14695981039346656037; unchecked { foreach (byte x in raw) sum = (sum ^ x) * 1099511628211; } Cover c = last; if (c != null && c.Sum == sum) return c;
                var t = new TaskCompletionSource<Cover>();
                var th = new Thread(delegate()
                {
                    try { var v = Decode(raw); v.Sum = sum; t.TrySetResult(v); } catch { t.TrySetResult(null); }
                    finally { var me = Dispatcher.FromThread(Thread.CurrentThread); if (me != null) me.InvokeShutdown(); }
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Halo cover" };
                th.SetApartmentState(ApartmentState.STA); th.Start(); c = await t.Task; if (c != null) last = c; return c;
            }
            catch { return null; }
        }
        internal static Cover Decode(byte[] raw)
        {
            int w, h; using (var m = new MemoryStream(raw)) { var f = BitmapDecoder.Create(m, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0]; w = f.PixelWidth; h = f.PixelHeight; }
            var b = new BitmapImage(); using (var m = new MemoryStream(raw))
            { b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; if (w > h) b.DecodePixelHeight = Math.Min(200, h); else b.DecodePixelWidth = Math.Min(200, w); b.StreamSource = m; b.EndInit(); }
            b.Freeze(); double k = Math.Min(1, 40.0 / Math.Min(b.PixelWidth, b.PixelHeight)); var s = new CachedBitmap(new TransformedBitmap(b, new ScaleTransform(k, k)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); s.Freeze();
            var c = new Cover { Art = b, Small = s }; Tints.Read(b, out c.C1, out c.C2); return c;
        }

        // ---- buttons
        public static void Do(string a)
        {
            if (a == "shuffle" || a == "repeat") { Mode(a == "shuffle"); return; } if (a == "next" || a == "prev") { Way = a == "prev" ? -1 : 1; skipped = DateTime.Now; } Track n = Now; Run(delegate(Session s)
            {
                if (a == "play") return s.TryTogglePlayPauseAsync(); if (a == "next") return s.TrySkipNextAsync(); if (a == "prev") return s.TrySkipPreviousAsync();
                return null;
            });
        }
        static readonly Wish wish = new Wish();
        // Shuffle and repeat: shown at once, sent to the player, then read back a few times until it agrees.
        static async void Mode(bool shuffle)
        {
            Track n = Now; Session s = cur; if (App.Preview || n == null || s == null || !(shuffle ? n.CanShuffle : n.CanRepeat)) return;
            var t = n.Copy(); if (shuffle) { t.Shuffle = !n.Shuffle; wish.Shuffle(n.AppId, t.Shuffle, Environment.TickCount); } else { t.Repeat = Wish.Next(n.Repeat); wish.Repeat(n.AppId, t.Repeat, Environment.TickCount); } t.Base = n.Position; t.Stamp = Stopwatch.GetTimestamp(); Publish(t, true); bool ok = false;
            try { ok = await Wait(shuffle ? s.TryChangeShuffleActiveAsync(t.Shuffle) : s.TryChangeAutoRepeatModeAsync((Windows.Media.MediaPlaybackAutoRepeatMode)t.Repeat)); } catch (Exception e) { if (errors++ < 3) Log.Write("media key: " + e.GetType().Name); }
            if (!ok) { wish.Drop(); Poke(Playback); return; }   // refused: show what is really true
            foreach (int ms in new[] { 250, 700, 1700 }) { await Task.Delay(ms); Poke(Playback); }
        }
        public static void Seek(double seconds)
        {
            if (Now == null || !Now.CanSeek || Now.Duration <= 0) return; double to = Ui.Clamp(seconds, 0, Now.Duration); if (App.Preview) return;
            var t = Now.Copy(); t.Base = to; t.Stamp = Stopwatch.GetTimestamp(); Now = t; Raise(moved);   // move at once; the player confirms
            Run(s => s.TryChangePlaybackPositionAsync((long)(to * TimeSpan.TicksPerSecond)));
        }
        static async void Run(Func<Session, Windows.Foundation.IAsyncOperation<bool>> f)
        {
            if (App.Preview || cur == null) return;   // a preview never touches the player
            try { var op = f(cur); if (op == null) return; await Wait(op); await Task.Delay(400); Poke(Playback | Props); } catch (Exception e) { if (errors++ < 3) Log.Write("media key: " + e.Message); }
        }
        public static int Way = 1; static DateTime skipped;   // 1 = to the next song, -1 = back
        internal static bool Animate { get { return !App.Preview && Config.Now.AnimationMs > 0; } }
    }

    // ---- small parts shared by the bar, the card and the popup
    class Glide
    {
        public double X, V, Goal;
        public void Step(double t, double k, double z) { double c = 2 * z * Math.Sqrt(k); for (; t > 0; t -= 0.002) { double q = Math.Min(t, 0.002); V += (-k * (X - Goal) - c * V) * q; X += V * q; } }
        public bool Rest(double e) { return Math.Abs(X - Goal) < e && Math.Abs(V) < e * 20; }
        public void Snap() { X = Goal; V = 0; }
        public static double Pace { get { double p = Ui.Clamp(190.0 / Math.Max(60, Config.Now.AnimationMs), 0.5, 2); return p * p; } }
    }

    // A cover that turns over when the song changes: on edge it melts into a disc, and out of the disc comes the next cover. "Previous" turns the other way.
    class CoverBox : Grid
    {
        class Face { public readonly Rectangle R; public readonly ScaleTransform S = new ScaleTransform(); public readonly SkewTransform K = new SkewTransform(); public Face(double size, double r) { var g = new TransformGroup(); g.Children.Add(S); g.Children.Add(K); R = new Rectangle { RadiusX = r, RadiusY = r, RenderTransform = g, RenderTransformOrigin = new Point(0.5, 0.5) }; } }
        readonly Face old, now; readonly Border note; readonly double size, radius; ImageSource have, want; int turn; DispatcherTimer late; readonly ScaleTransform lift = new ScaleTransform();
        public CoverBox(double size, double radius)
        {
            this.size = size; this.radius = radius; Width = Height = size; VerticalAlignment = VerticalAlignment.Center; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); old = new Face(size, radius); now = new Face(size, radius);
            note = new Border { CornerRadius = new CornerRadius(radius), Background = Tints.Line(Tints.Alpha(Tints.A, 70), Tints.Alpha(Tints.B, 60), 45), Child = Ui.I("\uE8D6", size * (size < 30 ? 0.55 : 0.36)) }; Children.Add(note); Children.Add(old.R); Children.Add(now.R); RenderTransformOrigin = new Point(0.5, 0.5);
        }
        public void Set(ImageSource s, bool move)
        {
            if (ReferenceEquals(s, want)) return; want = s; if (late != null) late.Stop();
            if (s == null && move && have != null) { if (late == null) { late = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; late.Tick += delegate { late.Stop(); Swap(want, true); }; } late.Start(); return; }   // players send the title first; the old cover stays until the new one is there
            Swap(s, move);
        }
        void Swap(ImageSource s, bool move)
        {
            if (ReferenceEquals(s, have)) return; have = s; int me = ++turn, way = Media.Way; Brush b = null; if (s != null) { b = new ImageBrush(s) { Stretch = Stretch.UniformToFill }; b.Freeze(); } Brush was = now.R.Fill; now.R.Fill = b; note.BeginAnimation(OpacityProperty, null); note.Opacity = s == null ? 1 : 0;
            foreach (Face f in new[] { old, now }) { f.S.BeginAnimation(ScaleTransform.ScaleXProperty, null); f.K.BeginAnimation(SkewTransform.AngleYProperty, null); f.R.BeginAnimation(Rectangle.RadiusXProperty, null); f.R.BeginAnimation(Rectangle.RadiusYProperty, null); } old.R.Fill = move ? was : null; if (!move) return;
            const int half = 150, all = 600; double round = size / 2, lean = size < 30 ? 14 : 11; var a = Fx.Keys(new double[] { 1, 0, 0 }, new[] { 0, half, all }, null, Fx.In); a.Completed += delegate { if (me == turn) old.R.Fill = null; };
            old.S.BeginAnimation(ScaleTransform.ScaleXProperty, a); now.S.BeginAnimation(ScaleTransform.ScaleXProperty, Fx.Keys(new double[] { 0, 0, 1 }, new[] { 0, half, all }, null, null, SpringEase.One));
            old.K.BeginAnimation(SkewTransform.AngleYProperty, Fx.Keys(new[] { 0, lean * way, lean * way }, new[] { 0, half, all }, null, Fx.In)); now.K.BeginAnimation(SkewTransform.AngleYProperty, Fx.Keys(new[] { -lean * way, -lean * way, 0 }, new[] { 0, half, all }, null, null, SpringEase.One));
            foreach (Face f in new[] { old, now }) foreach (var p in new[] { Rectangle.RadiusXProperty, Rectangle.RadiusYProperty }) f.R.BeginAnimation(p, Fx.Keys(new[] { radius, round, round, radius }, new[] { 0, half, half + 60, all - 90 }, null, Fx.In, null, Fx.Out));
            if (s == null) { note.BeginAnimation(OpacityProperty, Fx.Keys(new double[] { 0, 0, 1 }, new[] { 0, half, all }, null, null, Fx.Out)); }
        }
        public void Lift(bool on) { if (RenderTransform != lift) RenderTransform = lift; double to = on ? 1.05 : 1; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) if (Media.Animate) lift.BeginAnimation(p, Ui.Ease(to, 220)); else { lift.BeginAnimation(p, null); lift.SetValue(p, to); } }
    }

    // One line of text; a new text glides in from the side you skip to while the old one makes way.
    class Roller : Grid
    {
        TextBlock a, b; string now, hint; readonly bool tip; public int Wait; readonly Letters fly = new Letters();
        public Roller(double size, Brush c, bool bold, double max, bool tip) { this.tip = tip; ClipToBounds = true; a = Make(size, c, bold, max); b = Make(size, c, bold, max); b.Opacity = 0; Children.Add(b); Children.Add(a); Children.Add(fly); VerticalAlignment = VerticalAlignment.Center; HorizontalAlignment = HorizontalAlignment.Left; }
        static TextBlock Make(double size, Brush c, bool bold, double max) { var t = Ui.T("", size, c, bold); t.MaxWidth = max; t.RenderTransform = new TranslateTransform(); t.HorizontalAlignment = HorizontalAlignment.Left; return t; }
        public string Text { get { return now ?? ""; } }
        public void Set(string s, string dim, bool move)
        {
            string k = s + "\n" + dim; if (k == now) return; now = k; fly.Stop(); TextBlock n = move ? b : a; n.Inlines.Clear(); n.Inlines.Add(new Run(s)); if (!string.IsNullOrEmpty(dim)) n.Inlines.Add(new Run("  \u00B7  " + dim) { Foreground = Ui.Dim, FontWeight = FontWeights.Normal });
            if (tip) { n.Measure(new Size(double.PositiveInfinity, 100)); double had = n.MaxWidth; n.MaxWidth = double.PositiveInfinity; n.Measure(new Size(double.PositiveInfinity, 100)); ToolTip = n.DesiredSize.Width > had + 1 ? s + (hint == null ? "" : "\n" + hint) : hint; n.MaxWidth = had; }
            if (!move) { a.Opacity = 1; b.Opacity = 0; return; }
            TextBlock o = a; a = b; b = o; a.Opacity = 1; b.Opacity = 0; double far = 26 * Media.Way; Ui.Fade(b, 1, 0, 0, 130); b.RenderTransform.BeginAnimation(TranslateTransform.XProperty, Ui.From(0, -far * 0.7, 0, 220)); a.RenderTransform.BeginAnimation(TranslateTransform.XProperty, null); a.BeginAnimation(OpacityProperty, null);
            if (Math.Abs(a.MaxWidth) < 5000) { TextBlock land = a; string more = string.IsNullOrEmpty(dim) ? "" : "  \u00B7  " + dim; a.Opacity = 0; if (fly.Play(s + more, s.Length, a.FontSize, a.Foreground, a.FontWeight, a.MaxWidth, Media.Way, 60 + Wait, delegate { if (land == a) a.Opacity = 1; })) return; a.Opacity = 1; }
            Ui.Fade(a, 0, 1, Wait, 190);
            a.RenderTransform.BeginAnimation(TranslateTransform.XProperty, Ui.Spring(far, 0, Wait * 2 / 5, 420));
        }
        // The words are a link: they underline under the mouse and open something.
        public void Link(string hint, Action open)
        {
            this.hint = hint; ToolTip = hint; Background = Ui.Clear; Cursor = Cursors.Hand; MouseEnter += delegate { a.TextDecorations = TextDecorations.Underline; }; MouseLeave += delegate { a.TextDecorations = b.TextDecorations = null; };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; open(); };
        }
        public double Wide { get { a.Measure(new Size(double.PositiveInfinity, 100)); return Math.Ceiling(a.DesiredSize.Width); } }
    }

    static class Clocks
    {
        public static string Time(double s) { int t = (int)Math.Max(0, s); return t >= 3600 ? t / 3600 + ":" + (t / 60 % 60).ToString("00") + ":" + (t % 60).ToString("00") : t / 60 + ":" + (t % 60).ToString("00"); }
        public static Border Key(string icon, double size, double w, double h, string act, string tip) { var b = Ui.Button(Ui.I(icon, size), delegate { Media.Do(act); }, tip); b.Padding = new Thickness(0); b.Width = w; b.Height = h; return b; }
        public static void Can(Border b, bool yes) { b.Opacity = yes ? 1 : 0.3; b.IsHitTestVisible = yes; }
        public static void To(UIElement e, double o, int ms) { if (Media.Animate) e.BeginAnimation(UIElement.OpacityProperty, Ui.Ease(o, ms)); else { e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = o; } }
    }

    // The date pill in the middle of the bar. While music plays it carries the cover; a new song unfolds it to show the title for a moment.
    // The element itself never changes size: a rounded clip and a few transforms on one spring do all the moving, so nothing else in the bar is laid out again.
    public class Island : Border
    {
        const double TextAt = 29; readonly double High = Feel.Tall ? 34 : 24; readonly bool flat = Feel.Flat; readonly double max; readonly Grid stage = new Grid(); readonly RectangleGeometry shape; readonly TextBlock clock = Ui.T("", 13, null, true); readonly Border glow;
        readonly CoverBox pic = new CoverBox(18, 9); readonly Roller title; readonly Beats beats = new Beats(); readonly Grid picBox = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }, beatsBox = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center }; readonly SolidColorBrush back = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
        readonly TranslateTransform picAt = new TranslateTransform(), clockAt = new TranslateTransform(), titleAt = new TranslateTransform(), beatsAt = new TranslateTransform(); readonly ScaleTransform picSize = new ScaleTransform();
        readonly Glide wide = new Glide(), say = new Glide(), song = new Glide(); readonly DispatcherTimer hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3500) }, quiet = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        double clockWide; int minute = -1, seen; bool moving; long last; internal bool Manual;   // Manual: a preview steps the springs itself
        public Island(Bar b)
        {
            max = b.M.Full.W / b.M.Scale >= 1500 ? 460 : 320; title = new Roller(12.5, null, true, max - TextAt - 38, false); seen = Media.Songs;
            Width = max; Height = High; HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Center; shape = new RectangleGeometry(new Rect(max / 2 - 40, 0, 80, High), 12, 12);
            glow = new Border { Opacity = 0, IsHitTestVisible = false }; pic.HorizontalAlignment = clock.HorizontalAlignment = HorizontalAlignment.Left; clock.TextTrimming = TextTrimming.None;
            picBox.Children.Add(pic); picBox.RenderTransformOrigin = new Point(0.5, 0.5); picBox.RenderTransform = new TransformGroup { Children = { picSize, picAt } }; clock.RenderTransform = clockAt; title.RenderTransform = titleAt; beatsBox.Children.Add(beats); beatsBox.RenderTransform = beatsAt; beats.Tint(Tints.A, Tints.B);
            back.Color = Look; if (Feel.Tall) { clock.FontSize = 12; clock.FontWeight = FontWeights.Normal; clock.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; clock.LineHeight = 16; clock.TextAlignment = TextAlignment.Right; } stage.Background = back; stage.Clip = shape; stage.Children.Add(glow); stage.Children.Add(clock); stage.Children.Add(title); stage.Children.Add(picBox); stage.Children.Add(beatsBox); Child = stage;
            stage.MouseEnter += delegate { hot = true; Paint(110); }; stage.MouseLeave += delegate { hot = false; Paint(190); Near(false); };
            stage.MouseMove += delegate(object s, MouseEventArgs e) { Near(OnSong(e.GetPosition(stage).X)); }; ToolTipService.SetInitialShowDelay(stage, 700);
            stage.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (OnSong(e.GetPosition(stage).X)) { SongPopup.Dismiss(); SongLink.Player(Media.Now); return; } SongPopup.Dismiss(); Panels.Calendar(b); };
            hold.Tick += delegate { hold.Stop(); say.Goal = 0; Go(); }; quiet.Tick += delegate { quiet.Stop(); song.Goal = 0; Go(); };
            IsVisibleChanged += delegate { if (!IsVisible) Settle(); };
        }
        // Two places in one pill: the song (cover, title and bars) opens the player; the date and time open the card.
        internal Point? ClockAt() { try { return clock.IsVisible ? (Point?)clock.PointToScreen(new Point(clock.ActualWidth / 2, clock.ActualHeight / 2)) : null; } catch (InvalidOperationException) { return null; } }
        internal Point? Centre() { try { return IsVisible && ActualWidth > 0 ? (Point?)PointToScreen(new Point(ActualWidth / 2, ActualHeight / 2)) : null; } catch (InvalidOperationException) { return null; } }
        // The pill as one with the words under it (LyricDrop): then it has their solid colour. o: 0 by itself, 1 joined.
        bool hot; double joined; Color Look { get { return hot ? flat ? Color.FromArgb(34, 255, 255, 255) : Color.FromArgb(190, 24, 26, 34) : flat ? Color.FromArgb(0, 0, 0, 0) : Color.FromArgb(150, 0, 0, 0); } } void Paint(int ms) { if (joined <= 0) back.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Look, Ui.Ms(ms))); }
        internal void Merge(double o) { if (o == joined) return; joined = o; if (o <= 0) { Paint(160); return; } Color a = Look, g = LyricDrop.Ground; back.BeginAnimation(SolidColorBrush.ColorProperty, null); back.Color = Color.FromArgb((byte)(a.A + (255 - a.A) * o), (byte)(a.R + (g.R - a.R) * o), (byte)(a.G + (g.G - a.G) * o), (byte)(a.B + (g.B - a.B) * o)); }
        internal RECT? Place() { try { if (!IsVisible || ActualWidth <= 0) return null; Rect q = shape.Rect; double at = (ActualWidth - max) / 2; Point p = PointToScreen(new Point(at + q.X, 0)), e = PointToScreen(new Point(at + q.Right, High)); return new RECT((int)Math.Round(p.X), (int)Math.Round(p.Y), (int)Math.Round(e.X), (int)Math.Round(e.Y)); } catch (InvalidOperationException) { return null; } }
        internal double Pill { get { return wide.Goal; } }
        internal bool OnSong(double x) { if (song.Goal <= 0 || Media.Now == null && !App.Preview) return false; if (say.Goal > 0) return true; double l = (max - wide.Goal) / 2; return x < l + TextAt - 2 || x > l + wide.Goal - 32; }
        bool near; void Near(bool on) { if (on == near) return; near = on; pic.Lift(on); stage.Cursor = on ? Cursors.Hand : null; stage.ToolTip = on && Media.Now != null ? "Open " + Media.Now.App : null; }
        public void Tick()   // every second
        {
            DateTime n = DateTime.Now; int m = n.DayOfYear * 1440 + n.Hour * 60 + n.Minute; if (!moving && song.Goal > 0 && !App.Preview) beats.Settle(true); if (m == minute) return; minute = m; clock.Text = Feel.Time(n, Parts.On("date")); clock.Measure(new Size(1000, 100)); clockWide = Math.Ceiling(clock.DesiredSize.Width); Go();
        }
        internal void Choose() { minute = -1; Tick(); Song(); }   // a part was switched on or off
        public void Song() { Show(Media.Now, Media.Songs != seen, Media.Popped); seen = Media.Songs; }   // Media.Changed
        internal void Show(Track t, bool fresh, bool popped)
        {
            if (!Parts.On("song")) t = null; beatsBox.Visibility = Parts.On("beats") ? Visibility.Visible : Visibility.Collapsed; bool move = IsVisible && Media.Animate, on = t != null && t.Playing;
            if (t != null) { pic.Set(t.Small, move && song.Goal > 0); beats.Tint(t.C1, t.C2); }
            beats.Set(on && Parts.On("beats"), move); if (on) { quiet.Stop(); song.Goal = 1; } else if (t == null) { quiet.Stop(); song.Goal = 0; } else if (song.Goal > 0 && !quiet.IsEnabled) if (App.Preview) song.Goal = 0; else quiet.Start();   // a short pause keeps the cover
            if (t != null) Meter.Song(t.AppId); if (t != null && (say.Goal > 0 || fresh)) glow.Background = Tints.Line(Tints.Alpha(t.C1, 72), Tints.Alpha(t.C2, 20), 0);
            if (t == null || fresh && popped) { hold.Stop(); say.Goal = 0; }
            else if (fresh && on && (IsVisible || App.Preview))
            {
                title.Set(t.Title, t.Artist, move && say.X > 0.35); say.Goal = 1; hold.Stop(); if (!App.Preview) hold.Start();
            }
            Go();
        }
        public void Stop() { beats.Hush(); Settle(); }   // the bar closes
        void Settle() { hold.Stop(); if (quiet.IsEnabled) { quiet.Stop(); song.Goal = 0; } say.Goal = 0; Halt(); Aim(); Snap(); }

        void Aim() { double w = say.Goal > 0 ? Math.Min(max, TextAt + title.Wide + 38) : song.Goal > 0 ? TextAt + clockWide + (beatsBox.Visibility == Visibility.Visible ? 36 : 14) : clockWide + 28; wide.Goal = Math.Ceiling(w / 2) * 2; }   // even, so the text rests on whole pixels
        void Snap() { wide.Snap(); say.Snap(); song.Snap(); Put(); Rest(); }
        // Once the pill has been laid out in its new place, the bars may leave it to their own small window.
        void Rest() { if (App.Preview || song.Goal <= 0) return; Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { if (!moving) beats.Settle(true); })); }
        void Go()
        {
            Aim(); if (Manual) return; if (wide.X == wide.Goal && say.X == say.Goal && song.X == song.Goal) return;
            if (!IsVisible || !Media.Animate || wide.X == 0) { Halt(); Snap(); return; }
            if (!moving) { moving = true; beats.Settle(false); last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        }
        void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; }
        void Frame(object s, EventArgs e)
        {
            long n = Stopwatch.GetTimestamp(); double t = Math.Min(0.05, (n - last) / (double)Stopwatch.Frequency); if (t < 0.002) return; last = n;
            if (Step(t)) { Halt(); Snap(); } else Put();
        }
        bool Step(double t)   // opening: the pill leads and the words follow; closing: the words leave first
        {
            double p = Glide.Pace; bool open = say.Goal > 0; wide.Step(t, (open ? 330 : 170) * p, open ? 0.8 : 0.95); say.Step(t, (open ? 170 : 620) * p, 1); song.Step(t, 260 * p, 0.9);
            return wide.Rest(0.3) && say.Rest(0.004) && song.Rest(0.004);
        }
        void Put()
        {
            double w = Math.Min(max, wide.X), l = (max - w) / 2, a = Ui.Clamp(say.X, 0, 1), m = Ui.Clamp(song.X, 0, 1); shape.Rect = new Rect(l, 0, Math.Max(24, w), High);
            picAt.X = l + 3; pic.Opacity = m; picSize.ScaleX = picSize.ScaleY = 0.5 + 0.5 * m; beatsAt.X = l + w - 27; beatsBox.Opacity = m;
            clockAt.X = l + 14 + (TextAt - 14) * m; clockAt.Y = -9 * a; clock.Opacity = Ui.Clamp(1 - a * 2.4, 0, 1); titleAt.X = l + TextAt; titleAt.Y = 9 * (1 - a); title.Opacity = Ui.Clamp((a - 0.45) / 0.45, 0, 1); glow.Opacity = a;
        }
        internal void Sim(int ms) { Aim(); for (int i = 0; i < ms; i += 5) Step(0.005); Put(); }   // preview: the picture after so many milliseconds
        internal void Back() { say.Goal = 0; }
    }

    // The player at the top of the calendar panel. Null when no music program has a song, so the panel stays a plain calendar.
    public static class MusicCard
    {
        public static FrameworkElement Make() { return Media.Now == null ? null : new Player(Media.Now); }
        internal static FrameworkElement Of(Track t) { return new Player(t); }

        class Player : Border
        {
            const double Inner = 270, Words = 168; readonly CoverBox pic = new CoverBox(88, 10); readonly Roller title = new Roller(15, null, true, Words, true), artist = new Roller(13, null, false, Words, true), album = new Roller(12, Ui.Dim, false, Words, true);
            readonly TextBlock app = Ui.T("", 11.5, Ui.Dim, false), at = Ui.T("", 11.5, Ui.Dim, false), end = Ui.T("", 11.5, Ui.Dim, false), glyph, shufI, repI; readonly Border prev, play, next, shuf, rep, fill, knob, dj; readonly Flow flow = new Flow(11); readonly Grid seek, times; readonly MusicBar volume = new MusicBar(delegate { if (Flyout.Open != null) Flyout.Open.Refit(); }) { Margin = new Thickness(0, 6, 0, -4) }; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            Track n; bool live, drag; double wish;
            public Player(Track t)
            {
                Width = 294; dj = DjButton.Make(() => n); dj.Margin = new Thickness(6, 0, 0, 0); var fold = new LyricFold(); var lyric = LyricButton.Make(fold); lyric.Margin = new Thickness(5, 0, 0, 0); if (!Parts.On("dj")) dj.Visibility = Visibility.Collapsed; app.TextTrimming = TextTrimming.CharacterEllipsis; app.MaxWidth = Parts.On("dj") ? 50 : 102; CornerRadius = new CornerRadius(11); Margin = new Thickness(0, 0, 0, 10);
                var words = Ui.Col(title, artist.At(0, 1, 0, 0), album.At(0, 1, 0, 0), Ui.Row(app, dj, lyric).At(0, 4, 0, 0));
                title.Link("Open the song", () => SongLink.Go(n, "song")); artist.Link("Open the artist", () => SongLink.Go(n, "artist")); album.Link("Open the album", () => SongLink.Go(n, "album"));
                pic.Cursor = Cursors.Hand; pic.ToolTip = "Open the album"; pic.MouseEnter += delegate { pic.Lift(true); }; pic.MouseLeave += delegate { pic.Lift(false); }; pic.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; SongLink.Go(n, "album"); }; words.VerticalAlignment = VerticalAlignment.Center; var top = Ui.Row(pic, words.At(14, 0, 0, 0));
                fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Width = 0 };
                knob = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, RenderTransform = new TranslateTransform() };
                seek = new Grid { Height = 18, Width = Inner, Background = Ui.Clear, Margin = new Thickness(0, 10, 0, 0) }; seek.Children.Add(new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.Hover, VerticalAlignment = VerticalAlignment.Center }); seek.Children.Add(fill); seek.Children.Add(knob);
                times = new Grid { Width = Inner }; at.HorizontalAlignment = HorizontalAlignment.Left; end.HorizontalAlignment = HorizontalAlignment.Right; times.Children.Add(at); times.Children.Add(end);
                shuf = Clocks.Key("\uE8B1", 14, 34, 32, "shuffle", "Shuffle"); prev = Clocks.Key("\uE892", 16, 38, 32, "prev", "Previous"); next = Clocks.Key("\uE893", 16, 38, 32, "next", "Next"); rep = Clocks.Key("\uE8EE", 14, 34, 32, "repeat", "Repeat"); shufI = (TextBlock)shuf.Child; repI = (TextBlock)rep.Child;
                glyph = Ui.I("\uE768", 15); glyph.Foreground = Ui.B(255, 18, 20, 28); play = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = Ui.White, Child = glyph, ToolTip = "Play or pause", Margin = new Thickness(12, 0, 12, 0) };
                play.MouseEnter += delegate { play.Background = Brushes.White; }; play.MouseLeave += delegate { play.Background = Ui.White; }; play.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Media.Do("play"); };
                var keys = Ui.Row(shuf, prev, play, next, rep); keys.HorizontalAlignment = HorizontalAlignment.Center; var all = new Grid(); all.Children.Add(flow); all.Children.Add(Ui.Col(top, fold, seek, times, keys, volume, new LyricNote()).At(12, 12, 12, 12)); Child = all;
                seek.MouseEnter += delegate { if (n != null && n.CanSeek) Clocks.To(knob, 1, 120); }; seek.MouseLeave += delegate { if (!drag) Clocks.To(knob, 0, 180); };
                seek.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (n == null || !n.CanSeek || n.Duration <= 0) return; drag = seek.CaptureMouse(); Drag(e); };
                seek.MouseMove += delegate(object s, MouseEventArgs e) { if (drag) Drag(e); };
                seek.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!drag) return; drag = false; seek.ReleaseMouseCapture(); if (!seek.IsMouseOver) Clocks.To(knob, 0, 180); Media.Seek(wish); };
                seek.LostMouseCapture += delegate { if (drag) { drag = false; Clocks.To(knob, 0, 180); Time(); } };
                tick.Tick += delegate { if (PresentationSource.FromVisual(this) == null) Off(); else Time(); }; Loaded += delegate { On(); }; Unloaded += delegate { Off(); }; Draw(t, false);
            }
            void On() { if (live) return; live = true; Media.Changed += Song; Media.Moved += Moved; Song(); }
            void Off() { if (!live) return; live = false; tick.Stop(); Media.Changed -= Song; Media.Moved -= Moved; }
            void Song() { Draw(Media.Now, IsVisible && Media.Animate); }
            void Moved() { if (Media.Now != null) { n = Media.Now; Time(); } }
            void Drag(MouseEventArgs e) { if (n == null) return; wish = Ui.Clamp(e.GetPosition(seek).X / Inner, 0, 1) * n.Duration; Time(); }
            void Draw(Track t, bool move)
            {
                Track old = n; n = t; bool some = t != null; volume.For(t); Clocks.Can(play, some); Clocks.Can(prev, some && t.CanPrev); Clocks.Can(next, some && t.CanNext); if (live && some && t.Playing) tick.Start(); else tick.Stop();
                if (!some) { title.Set("Nothing playing", "", move); artist.Set("", "", false); album.Set("", "", false); app.Text = ""; app.Visibility = artist.Visibility = album.Visibility = Visibility.Collapsed; pic.Set(null, move); glyph.Text = "\uE768"; Background = Ui.Faint; shuf.Visibility = rep.Visibility = Visibility.Hidden; dj.Visibility = Visibility.Collapsed; Time(); return; }
                dj.Visibility = SongLink.Spotify(t) ? Visibility.Visible : Visibility.Collapsed; app.MaxWidth = 104; if (move && old != null && old.Key != t.Key) flow.Play(t.C1, t.C2, new Point(56, 56));
                title.Set(t.Title, "", move); artist.Set(t.Artist, "", move); album.Set(t.Album, "", move); album.Visibility = t.Album == "" ? Visibility.Collapsed : Visibility.Visible; artist.Visibility = t.Artist == "" ? Visibility.Collapsed : Visibility.Visible; app.Text = t.App; app.Visibility = Visibility.Visible; pic.Set(t.Art, move); glyph.Text = t.Playing ? "\uE769" : "\uE768";
                if (old == null || old.C1 != t.C1 || old.C2 != t.C2 || fill.Background == null) { Background = Tints.Line(Tints.Alpha(t.C1, 52), Tints.Alpha(t.C2, 20), 50); fill.Background = Tints.Line(t.C1, t.C2, 0); }
                shuf.Visibility = t.CanShuffle ? Visibility.Visible : Visibility.Hidden; rep.Visibility = t.CanRepeat ? Visibility.Visible : Visibility.Hidden; Brush hot = Tints.Flat(t.C1); shufI.Foreground = t.Shuffle ? hot : Ui.Dim; repI.Foreground = t.Repeat > 0 ? hot : Ui.Dim; repI.Text = t.Repeat == 1 ? "\uE8ED" : "\uE8EE"; Lit(shuf, t.Shuffle, t.C1, "Shuffle: " + (t.Shuffle ? "on" : "off")); Lit(rep, t.Repeat > 0, t.C1, t.Repeat == 0 ? "Repeat: off" : t.Repeat == 1 ? "Repeat: this song" : "Repeat: the whole list"); Time();
            }
            static void Lit(Border b, bool on, Color c, string tip) { b.CornerRadius = new CornerRadius(16); b.BorderThickness = new Thickness(1); b.BorderBrush = on ? Tints.Flat(Tints.Alpha(c, 110)) : Brushes.Transparent; b.ToolTip = tip; }   // a ring around what is on
            void Time()
            {
                bool know = n != null && n.Duration > 0; seek.Opacity = times.Opacity = know ? 1 : 0; seek.Cursor = know && n.CanSeek ? Cursors.Hand : null; double p = drag ? wish : know ? n.Position : 0, w = know ? Math.Round(p / n.Duration * Inner, 1) : 0;
                if (Math.Abs(fill.Width - w) > 0.4) fill.Width = w; ((TranslateTransform)knob.RenderTransform).X = Ui.Clamp(w - 6, 0, Inner - 12); string a = Clocks.Time(p), b = know ? Clocks.Time(n.Duration) : ""; if (at.Text != a) at.Text = a; if (end.Text != b) end.Text = b;
            }
        }
    }

    // A small glass card at the top that announces a new song. It never takes the focus; over a game or a full screen window it lets every click through.
    public class SongPopup : GlassWindow
    {
        const double W = 348, Tall = 96, Words = 238; static SongPopup it; public static bool Up { get { return it != null && it.shown; } }
        readonly CoverBox pic = new CoverBox(72, 9); readonly Roller title = new Roller(15, null, true, Words, false), artist = new Roller(13, Ui.B(200, 255, 255, 255), false, Words, false); readonly TextBlock app = Ui.T("", 11.5, Ui.Dim, false), glyph; readonly Flow flow = new Flow(8); readonly Border light, glow, prev, play, next, fill; readonly StackPanel keys; internal readonly Grid Body = new Grid();
        readonly DispatcherTimer hold = new DispatcherTimer(), tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; readonly Glide y = new Glide(), kick = new Glide(); readonly ScaleTransform grow = new ScaleTransform(1, 1); bool shown, leaving, moving, closed; long last; Track n;

        // True when the card takes this song, so the bar stays calm.
        public static bool Offer(Track t)
        {
            try
            {
                if (App.Preview || App.Leaving || App.Tiler == null || App.Tiler.Mons.Count == 0) return false; Mon m = App.Tiler.Mons.Find(x => x.Primary) ?? App.Tiler.Mons[0];
                if (!Config.Now.SongPopup || Flyout.Open != null || StartMenu.IsOpen || Front(m) == 3) { if (it != null) it.Away(); return false; }
                if (it != null && (it.M.Handle != m.Handle || it.M.Scale != m.Scale || !it.M.Full.Same(m.Full))) { it.Close(); it = null; }
                if (it == null) it = new SongPopup(m); it.Through(Front(m)); it.Say(t); return true;
            }
            catch (Exception e) { Log.Write("song card: " + e); return false; }
        }
        // What is in front of this screen. 0: normal windows, also maximised ones; 1: a game in a window; 2: something covers the whole screen; 3: leave it alone.
        [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        internal static int Judge(int windows, bool full, bool game, bool allowed)   // windows: 3 = a game owns the screen exclusively, 4 = presentation
        {
            if (windows == 3 || windows == 4) return 3; if (!full && !game) return 0; return !allowed ? 3 : full ? 2 : 1;
        }
        internal static bool Owned() { int s; return SHQueryUserNotificationState(out s) == 0 && (s == 3 || s == 4); }
        static int Front(Mon m)
        {
            Tiler t = App.Tiler; int s; if (SHQueryUserNotificationState(out s) != 0) s = 5; bool full = t.Playing() || t.FullscreenOn(m), game = false; IntPtr h = N.GetForegroundWindow();
            if (!full && h != IntPtr.Zero) { Win w = t.Find(h); string exe = w != null ? w.Exe : "", path, id; if (exe == "") { N.Process(N.Pid(h), out path, out id); if (path != "") exe = Path.GetFileNameWithoutExtension(path); } game = exe != "" && Config.Now.NeverTile.Exists(x => string.Equals(x, exe, StringComparison.OrdinalIgnoreCase)); }
            return Judge(s, full, game, Config.Now.SongInGames);
        }
        int front, mid; static bool Low { get { return Bar.Low && Parts.On("bar"); } } int Top { get { int d = Px(front == 2 ? 16 : Config.Now.BarHeight + 12); return Low ? M.Full.B - d - Px(Tall) : M.Full.T + d; } }
        // What the card takes of the lower edge, so that notifications stand above it.
        internal static int Takes(Mon m) { return it != null && it.shown && !it.leaving && Low && it.M.Handle == m.Handle ? it.Px(Tall + 10) : 0; }
        // Over a game every click goes straight through to it. Only our own window changes; the game is never touched.
        void Through(int f) { front = f; if (H == IntPtr.Zero) return; long ex = N.GetLong(H, -20).ToInt64(), to = f > 0 ? ex | 0x20 : ex & ~0x20L; if (to != ex) N.SetLong(H, -20, new IntPtr(to)); }

        internal SongPopup(Mon m) : base(m)
        {
            Shade = 0xCC1C1614; Title = "Halo song"; light = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(8) }; glow = new Border { IsHitTestVisible = false, CornerRadius = new CornerRadius(8) }; artist.Wait = 90; Body.RenderTransformOrigin = new Point(0.5, 0.5); var rim = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
            prev = Clocks.Key("\uE892", 13, 32, 24, "prev", null); play = Clocks.Key("\uE769", 14, 32, 24, "play", null); next = Clocks.Key("\uE893", 13, 32, 24, "next", null); glyph = (TextBlock)play.Child; keys = Ui.Row(prev, play, next).At(-9, 0, 0, 0); keys.Opacity = 0; keys.IsHitTestVisible = false; app.HorizontalAlignment = HorizontalAlignment.Left;
            var low = new Grid { Height = 24, Margin = new Thickness(0, 1, 0, 1) }; low.Children.Add(app); low.Children.Add(keys); fill = new Border { Height = 2, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            var line = new Grid { Height = 2, Width = Words }; line.Children.Add(new Border { CornerRadius = new CornerRadius(1), Background = Ui.Hover }); line.Children.Add(fill);
            var words = Ui.Col(title, artist, low, line); words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(14, 0, 0, 0); var row = Ui.Row(pic, words); row.Margin = new Thickness(12, 0, 12, 0);
            Body.Width = W; Body.Height = Tall; Body.Background = Ui.Clear; Body.Children.Add(glow); Body.Children.Add(light); Body.Children.Add(flow); Body.Children.Add(rim); Body.Children.Add(row); row.RenderTransform = grow; row.RenderTransformOrigin = new Point(0.5, 0.5); Content = Body;
            hold.Tick += delegate { hold.Stop(); if (!IsMouseOver) Away(); }; tick.Tick += delegate { if (Flyout.Open != null) Away(); else Time(); };
            MouseEnter += delegate { if (leaving) return; hold.Stop(); Hover(true); }; MouseLeave += delegate { Hover(false); if (shown && !leaving) Wait(1300); }; MouseLeftButtonUp += delegate { Away(); };
            title.Link("Open the song", () => Open("song")); artist.Link("Open the artist", () => Open("artist")); pic.Cursor = Cursors.Hand; pic.ToolTip = "Open the album"; pic.MouseEnter += delegate { pic.Lift(true); }; pic.MouseLeave += delegate { pic.Lift(false); }; pic.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Open("album"); };
        }
        void Open(string what) { Track t = n; Away(); SongLink.Go(t, what); }
        void Hover(bool on) { keys.IsHitTestVisible = on; Clocks.To(keys, on ? 1 : 0, 160); Clocks.To(app, on ? 0 : 1, 160); }
        void Wait(int ms) { hold.Stop(); hold.Interval = TimeSpan.FromMilliseconds(ms); hold.Start(); }
        internal void Skip(Track t) { Draw(t, true); }
        internal void Pose(Track t, bool hover) { Draw(t, false); Hover(hover); }
        void Draw(Track t, bool move)
        {
            Track old = n; n = t; if (move && old != null && old.Key != t.Key) { if (!App.Preview) { kick.V += Media.Way * Px(300); Go(); } flow.Play(t.C1, t.C2, new Point(48, Tall / 2)); } title.Set(t.Title, "", move); artist.Set(t.Artist, "", move); artist.Visibility = t.Artist == "" ? Visibility.Collapsed : Visibility.Visible; app.Text = t.App; pic.Set(t.Art, move); glyph.Text = t.Playing ? "\uE769" : "\uE768"; Clocks.Can(prev, t.CanPrev); Clocks.Can(next, t.CanNext);
            if (old == null || old.C1 != t.C1 || old.C2 != t.C2 || fill.Background == null)
            {
                fill.Background = Tints.Line(t.C1, t.C2, 0); var g = new RadialGradientBrush { Center = new Point(0.14, 0.5), GradientOrigin = new Point(0.14, 0.5), RadiusX = 0.75, RadiusY = 1.7 };
                g.GradientStops.Add(new GradientStop(Tints.Alpha(t.C1, 82), 0)); g.GradientStops.Add(new GradientStop(Tints.Alpha(t.C2, 30), 0.55)); g.GradientStops.Add(new GradientStop(Tints.Alpha(t.C2, 0), 1)); g.Freeze(); glow.Background = move ? light.Background : null; light.Background = g; if (move) { Ui.Fade(light, 0, 1, 0, 620); Ui.Fade(glow, 1, 0, 0, 620); }
            }
            Time();
        }
        void Time() { double w = n == null || n.Duration <= 0 ? 0 : Math.Round(n.Position / n.Duration * Words, 1), was = fill.Width; if (Math.Abs(was - w) <= 0.4) return; fill.Width = w; if (shown && Media.Animate && Math.Abs(was - w) > 6) fill.BeginAnimation(WidthProperty, Ui.From(was, w, 0, 460)); }

        void Say(Track t)
        {
            bool still = !Media.Animate; Draw(t, shown && !still); if (!IsMouseOver || !shown) Wait(4000 + (still ? 0 : 200)); if (shown && !leaving) return;
            double from = shown ? Alpha / 255.0 : 0; bool first = !shown; shown = true; leaving = false; IsHitTestVisible = true; Bar at = App.BarOf(M); mid = at == null ? (M.Full.L + M.Full.R) / 2 : at.Middle; Toast.Again(); y.Goal = Top; if (first || still) { y.X = still ? y.Goal : y.Goal + (Low ? Px(24) : -Px(24)); y.V = 0; kick.Snap(); if (!still) foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) grow.BeginAnimation(p, Ui.Spring(0.93, 1, 0, 420)); }
            if (first) { if (H != IntPtr.Zero) Put(); Show(); Through(front); Media.Changed += Song; Media.Moved += Moved; App.Tiler.FocusChanged += Focused; tick.Start(); Hover(false); }
            Fade(from, 1, 120, null); Put(); if (!still) Go();
        }
        void Away()
        {
            if (!shown || leaving) return; leaving = true; Toast.Again(); hold.Stop(); IsHitTestVisible = false; if (Media.Animate) { y.Goal = Top + (Low ? Px(10) : -Px(10)); Go(); }
            Fade(Alpha / 255.0, 0, 150, delegate { if (leaving) Gone(); });
        }
        void Gone()   // hidden: nothing runs, nothing is kept but the empty window
        {
            if (!shown) return; shown = leaving = false; Halt(); hold.Stop(); tick.Stop(); Media.Changed -= Song; Media.Moved -= Moved; App.Tiler.FocusChanged -= Focused; if (!closed) Hide(); pic.Set(null, false); n = null;
        }
        void Song() { Track t = Media.Now; if (t == null) Away(); else if (!leaving) Draw(t, Media.Animate); }
        void Moved() { if (Media.Now != null) { n = Media.Now; Time(); } }
        void Focused() { if (!shown || leaving) return; int f = Front(M); if (f == 3) { Away(); return; } if (f == front) return; Through(f); if (f > 0) Hover(false); y.Goal = Top; Go(); }
        public static void Dismiss() { if (it != null) it.Away(); }   // a panel opens in its place
        protected override void OnClosed(EventArgs e) { closed = true; Gone(); if (it == this) it = null; base.OnClosed(e); }

        void Put() { int x = Math.Max(M.Full.L + Px(8), Math.Min(M.Full.R - Px(8) - Px(W), mid - Px(W) / 2)) + (int)Math.Round(kick.X), t = (int)Math.Round(y.X); Place(new RECT(x, t, x + Px(W), t + Px(Tall))); }
        void Go() { if (moving) return; moving = true; last = Stopwatch.GetTimestamp(); Pulse.Tick += Frame; }
        void Halt() { if (!moving) return; moving = false; Pulse.Tick -= Frame; }
        void Frame(object s, EventArgs e)
        {
            long k = Stopwatch.GetTimestamp(); double t = Math.Min(0.05, (k - last) / (double)Stopwatch.Frequency); if (t < 0.002) return; last = k; y.Step(t, 420 * Glide.Pace, 0.76); kick.Step(t, 380 * Glide.Pace, 0.5); if (y.Rest(0.4) && kick.Rest(0.4)) { y.Snap(); kick.Snap(); Halt(); } Put();
        }
    }

    // Pictures for --preview, with made-up songs. Never plays, pauses or skips anything.
    static class MusicPreview
    {
        static byte[] Paint(Color a, Color b, Color c, int w, int h)
        {
            var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(a, b, 60), null, new Rect(0, 0, w, h)); d.DrawEllipse(new SolidColorBrush(c), null, new Point(w * 0.62, h * 0.42), h * 0.24, h * 0.24); d.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), null, new Rect(0, h * 0.72, w, h * 0.28)); }
            var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); var m = new MemoryStream(); p.Save(m); return m.ToArray();
        }
        static Track Song(string t, string a, string al, int look, bool play)
        {
            var x = new Track { Title = t, Artist = a, Album = al, App = "Spotify", AppId = "Spotify.exe", Key = t, Playing = play, CanNext = true, CanPrev = true, CanSeek = true, CanShuffle = true, CanRepeat = true, Shuffle = look == 1, Repeat = look == 2 ? 1 : 0, Duration = 227, Base = 83, Stamp = Stopwatch.GetTimestamp() };
            if (look == 1) x.Wear(Media.Decode(Paint(Color.FromRgb(20, 30, 90), Color.FromRgb(190, 40, 110), Color.FromRgb(255, 170, 60), 640, 640))); if (look == 2) x.Wear(Media.Decode(Paint(Color.FromRgb(10, 60, 50), Color.FromRgb(40, 150, 120), Color.FromRgb(230, 230, 200), 1280, 720))); if (look == 3) x.Wear(Media.Decode(Paint(Color.FromRgb(30, 30, 30), Color.FromRgb(150, 150, 150), Color.FromRgb(240, 240, 240), 300, 300))); return x;
        }
        internal static Track Sample() { return Short; }
        static Track Short { get { return Song("Night Drive", "Neon Harbour", "Coastlines", 1, true); } }
        static Track Long { get { return Song("The Unreasonably Long Title of a Song That Never Seems to End (Live at the Old Harbour, 2019 Remaster)", "An Orchestra With a Very Long Name and Friends", "Collected Recordings, Volume Three: The Quiet Years", 2, true); } }
        static Track Bare { get { return Song("Untitled", "", "", 0, true); } }
        static Border Glass(UIElement e) { return new Border { Child = e, Background = Ui.B(204, 20, 22, 28), CornerRadius = new CornerRadius(8), Margin = new Thickness(12) }; }
        static UIElement Row(string s, Island i) { return Ui.Row(new Border { Width = 190, Child = Ui.T(s, 12, Ui.Dim, false) }, new Border { Width = 480, Child = i }).At(10, 4, 0, 4); }
        static Island New(Bar b, Track t) { var i = new Island(b); i.Tick(); i.Show(t, false, false); i.Manual = true; i.Sim(3000); return i; }
        static void Islands(Bar b)
        {
            var c = Ui.Col(); c.Children.Add(Row("no music", New(b, null))); c.Children.Add(Row("playing", New(b, Short))); c.Children.Add(Row("playing, no cover", New(b, Bare))); var p = New(b, Short); var q = Short; q.Playing = false; p.Show(q, false, false); p.Sim(130); c.Children.Add(Row("4 s after a pause, +130 ms", p));
            foreach (int ms in new[] { 40, 80, 120, 160, 200, 260, 340, 1500 }) { var i = New(b, Short); i.Show(Short, true, false); i.Sim(ms); c.Children.Add(Row("new song +" + ms + " ms", i)); }
            foreach (int ms in new[] { 40, 80, 120, 200, 300, 600 }) { var i = New(b, Short); i.Show(Short, true, false); i.Sim(2000); i.Back(); i.Sim(ms); c.Children.Add(Row("back +" + ms + " ms", i)); }
            var z = New(b, Short); z.Show(Short, true, false); z.Sim(90); z.Show(Long, true, false); z.Sim(90); z.Show(Bare, true, false); z.Sim(1500); c.Children.Add(Row("two quick skips, then rest", z));
            foreach (Track t in new[] { Long, Bare }) { var i = New(b, t); i.Show(t, true, false); i.Sim(1500); c.Children.Add(Row(t == null ? "" : t.Artist == "" ? "no artist, no cover" : "long title", i)); }
            App.Shoot(c, 700, 740, "island");
        }
        // The change of song, picture by picture.
        static void Film(Bar b)
        {
            var c = Ui.Col(); foreach (int way in new[] { 1, -1 }) foreach (int at in new[] { 40, 110, 200, 420 })
            {
                Media.Way = way; var p = new SongPopup(b.M); p.Pose(Short, false); p.Content = null; var g = Glass(p.Body); g.Measure(new Size(400, 140)); g.Arrange(new Rect(0, 0, 400, 140)); g.UpdateLayout(); p.Skip(Long); var k = Stopwatch.StartNew(); while (k.ElapsedMilliseconds < at) { System.Windows.Application.Current.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(2); }
                var x = new RenderTargetBitmap(400, 116, 96, 96, PixelFormats.Pbgra32); x.Render(g); x.Freeze(); c.Children.Add(new Image { Source = x, Width = 400, Height = 116 });
            }
            Media.Way = 1; App.Shoot(c, 420, 8 * 116 + 10, "popup-skip");
        }
        static void Popups(Bar b)
        {
            var c = Ui.Col(); int i = 0; foreach (Track t in new[] { Short, Short, Long, Bare, Song("Grey Morning", "Paper Lanterns", "", 3, false) }) { var p = new SongPopup(b.M); p.Pose(t, i++ == 1); p.Content = null; c.Children.Add(Glass(p.Body)); }
            App.Shoot(c, 372, 610, "popup");
        }
        static void Cards()
        {
            var c = new WrapPanel(); var none = Short; none.Duration = 0; none.CanShuffle = none.CanRepeat = none.CanSeek = none.CanPrev = false; foreach (Track t in new[] { Short, Long, Bare, none, Song("Grey Morning", "Paper Lanterns", "Dust", 3, false), null }) c.Children.Add(Glass(new Border { Padding = new Thickness(13), Child = MusicCard.Of(t) }));
            App.Shoot(c, 1040, 560, "musiccard");
        }
        static void Pump(int ms) { var until = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < until) { Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle); Thread.Sleep(15); } }
        // Listens to the real players for a few seconds, read-only, and writes down what came in.
        static void Live()
        {
            var l = new List<string>(); int ch = 0, mv = 0; Action a = delegate { ch++; }, m = delegate { mv++; }; Media.Changed += a; Media.Moved += m; double p0 = Media.Now == null ? 0 : Media.Now.Position; Pump(12000); Media.Changed -= a; Media.Moved -= m; Track t = Media.Now;
            l.Add("messages: sessions " + Media.Heard[0] + ", playback " + Media.Heard[1] + ", song " + Media.Heard[2] + ", time " + Media.Heard[3] + "; Changed " + ch + ", Moved " + mv);
            if (t != null) l.Add("level: " + Meter.Probe(t.AppId)); if (t == null) l.Add("no music program has a song"); else { l.Add("title " + t.Title.Length + " letters, artist " + t.Artist.Length + ", album " + t.Album.Length); l.Add(t.App + " (" + t.AppId + ") playing " + t.Playing + " next " + t.CanNext + " prev " + t.CanPrev + " seek " + t.CanSeek + " shuffle " + t.CanShuffle + "/" + t.Shuffle + " repeat " + t.CanRepeat + "/" + t.Repeat); l.Add("position " + p0.ToString("0.0") + " then, 12 s later, " + t.Position.ToString("0.0") + " of " + t.Duration.ToString("0.0") + "; cover " + (t.Art == null ? "none" : t.Art.PixelWidth + "x" + t.Art.PixelHeight + ", small " + t.Small.PixelWidth) + "; colours " + t.C1 + " " + t.C2); }
            l.Add("allowed list: " + string.Join(", ", Config.Now.MusicApps)); l.Add("");
            foreach (string id in new[] { "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App", "com.github.th-ch.youtube-music", "Brave", "Brave._crx_cinhimbnkkaeohfgghhklpknlkffjgod", "Chrome", "MSEdge", "Microsoft.MicrosoftEdge.Stable_8wekyb3d8bbwe!App", "308046B0AF4A39CB", "firefox.exe", "open.spotify.com-1A2B3C4D_pd8mbgmqs65xy!App", "Brave.Spotify._crx_abc", "vlc.exe" }) l.Add((Media.IsMusic(id) ? "music    " : "ignored  ") + id);
            var c = Ui.Col(); foreach (string s in l) { var x = Ui.T(s, 12.5, null, false); x.TextWrapping = TextWrapping.Wrap; c.Children.Add(x.At(10, 3, 10, 0)); } App.Shoot(c, 760, 460, "musiclive");
        }
        public static Dictionary<string, Action> All(Bar b) { return new Dictionary<string, Action> { { "island", () => Islands(b) }, { "popup", () => Popups(b) }, { "popup-skip", () => Film(b) }, { "musiccard", Cards }, { "musiclive", Live }, { "music-check", () => MusicTest.Check(b) }, { "music-cost", MusicTest.Cost }, { "beats", MusicTest.Bars } }; }
    }
}
