using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Halo
{
    // Which files Halo can open: text in Halo Notes, pictures in Halo Photos. Halo tells Windows that it can, in the documented way.
    // Which program is the standard one is decided by the user in Windows' own dialog; Windows takes that from nobody else, and Halo does not work around it.
    class HaloKind { public string Id, App, About, Caps, What; public string[] Ends; }
    static class HaloKinds
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OPENAS { [MarshalAs(UnmanagedType.LPWStr)] public string File, Class; public int Flags; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHOpenWithDialog(IntPtr h, ref OPENAS i); [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
        public static readonly HaloKind Text = new HaloKind { Id = "HaloNotes", App = "Halo Notes", About = "Notes and text files in Halo", Caps = @"Software\Halo\Capabilities", What = "Text", Ends = new[] { ".txt", ".log", ".md", ".ini", ".cfg", ".nfo" } };
        public static readonly HaloKind Pictures = new HaloKind { Id = "HaloPhotos", App = "Halo Photos", About = "Pictures in Halo", Caps = @"Software\Halo\PhotosCapabilities", What = "Picture", Ends = PhotosApp.Kinds };
        const string Classes = @"Software\Classes\";
        static string Run(string exe) { return "\"" + exe + "\" --note \"%1\""; }

        internal static bool Register(IInstallWindows w, HaloKind k, string exe)   // true: something was new
        {
            string cmd = Classes + k.Id + @"\shell\open\command"; if ((w.Get(cmd, "") as string) == Run(exe) && w.Get(@"Software\RegisteredApplications", k.App) as string == k.Caps) return false;
            w.Set(cmd, "", Run(exe)); w.Set(Classes + k.Id, "", k.What); w.Set(Classes + k.Id + @"\Application", "ApplicationName", k.App); w.Set(Classes + k.Id + @"\Application", "ApplicationIcon", exe + ",0"); w.Set(Classes + k.Id + @"\DefaultIcon", "", exe + ",0");
            w.Set(k.Caps, "ApplicationName", k.App); w.Set(k.Caps, "ApplicationDescription", k.About); w.Set(k.Caps, "ApplicationIcon", exe + ",0"); foreach (string e in k.Ends) { w.Set(k.Caps + @"\FileAssociations", e, k.Id); w.Set(Classes + e + @"\OpenWithProgids", k.Id, ""); } w.Set(@"Software\RegisteredApplications", k.App, k.Caps); return true;
        }
        // Everything of the pictures goes; the text part is in Install.Forget, which was there first.
        public static void Forget(IInstallWindows w, string exe)
        {
            HaloKind k = Pictures; string now = w.Get(Classes + k.Id + @"\shell\open\command", "") as string; if (now == null || now.IndexOf(exe, StringComparison.OrdinalIgnoreCase) < 0) return;
            foreach (string e in k.Ends) { string p = Classes + e + @"\OpenWithProgids"; w.Drop(p, k.Id); if (w.Empty(p)) w.DropTree(p); if (w.Empty(Classes + e)) w.DropTree(Classes + e); } w.DropTree(Classes + k.Id); w.Drop(@"Software\RegisteredApplications", k.App); w.DropTree(k.Caps);
        }
        // Shortly after the start; the registry is only written when something changed.
        public static void Begin()
        {
            if (App.Preview) return; ThreadPool.QueueUserWorkItem(delegate { try { var w = new RealWindows(); if (Register(w, Text, Install.Me) | Register(w, Pictures, Install.Me)) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch (Exception e) { Log.Write("file kinds: " + e.Message); } }); HaloTerm.Begin();
        }
        public static bool Ours(HaloKind k) { try { using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + k.Ends[0] + @"\UserChoice")) return r != null && (r.GetValue("ProgId") as string) == k.Id; } catch (Exception) { return false; } }
        // Windows' own question. For text it is the "How do you want to open .txt files" dialog; pictures have several endings, so there Windows 11 shows the page of Halo Photos with all of them.
        public static void Choose(HaloKind k)
        {
            if (App.Preview) return; if (k == Pictures) { Apps.Windows(Install.Build >= 22000 ? "ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(k.App) : "ms-settings:defaultapps"); return; }
            var t = new Thread(delegate() { try { Register(new RealWindows(), k, Install.Me); string f = Path.Combine(Config.Dir, "Halo Notes.txt"); File.WriteAllText(f, "Halo Notes opens your text files now.\r\n"); var o = new OPENAS { File = f, Flags = 1 | 2 | 4 }; SHOpenWithDialog(IntPtr.Zero, ref o); } catch (Exception e) { Log.Write("notes: " + e.Message); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        // When Halo itself cannot show a file that Windows gave it: never leave the user with nothing.
        public static void Elsewhere(string f)
        {
            if (!PhotosApp.Is(f)) { Takeover.Notepad(f); return; } try { Process.Start(new ProcessStartInfo("mspaint.exe", "\"" + f + "\"") { UseShellExecute = true }); } catch (Exception e) { Log.Write("picture: " + e.Message); }
        }

        // The question, once, as a quiet strip on top of the app. Null: already answered, or already so.
        public static Border Offer(HaloKind k)
        {
            var n = Config.Now.Notes; if (App.Preview || (k == Text ? n.AskedText : n.AskedPictures) || Ours(k)) return null; return Strip(k, () => { if (k == Text) n.AskedText = true; else n.AskedPictures = true; Config.Save(); });
        }
        internal static Border Strip(HaloKind k, Action done)
        {
            Border b = null; var a = Ui.T("Open your " + (k == Text ? "text files" : "pictures") + " with " + k.App + "?", 13, null, true); var c = Ui.T(k == Text ? "Windows asks which app: choose Halo Notes and Always" : "Windows opens its list: choose Halo Photos there", 12, Ui.Dim, false).At(0, 1, 0, 0); var words = Ui.Col(a, c); words.VerticalAlignment = VerticalAlignment.Center;
            Action gone = () => { b.Visibility = Visibility.Collapsed; done(); }; var yes = SetTap.Button("Choose", () => { gone(); Choose(k); }, 1); var no = SetTap.Button("Not now", gone, 0); no.Margin = new Thickness(0, 0, 8, 0); var both = Ui.Row(no, yes); DockPanel.SetDock(both, System.Windows.Controls.Dock.Right); var d = new DockPanel(); d.Children.Add(both); d.Children.Add(words);
            return b = new Border { Child = d, Background = Ui.B(26, 168, 196, 255), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 9, 10, 10), Margin = new Thickness(0, 0, 0, 10) };
        }
        // For the settings, on the page with default apps.
        public static void Row(SetPage p)
        {
            p.Card(new SetLine("\uE8A5", "Text files", "Open them with Halo Notes. Windows asks you to confirm", SetTap.Button("Choose", () => Choose(Text), 0)), new SetLine("\uE91B", "Picture files", "Open them with Halo Photos. Windows asks you to confirm", SetTap.Button("Choose", () => Choose(Pictures), 0)));
        }
    }
}
