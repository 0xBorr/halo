using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace HaloGlow
{
    // A small piece of Direct3D 11: exactly what one full-screen scene needs. Shared by the sign-in screen and the greeting.
    static class Gpu
    {
        // ---- calls by place in the interface table
        static readonly Dictionary<Type, Dictionary<IntPtr, Delegate>> known = new Dictionary<Type, Dictionary<IntPtr, Delegate>>();
        static T F<T>(IntPtr o, int slot) where T : class
        {
            IntPtr p = Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size); Dictionary<IntPtr, Delegate> d; if (!known.TryGetValue(typeof(T), out d)) known[typeof(T)] = d = new Dictionary<IntPtr, Delegate>();
            Delegate x; if (!d.TryGetValue(p, out x)) d[p] = x = Marshal.GetDelegateForFunctionPointer(p, typeof(T)); return (T)(object)x;
        }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DMake(IntPtr t, IntPtr a, IntPtr b, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DShader(IntPtr t, IntPtr code, IntPtr size, IntPtr link, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DOne(IntPtr t, IntPtr desc, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DSet(IntPtr t, uint slot, uint n, IntPtr[] a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DUse(IntPtr t, IntPtr s, IntPtr a, uint n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DInt(IntPtr t, uint v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DTwo(IntPtr t, uint a, uint b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DTargets(IntPtr t, uint n, IntPtr[] v, IntPtr depth);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DBlend(IntPtr t, IntPtr s, IntPtr f, uint mask);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DFloats(IntPtr t, uint n, float[] v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DClear(IntPtr t, IntPtr v, float[] c);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DUpdate(IntPtr t, IntPtr r, uint sub, IntPtr box, IntPtr data, uint row, uint depth);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DPtr(IntPtr t, IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DPair(IntPtr t, IntPtr a, IntPtr b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DMap(IntPtr t, IntPtr r, uint sub, uint how, uint f, out MAPPED m);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DUnmap(IntPtr t, IntPtr r, uint sub);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DHr(IntPtr t);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DHr1(IntPtr t, uint a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DHr2(IntPtr t, uint a, uint b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DHrPtr(IntPtr t, IntPtr a);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGet(IntPtr t, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGetBy(IntPtr t, ref Guid g, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGetBuffer(IntPtr t, uint n, ref Guid g, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DTarget(IntPtr t, IntPtr h, int top, out IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DChain(IntPtr t, IntPtr dev, IntPtr desc, IntPtr output, out IntPtr o);
        [StructLayout(LayoutKind.Sequential)] struct MAPPED { public IntPtr Data; public uint Row, Depth; }

        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr a, int type, IntPtr sw, uint flags, int[] levels, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice(IntPtr dxgi, ref Guid g, out IntPtr o);
        static readonly Guid DxgiDevice = new Guid("77db970f-6276-48ba-ba28-070143b4392c"), Factory2 = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"), Texture = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"), CompDevice = new Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3");
        const int Bgra = 87;

        static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " 0x" + hr.ToString("X8")); }
        public static void Free(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }
        static IntPtr Ask(IntPtr o, Guid g, string what) { IntPtr r; Ok(Marshal.QueryInterface(o, ref g, out r), what); return r; }
        static T With<T>(int[] v, Func<IntPtr, T> f) { GCHandle h = GCHandle.Alloc(v, GCHandleType.Pinned); try { return f(h.AddrOfPinnedObject()); } finally { h.Free(); } }
        static int Bits(float f) { return BitConverter.ToInt32(BitConverter.GetBytes(f), 0); }

        public sealed class Tex : IDisposable { public IntPtr T, View; public int W, H; public void Dispose() { Free(ref View); Free(ref T); } }

        // One graphics device with the scene's shaders. All calls from one thread.
        public sealed class Device : IDisposable
        {
            IntPtr dev, ctx, vs, ps, psi, cb, cb2, blend, plain, sampler, dxgi, factory, comp;
            public Device()
            {
                try
                {
                    int level; Ok(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, new[] { 0xb000, 0xa100, 0xa000 }, 3, 7, out dev, out level, out ctx), "graphics device");   // the graphics card only: drawing this with the processor would be slow
                    dxgi = Ask(dev, DxgiDevice, "dxgi"); IntPtr ad; Ok(F<DGet>(dxgi, 7)(dxgi, out ad), "adapter");
                    try { IntPtr d = Marshal.AllocHGlobal(512); try { Ok(F<DHrPtr>(ad, 8)(ad, d), "adapter info"); if (Marshal.ReadInt32(d, 256) == 0x1414) throw new InvalidOperationException("no graphics card driver"); } finally { Marshal.FreeHGlobal(d); } Guid g = Factory2; Ok(F<DGetBy>(ad, 6)(ad, ref g, out factory), "factory"); } finally { Marshal.Release(ad); }
                    F<DHr1>(dxgi, 12)(dxgi, 1); vs = Shade(12, Shader.VS); ps = Shade(15, Shader.PS); psi = Shade(15, Shader.PSI);
                    foreach (int size in new[] { Values * 4, 16 }) With(new[] { size, 0, 4, 0, 0, 0 }, p => { IntPtr o; Ok(F<DMake>(dev, 3)(dev, p, IntPtr.Zero, out o), "constants"); if (size == 16) cb2 = o; else cb = o; return 0; });
                    foreach (bool on in new[] { true, false }) { var b = new int[66]; for (int i = 0; i < 8; i++) { int k = 2 + i * 8; b[k] = on ? 1 : 0; b[k + 1] = 2; b[k + 2] = on ? 6 : 1; b[k + 3] = 1; b[k + 4] = 2; b[k + 5] = on ? 6 : 1; b[k + 6] = 1; b[k + 7] = 15; } With(b, p => { IntPtr o; Ok(F<DOne>(dev, 20)(dev, p, out o), "blend"); if (on) blend = o; else plain = o; return 0; }); }
                    With(new[] { 0x15, 3, 3, 3, 0, 1, 1, 0, 0, 0, 0, 0, Bits(99) }, p => { Ok(F<DOne>(dev, 23)(dev, p, out sampler), "sampler"); return 0; });
                }
                catch { Dispose(); throw; }
            }
            IntPtr Shade(int slot, string code) { byte[] b = Convert.FromBase64String(code); GCHandle h = GCHandle.Alloc(b, GCHandleType.Pinned); try { IntPtr o; Ok(F<DShader>(dev, slot)(dev, h.AddrOfPinnedObject(), new IntPtr(b.Length), IntPtr.Zero, out o), "shader"); return o; } finally { h.Free(); } }
            public void Dispose() { if (ctx != IntPtr.Zero) { F<DHr0>(ctx, 110)(ctx); F<DHr0>(ctx, 111)(ctx); } foreach (IntPtr x in new[] { comp, factory, dxgi, sampler, plain, blend, cb2, cb, psi, ps, vs, ctx, dev }) if (x != IntPtr.Zero) Marshal.Release(x); comp = factory = dxgi = sampler = plain = blend = cb2 = cb = psi = ps = vs = ctx = dev = IntPtr.Zero; }
            [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DHr0(IntPtr t);

            IntPtr NewTexture(int w, int h, int mips, int usage, int bind, int cpu, int misc) { return With(new[] { w, h, mips, 1, Bgra, 1, 0, usage, bind, cpu, misc }, p => { IntPtr o; Ok(F<DMake>(dev, 5)(dev, p, IntPtr.Zero, out o), "texture"); return o; }); }
            // A picture with all its smaller sizes, which the scene uses for soft light around the letters.
            public Tex Upload(Bitmap b)
            {
                var t = new Tex { W = b.Width, H = b.Height }; BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try { t.T = NewTexture(b.Width, b.Height, 0, 0, 0x28, 0, 1); Ok(F<DMake>(dev, 7)(dev, t.T, IntPtr.Zero, out t.View), "view"); F<DUpdate>(ctx, 48)(ctx, t.T, 0, IntPtr.Zero, d.Scan0, (uint)d.Stride, 0); F<DPtr>(ctx, 54)(ctx, t.View); return t; }
                catch { t.Dispose(); throw; }
                finally { b.UnlockBits(d); }
            }
            void Constants(IntPtr buffer, float[] v) { GCHandle h = GCHandle.Alloc(v, GCHandleType.Pinned); try { F<DUpdate>(ctx, 48)(ctx, buffer, 0, IntPtr.Zero, h.AddrOfPinnedObject(), 0, 0); } finally { h.Free(); } }

            public const int Values = 56;   // numbers in the shader's constant block
            public struct Sign { public float X, Y, Size, Kind; }
            readonly IntPtr[] a1 = new IntPtr[1], a2 = new IntPtr[2], none2 = new IntPtr[2]; readonly float[] view = new float[6], k4 = new float[4]; static readonly float[] clear = new float[4];
            public void Draw(IntPtr target, int w, int h, float[] v, Tex words, Tex name, List<Sign> signs, float strength, float time)
            {
                a1[0] = target; F<DTargets>(ctx, 33)(ctx, 1, a1, IntPtr.Zero); F<DClear>(ctx, 50)(ctx, target, clear); Constants(cb, v);
                F<DPtr>(ctx, 17)(ctx, IntPtr.Zero); F<DInt>(ctx, 24)(ctx, 4); F<DUse>(ctx, 11)(ctx, vs, IntPtr.Zero, 0); a1[0] = cb; F<DSet>(ctx, 16)(ctx, 0, 1, a1); a1[0] = cb2; F<DSet>(ctx, 16)(ctx, 1, 1, a1); a1[0] = sampler; F<DSet>(ctx, 10)(ctx, 0, 1, a1);
                a2[0] = words == null ? IntPtr.Zero : words.View; a2[1] = name == null ? IntPtr.Zero : name.View; F<DSet>(ctx, 8)(ctx, 0, 2, a2);
                View(0, 0, w, h); F<DBlend>(ctx, 35)(ctx, plain, IntPtr.Zero, 0xffffffff); F<DUse>(ctx, 9)(ctx, ps, IntPtr.Zero, 0); F<DTwo>(ctx, 13)(ctx, 3, 0);
                if (signs != null && strength > 0.004f)
                {
                    F<DBlend>(ctx, 35)(ctx, blend, IntPtr.Zero, 0xffffffff); F<DUse>(ctx, 9)(ctx, psi, IntPtr.Zero, 0);
                    foreach (Sign s in signs) { k4[0] = s.Kind; k4[1] = time + s.X * 0.013f; k4[2] = strength; k4[3] = s.Size; Constants(cb2, k4); View(s.X, s.Y, s.Size, s.Size); F<DTwo>(ctx, 13)(ctx, 3, 0); }
                }
                F<DSet>(ctx, 8)(ctx, 0, 2, none2);
            }
            void View(float x, float y, float w, float h) { view[0] = x; view[1] = y; view[2] = w; view[3] = h; view[4] = 0; view[5] = 1; F<DFloats>(ctx, 44)(ctx, 1, view); }

            // ---- a window that this device draws, with see-through parts
            public sealed class Surface : IDisposable
            {
                internal IntPtr Chain, Target, Visual, View; public int W, H;
                public void Dispose() { Free(ref View); Free(ref Visual); Free(ref Target); Free(ref Chain); }
                // Both return false when the graphics card was lost.
                public bool Present(uint wait) { int hr = F<DHr2>(Chain, 8)(Chain, wait, 0); return hr >= 0; }
            }
            public Surface Attach(IntPtr hwnd, int w, int h)
            {
                var s = new Surface { W = w, H = h };
                try
                {
                    if (comp == IntPtr.Zero) { Guid g = CompDevice; Ok(DCompositionCreateDevice(dxgi, ref g, out comp), "composition"); }
                    With(new[] { w, h, Bgra, 0, 1, 0, 0x20, 2, 0, 3, 1, 0 }, p => { Ok(F<DChain>(factory, 24)(factory, dev, p, IntPtr.Zero, out s.Chain), "swap chain"); return 0; });   // flip, premultiplied
                    Ok(F<DTarget>(comp, 6)(comp, hwnd, 1, out s.Target), "target"); Ok(F<DGet>(comp, 7)(comp, out s.Visual), "visual"); Ok(F<DHrPtr>(s.Visual, 15)(s.Visual, s.Chain), "content"); Ok(F<DHrPtr>(s.Target, 3)(s.Target, s.Visual), "root"); Ok(F<DHr>(comp, 3)(comp), "commit");
                    IntPtr back; Guid tx = Texture; Ok(F<DGetBuffer>(s.Chain, 9)(s.Chain, 0, ref tx, out back), "buffer"); try { Ok(F<DMake>(dev, 9)(dev, back, IntPtr.Zero, out s.View), "target view"); } finally { Marshal.Release(back); } return s;
                }
                catch { s.Dispose(); throw; }
            }
            public void Draw(Surface s, float[] v, Tex words, Tex name, List<Sign> signs, float strength, float time) { Draw(s.View, s.W, s.H, v, words, name, signs, strength, time); }

            // For checking: one moment as a picture, without a window.
            public Bitmap Shot(int w, int h, float[] v, Tex words, Tex name, List<Sign> signs, float strength, float time)
            {
                IntPtr t = NewTexture(w, h, 1, 0, 0x20, 0, 0), st = NewTexture(w, h, 1, 3, 0, 0x20000, 0), rt = IntPtr.Zero;
                try
                {
                    Ok(F<DMake>(dev, 9)(dev, t, IntPtr.Zero, out rt), "view"); Draw(rt, w, h, v, words, name, signs, strength, time); F<DPair>(ctx, 47)(ctx, st, t); MAPPED m; Ok(F<DMap>(ctx, 14)(ctx, st, 0, 1, 0, out m), "map");
                    var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); var row = new byte[w * 4];
                    for (int y = 0; y < h; y++) { Marshal.Copy(new IntPtr(m.Data.ToInt64() + y * m.Row), row, 0, row.Length); Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + y * d.Stride), row.Length); } b.UnlockBits(d); F<DUnmap>(ctx, 15)(ctx, st, 0); return b;
                }
                finally { Free(ref rt); Free(ref st); Free(ref t); }
            }
        }
    }

    // A bare window over one monitor that never becomes the active one. Every message that matters is passed on.
    sealed class Pane : IDisposable
    {
        delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASS { public uint Style; public Proc P; public int A, B; public IntPtr Inst, Icon, Cursor, Back; public string Menu, Name; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClass(ref WNDCLASS c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string c, string n, int s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int he, uint f);
        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr c);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        static readonly Proc keep = Wnd; static bool made; static readonly Dictionary<IntPtr, Pane> all = new Dictionary<IntPtr, Pane>();
        public IntPtr H; public readonly Rectangle At; public readonly bool Primary; public bool Visible; public Action<uint, IntPtr, IntPtr> Heard;
        public Pane(Rectangle at, bool primary)
        {
            At = at; Primary = primary; IntPtr inst = GetModuleHandle(null); if (!made) { var c = new WNDCLASS { P = keep, Inst = inst, Name = "HaloGlowPane" }; if (RegisterClass(ref c) == 0) throw new InvalidOperationException("window class " + Marshal.GetLastWin32Error()); made = true; }
            // on top, not in the taskbar, never active, drawn by composition only
            H = CreateWindowEx(0x8 | 0x80 | 0x08000000 | 0x00200000, "HaloGlowPane", "Halo", unchecked((int)0x80000000), at.X, at.Y, at.Width, at.Height, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero); if (H == IntPtr.Zero) throw new InvalidOperationException("window " + Marshal.GetLastWin32Error()); all[H] = this;
        }
        public void Show() { SetWindowPos(H, new IntPtr(-1), At.X, At.Y, At.Width, At.Height, 0x10 | 0x40); Visible = true; }
        public void Hide() { ShowWindow(H, 0); Visible = false; }
        public void Raise() { SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
        public void Dispose() { if (H == IntPtr.Zero) return; all.Remove(H); DestroyWindow(H); H = IntPtr.Zero; }
        static IntPtr Wnd(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            Pane p; try { if (all.TryGetValue(h, out p) && p.Heard != null && (m == 0x21 || m == 0x7E || m == 0x218 || m == 0x246)) p.Heard(m, w, l); } catch { }
            if (m == 0x21) return new IntPtr(4);   // a click: do not become active, and it goes nowhere else
            if (m == 0x20) { SetCursor(IntPtr.Zero); return new IntPtr(1); }
            if (m == 0x10) return IntPtr.Zero;
            return DefWindowProc(h, m, w, l);
        }

        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public int X, Y; public uint P; }
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint r);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr[] h, uint ms, uint mask, uint f);
        public static void Pump() { MSG m; for (int i = 0; i < 500 && PeekMessage(out m, IntPtr.Zero, 0, 0, 1); i++) DispatchMessage(ref m); }
        public static void Wait(int ms) { if (ms > 0) MsgWaitForMultipleObjectsEx(0, null, (uint)ms, 0x4FF, 4); Pump(); }

        delegate bool MonProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr d);
        [StructLayout(LayoutKind.Sequential)] struct MONINFO { public int Size, L, T, R, B, WL, WT, WR, WB, Flags; }
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr d);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONINFO i);
        public struct Screen { public Rectangle At; public bool Primary; }
        public static List<Screen> Screens()
        {
            var l = new List<Screen>(); MonProc p = delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d) { var i = new MONINFO { Size = 40 }; if (GetMonitorInfo(m, ref i) && i.R - i.L > 100 && i.B - i.T > 100 && l.Count < 8) l.Add(new Screen { At = Rectangle.FromLTRB(i.L, i.T, i.R, i.B), Primary = (i.Flags & 1) != 0 }); return true; };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero); GC.KeepAlive(p); return l;
        }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public int Size; public uint Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT i);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
        // Only WHEN there was input; never what it was.
        public static uint LastInput() { var i = new LASTINPUT { Size = 8 }; return GetLastInputInfo(ref i) ? i.Time : 0; }
        public static Point Cursor() { Point p; return GetCursorPos(out p) ? p : new Point(-1, -1); }
    }
}
