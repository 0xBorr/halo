using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using System.Windows; using System.Windows.Media;
namespace Halo
{
    // Is this a PC that has to be careful with its strength? One place for the answer; everything else asks here. Quick and safe on every thread.
    public static class Lite
    {
        static SetupKeep K { get { return Config.Now.SetupKeep; } }
        public static bool On { get { string s = K.Effects; return s == "light" || s != "full" && K.Weak == 1; } }
        internal static int Now { get { return K.Weak; } }
        public static int Fps { get { return On ? 60 : 120; } }             // for things that move
        public static int Calm { get { return On ? 20 : 60; } }              // for things that go on and on, such as a glow or bars
        public static bool Previews { get { return !On; } }                  // live pictures of windows
        public static bool Glass { get { return !On; } }                     // blur and large soft shadows
        public static event Action Changed;                                  // on the UI thread

        // The rule. cores: what Windows counts, so with two threads per core. tier: 2 = the graphics card draws.
        internal static bool Slow(int cores, double ram, string card, int tier) { return tier < 2 || cores <= 2 || ram > 0 && ram <= 4.5 || cores <= 4 && ram > 0 && ram <= 8.5 && !Strong(card); }
        internal static bool Strong(string card) { return System.Text.RegularExpressions.Regex.IsMatch(card ?? "", @"GeForce|Quadro|NVIDIA (RTX|T\d)|Radeon (RX|Pro|R[579])|\bArc\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
        // Once per PC, aside. On the UI thread.
        public static void Begin()
        {
            if (App.Preview || K.Weak >= 0) return; int tier = RenderCapability.Tier >> 16; var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher; Task.Run(delegate { SetupFacts f; try { f = SetupFacts.Read(); } catch (Exception e) { Log.Write("light profile: " + e.Message); return; } ui.BeginInvoke(new Action(delegate { Know(f, tier); })); });
        }
        internal static void Know(SetupFacts f, int tier) { if (K.Weak >= 0) return; K.Weak = Slow(f.Cores, f.Ram, f.Card, tier) ? 1 : 0; Log.Write("this PC: " + f.Cores + " threads, " + f.Ram + " GB, " + f.Card + ", drawing " + tier + ": " + (K.Weak == 1 ? "light profile" : "everything")); if (!App.Preview) Config.Save(); if (K.Weak == 1) Tell(); }
        // Chosen by hand. The settings that cost most are switched off with it and come back when it goes.
        public static void Choose(string how)
        {
            if (how != "light" && how != "full" && how != "auto") return; bool was = On; K.Effects = how; Rest(On); if (!App.Preview) Config.Save(); if (On != was) Tell();
        }
        static void Rest(bool on)
        {
            Config c = Config.Now; var off = new List<string>((K.Rests ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); if (on)
            {
                Action<string, bool, Action> one = (n, now, stop) => { if (!now || off.Contains(n)) return; off.Add(n); stop(); }; one("peek", c.Moves.Peek, () => c.Moves.Peek = false); one("trail", c.DragTrail, () => c.DragTrail = false); one("bubble", c.Moves.Bubble, () => c.Moves.Bubble = false); foreach (string p in new[] { "stars", "light" }) { string q = p; one("lock-" + q, c.LockParts.Contains(q), () => c.LockParts.Remove(q)); }
            }
            else { foreach (string n in off) if (n == "peek") c.Moves.Peek = true; else if (n == "trail") c.DragTrail = true; else if (n == "bubble") c.Moves.Bubble = true; else if (n.StartsWith("lock-") && !c.LockParts.Contains(n.Substring(5))) c.LockParts.Add(n.Substring(5)); off.Clear(); } K.Rests = string.Join(",", off);
        }
        static void Tell() { Action a = Changed; if (a != null) try { a(); } catch (Exception e) { Log.Write("light profile: " + e.Message); } }

        // A line for a settings page.
        internal static SetLine Row(SetPage p)
        {
            string[] ids = { "auto", "light", "full" }; SetLine l = null; Func<string> say = () => (K.Effects == "auto" ? K.Weak == 1 ? "Halo chose Light, because this PC is not very strong. " : K.Weak == 0 ? "This PC is strong enough for everything. " : "" : "") + "Light means fewer effects, no live window pictures and less work for the graphics card"; l = new SetLine("\uE945", "Effects of Halo", say(), new SetDrop(new[] { "Halo decides", "Light", "Everything" }, Math.Max(0, Array.IndexOf(ids, K.Effects)), i => { Choose(ids[i]); l.Say(say()); })); return l;
        }

        static void Checks(Dictionary<string, Action> all) { all["lite-check"] = Check; }
        static void Check()
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (s, r) => { if (!r) bad++; o.AppendLine((r ? "ok   " : "FAIL ") + s); }; Config real = Config.Now; try
            {
                ok("old laptop", Slow(4, 8, "Intel HD Graphics 520", 2)); ok("small laptop", Slow(4, 4, "Intel UHD Graphics 600", 2)); ok("two threads", Slow(2, 16, "GeForce GT 1030", 2)); ok("no graphics card that draws", Slow(16, 32, "", 0)); ok("office PC", !Slow(8, 16, "Intel UHD Graphics 630", 2)); ok("old game PC", !Slow(4, 8, "NVIDIA GeForce GTX 1060 6GB", 2)); ok("game PC", !Slow(20, 32, "NVIDIA GeForce RTX 3090", 2)); ok("new laptop", !Slow(16, 16, "AMD Radeon(TM) Graphics", 2)); ok("unknown memory", !Slow(8, 0, "", 2)); ok("card inside the processor", !Strong("AMD Radeon(TM) Graphics") && Strong("AMD Radeon RX 6600"));
                Config.Now = new Config(); Config.Now.Moves.Fix(); ok("not measured yet: everything", !On && Fps == 120); Know(new SetupFacts { Cores = 2, Ram = 4 }, 2); ok("weak: light by itself", On && Fps == 60 && !Previews && Config.Now.Moves.Peek); Choose("light"); ok("by hand: switches off", !Config.Now.Moves.Peek && !Config.Now.DragTrail && !Config.Now.LockParts.Contains("stars")); Choose("full"); ok("and back", !On && Config.Now.Moves.Peek && Config.Now.DragTrail && Config.Now.LockParts.Contains("stars") && K.Rests == "");
                Config.Now.DragTrail = false; Choose("light"); Choose("full"); ok("what was off stays off", !Config.Now.DragTrail && Config.Now.Moves.Peek); Know(new SetupFacts { Cores = 32, Ram = 64 }, 2); ok("measured once", K.Weak == 1);
            }
            catch (Exception e) { ok("no exception: " + e, false); } finally { Config.Now = real; } o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " WRONG"); File.WriteAllText(Path.Combine(App.outDir, "lite-check.txt"), o.ToString());
        }
    }
}
