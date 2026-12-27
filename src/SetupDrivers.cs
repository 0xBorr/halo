using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Runtime.InteropServices; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks; using System.Windows; using System.Windows.Controls; using System.Windows.Media;
namespace Halo
{
    // Drivers for this PC, found by Windows Update: signed, and tested by Microsoft for exactly this hardware. Halo never takes a driver from anywhere else.
    class DriverItem { public string Id, Name, What; public long Bytes; public bool Extra; }   // Extra: Windows calls it optional
    class DriverLook { public List<DriverItem> Items = new List<DriverItem>(), Broken = new List<DriverItem>(); public string Error; }
    static class Drivers
    {
        public const string Wanted = "IsInstalled=0 and IsHidden=0 and Type='Driver'";
        public static Func<DriverLook> Find = Real; public static Func<SetupJob, List<string>, string> Install = Put;
        internal static bool GoodIds(string s) { return s != null && Regex.IsMatch(s, @"^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}(,[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}){0,59}\z"); }
        static DriverLook Real()   // slow: never on the UI thread
        {
            var o = new DriverLook(); try
            {
                dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); session.ClientApplicationID = "Halo"; dynamic l = session.CreateUpdateSearcher().Search(Wanted).Updates; int n = l.Count;
                for (int i = 0; i < n; i++) { dynamic u = l.Item(i); string kind = "", maker = "", date = ""; bool extra = false; try { kind = u.DriverClass as string; maker = u.DriverManufacturer as string; date = ((DateTime)u.DriverVerDate).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { } try { extra = (bool)u.BrowseOnly; } catch (Exception) { } o.Items.Add(new DriverItem { Id = (string)u.Identity.UpdateID, Name = u.Title as string ?? "Driver", Extra = extra, Bytes = (long)(decimal)u.MaxDownloadSize, What = string.Join("  \u00B7  ", new[] { Kind(kind), maker, date }.Where(x => !string.IsNullOrEmpty(x))) }); }
            }
            catch (Exception e) { Log.Write("drivers: " + e.Message); o.Error = "Windows Update could not be reached. Check the internet connection."; }
            try { dynamic w = Marshal.BindToMoniker("winmgmts:"); foreach (dynamic d in w.ExecQuery("SELECT Name, PNPClass, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0")) { int c = (int)d.ConfigManagerErrorCode; if (c == 22 || c == 45) continue; o.Broken.Add(new DriverItem { Name = (d.Name as string) ?? "Unknown device", What = c == 28 ? "Has no driver yet" : "Does not work properly (code " + c + ")" }); } } catch (Exception e) { Log.Write("devices: " + e.Message); }
            return o;
        }
        internal static string Kind(string c) { switch ((c ?? "").ToLowerInvariant()) { case "display": return "Graphics"; case "net": return "Network"; case "media": return "Sound"; case "bluetooth": return "Bluetooth"; case "usb": return "USB"; case "system": return "Main board"; case "firmware": return "Firmware"; case "hidclass": case "mouse": case "keyboard": return "Mouse and keyboard"; case "monitor": return "Screen"; case "printer": return "Printer"; case "": return ""; } return c; }
        // Firmware changes the device itself and must not be interrupted, so it is never ticked beforehand.
        internal static bool Tick(DriverItem d) { return !d.Extra && !d.What.StartsWith("Firmware"); }
        static string Put(SetupJob j, List<string> ids)
        {
            string s = string.Join(",", ids); if (App.Preview || !GoodIds(s)) return "Nothing was done"; try { System.IO.File.Delete(Own.Report); } catch (System.IO.IOException) { }
            try { using (Process p = Own.Start("drivers", s)) { if (p == null) return "It did not start"; while (!p.WaitForExit(400)) { var h = Own.Heard(); if (h != null && h[0] == "busy" && h[2] != j.Verb) { j.Verb = h[2]; SetupQueue.Main.Tell(); } } var end = Own.Heard(); if (p.ExitCode == 0) { if (end != null && end[0] == "restart") j.Note = "Ready after you restart the PC"; return null; } return end == null ? "It did not work" : end[2]; } }
            catch (System.ComponentModel.Win32Exception e) { return e.NativeErrorCode == 1223 ? "Permission was refused" : e.Message; }
        }
        // The graphics card: for games its maker's own driver is newer than the one Windows has.
        internal static string[] Maker(string card) { string c = (card ?? "").ToUpperInvariant(); return c.Contains("NVIDIA") ? new[] { "NVIDIA", "https://www.nvidia.com/en-us/drivers/" } : c.Contains("AMD") || c.Contains("RADEON") ? new[] { "AMD", "https://www.amd.com/en/support/download/drivers.html" } : c.Contains("INTEL") ? new[] { "Intel", "https://www.intel.com/content/www/us/en/support/detect.html" } : null; }
    }

    static class LeftSide { public static T Left<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; } }
    partial class SetupView
    {
        DriverLook drivers; bool lookingDrivers; Action drawDrivers = delegate { };
        internal void Got(DriverLook d) { lookingDrivers = false; drivers = d; Plan.Drivers.Clear(); foreach (DriverItem x in d.Items) if (Drivers.Tick(x)) Plan.Drivers.Add(x.Id); drawDrivers(); if (At < Steps.Count) Label(); }
        void LookDrivers() { if (lookingDrivers || drivers != null || App.Preview) return; lookingDrivers = true; Task.Run(delegate { DriverLook d; try { d = Drivers.Find(); } catch (Exception e) { d = new DriverLook { Error = e.Message }; } Dispatcher.BeginInvoke(new Action(delegate { Got(d); })); }); }
        SetupStep DriverStep()
        {
            var list = new StackPanel(); drawDrivers = delegate
            {
                list.Children.Clear(); if (drivers == null) { var pic = SetPaint.Icon("\uE895", 20, SetPaint.Accent); Loop.Play(pic, OpacityProperty, 1.6, 0, 1, 0.8, 0.35, 1.6, 1); list.Children.Add(Card(Beside(pic, Ui.T("Looking for what this PC needs\u2026", 14, null, true), SetPaint.Wrap("This can take a minute. You can go on; the result waits here.", 12.5, Ui.Dim, false)))); }
                else if (drivers.Error != null) list.Children.Add(Card(Beside(SetPaint.Icon("\uE783", 18, SetPaint.Danger), Ui.T("Could not look", 14, null, true), SetPaint.Wrap(drivers.Error, 12.5, Ui.Dim, false), SetTap.Button("Try again", delegate { drivers = null; LookDrivers(); drawDrivers(); }, 0).At(0, 8, 0, 0).Left())));
                else if (drivers.Items.Count == 0) list.Children.Add(Card(Beside(SetPaint.Icon("\uE73E", 18, SetPaint.Good), Ui.T("Windows has no newer drivers", 14, null, true), SetPaint.Wrap(drivers.Broken.Count == 0 ? "Every device in this PC works." : "But not every device works yet, see below.", 12.5, Ui.Dim, false))));
                else list.Children.Add(Board(330, drivers.Items.OrderBy(d => d.Extra).Select(d => { DriverItem x = d; return (UIElement)TickRow(x.Name, x.What + (x.Bytes > 1 << 20 ? "  \u00B7  " + (x.Bytes >> 20) + " MB" : ""), x.Extra ? "Optional" : null, false, () => Plan.Drivers.Contains(x.Id), true, delegate { if (!Plan.Drivers.Remove(x.Id)) Plan.Drivers.Add(x.Id); if (At < Steps.Count) Label(); }); })));
                if (drivers != null && drivers.Broken.Count > 0) { var b = Ui.Col(SetPaint.Wrap("These devices need attention", 14, null, true)); foreach (DriverItem x in drivers.Broken.Take(8)) b.Children.Add(SetPaint.Wrap(x.Name + ": " + x.What, 12.5, Ui.B(255, 255, 200, 130), false).At(0, 6, 0, 0)); if (drivers.Items.Count == 0) b.Children.Add(SetPaint.Wrap("Look on the support page of the maker of this PC or main board.", 12.5, Ui.Dim, false).At(0, 8, 0, 0)); list.Children.Add(Card(b).At(0, 12, 0, 0)); }
                string[] m = Facts == null ? null : Drivers.Maker(Facts.Card); if (m != null) list.Children.Add(Card(Beside(SetPaint.Icon("\uE7F4", 18, SetPaint.Accent), Ui.T(Facts.Card, 14, null, true), SetPaint.Wrap((Facts.Driver == "" ? "" : "You have driver " + Facts.Driver + (Facts.DriverDate.Year > 2000 ? " of " + Facts.DriverDate.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) : "") + ". ") + "For games, " + m[0] + " itself often has a newer one than Windows. Halo cannot install that one for you, but this opens the right page.", 12.5, Ui.Dim, false), SetTap.Button("Open " + m[0] + "\u2019s driver page", delegate { if (!App.Preview) try { Process.Start(new ProcessStartInfo(m[1]) { UseShellExecute = true }); } catch (Exception e) { Log.Write("driver page: " + e.Message); } }, 0).At(0, 9, 0, 0).Left())).At(0, 12, 0, 0));
            };
            onFacts.Add(() => drawDrivers()); drawDrivers(); Func<int> n = () => drivers == null ? 0 : Plan.Drivers.Count;
            return new SetupStep { Id = "drivers", Title = "The right drivers for this PC", Sub = "Drivers make your hardware work well. These come from Windows Update, chosen for exactly this PC.", Body = list, Enter = delegate { LookDrivers(); drawDrivers(); }, Next = () => n() == 0 ? "Next" : "Install " + n() + (n() == 1 ? " driver" : " drivers"),
                Leave = delegate
                {
                    if (n() == 0) return true; var ids = Plan.Drivers.ToList(); var names = drivers.Items.Where(d => ids.Contains(d.Id)).ToList(); var c = Ui.Col(Say("Windows asks for permission once. The screen can go black for a moment, the sound or the internet can stop briefly, and a restart may be needed.")); foreach (DriverItem d in names) c.Children.Add(SetPaint.Wrap(d.Name, 13, null, true).At(0, 8, 0, 0));
                    Ask("Install " + ids.Count + (ids.Count == 1 ? " driver?" : " drivers?"), c, "Install", "Not yet", false, delegate { Queue.Add(new[] { new SetupJob { Key = "drivers", Name = ids.Count == 1 ? names[0].Name : ids.Count + " drivers", Body = j => Drivers.Install(j, ids) } }); drivers.Items.RemoveAll(d => ids.Contains(d.Id)); Plan.Drivers.Clear(); drawDrivers(); Show(At + 1); }); return false;
                } };
        }
    }
}
