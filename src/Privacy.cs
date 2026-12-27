using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Foundation;
using Windows.Security.Credentials.UI;

namespace Halo
{
    // Who is at the keyboard? Answers exactly once, on the thread that asked; anything but a clear yes is a no.
    public interface IPrivacyCheck { void Ask(IntPtr hwnd, Action<bool> done); }

    public static class Privacy
    {
        public const string Dots = "\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022";   // always eight, so the length tells nothing
        public static IPrivacyCheck Check = new HaloCheck();
        internal static Func<long> Clock = () => (long)GetTickCount64();   // also counts while the PC sleeps
        internal static Func<bool> IsLocked = () => { double s; bool l; return Welcome.Session(out s, out l) && l; };
        internal static event Action Locked; internal static event Action Dropped;   // nobody waits for the answer any more
        static bool listening;
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        // Lets Windows verify the user (Windows Hello, or else the account password). hwnd: the window that asks.
        public static void Ask(IntPtr hwnd, Action<bool> done)
        {
            bool told = false; Action<bool> once = ok => { if (told) return; told = true; done(ok); };
            try { Check.Ask(hwnd, once); } catch (Exception e) { Log.Write("privacy: " + e.GetType().Name); once(false); }
        }
        public static IntPtr Window(Visual v) { var s = PresentationSource.FromVisual(v) as HwndSource; return s == null ? IntPtr.Zero : s.Handle; }

        internal static void Listen()
        {
            if (listening || App.Preview) return; listening = true; Dispatcher ui = Dispatcher.CurrentDispatcher;
            SystemEvents.SessionSwitch += delegate(object s, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect || e.Reason == SessionSwitchReason.SessionLogoff) ui.BeginInvoke(DispatcherPriority.Send, new Action(SayLocked)); };
        }
        internal static void SayLocked() { Action a = Locked; if (a != null) a(); }
        internal static void SayDropped() { Action a = Dropped; if (a != null) a(); }
    }

    // One eye for a group of private values. They are shown after a yes, for a minute at most, and hide again when the page closes or the PC locks.
    public class PrivacyGate
    {
        public const int Seconds = 60, Patience = 180;
        public bool Shown { get; private set; } public bool Asking { get; private set; } public bool Refused { get; private set; }
        readonly Func<IntPtr> window; readonly List<Action> views = new List<Action>(); readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; int turn; long until; bool closed;
        public PrivacyGate(Func<IntPtr> hwnd) { window = hwnd; tick.Tick += delegate { Step(); }; }
        public int Left { get { return Shown ? (int)Math.Max(0, (until - Privacy.Clock() + 999) / 1000) : 0; } }
        public void Watch(Action draw) { views.Add(draw); draw(); }   // draw is called whenever something changes
        public void Forget() { views.Clear(); }
        void Raise() { foreach (Action a in views.ToArray()) a(); }
        public void Toggle()
        {
            if (closed || Asking) return; if (Shown) { Hide(); return; }
            int me = ++turn; Asking = true; Refused = false; until = Privacy.Clock() + Patience * 1000L; Privacy.Listen(); Privacy.Locked -= Hide; Privacy.Locked += Hide; tick.Start(); Raise();
            Privacy.Ask(window(), ok =>
            {
                if (me != turn || closed) return;   // too late: the page is gone, the PC was locked or it took too long
                Asking = false; if (!ok || Privacy.IsLocked()) { Hide(); Refused = true; Raise(); return; }
                Shown = true; until = Privacy.Clock() + Seconds * 1000L; Raise();
            });
        }
        internal void Step()
        {
            if (Shown || Asking) { if (Privacy.Clock() >= until || Shown && Privacy.IsLocked()) Hide(); else if (Shown) Raise(); } else tick.Stop();
        }
        public void Hide() { turn++; tick.Stop(); Privacy.Locked -= Hide; Refused = false; if (!Shown && !Asking) return; bool was = Asking; Shown = Asking = false; Raise(); if (was) Privacy.SayDropped(); }
        public void Close() { closed = true; Hide(); Forget(); }
    }

    // The real thing: Windows' own dialogs. Halo never sees what is typed into Windows Hello; the password of the fallback is only held in unmanaged memory and wiped at once.
    class WindowsCheck : IPrivacyCheck
    {
        [ComImport, Guid("39E050C3-4E74-441A-8DC0-B81104DF949C"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
        internal interface IUserConsentVerifierInterop { IAsyncOperation<UserConsentVerificationResult> RequestVerificationForWindowAsync(IntPtr window, [MarshalAs(UnmanagedType.HString)] string message, [In] ref Guid riid); }
        const string Why = "Show your private details in Halo";
        static bool busy;   // one question at a time

        public async void Ask(IntPtr hwnd, Action<bool> done)
        {
            if (App.Preview || busy || hwnd == IntPtr.Zero) { done(false); return; } bool ok = false; busy = true;
            try { bool? hello = await Hello(hwnd); ok = hello ?? await Task.Run(() => Password.Ask(hwnd)); }
            catch (Exception e) { Log.Write("privacy: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8")); }
            finally { busy = false; }
            done(ok);
        }
        static Task<T> Wait<T>(IAsyncOperation<T> op)
        {
            var t = new TaskCompletionSource<T>(); op.Completed = delegate(IAsyncOperation<T> o, AsyncStatus s) { try { if (s == AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else if (s == AsyncStatus.Canceled) t.TrySetCanceled(); else t.TrySetException(o.ErrorCode ?? new Exception("failed")); } catch (Exception e) { t.TrySetException(e); } }; return t.Task;
        }
        internal static object Factory() { return System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeMarshal.GetActivationFactory(typeof(UserConsentVerifier)); }
        // null = this PC or account has no Windows Hello
        internal static async Task<bool?> Hello(IntPtr hwnd)
        {
            try
            {
                if (await Wait(UserConsentVerifier.CheckAvailabilityAsync()) != UserConsentVerifierAvailability.Available) return null;
                Guid g = typeof(IAsyncOperation<UserConsentVerificationResult>).GUID; var r = await Wait(((IUserConsentVerifierInterop)Factory()).RequestVerificationForWindowAsync(hwnd, Why, ref g));
                if (r == UserConsentVerificationResult.Verified) return true;
                return r == UserConsentVerificationResult.DeviceNotPresent || r == UserConsentVerificationResult.NotConfiguredForUser || r == UserConsentVerificationResult.DisabledByPolicy ? (bool?)null : false;
            }
            catch (Exception e) { Log.Write("privacy, hello: " + e.GetType().Name + " 0x" + e.HResult.ToString("X8")); return null; }
        }

        internal static class Password
        {
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct INFO { public int Size; public IntPtr Parent; public string Message, Caption; public IntPtr Banner; }
            [DllImport("credui.dll", CharSet = CharSet.Unicode, EntryPoint = "CredUIPromptForWindowsCredentialsW")] static extern int Prompt(ref INFO i, int error, ref uint package, IntPtr given, uint givenSize, out IntPtr got, out uint gotSize, ref bool save, int flags);
            [DllImport("credui.dll", CharSet = CharSet.Unicode, EntryPoint = "CredPackAuthenticationBufferW", SetLastError = true)] internal static extern bool Pack(int flags, string user, string pass, IntPtr buf, ref int size);
            [DllImport("credui.dll", CharSet = CharSet.Unicode, EntryPoint = "CredUnPackAuthenticationBufferW", SetLastError = true)] static extern bool Unpack(int flags, IntPtr buf, uint size, IntPtr user, ref int userLen, IntPtr domain, ref int domainLen, IntPtr pass, ref int passLen);
            [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "LogonUserW", SetLastError = true)] static extern bool LogonUser(string user, string domain, IntPtr pass, int type, int provider, out IntPtr token);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
            [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory")] internal static extern void Zero(IntPtr p, IntPtr n);
            [DllImport("ole32.dll")] static extern void CoTaskMemFree(IntPtr p);
            const int Wrong = 1326;

            public static bool Ask(IntPtr hwnd)
            {
                string me = WindowsIdentity.GetCurrent().Name; int error = 0;
                for (int i = 0; i < 3; i++)
                {
                    IntPtr given = IntPtr.Zero, got = IntPtr.Zero; uint gotSize = 0; int n = 0; try
                    {
                        Pack(4, me, "", IntPtr.Zero, ref n); if (n > 0) { given = Marshal.AllocHGlobal(n); if (!Pack(4, me, "", given, ref n)) n = 0; }   // the name is filled in
                        var info = new INFO { Parent = hwnd, Message = Why + ". Use the password you sign in to this PC with.", Caption = "Halo" }; info.Size = Marshal.SizeOf(typeof(INFO)); uint package = 0; bool save = false;
                        if (Prompt(ref info, error, ref package, n > 0 ? given : IntPtr.Zero, (uint)n, out got, out gotSize, ref save, 1) != 0) return false;   // cancelled
                        error = Open(got, gotSize, Logon); if (error == 0) return true; if (error != Wrong) { Log.Write("privacy: the password could not be checked (" + error + ")"); return false; }
                    }
                    finally { if (given != IntPtr.Zero) Marshal.FreeHGlobal(given); if (got != IntPtr.Zero) { Zero(got, new IntPtr(gotSize)); CoTaskMemFree(got); } }
                }
                return false;
            }
            // Takes the password out of Windows' packet, hands it on and wipes it.
            internal static int Open(IntPtr buf, uint size, Func<IntPtr, int> use)
            {
                const int Max = 1024; int a = Max, b = Max, c = Max; IntPtr m = Marshal.AllocHGlobal(Max * 6); try
                {
                    Zero(m, new IntPtr(Max * 6)); IntPtr pass = IntPtr.Add(m, Max * 4); if (!Unpack(1, buf, size, m, ref a, IntPtr.Add(m, Max * 2), ref b, pass, ref c)) return Marshal.GetLastWin32Error(); return use(pass);
                }
                finally { Zero(m, new IntPtr(Max * 6)); Marshal.FreeHGlobal(m); }
            }
            // Always the account that is signed in now, whatever name was typed.
            internal static int Logon(IntPtr pass)
            {
                using (var me = WindowsIdentity.GetCurrent())
                {
                    string[] n = me.Name.Split(new[] { '\\' }, 2); string user = n[n.Length - 1], domain = n.Length > 1 ? n[0] : "."; IntPtr t = IntPtr.Zero; int e = 0;
                    if (!LogonUser(user, domain, pass, 3, 0, out t)) { e = Marshal.GetLastWin32Error(); if (e != 1385) return e; if (!LogonUser(user, domain, pass, 2, 0, out t)) return Marshal.GetLastWin32Error(); }   // 1385: this kind of sign-in is not allowed here, so try the ordinary one
                    try { using (var who = new WindowsIdentity(t)) return who.User == me.User ? 0 : Wrong; } finally { CloseHandle(t); }
                }
            }
        }
    }
}
