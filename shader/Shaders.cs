using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Build tool: compiles scene.hlsl with the shader compiler that is part of Windows and writes the result as a source file,
// so nothing has to be compiled on the sign-in screen. Use: Shaders.exe <scene.hlsl> <GlowShader.cs>
static class Shaders
{
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] s, IntPtr n, string f, IntPtr d, IntPtr i, string e, string t, uint f1, uint f2, out IntPtr code, out IntPtr err);
    delegate IntPtr Get(IntPtr t);
    static byte[] Bytes(IntPtr b)
    {
        IntPtr v = Marshal.ReadIntPtr(b); var at = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(v, 24), typeof(Get)); var size = (Get)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(v, 32), typeof(Get));
        var r = new byte[size(b).ToInt64()]; Marshal.Copy(at(b), r, 0, r.Length); return r;
    }
    static int Main(string[] a)
    {
        byte[] s = File.ReadAllBytes(a[0]); var o = new StringBuilder("// Made from service\\scene.hlsl by service\\build.ps1. Do not edit.\r\nnamespace HaloGlow\r\n{\r\n    static class Shader\r\n    {\r\n");
        foreach (string x in new[] { "VS vs_4_0", "PS ps_4_0", "PSI ps_4_0" })
        {
            string[] p = x.Split(' '); IntPtr code, err; int hr = D3DCompile(s, new IntPtr(s.Length), "scene", IntPtr.Zero, IntPtr.Zero, p[0], p[1], 1u << 15, 0, out code, out err);
            if (hr < 0) { Console.WriteLine(p[0] + " failed: " + (err == IntPtr.Zero ? hr.ToString("x") : Encoding.ASCII.GetString(Bytes(err)))); return 1; }
            byte[] b = Bytes(code); Console.WriteLine(p[0] + " " + b.Length + " bytes"); o.Append("        public const string " + p[0] + " = \"" + Convert.ToBase64String(b) + "\";\r\n");
        }
        File.WriteAllText(a[1], o + "    }\r\n}\r\n"); return 0;
    }
}
