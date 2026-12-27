using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Security.Credentials;

namespace Halo
{
    // ---- which ways there are to sign in. -1: Windows does not say
    class SignInNow { public bool Online, Admin, Work, Eye, Pad; public int Pin = -1, Face = -1, Finger = -1, Days = -1; }   // Work: an account of a company or school. Eye, Pad: a camera or reader that can do it
    static class SignInWays
    {
        [DllImport("winbio.dll")] static extern int WinBioEnumBiometricUnits(uint factor, out IntPtr list, out IntPtr n); [DllImport("winbio.dll")] static extern int WinBioFree(IntPtr p);
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserChangePassword(string where, string who, IntPtr old, IntPtr fresh);
        public static Func<SignInNow> Read = Real;
        static bool Device(uint factor) { try { IntPtr l, n; if (WinBioEnumBiometricUnits(factor, out l, out n) != 0) return false; if (l != IntPtr.Zero) WinBioFree(l); return n.ToInt64() > 0; } catch (Exception) { return false; } }
        internal static bool Local { get { return string.Equals(Environment.UserDomainName, Environment.MachineName, StringComparison.OrdinalIgnoreCase); } }
        static SignInNow Real()
        {
            SetMe me = SetMore.Me(); var o = new SignInNow { Online = me.Online, Admin = me.Admin, Work = !me.Online && !Local }; if (App.Preview) return o; try { o.Pin = Blue.Get(KeyCredentialManager.IsSupportedAsync(), 5000) ? 1 : 0; } catch (Exception e) { Log.Write("pin: " + e.Message); }
            o.Eye = Device(2); o.Pad = Device(8); try { using (var i = WindowsIdentity.GetCurrent()) { object v = SetSystem.Now.Get("HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\WinBio\\AccountInfo\\" + i.User.Value, "EnrolledFactors"); int f = v is int ? (int)v : 0; o.Face = (f & 2) != 0 ? 1 : 0; o.Finger = (f & 8) != 0 ? 1 : 0; } } catch (Exception e) { Log.Write("hello: " + e.Message); }
            if (!o.Online && !o.Work) o.Days = People.PasswordDays(Environment.UserName); return o;
        }
        // The two passwords go from the boxes straight to Windows. null = changed
        internal static string Change(SecureString old, SecureString fresh)
        {
            if (App.Preview) return "Not in a preview"; IntPtr a = IntPtr.Zero, b = IntPtr.Zero; try { a = Marshal.SecureStringToGlobalAllocUnicode(old); b = Marshal.SecureStringToGlobalAllocUnicode(fresh); return Why(NetUserChangePassword(null, null, a, b)); } finally { if (a != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(a); if (b != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(b); }
        }
        internal static string Why(int e) { return e == 0 ? null : e == 86 ? "The old password is not right." : e == 2245 || e == 1325 ? "This PC has rules for passwords, and the new one does not fit: it is too short, too simple, used before, or too soon after the last." : e == 1909 ? "Too many wrong tries. Wait a while." : e == 5 ? "Windows does not allow this account to change its password." : "Windows did not change it (" + e + ")."; }
    }

    // ---- the other accounts on this PC
    class Person { public string Name = "", Full = "", Sid = "", Mail = ""; public uint Rid; public bool Admin, Off, Me, In; public string Shown { get { return Full != "" ? Full : Name; } } }   // Off: switched off; In: signed in now
    static class People
    {
        [StructLayout(LayoutKind.Sequential)] struct USER20 { public IntPtr Name, Full, Comment; public uint Flags, Id; } [StructLayout(LayoutKind.Sequential)] struct USER24 { public int Online; public uint Flags; public IntPtr Provider, Mail, Sid; } [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct USER1 { public string Name; public IntPtr Password; public uint Age, Kind; public string Home, Comment; public uint Flags; public string Script; }
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserEnum(string s, int level, int filter, out IntPtr b, int most, out int n, out int all, ref int next); [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserGetInfo(string s, string user, int level, out IntPtr b); [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr b);
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserAdd(string s, int level, ref USER1 u, out int bad); [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserDel(string s, string user);
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetLocalGroupGetMembers(string s, string grp, int level, out IntPtr b, int most, out int n, out int all, IntPtr next); [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetLocalGroupAddMembers(string s, string grp, int level, ref IntPtr sid, int n); [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetLocalGroupDelMembers(string s, string grp, int level, ref IntPtr sid, int n);
        [DllImport("userenv.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteProfile(string sid, string path, string pc);
        [StructLayout(LayoutKind.Sequential)] struct WTS { public int Id; public IntPtr Station; public int State; } [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSEnumerateSessions(IntPtr s, int zero, int one, out IntPtr b, out int n); [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr s, int id, int what, out IntPtr b, out int n); [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr b);
        public static Func<List<Person>> Read = Real;
        static string S(IntPtr p) { return p == IntPtr.Zero ? "" : (Marshal.PtrToStringUni(p) ?? "").Trim(); }
        // Groups have another name in every language; their number is the same everywhere.
        static string Group(WellKnownSidType t) { string s = new SecurityIdentifier(t, null).Translate(typeof(NTAccount)).Value; return s.Substring(s.IndexOf('\\') + 1); }
        static HashSet<string> Members(WellKnownSidType t) { var h = new HashSet<string>(); IntPtr b; int n, all; if (NetLocalGroupGetMembers(null, Group(t), 0, out b, -1, out n, out all, IntPtr.Zero) != 0) return h; try { for (int i = 0; i < n; i++) h.Add(new SecurityIdentifier(Marshal.ReadIntPtr(b, i * IntPtr.Size)).Value); } finally { NetApiBufferFree(b); } return h; }
        static HashSet<string> Inside()
        {
            var h = new HashSet<string>(StringComparer.OrdinalIgnoreCase); IntPtr b; int n; if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out b, out n)) return h; try { int size = Marshal.SizeOf(typeof(WTS)); for (int i = 0; i < n; i++) { var w = (WTS)Marshal.PtrToStructure(b + i * size, typeof(WTS)); IntPtr s; int k; if (!WTSQuerySessionInformation(IntPtr.Zero, w.Id, 5, out s, out k)) continue; string u = S(s); WTSFreeMemory(s); if (u != "") h.Add(u); } } finally { WTSFreeMemory(b); } return h;
        }
        static List<Person> Real()
        {
            var l = new List<Person>(); string me; using (var i = WindowsIdentity.GetCurrent()) me = i.User.Value; var admins = Members(WellKnownSidType.BuiltinAdministratorsSid); var inside = Inside(); IntPtr b; int n, all, next = 0; int e = NetUserEnum(null, 20, 2, out b, -1, out n, out all, ref next); if (e != 0) throw new System.ComponentModel.Win32Exception(e);
            try { int size = Marshal.SizeOf(typeof(USER20)); for (int i = 0; i < n; i++) { var u = (USER20)Marshal.PtrToStructure(b + i * size, typeof(USER20)); var x = new Person { Name = S(u.Name), Full = S(u.Full), Rid = u.Id, Off = (u.Flags & 2) != 0 }; if (x.Name == "" || x.Off && x.Rid < 1000) continue; try { x.Sid = new NTAccount(Environment.MachineName, x.Name).Translate(typeof(SecurityIdentifier)).Value; } catch (IdentityNotMappedException) { continue; } x.Admin = admins.Contains(x.Sid); x.Me = x.Sid == me; x.In = inside.Contains(x.Name); IntPtr d; if (NetUserGetInfo(null, x.Name, 24, out d) == 0) { var o = (USER24)Marshal.PtrToStructure(d, typeof(USER24)); if (o.Online != 0) x.Mail = S(o.Mail); NetApiBufferFree(d); } l.Add(x); } } finally { NetApiBufferFree(b); }
            return l.OrderByDescending(x => x.Me).ThenBy(x => x.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static int PasswordDays(string user) { try { IntPtr b; if (NetUserGetInfo(null, user, 1, out b) != 0) return -1; try { return (int)(((USER1)Marshal.PtrToStructure(b, typeof(USER1))).Age / 86400); } finally { NetApiBufferFree(b); } } catch (Exception) { return -1; } }

        // Why this cannot be somebody's name, or null.
        internal static string BadName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Type a name."; if (s.Length > 20) return "A name has 20 letters at most."; if (s.IndexOfAny("\"/\\[]:;|=,+*?<>@%".ToCharArray()) >= 0 || s.Any(char.IsControl) || s != s.Trim() || s.EndsWith(".")) return "Use letters, numbers, spaces and dashes only."; if (s.Trim('.', ' ') == "") return "Use letters in the name."; return s.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) ? "The PC itself has that name." : null;
        }
        // Why this account may not be changed, or null. gone: it is about to be removed. Somebody must be left who can manage this PC.
        internal static string Refuse(List<Person> all, string sid, string asker, bool gone, bool admin)
        {
            Person x = all.Find(p => p.Sid == sid); if (x == null) return "That account is not there any more."; if (x.Rid < 1000) return "This account belongs to Windows itself."; if (x.Sid == asker) return gone ? "You cannot remove your own account." : "You cannot change your own type. Another administrator can.";
            if (gone && x.In) return x.Shown + " is still signed in. Sign that account out first."; return (gone || !admin) && x.Admin && !all.Any(p => p.Sid != sid && p.Admin && !p.Off) ? "This is the last administrator of this PC." : null;
        }
        static void Sure(int e) { if (e != 0) throw new AdminNo(e == 2224 || e == 1379 ? "There is already an account or group with that name." : e == 2245 || e == 1325 ? "This PC has rules for passwords, and this one does not fit." : e == 2202 ? "Windows does not accept that name." : e == 5 ? "Windows did not allow it." : "Windows did not do it (" + e + ")."); }
        static int Join(WellKnownSidType t, string sid, bool add) { var s = new SecurityIdentifier(sid); var b = new byte[s.BinaryLength]; s.GetBinaryForm(b, 0); IntPtr p = Marshal.AllocHGlobal(b.Length); try { Marshal.Copy(b, 0, p, b.Length); int e = add ? NetLocalGroupAddMembers(null, Group(t), 0, ref p, 1) : NetLocalGroupDelMembers(null, Group(t), 0, ref p, 1); return add && e == 1378 || !add && e == 1377 ? 0 : e; } finally { Marshal.FreeHGlobal(p); } }   // already in, already out: fine

        // ---- the helper with administrator rights
        internal static Dictionary<string, object> AdminAdd(Dictionary<string, object> d)
        {
            string name = PageAdmin.Text(d, "name"), pass = PageAdmin.Text(d, "password"), no = BadName(name); if (no != null) throw new AdminNo(no); if (pass.Length > 127) throw new AdminNo("That password is too long."); IntPtr p = Marshal.StringToHGlobalUni(pass);
            try { var u = new USER1 { Name = name, Password = p, Kind = 1, Flags = 0x10201u | (pass == "" ? 0x20u : 0) }; int bad; Sure(NetUserAdd(null, 1, ref u, out bad)); } finally { Marshal.ZeroFreeGlobalAllocUnicode(p); d.Remove("password"); }
            string sid = new NTAccount(Environment.MachineName, name).Translate(typeof(SecurityIdentifier)).Value; int e = Join(WellKnownSidType.BuiltinUsersSid, sid, true); if (e != 0) { NetUserDel(null, name); Sure(e); } return null;
        }
        internal static Dictionary<string, object> AdminKind(Dictionary<string, object> d, SecurityIdentifier who) { string sid = PageAdmin.Text(d, "sid"); bool admin = PageAdmin.Yes(d, "admin"); string no = Refuse(Real(), sid, who.Value, false, admin); if (no != null) throw new AdminNo(no); if (!admin) Sure(Join(WellKnownSidType.BuiltinUsersSid, sid, true)); Sure(Join(WellKnownSidType.BuiltinAdministratorsSid, sid, admin)); return null; }   // first in Users, so the account always belongs somewhere
        internal static Dictionary<string, object> AdminRemove(Dictionary<string, object> d, SecurityIdentifier who)
        {
            string sid = PageAdmin.Text(d, "sid"); var all = Real(); string no = Refuse(all, sid, who.Value, true, false); if (no != null) throw new AdminNo(no); Person x = all.Find(p => p.Sid == sid); Sure(NetUserDel(null, x.Name)); var o = new Dictionary<string, object>();
            if (PageAdmin.Yes(d, "files") && !DeleteProfile(sid, null, null)) { int e = Marshal.GetLastWin32Error(); if (e != 2) { Log.Write("profile: " + e); o["say"] = "The account is gone, but its files are still in the Users folder."; } } return o;
        }
    }

    // ---- the picture of the account
    static class Portrait
    {
        internal static readonly int[] Sizes = { 32, 40, 48, 64, 96, 192, 208, 240, 424, 448, 1080 }; const string Key = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\AccountPicture\\Users\\";
        public static List<string> Ready() { try { return Directory.GetFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft\\User Account Pictures"), "*.png").Where(f => new FileInfo(f).Length > 4000).Take(8).ToList(); } catch (Exception) { return new List<string>(); } }
        // The largest square in the middle, not larger than Windows needs.
        internal static Int32Rect Middle(int w, int h) { int n = Math.Min(w, h); return new Int32Rect((w - n) / 2, (h - n) / 2, n, n); }
        internal static BitmapSource Square(BitmapSource b, int px) { var c = new CroppedBitmap(b, Middle(b.PixelWidth, b.PixelHeight)); double k = (double)px / c.PixelWidth; var t = new TransformedBitmap(c, new ScaleTransform(k, k)); t.Freeze(); return t; }
        static BitmapSource Open(Stream s) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); if (b.PixelWidth < 16 || b.PixelHeight < 16) throw new AdminNo("That picture is too small."); return b; }
        internal static byte[] Jpg(BitmapSource b) { var e = new JpegBitmapEncoder { QualityLevel = 93 }; e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
        internal static byte[] Load(string file)
        {
            int turn = 1; using (var s = File.OpenRead(file)) { try { var f = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); var m = f.Metadata as BitmapMetadata; object v = m == null ? null : m.GetQuery("/app1/ifd/{ushort=274}"); if (v is ushort) turn = (ushort)v; } catch (Exception) { } }   // photos from a phone lie on their side
            using (var s = File.OpenRead(file)) { BitmapSource b = Open(s); int n = Math.Min(1080, Math.Min(b.PixelWidth, b.PixelHeight)); b = Square(b, n); int angle = turn == 6 ? 90 : turn == 3 ? 180 : turn == 8 ? 270 : 0; if (angle != 0) b = new TransformedBitmap(b, new RotateTransform(angle)); return Jpg(b); }
        }
        // null = done. First the way without an administrator; not every Windows still listens to that.
        public static string Set(byte[] jpg)
        {
            if (App.Preview) return "Not in a preview"; string was = SetMore.Me().Picture, f = Path.Combine(Path.GetTempPath(), "halo-picture-" + Guid.NewGuid().ToString("N") + ".jpg"); try { File.WriteAllBytes(f, jpg); var file = Blue.Get(Windows.Storage.StorageFile.GetFileFromPathAsync(f), 5000); if (Blue.Get(Windows.System.UserProfile.UserInformation.SetAccountPictureAsync(file), 10000) == Windows.System.UserProfile.SetAccountPictureResult.Success) for (int i = 0; i < 12; i++) { if (SetMore.Me().Picture != was) return null; Thread.Sleep(250); } } catch (Exception e) { Log.Write("picture, plain way: " + e.Message); } finally { try { File.Delete(f); } catch (Exception) { } }
            AdminReply r = PageAdmin.Ask("picture", new Dictionary<string, object> { { "jpg", Convert.ToBase64String(jpg) } }, 60000); return r.Ok ? null : r.Say;
        }
        // The helper: writes the picture in all of Windows' sizes and tells Windows where they are. Only for the user who asked.
        internal static Dictionary<string, object> AdminSet(Dictionary<string, object> d, SecurityIdentifier who)
        {
            byte[] jpg = Convert.FromBase64String(PageAdmin.Text(d, "jpg")); if (jpg.Length < 100 || jpg.Length > 6 << 20 || who == null || !Regex.IsMatch(who.Value, "^S-1-(5-21|12-1)-[0-9-]+\\z")) throw new AdminNo("That picture cannot be used."); BitmapSource b; using (var m = new MemoryStream(jpg)) b = Open(m); if (b.PixelWidth > 2200 || b.PixelHeight > 2200) throw new AdminNo("That picture is too large.");
            string root = Path.Combine(Directory.GetParent(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments)).FullName, "AccountPictures"), dir = Path.Combine(root, who.Value), id = Guid.NewGuid().ToString("B").ToUpperInvariant(); Directory.CreateDirectory(dir); foreach (string x in new[] { root, dir }) if ((File.GetAttributes(x) & FileAttributes.ReparsePoint) != 0) throw new AdminNo("Windows\u2019 folder for pictures is not where it should be.");
            var made = new Dictionary<string, string>(); foreach (int n in Sizes) { string f = Path.Combine(dir, id + "-Image" + n + ".jpg"); using (var o = new FileStream(f, FileMode.CreateNew)) { byte[] x = Jpg(Square(b, n)); o.Write(x, 0, x.Length); } made["Image" + n] = f; } using (var k = Registry.LocalMachine.CreateSubKey(Key + who.Value)) foreach (var x in made) k.SetValue(x.Key, x.Value, RegistryValueKind.String); return null;
        }
    }

    static partial class SetPages
    {
        public static void PicturePage(SetPage p)
        {
            var disc = new global::System.Windows.Shapes.Ellipse { Width = 132, Height = 132, Fill = Ui.Hover }; var say = SetPaint.Wrap("A new picture shows on the sign-in screen, in Halo and in apps that ask for it. With a Microsoft account Windows may also put it online.", 12.5, Ui.Dim, false); say.Margin = new Thickness(22, 0, 0, 0); say.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); DockPanel.SetDock(disc, global::System.Windows.Controls.Dock.Left); d.Children.Add(disc); d.Children.Add(say); var card = p.Card(new Border { Child = d, Padding = new Thickness(20) });
            Action<string> show = f => p.Load(() => { try { return f == "" ? null : Small(f); } catch (Exception) { return null; } }, b => { if (b != null) disc.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; }); Action load = () => p.Load(() => { try { return SetMore.Me().Picture; } catch (Exception) { return ""; } }, show); load(); bool busy = false; SetLine line = null;
            Action<string> use = f =>
            {
                if (busy || App.Preview) return; busy = true; line.Say("Setting your picture\u2026"); string no = null; Work(p, () => { no = "Windows did not take it over."; byte[] j; try { j = Portrait.Load(f); } catch (AdminNo e) { no = e.Message; return; } catch (Exception e) { Log.Write("picture: " + e.Message); no = "Halo cannot open that picture."; return; } no = Portrait.Set(j); }, () => { busy = false; line.Say(no == null ? "Done. The sign-in screen shows it the next time" : no); if (no == null) load(); });
            };
            line = new SetLine("\uE91B", "Choose a picture", "Halo takes the middle of it", SetTap.Button("Choose", () => { string f = File1(p, "Choose your picture", "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.heic;*.tif;*.tiff"); if (f != null) use(f); }, 1)) { Key = "Picture" }; p.Card(line);
            p.Load(Portrait.Ready, l => { if (l.Count == 0) return; var t = new SetTiles { Least = 84, Gap = 10 }; foreach (string x in l) { string f = x; var pic = new global::System.Windows.Shapes.Ellipse { Width = 70, Height = 70, Fill = Ui.Hover }; t.Children.Add(new SetTap(pic, () => use(f), 1, 26) { Padding = new Thickness(6), CornerRadius = new CornerRadius(12) }); p.Load(() => { try { return Small(f); } catch (Exception) { return null; } }, b => { if (b != null) pic.Fill = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; }); } p.Card(new SetLine("\uE8B9", "Pictures of Windows", null, null), new Border { Child = t, Padding = new Thickness(14, 0, 14, 14), Tag = "joined" }); });
            p.Card(Outside("\uE722", "Take one with the camera", "On the page of Windows", "ms-settings:yourinfo"));
        }

        static PasswordBox Hidden1(string hint, out FrameworkElement view) { var b = new PasswordBox { FontSize = 14, Foreground = Ui.White, CaretBrush = Ui.White, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 6, 4, 7), MaxLength = 127 }; view = Ui.Col(Ui.T(hint, 12, Ui.Dim, false).At(2, 10, 0, 4), new Border { Child = b, Background = SetPaint.Well, CornerRadius = new CornerRadius(7) }); global::System.Windows.Automation.AutomationProperties.SetName(b, hint); return b; }
        static bool Same(SecureString a, SecureString b) { IntPtr x = IntPtr.Zero, y = IntPtr.Zero; try { x = Marshal.SecureStringToGlobalAllocUnicode(a); y = Marshal.SecureStringToGlobalAllocUnicode(b); if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (Marshal.ReadInt16(x, i * 2) != Marshal.ReadInt16(y, i * 2)) return false; return true; } finally { if (x != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(x); if (y != IntPtr.Zero) Marshal.ZeroFreeGlobalAllocUnicode(y); } }
        public static void SignInPage(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 5); p.Card(new SetLine("\uE72E", "Why some of this opens Windows", "A PIN, face or finger may only be asked by Windows\u2019 own safe window. No other program can, and that is what keeps them safe", null)); p.Card(p.Switch("\uE8EA", "Lock when I walk away", "Windows locks when your phone, paired by Bluetooth, is out of reach", () => Num("HKCU\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon", "EnableGoodbye", 0) != 0, v => Sys.Put("HKCU\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon", "EnableGoodbye", v ? 1 : 0, RegistryValueKind.DWord)));
            Get(p, card, "PIN", SignInWays.Read, s =>
            {
                Func<string, string, string, int, string, string, SetLine> row = (g, title, sub, n, button, to) => new SetLine(g, title, sub, Ui.Row(Ui.T(n > 0 ? "Set up" : n == 0 ? "Not set up" : "Unknown", 12.5, n > 0 ? SetPaint.Good : Ui.Dim, false).At(0, 0, 12, 0), SetTap.Button(button, () => SetView.Launch(to), 0)));
                SetLine pass = s.Online ? new SetLine("\uE8D7", "Password", "The one of your Microsoft account", SetTap.Button("Change online", () => { if (!App.Preview) SetView.Launch("https://account.microsoft.com/security"); }, 0)) : s.Work ? new SetLine("\uE8D7", "Password", "Your company or school looks after it", null) : new SetLine("\uE8D7", "Password", "Only for this PC" + (s.Days < 0 ? "" : s.Days == 0 ? ", changed today" : s.Days == 1 ? ", changed yesterday" : ", changed " + s.Days + " days ago"), SetTap.Button("Change", () => NewPassword(p), 0));
                Put(p, card, new UIElement[] { row("\uE75F", "PIN", "Only works on this PC, and never leaves it", s.Pin, s.Pin > 0 ? "Change" : "Set up", "ms-settings:signinoptions"), s.Eye || s.Face > 0 ? row("\uE8D4", "Face", "The camera knows you", s.Face, s.Face > 0 ? "Improve" : "Set up", "ms-settings:signinoptions-launchfaceenrollment") : Fact("\uE8D4", "Face", "Needs a camera made for it", "Not on this PC", Ui.Dim), s.Pad || s.Finger > 0 ? row("\uE928", "Finger", "The reader knows your finger", s.Finger, s.Finger > 0 ? "Add another" : "Set up", "ms-settings:signinoptions-launchfingerprintenrollment") : Fact("\uE928", "Finger", "Needs a fingerprint reader", "Not on this PC", Ui.Dim),
                    pass, new SetLine("\uE88E", "Security key", "A small key for USB or NFC. Windows does not tell Halo if you have one", SetTap.Button("Set up", () => SetView.Launch("ms-settings:signinoptions-launchsecuritykeyenrollment"), 0)) });
            });
        }
        static void NewPassword(SetPage p)
        {
            FrameworkElement a, b, c; var old = Hidden1("The password you have now", out a); var one = Hidden1("The new one", out b); var two = Hidden1("The new one again", out c); p.View.Ask("Change your password", Ui.Col(SetPaint.Wrap("Leave the first box empty if you have no password. Write the new one down in a safe place: nobody can look it up for you.", 12.5, Ui.Dim, false), a, b, c), "Change", "Cancel", false, delegate
            {
                SecureString o = old.SecurePassword, x = one.SecurePassword, y = two.SecurePassword; old.Clear(); one.Clear(); two.Clear(); if (x.Length == 0) { Says(p, "Nothing was changed", "Type a new password. Halo does not take a password away."); return; } if (!Same(x, y)) { Says(p, "Nothing was changed", "The two new passwords are not the same."); return; } string no = null; Work(p, () => { no = "Windows did not change it."; no = SignInWays.Change(o, x); }, () => { o.Dispose(); x.Dispose(); y.Dispose(); Says(p, no == null ? "Your password is changed" : "Nothing was changed", no ?? "Use the new one the next time you sign in."); });
            }, null); old.Dispatcher.BeginInvoke(new Action(delegate { old.Focus(); }), DispatcherPriority.Input);
        }

        public static void PeoplePage(SetPage p)
        {
            var card = p.Card(); p.Wait(card, 3); bool busy = false; Action load = null; Action<string, Dictionary<string, object>, string> go = (verb, d, done) => { if (busy) return; busy = true; AdminReply r = null; Work(p, () => r = PageAdmin.Ask(verb, d, 120000), () => { busy = false; if (r == null || !r.Ok) { if (r == null || !r.Cancelled) Says(p, "Nothing was changed", r == null ? "Something went wrong." : r.Say); } else Says(p, "Done", r.Say == "" ? done : r.Say); load(); }); };
            load = () => Get(p, card, "Other users", People.Read, all =>
            {
                var rows = new List<UIElement>(); var others = all.Where(x => !x.Me).ToList(); if (others.Count == 0) rows.Add(new SetLine("\uE716", "Nobody else", all.Count == 0 ? "This PC does not name any local account" : "You are the only one with an account on this PC", null));
                foreach (Person y in others)
                {
                    Person x = y; var kind = new SetPick(new[] { "Standard", "Administrator" }, x.Admin ? 1 : 0, n => { string no = People.Refuse(all, x.Sid, "", false, n == 1); if (no != null) { Says(p, "This stays as it is", no); load(); return; } if (n == 1) p.View.Ask("Make " + x.Shown + " an administrator?", SetPaint.Wrap("An administrator can change everything on this PC: install programs, see the files of others, and remove your account.", 12.5, Ui.Dim, false), "Make administrator", "Cancel", true, () => go("user-kind", new Dictionary<string, object> { { "sid", x.Sid }, { "admin", true } }, x.Shown + " is an administrator from the next sign-in."), load); else p.View.Ask("Make " + x.Shown + " a standard user?", SetPaint.Wrap("It can then no longer install programs for everyone or change the PC without a password of an administrator.", 12.5, Ui.Dim, false), "Make standard", "Cancel", false, () => go("user-kind", new Dictionary<string, object> { { "sid", x.Sid }, { "admin", false } }, x.Shown + " is a standard user from the next sign-in."), load); });
                    rows.Add(new SetLine("\uE77B", x.Shown, string.Join(", ", new[] { x.Mail != "" ? x.Mail : x.Full != "" && x.Full != x.Name ? x.Name : "Only on this PC", x.Off ? "switched off" : null, x.In ? "signed in now" : null }.Where(s => s != null)), Ui.Row(kind, SetTap.Button("Remove", delegate
                    {
                        string no = People.Refuse(all, x.Sid, "", true, false); if (no != null) { Says(p, "This account stays", no); return; } bool files = false; var also = new SetLine(null, "Delete its files too", "Documents, pictures, desktop: everything of " + x.Shown, new SetToggle(() => files, v => files = v)); p.View.Ask("Remove " + x.Shown + "?", Ui.Col(SetPaint.Wrap(x.Shown + " can no longer sign in here. This cannot be undone. " + (x.Mail != "" ? "The Microsoft account itself stays." : ""), 12.5, Ui.Dim, false), new Border { Child = also, Margin = new Thickness(-16, 8, -16, 0) }), "Remove", "Cancel", true, () => go("user-remove", new Dictionary<string, object> { { "sid", x.Sid }, { "files", files } }, x.Shown + " is gone." + (files ? " Its files too." : " Its files are still in the Users folder.")), null);
                    }, 0).At(8, 0, 0, 0))));
                }
                ((SetLine)rows[0]).Key = "Other users"; Put(p, card, rows);
            }); load();
            p.Card(new SetLine("\uE8FA", "Add someone", "An account only for this PC. No e-mail address needed", SetTap.Button("Add", delegate
            {
                FrameworkElement a, b; var name = new SetField("", "Name", null, null, false); var one = Hidden1("Password. Empty means none", out a); var two = Hidden1("The password again", out b); p.View.Ask("Who is it?", Ui.Col(SetPaint.Wrap("They get their own desktop and files, as a standard user.", 12.5, Ui.Dim, false).At(0, 0, 0, 12), name, a, b), "Add", "Cancel", false, delegate
                {
                    string who = name.Box.Text.Trim(), no = People.BadName(who), x = one.Password, y = two.Password; one.Clear(); two.Clear(); if (no == null && x != y) no = "The two passwords are not the same."; if (no != null) { Says(p, "Nobody was added", no); return; } go("user-add", new Dictionary<string, object> { { "name", who }, { "password", x } }, who + " can sign in now.");
                }, null); name.Dispatcher.BeginInvoke(new Action(delegate { name.Box.Focus(); }), DispatcherPriority.Input);
            }, 1)), Outside("\uE716", "Someone with a Microsoft account, or a child", "Microsoft checks who it is, so this goes on in Windows", "ms-settings:otherusers"));
        }
    }
}
