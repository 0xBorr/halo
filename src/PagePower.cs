using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Halo
{
    // One setting of a power plan, with the names that Windows gives it in its own language.
    class PlanItem
    {
        public Guid Sub, Id; public string Group = "", Name = "", About = "", Unit = ""; public bool Hidden, Range; public uint Min, Max = 100, Step = 1; public List<string> Choices = new List<string>(); public uint? Ac, Dc;
        // Seconds are shown as minutes and hours. Units are translated, so the known ones are named here.
        static readonly HashSet<string> clocks = new HashSet<string> { "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e", "29f6c1db-86da-48c5-9fdb-f2b67b1f44da", "9d7815a6-7ee4-497e-8888-515a05f02364", "6738e2c4-e8a5-4a42-b16a-e040e769756e", "7bc4a2f9-d8fc-4469-b07b-33eb785aaca0", "8ec4b3a5-6868-48c2-be75-4f3044be88a7", "17aaa29b-8b43-4b94-aafe-35f64daaf1ee", "d502f7ee-1dc7-4efd-a55d-f04b6f5c0545", "90959d22-d6a1-49b9-af93-bce885ad335b" };
        public bool Clock { get { return Range && Max > 600 && clocks.Contains(Id.ToString()); } }
        public bool Slider { get { return Range && !Clock && Step > 0 && Max > Min && (Max - Min) / Step <= 200; } }
        public bool Fits(uint v) { return Range ? v >= Min && v <= Max : v < Choices.Count; }
        public string Say(uint? v) { return v == null ? "Unknown" : Clock ? SetPages.Time(v.Value) : Range ? v + (Unit == "" ? "" : " " + Unit) : v < Choices.Count ? Choices[(int)v.Value] : v.ToString(); }
    }

    // Everything a power plan can hold, read through powrprof.
    static class PlanBook
    {
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr r, IntPtr s, IntPtr sub, uint what, uint i, byte[] b, ref uint n); [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr r, IntPtr s, ref Guid sub, uint what, uint i, byte[] b, ref uint n);
        [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr r, IntPtr s, ref Guid sub, IntPtr id, byte[] b, ref uint n); [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr r, IntPtr s, ref Guid sub, ref Guid id, byte[] b, ref uint n); [DllImport("powrprof.dll")] static extern uint PowerReadDescription(IntPtr r, IntPtr s, ref Guid sub, ref Guid id, byte[] b, ref uint n);
        [DllImport("powrprof.dll")] static extern uint PowerReadPossibleFriendlyName(IntPtr r, ref Guid sub, ref Guid id, uint i, byte[] b, ref uint n); [DllImport("powrprof.dll")] static extern uint PowerReadValueUnitsSpecifier(IntPtr r, ref Guid sub, ref Guid id, byte[] b, ref uint n);
        [DllImport("powrprof.dll")] static extern uint PowerReadValueMin(IntPtr r, ref Guid sub, ref Guid id, out uint v); [DllImport("powrprof.dll")] static extern uint PowerReadValueMax(IntPtr r, ref Guid sub, ref Guid id, out uint v); [DllImport("powrprof.dll")] static extern uint PowerReadValueIncrement(IntPtr r, ref Guid sub, ref Guid id, out uint v);
        [DllImport("powrprof.dll")] static extern bool PowerIsSettingRangeDefined(ref Guid sub, ref Guid id); [DllImport("powrprof.dll")] static extern uint PowerReadSettingAttributes(ref Guid sub, ref Guid id); [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] b);
        static readonly Guid loose = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");   // settings without a group
        public static Func<List<PlanItem>> Read = Real;
        // Lid, sleep that keeps the network going, and so on: what this PC has.
        public static bool Lid { get { var b = new byte[256]; return GetPwrCapabilities(b) && b[2] != 0; } } public static bool Sleeps { get { var b = new byte[256]; return !GetPwrCapabilities(b) || b[3] != 0 || b[4] != 0 || b[5] != 0 || b[20] != 0; } } public static bool Hibernates { get { var b = new byte[256]; return GetPwrCapabilities(b) && b[6] != 0 && b[8] != 0; } } public static bool Modern { get { var b = new byte[256]; return GetPwrCapabilities(b) && b[20] != 0; } }

        delegate uint Ask(byte[] b, ref uint n);
        static string Words(Ask a) { uint n = 4096; var b = new byte[n]; return a(b, ref n) != 0 || n < 2 ? "" : Encoding.Unicode.GetString(b, 0, (int)Math.Min(n, 4096)).Split('\0')[0].Trim(); }
        static List<Guid> Walk(Guid? sub) { var l = new List<Guid>(); for (uint i = 0; i < 400; i++) { uint n = 16; var b = new byte[16]; Guid g = sub ?? Guid.Empty; uint e = sub == null ? PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 17, i, b, ref n) : PowerEnumerate(IntPtr.Zero, IntPtr.Zero, ref g, 18, i, b, ref n); if (e != 0) break; l.Add(new Guid(b)); } return l; }
        static List<PlanItem> Real()
        {
            var o = new List<PlanItem>(); var subs = Walk(null); if (!subs.Contains(loose)) subs.Add(loose); foreach (Guid s in subs)
            {
                Guid sub = s; string grp = s == loose ? "" : Words((byte[] b, ref uint n) => PowerReadFriendlyName(IntPtr.Zero, IntPtr.Zero, ref sub, IntPtr.Zero, b, ref n)); if (grp == "") grp = "Other";
                foreach (Guid g in Walk(s))
                {
                    Guid id = g; var x = new PlanItem { Sub = s, Id = g, Group = grp }; x.Name = Words((byte[] b, ref uint n) => PowerReadFriendlyName(IntPtr.Zero, IntPtr.Zero, ref sub, ref id, b, ref n)); if (x.Name == "") continue; x.About = Words((byte[] b, ref uint n) => PowerReadDescription(IntPtr.Zero, IntPtr.Zero, ref sub, ref id, b, ref n)); if (x.About == x.Name) x.About = "";
                    x.Hidden = (PowerReadSettingAttributes(ref sub, ref id) & 1) != 0; x.Range = PowerIsSettingRangeDefined(ref sub, ref id);
                    if (x.Range) { uint v; if (PowerReadValueMin(IntPtr.Zero, ref sub, ref id, out v) == 0) x.Min = v; if (PowerReadValueMax(IntPtr.Zero, ref sub, ref id, out v) == 0) x.Max = v; if (PowerReadValueIncrement(IntPtr.Zero, ref sub, ref id, out v) == 0 && v > 0) x.Step = v; x.Unit = Words((byte[] b, ref uint n) => PowerReadValueUnitsSpecifier(IntPtr.Zero, ref sub, ref id, b, ref n)); }
                    else for (uint i = 0; i < 64; i++) { uint k = i; string w = Words((byte[] b, ref uint n) => PowerReadPossibleFriendlyName(IntPtr.Zero, ref sub, ref id, k, b, ref n)); if (w == "") break; x.Choices.Add(w); }
                    if (x.Range || x.Choices.Count > 0) o.Add(x);
                }
            }
            return o;
        }
    }

    static partial class SetPages
    {
        static readonly Guid Hiber = new Guid("9d7815a6-7ee4-497e-8888-515a05f02364"), DiskGroup = new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442"), DiskOff = new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e");
        static string PutPlan(Guid plan, Guid sub, Guid id, bool mains, uint v) { int e = HaloPlans.Sys.Put(plan, sub, id, mains, v); if (e == 0 && HaloPlans.Sys.Active() == plan) e = HaloPlans.Sys.Activate(plan); if (e != 0) Log.Write("power plan: " + e); return e == 0 ? null : e == 5 ? "Only an administrator can change this plan" : "Windows did not take this over"; }   // making it active again makes the new value count
        static FrameworkElement Under(string caption, FrameworkElement e) { var t = Ui.T(caption, 11, Ui.Dim, false).At(2, 0, 0, 3); t.HorizontalAlignment = HorizontalAlignment.Left; return Ui.Col(t, e); }

        // One setting for battery and mains next to each other. null when this PC does not have it.
        static SetLine Both(SetPage p, Guid plan, string glyph, string title, string sub, Guid grp, Guid id, Func<uint, KeyValuePair<List<uint>, string[]>> list, bool bat)
        {
            uint? ac = HaloPlans.Sys.Get(plan, grp, id, true), dc = HaloPlans.Sys.Get(plan, grp, id, false); if (ac == null && dc == null) return null; SetLine l = null;
            Func<bool, uint, SetDrop> make = (mains, v) => { var c = list(v); return Pick(c.Value, c.Key.IndexOf(v), i => { string no = PutPlan(plan, grp, id, mains, c.Key[i]); if (no != null) l.Say(no); }); }; FrameworkElement a = make(true, ac ?? 0); if (bat && dc != null) { var b = Under("On battery", make(false, dc.Value)); b.Margin = new Thickness(0, 0, 8, 0); a = Ui.Row(b, Under("Plugged in", a)); }
            return l = new SetLine(glyph, title, sub, a);
        }
        static KeyValuePair<List<uint>, string[]> TimeList(uint v) { var l = Times(v); return new KeyValuePair<List<uint>, string[]>(l, l.Select(Time).ToArray()); }
        static Func<uint, KeyValuePair<List<uint>, string[]>> PressList(bool hib) { return v => { var id = new List<uint> { 0, 1, 2, 3, 4 }; var name = new List<string> { "Do nothing", "Sleep", "Hibernate", "Shut down", "Screen off" }; if (!hib && v != 2) { id.RemoveAt(2); name.RemoveAt(2); } return new KeyValuePair<List<uint>, string[]>(id, name.ToArray()); }; }
        // Screen, sleep and buttons, for battery and mains apart.
        static List<UIElement> TimeRows(SetPage p, Guid plan, bool bat, bool lid, bool hib)
        {
            return new List<UIElement> { Both(p, plan, "\uE7F4", "Screen goes off", "After this long without input", Video, VideoOff, TimeList, bat), Both(p, plan, "\uE708", "The PC goes to sleep", "Running apps stay as they are", Sleep, SleepAfter, TimeList, bat), hib ? Both(p, plan, "\uE74E", "The PC hibernates", "Saves open apps to the disk and uses no power", Sleep, Hiber, TimeList, bat) : null, Both(p, plan, "\uEDA2", "Hard disks stop", "An SSD does not mind either way", DiskGroup, DiskOff, TimeList, bat) }.Where(x => x != null).ToList();
        }
        // For the Power page itself: the first two rows with battery and mains apart.
        public static void PowerTimes(SetPage p) { bool bat = !App.Preview && Laptop.HasBattery; Guid plan = HaloPlans.Sys.Active(); var card = p.Card(); Put(p, card, TimeRows(p, plan, bat, false, !App.Preview && PlanBook.Hibernates)); }

        public static void PlanPage(SetPage p)
        {
            bool bat = App.Preview || Laptop.HasBattery; Guid plan = HaloPlans.Sys.Active(); var plans = SetData.Plans(); p.Section("Plan"); var head = p.Card(); var times = p.Card(); var keys = p.Card(); p.Section("Every setting"); var pick = p.Card(); var every = p.Card(); p.Wait(every, 4); p.Section("Battery"); BatteryCards(p); p.Section("Energy per app"); EnergyCard(p);
            List<PlanItem> all = null; string grp = null; bool mains = App.Preview || !Laptop.OnBattery, hidden = false; Action draw = null, list = null;
            draw = delegate
            {
                int own = HaloPlans.Of(plan), at = plans.FindIndex(x => x.Key == plan); Guid now = HaloPlans.Sys.Active(); SetLine note = null; bool hib = !App.Preview && PlanBook.Hibernates, lid = App.Preview || PlanBook.Lid;
                Put(p, head, new UIElement[] { new SetLine("\uEC4A", "Which plan", plan == now ? "In use now" : "Not in use. You can change it, or use it", Pick(plans.Select(x => x.Value).ToArray(), at, i => { plan = plans[i].Key; draw(); if (all != null) list(); })), plan == now ? null : new SetLine("\uE73E", "Use this plan", "Its own times for the screen and sleep count from then on", SetTap.Button("Use", () => { int e = 0; Work(p, () => { e = own < 0 ? HaloPlans.Sys.Activate(plan) : HaloPlans.Use(own) == null ? 0 : 5; PaceMode.Say(); }, () => { if (e != 0) Says(p, "The plan did not change", "Windows keeps the one it has. A company or school can lock this."); draw(); }); }, 1)),
                    own < 0 ? null : note = new SetLine("\uE72C", "As Halo made it", "Puts speed, cooling and saving back. Your times and buttons stay", SetTap.Button("Put back", () => { int n = own; Work(p, () => HaloPlans.Fresh(n), () => { note.Say("Put back"); if (all != null) list(); }); }, 0)) });
                Put(p, times, TimeRows(p, plan, bat, lid, hib)); var press = PressList(hib); Put(p, keys, new UIElement[] { Both(p, plan, "\uE7E8", "Power button", null, Buttons, OnPower, press, bat), Both(p, plan, "\uE708", "Sleep button", null, Buttons, OnSleep, press, bat), lid && bat ? Both(p, plan, "\uE7F8", "Closing the lid", null, Buttons, OnLid, press, bat) : null }.Where(x => x != null).DefaultIfEmpty(new SetLine("\uE7E8", "Buttons", "This plan does not hold what they do", null)));
            };
            list = delegate
            {
                var shown = all.Where(x => hidden || !x.Hidden).ToList(); var groups = shown.Select(x => x.Group).Distinct().ToList(); if (grp == null || !groups.Contains(grp)) grp = groups.FirstOrDefault();
                Put(p, pick, new UIElement[] { new SetLine("\uE71D", "Part", "The names come from Windows", Pick(groups.ToArray(), groups.IndexOf(grp), i => { grp = groups[i]; list(); })), bat ? new SetLine("\uE83F", "Values for", null, new SetPick(new[] { "On battery", "Plugged in" }, mains ? 1 : 0, n => { mains = n == 1; list(); })) : null, p.Switch("\uE7B3", "Also what Windows hides", "Made for makers of PCs. A wrong value can make this PC slow or hot", () => hidden, v => { hidden = v; list(); }) });
                var rows = new List<UIElement>(); foreach (PlanItem x in shown.Where(y => y.Group == grp)) { PlanItem me = x; uint? v = HaloPlans.Sys.Get(plan, me.Sub, me.Id, mains); if (v == null) continue; SetLine l = null; Action<uint> put = n => { string no = me.Fits(n) ? PutPlan(plan, me.Sub, me.Id, mains, n) : "Between " + me.Min + " and " + me.Max; l.Say(no ?? me.About); }; l = PlanLine(p, me, v.Value, put); rows.Add(l); }
                if (rows.Count == 0) rows.Add(new SetLine(null, "Nothing here for this plan", null, null)); Put(p, every, rows);
            };
            draw(); Get(p, every, "Every setting", PlanBook.Read, l => { all = l; if (l.Count == 0) throw new InvalidOperationException("no settings"); list(); });
        }
        static SetLine PlanLine(SetPage p, PlanItem x, uint v, Action<uint> put)
        {
            if (!x.Range) { var c = x.Choices.ToList(); int at = v < c.Count ? (int)v : -1; return new SetLine(null, x.Name, x.About, Pick(c.ToArray(), at, i => put((uint)i))) { Key = x.Id.ToString() }; } if (x.Clock) { var t = Times(v).Where(n => n >= x.Min && n <= x.Max || n == v).ToList(); return new SetLine(null, x.Name, x.About, Pick(t.Select(Time).ToArray(), t.IndexOf(v), i => put(t[i]))) { Key = x.Id.ToString() }; }
            if (x.Slider) { double want = v; string unit = x.Unit == "%" ? "%" : ""; var l = p.Slide(null, x.Name + (unit == "" && x.Unit != "" ? " (" + x.Unit + ")" : ""), x.About, x.Min, x.Max, x.Step, Ui.Clamp(v, x.Min, x.Max), n => Math.Round(n) + unit, n => want = n, () => put((uint)want)); l.Key = x.Id.ToString(); return l; }
            return new SetLine(null, x.Name + (x.Unit == "" ? "" : " (" + x.Unit + ")"), x.About, new SetField(v.ToString(), x.Min + " to " + x.Max, null, s => { uint n; put(uint.TryParse(s, out n) ? n : uint.MaxValue); }, true) { Width = 120 }) { Key = x.Id.ToString() };
        }

        // ---- the battery
        static string Wh(int mwh) { return (mwh / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Wh"; }
        static void BatteryCards(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 2); if (!App.Preview && !Laptop.HasBattery) { Put(p, card, new UIElement[] { new SetLine("\uE83F", "Battery", "This PC has no battery, or Windows does not see it", null) }); return; } var past = p.Card(); p.Wait(past, 3); Action<List<BatteryNow>, BatteryBook> show = (now, book) =>
            {
                var rows = new List<UIElement>(); var l = book != null && book.All.Count > 0 ? book.All : now; int n = 0; foreach (BatteryNow b in l)
                {
                    string who = (b.Maker + " " + b.Name).Trim(); rows.Add(new SetLine("\uE83F", l.Count > 1 ? "Battery " + (n + 1) : "Battery health", (who == "" ? "" : who + ", ") + (b.Full > 0 ? "holds " + Wh(b.Full) + (b.Design > 0 ? " of the " + Wh(b.Design) + " when new" : "") : "It does not say what it can hold") + (b.Cycles > 0 ? ", " + b.Cycles + " full charges" : ""), Ui.T(b.Health < 0 ? "Not available" : b.Health + "%", 13, b.Health < 0 ? Ui.Dim : b.Health < 60 ? SetPaint.Danger : SetPaint.Good, true)) { Key = n++ == 0 ? "Battery health" : "Battery " + n }); if (b.Health >= 0) rows.Add(new Border { Child = new PageBar(b.Health / 100.0, b.Health < 60), Padding = new Thickness(52, 0, 16, 14), Tag = "joined" });
                }
                if (rows.Count == 0) rows.Add(new SetLine("\uE83F", "Battery health", "The battery does not answer", null)); if (now.Count > 0 && now[0].Rate != 0) rows.Add(Fact("\uE945", now[0].Rate > 0 ? "Charging with" : "Uses now", null, (Math.Abs(now[0].Rate) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " W", null)); if (book != null && book.NowHours > 0) rows.Add(Fact("\uE823", "A full charge lasts", book.NewHours > 0 ? "When it was new, about " + Batteries.Say(book.NewHours) : "The way you use this PC", "About " + Batteries.Say(book.NowHours), null)); Put(p, card, rows);
            };
            List<BatteryNow> first = null; p.Load(Batteries.Read, l => { first = l; show(l, null); });
            var save = SetTap.Button("Save", () => { if (App.Preview) return; var d = new SaveFileDialog { Title = "Save the battery report", FileName = "Battery report.html", Filter = "Web page|*.html" }; if (d.ShowDialog(Window.GetWindow(p)) != true) return; string why = null; Work(p, () => { why = "Windows did not make the report"; why = Batteries.Save(d.FileName); }, () => Says(p, why == null ? "Saved" : "That did not work", why ?? d.FileName)); }, 0);
            Get(p, past, "Battery report", Batteries.Report, b =>
            {
                show(first ?? new List<BatteryNow>(), b); var m = Batteries.Months(b.Past); Many(p, past, new SetLine("\uE9F9", "Battery report", m.Count == 0 ? "Windows has not written anything down yet" : "What it could hold, month by month", save) { Tag = "\uE9F9" }, null, m.Select(x => Item(x.From.ToString("MMMM yyyy", CultureInfo.InvariantCulture), () => { int h = x.Design > 0 ? (int)Math.Min(100, Math.Round(100.0 * x.Full / x.Design)) : -1; return new SetLine(null, x.From.ToString("MMMM yyyy", CultureInfo.InvariantCulture), x.Hours > 0 ? Batteries.Say(x.Hours) + " used on battery in that week" : null, Ui.T(Wh(x.Full) + (h < 0 ? "" : "  \u00B7  " + h + "%"), 12.5, null, false)) { MinHeight = 42 }; })).ToList(), 6, "Nothing yet");
            });
        }
        static void EnergyCard(SetPage p)
        {
            var card = p.Card(); SetLine l = null; bool busy = false; l = new SetLine("\uE9D2", "Energy per app", "Windows keeps this for administrators only. Reading it takes up to a minute", SetTap.Button("Look", () =>
            {
                if (busy || App.Preview) return; busy = true; l.Say("Reading\u2026"); AdminReply r = null; Work(p, () => r = PageAdmin.Ask("energy", null, 170000), () =>
                {
                    busy = false; if (r == null || !r.Ok) { l.Say(r == null ? "That did not work" : r.Say); return; } var top = r.Rows("apps").Select(x => { double d; double.TryParse(PageAdmin.Text(x, "part"), NumberStyles.Float, CultureInfo.InvariantCulture, out d); return new EnergyApp { Name = PageAdmin.Text(x, "name"), Part = d }; }).ToList(); EnergyRows(p, card, top);
                });
            }, 0)); Put(p, card, new UIElement[] { l });
        }
        static void EnergyRows(SetPage p, Border card, List<EnergyApp> l) { double most = l.Count == 0 ? 1 : l[0].Part; Many(p, card, new SetLine("\uE9D2", "Energy per app", "Its share of everything Windows wrote down, on battery and on mains", null) { Tag = "\uE9D2" }, "Find an app", l.Select(x => Item(x.Name, () => { var b = new PageBar(x.Part / most, false) { Width = 120, VerticalAlignment = VerticalAlignment.Center }; var t = Ui.T(x.Part < 0.01 ? "< 1%" : Math.Round(x.Part * 100) + "%", 12.5, null, false); t.Width = 44; t.TextAlignment = TextAlignment.Right; return new SetLine(null, x.Name, null, Ui.Row(b, t)) { MinHeight = 42 }; })).ToList(), 10, "Windows wrote nothing down"); }
    }
}
