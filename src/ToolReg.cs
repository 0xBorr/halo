using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Halo
{
    // Types as Windows stores them: the plain bytes, so a backup gives back exactly what was there.
    class RegVal { public string Name = ""; public uint Type; public byte[] Data = new byte[0]; }
    enum RegDo { MakeKey, DropKey, Set, Drop, Rename }
    class RegOp
    {
        public RegDo Do; public string Key = "", Name = ""; public uint Type; public byte[] Data;
        public static RegOp Of(RegDo what, string key, string name) { return new RegOp { Do = what, Key = key, Name = name ?? "" }; }
        public static RegOp Put(string key, RegVal v) { return new RegOp { Do = RegDo.Set, Key = key, Name = v.Name, Type = v.Type, Data = v.Data }; }
    }

    // Words and numbers of the registry, without touching it.
    static class RegText
    {
        public const uint SZ = 1, EXPAND = 2, BINARY = 3, DWORD = 4, MULTI = 7, QWORD = 11; public const string Header = "Windows Registry Editor Version 5.00";
        public static readonly string[] Roots = { "HKEY_CLASSES_ROOT", "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE", "HKEY_USERS", "HKEY_CURRENT_CONFIG" }; static readonly string[] shorts = { "HKCR", "HKCU", "HKLM", "HKU", "HKCC" };
        public static string Kind(uint t) { return t == 0 ? "REG_NONE" : t == 1 ? "REG_SZ" : t == 2 ? "REG_EXPAND_SZ" : t == 3 ? "REG_BINARY" : t == 4 ? "REG_DWORD" : t == 5 ? "REG_DWORD_BIG_ENDIAN" : t == 6 ? "REG_LINK" : t == 7 ? "REG_MULTI_SZ" : t == 8 ? "REG_RESOURCE_LIST" : t == 9 ? "REG_FULL_RESOURCE_DESCRIPTOR" : t == 10 ? "REG_RESOURCE_REQUIREMENTS_LIST" : t == 11 ? "REG_QWORD" : "0x" + t.ToString("X"); }
        // What people paste: with or without "Computer\", short names, PowerShell's form, the brackets of a .reg file. "" when it is not a key.
        public static string Path(string s)
        {
            s = (s ?? "").Trim().Trim('"', '[', ']').Trim().Replace('/', '\\'); int i = s.IndexOf("Registry::", StringComparison.OrdinalIgnoreCase); if (i >= 0) s = s.Substring(i + 10); s = s.Trim('\\'); int at = s.IndexOf("HKEY_", StringComparison.OrdinalIgnoreCase); if (at > 0 && s[at - 1] == '\\' && s.IndexOf('\\') == at - 1) s = s.Substring(at);
            int cut = s.IndexOf('\\'); string root = (cut < 0 ? s : s.Substring(0, cut)).TrimEnd(':'), rest = cut < 0 ? "" : s.Substring(cut + 1); int n = Array.FindIndex(shorts, x => x.Equals(root, StringComparison.OrdinalIgnoreCase)); if (n < 0) n = Array.FindIndex(Roots, x => x.Equals(root, StringComparison.OrdinalIgnoreCase)); if (n < 0) return "";
            rest = string.Join("\\", rest.Split('\\').Where(x => x != "")); return rest == "" ? Roots[n] : Roots[n] + "\\" + rest;
        }
        public static string Parent(string p) { int i = p.LastIndexOf('\\'); return i < 0 ? "" : p.Substring(0, i); } public static string Last(string p) { int i = p.LastIndexOf('\\'); return i < 0 ? p : p.Substring(i + 1); }
        public static bool Under(string key, string top) { return key.Equals(top, StringComparison.OrdinalIgnoreCase) || key.StartsWith(top + "\\", StringComparison.OrdinalIgnoreCase); }
        // null: fine
        public static string BadKey(string n) { return string.IsNullOrWhiteSpace(n) ? "Give it a name." : n.IndexOf('\\') >= 0 ? "A key's name cannot have a \\ in it." : n.Length > 255 ? "That name is too long." : n.Any(char.IsControl) ? "That name has a character Windows does not take." : null; }
        public static string BadName(string n) { return n.Length > 16000 ? "That name is too long." : n.Any(char.IsControl) ? "That name has a character Windows does not take." : null; }

        // ---- values as text
        public static string Str(byte[] d) { string s = Encoding.Unicode.GetString(d, 0, d.Length & ~1); int z = s.IndexOf('\0'); return z < 0 ? s : s.Substring(0, z); }
        public static string[] Multi(byte[] d) { string s = Encoding.Unicode.GetString(d, 0, d.Length & ~1); if (s.EndsWith("\0\0")) s = s.Substring(0, s.Length - 2); else s = s.TrimEnd('\0'); return s == "" ? new string[0] : s.Split('\0'); }
        public static byte[] Bytes(string s) { return Encoding.Unicode.GetBytes((s ?? "") + "\0"); }
        public static byte[] Bytes(IEnumerable<string> l) { return Encoding.Unicode.GetBytes(string.Concat(l.Where(x => x != "").Select(x => x + "\0")) + "\0"); }   // an empty line would end the list early, so it is left out
        public static string Hex(byte[] d, int most) { var b = new StringBuilder(); for (int i = 0; i < d.Length && i < most; i++) { if (i > 0) b.Append(' '); b.Append(d[i].ToString("x2")); } if (d.Length > most) b.Append(" \u2026 " + d.Length + " bytes"); return b.ToString(); }
        public static string Show(uint type, byte[] d)
        {
            if (d.Length == 0 && type != SZ && type != EXPAND) return "(empty)"; switch (type) { case SZ: case EXPAND: return Str(d); case MULTI: return string.Join("  |  ", Multi(d)); case DWORD: if (d.Length != 4) break; uint v = BitConverter.ToUInt32(d, 0); return "0x" + v.ToString("x8") + "  (" + v + ")"; case QWORD: if (d.Length != 8) break; ulong q = BitConverter.ToUInt64(d, 0); return "0x" + q.ToString("x16") + "  (" + q + ")"; } return Hex(d, 48);
        }
        // What was typed for a number. hex: read as hexadecimal; "0x" always means that.
        public static bool Number(string s, bool hex, bool wide, out ulong v)
        {
            v = 0; s = (s ?? "").Trim().Replace(" ", "").Replace("_", ""); if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { s = s.Substring(2); hex = true; } if (s == "") return false; bool minus = !hex && s[0] == '-'; if (minus) { long n; if (!long.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) || !wide && n < int.MinValue) return false; v = wide ? unchecked((ulong)n) : unchecked((uint)(int)n); return true; }
            return ulong.TryParse(s, hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out v) && (wide || v <= uint.MaxValue);
        }
        public static bool Binary(string s, out byte[] d) { d = null; s = Regex.Replace(s ?? "", @"0x|[\s,;-]", "", RegexOptions.IgnoreCase); if (s.Length % 2 != 0 || !Regex.IsMatch(s, @"\A[0-9a-fA-F]*\z")) return false; d = new byte[s.Length / 2]; for (int i = 0; i < d.Length; i++) d[i] = Convert.ToByte(s.Substring(i * 2, 2), 16); return true; }

        // ---- .reg files
        static string Quote(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
        // null: this name cannot be written in a .reg file, so there would be no way back
        public static string Line(string name, uint type, byte[] d)
        {
            if (name.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0) return null; string n = name == "" ? "@=" : Quote(name) + "=";
            if (type == DWORD && d.Length == 4) return n + "dword:" + BitConverter.ToUInt32(d, 0).ToString("x8"); if (type == SZ && d.Length >= 2 && d.Length % 2 == 0) { string s = Encoding.Unicode.GetString(d); if (Encoding.Unicode.GetBytes(s).SequenceEqual(d) && s.IndexOf('\0') == s.Length - 1 && !s.Take(s.Length - 1).Any(char.IsControl)) return n + Quote(s.Substring(0, s.Length - 1)); }
            var b = new StringBuilder(n + (type == BINARY ? "hex:" : "hex(" + type.ToString("x") + "):")); int at = b.Length; for (int i = 0; i < d.Length; i++) { b.Append(d[i].ToString("x2")); at += 3; if (i == d.Length - 1) break; b.Append(','); if (at > 74) { b.Append("\\\r\n  "); at = 2; } } return b.ToString();
        }
        public static string Read(byte[] f)   // the text of a file, whichever alphabet it is written in
        {
            if (f.Length >= 2 && f[0] == 0xFF && f[1] == 0xFE) return Encoding.Unicode.GetString(f, 2, f.Length - 2); if (f.Length >= 2 && f[0] == 0xFE && f[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(f, 2, f.Length - 2); if (f.Length >= 3 && f[0] == 0xEF && f[1] == 0xBB && f[2] == 0xBF) return Encoding.UTF8.GetString(f, 3, f.Length - 3); return Encoding.Default.GetString(f);
        }
        // Reads one quoted text from i on, which stands at the first quote. false: it has no end.
        static bool Quoted(string s, ref int i, out string v)
        {
            var b = new StringBuilder(); v = null; for (int k = i + 1; k < s.Length; k++) { char c = s[k]; if (c == '\\' && k + 1 < s.Length && (s[k + 1] == '\\' || s[k + 1] == '"')) { b.Append(s[++k]); continue; } if (c == '"') { i = k + 1; v = b.ToString(); return true; } b.Append(c); } return false;
        }
        // bad: the numbers of the lines Halo did not understand. null: not a .reg file at all.
        public static List<RegOp> Parse(string text, List<int> bad)
        {
            string[] l = text.Split('\n'); for (int k = 0; k < l.Length; k++) l[k] = l[k].TrimEnd('\r'); int i = 0; while (i < l.Length && l[i].Trim() == "") i++; if (i == l.Length) return null; string head = l[i].Trim(); bool old = head.Equals("REGEDIT4", StringComparison.OrdinalIgnoreCase); if (!old && !head.StartsWith("Windows Registry Editor Version", StringComparison.OrdinalIgnoreCase)) return null;
            var o = new List<RegOp>(); string key = ""; for (i++; i < l.Length; i++)
            {
                int from = i; string s = l[i].Trim(); if (s == "" || s[0] == ';') continue;
                if (s[0] == '[') { int e = s.LastIndexOf(']'); if (e < 2) { bad.Add(from + 1); key = ""; continue; } string k = s.Substring(1, e - 1); bool drop = k[0] == '-'; k = Path(drop ? k.Substring(1) : k); if (k == "" || drop && k.IndexOf('\\') < 0) { bad.Add(from + 1); key = ""; continue; } o.Add(RegOp.Of(drop ? RegDo.DropKey : RegDo.MakeKey, k, null)); key = drop ? "" : k; continue; }
                int at = 0; string name; s = l[i].TrimStart(); if (s[0] == '@') { name = ""; at = 1; } else if (s[0] != '"' || !Quoted(s, ref at, out name)) { bad.Add(from + 1); continue; } while (at < s.Length && s[at] == ' ') at++; if (at >= s.Length || s[at] != '=') { bad.Add(from + 1); continue; } string v = s.Substring(at + 1).TrimStart();
                if (v.StartsWith("\"")) { string t; int e = 0; while (!Quoted(v, ref e, out t) && i + 1 < l.Length) { v += "\r\n" + l[++i]; e = 0; if (i - from > 4000) break; } if (t == null) { bad.Add(from + 1); i = from; continue; } if (key == "") { bad.Add(from + 1); continue; } o.Add(new RegOp { Do = RegDo.Set, Key = key, Name = name, Type = SZ, Data = Bytes(t) }); continue; }
                if (v.EndsWith("\\")) { var long1 = new StringBuilder(v); while (long1.Length > 0 && long1[long1.Length - 1] == '\\' && i + 1 < l.Length) { long1.Length--; long1.Append(l[++i].Trim()); } v = long1.ToString(); } int c = v.IndexOf(';'); if (c >= 0) v = v.Substring(0, c); v = v.Trim(); if (key == "") { bad.Add(from + 1); continue; }
                if (v == "-") { o.Add(RegOp.Of(RegDo.Drop, key, name)); continue; } Match m = Regex.Match(v, @"\Adword:([0-9a-fA-F]{1,8})\z", RegexOptions.IgnoreCase); if (m.Success) { o.Add(new RegOp { Do = RegDo.Set, Key = key, Name = name, Type = DWORD, Data = BitConverter.GetBytes(Convert.ToUInt32(m.Groups[1].Value, 16)) }); continue; }
                m = Regex.Match(v, @"\Ahex(?:\(([0-9a-f]{1,8})\))?:\s*((?:[0-9a-f]{1,2}\s*,\s*)*(?:[0-9a-f]{1,2})?)\s*\z", RegexOptions.IgnoreCase); if (!m.Success) { bad.Add(from + 1); continue; }
                uint type = m.Groups[1].Success ? Convert.ToUInt32(m.Groups[1].Value, 16) : BINARY; byte[] d = m.Groups[2].Value.Split(',').Select(x => x.Trim()).Where(x => x != "").Select(x => Convert.ToByte(x, 16)).ToArray(); if (old && (type == EXPAND || type == MULTI)) d = Encoding.Unicode.GetBytes(Encoding.Default.GetString(d)); o.Add(new RegOp { Do = RegDo.Set, Key = key, Name = name, Type = type, Data = d });
            }
            return o;
        }

        // What can go badly wrong. "" nothing special, else a sentence; heavy: Windows itself may not start.
        public static string Risk(string key, string name, bool drop, out bool heavy)
        {
            heavy = false; string k = key.ToUpperInvariant(); int deep = k.Split('\\').Length; if (drop && name == null && deep <= 2) { heavy = true; return "This is one of the main parts of the registry. Without it Windows or your account stops working."; }
            string[] core = { @"HKEY_LOCAL_MACHINE\SYSTEM", @"HKEY_LOCAL_MACHINE\SOFTWARE\MICROSOFT\WINDOWS NT\CURRENTVERSION", @"HKEY_LOCAL_MACHINE\SOFTWARE\CLASSES", @"HKEY_CLASSES_ROOT\.EXE", @"HKEY_CLASSES_ROOT\EXEFILE", @"HKEY_CLASSES_ROOT\LNKFILE", @"HKEY_LOCAL_MACHINE\SOFTWARE\MICROSOFT\WINDOWS\CURRENTVERSION" };
            if (drop && name == null && core.Any(c => Under(c, k) || k.StartsWith(c + "\\") && k.Split('\\').Length <= c.Split('\\').Length + 1 && c != @"HKEY_LOCAL_MACHINE\SOFTWARE\CLASSES")) { heavy = true; return "Windows itself uses this. It may not start again without it."; }
            if (k.EndsWith(@"\WINDOWS NT\CURRENTVERSION\WINLOGON") && name != null && Regex.IsMatch(name, @"\A(shell|userinit)\z", RegexOptions.IgnoreCase)) { heavy = true; return "This decides what starts when you sign in. With a wrong value you get an empty screen."; }
            if (k.StartsWith(@"HKEY_LOCAL_MACHINE\SYSTEM\")) return "This belongs to the inside of Windows. A wrong value can keep this PC from starting."; if (k.StartsWith("HKEY_LOCAL_MACHINE") || k.StartsWith("HKEY_USERS")) return "This counts for the whole PC."; return "";
        }
    }

    // The registry itself, always the 64-bit side. Errors of access come out as RegDenied.
    class RegDenied : Exception { public RegDenied(string key) : base(key) { } }
    static class Hive
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegEnumValueW(SafeRegistryHandle k, uint i, [Out] char[] name, ref uint len, IntPtr no, out uint type, [Out] byte[] data, ref uint size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegQueryValueExW(SafeRegistryHandle k, string name, IntPtr no, out uint type, [Out] byte[] data, ref uint size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegSetValueExW(SafeRegistryHandle k, string name, uint no, uint type, byte[] data, uint size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegDeleteValueW(SafeRegistryHandle k, string name);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegRenameKey(SafeRegistryHandle k, string old, string now);
        static RegistryKey Root(string p) { string r = p.Split('\\')[0]; int n = Array.IndexOf(RegText.Roots, r); if (n < 0) throw new ArgumentException(p); return RegistryKey.OpenBaseKey(new[] { RegistryHive.ClassesRoot, RegistryHive.CurrentUser, RegistryHive.LocalMachine, RegistryHive.Users, RegistryHive.CurrentConfig }[n], RegistryView.Registry64); }
        static string Sub(string p) { int i = p.IndexOf('\\'); return i < 0 ? "" : p.Substring(i + 1); }
        static T Guarded<T>(string p, Func<T> f) { try { return f(); } catch (SecurityException) { throw new RegDenied(p); } catch (UnauthorizedAccessException) { throw new RegDenied(p); } }
        // null: not there
        static RegistryKey Open(string p, RegistryRights rights)
        {
            return Guarded(p, () => { RegistryKey r = Root(p); string s = Sub(p); if (s == "" && (rights & RegistryRights.SetValue) == 0) return r; using (r) return r.OpenSubKey(s, (rights & (RegistryRights.SetValue | RegistryRights.CreateSubKey | RegistryRights.Delete)) != 0 ? RegistryKeyPermissionCheck.ReadWriteSubTree : RegistryKeyPermissionCheck.ReadSubTree, rights); });
        }
        static void Check(int e, string p) { if (e == 0) return; if (e == 5) throw new RegDenied(p); throw new System.ComponentModel.Win32Exception(e); }
        public static bool Exists(string p) { try { using (var k = Open(p, RegistryRights.EnumerateSubKeys)) return k != null; } catch (RegDenied) { return true; } }
        public static List<string> Keys(string p) { using (var k = Open(p, RegistryRights.ReadKey)) return k == null ? new List<string>() : Guarded(p, () => k.GetSubKeyNames().ToList()); }
        public static bool HasKeys(string p) { try { using (var k = Open(p, RegistryRights.ReadKey)) return k != null && k.SubKeyCount > 0; } catch (RegDenied) { return false; } catch (IOException) { return false; } }
        public static List<RegVal> Values(string p)
        {
            var l = new List<RegVal>(); using (var k = Open(p, RegistryRights.ReadKey))
            {
                if (k == null) return l; var name = new char[16400]; var data = new byte[4096]; for (uint i = 0; ; )
                {
                    uint n = (uint)name.Length, size = (uint)data.Length, type; int e = RegEnumValueW(k.Handle, i, name, ref n, IntPtr.Zero, out type, data, ref size); if (e == 234) { data = new byte[Math.Max(size, (uint)data.Length * 2)]; continue; } if (e == 259) break; Check(e, p); var d = new byte[size]; Buffer.BlockCopy(data, 0, d, 0, (int)size); l.Add(new RegVal { Name = new string(name, 0, (int)n), Type = type, Data = d }); i++;
                }
            }
            return l;
        }
        // null: there is no such value
        public static RegVal Value(string p, string name)
        {
            using (var k = Open(p, RegistryRights.QueryValues)) { if (k == null) return null; uint type, size = 0; int e = RegQueryValueExW(k.Handle, name, IntPtr.Zero, out type, null, ref size); if (e == 2) return null; if (e != 234) Check(e, p); for (int go = 0; go < 4; go++) { var d = new byte[size]; e = RegQueryValueExW(k.Handle, name, IntPtr.Zero, out type, d, ref size); if (e == 234) continue; if (e == 2) return null; Check(e, p); if (size < d.Length) Array.Resize(ref d, (int)size); return new RegVal { Name = name, Type = type, Data = d }; } throw new IOException("the value keeps changing"); }
        }
        public static bool CanWrite(string p) { try { using (var k = Open(p, RegistryRights.SetValue | RegistryRights.CreateSubKey)) return k != null; } catch (RegDenied) { return false; } }
        public static void Do(RegOp o)
        {
            if (App.Preview && !o.Key.StartsWith(TestKey, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("a preview never changes the registry"); string p = o.Key;
            switch (o.Do)
            {
                case RegDo.MakeKey: if (Exists(p)) return; Guarded(p, () => { using (var r = Root(p)) using (var k = r.CreateSubKey(Sub(p))) return k != null; }); return;
                case RegDo.DropKey: { string up = RegText.Parent(p); if (up == "") throw new InvalidOperationException("a main part cannot go"); if (!Exists(p)) return; Guarded(p, () => { using (var r = Root(p)) r.DeleteSubKeyTree(Sub(p), false); return true; }); return; }
                case RegDo.Rename: using (var k = Open(p, RegistryRights.WriteKey | RegistryRights.ReadKey)) { if (k == null) throw new IOException("the key is no longer there"); Check(RegRenameKey(k.Handle, null, o.Name), p); } return;
                case RegDo.Set: using (var k = Open(p, RegistryRights.SetValue)) { if (k == null) throw new IOException("the key is no longer there"); Check(RegSetValueExW(k.Handle, o.Name, 0, o.Type, o.Data, (uint)o.Data.Length), p); } return;
                case RegDo.Drop: using (var k = Open(p, RegistryRights.SetValue)) { if (k == null) return; int e = RegDeleteValueW(k.Handle, o.Name); if (e != 2) Check(e, p); } return;
            }
        }
        public static string TestKey = "HKEY_CURRENT_USER\\Software\\Halo test";

        // Everything below a key, as the lines of a .reg file. Throws when something cannot be read: half a backup is no backup.
        public static int Write(TextWriter w, string top)
        {
            int n = 0; var todo = new Stack<string>(); todo.Push(top); while (todo.Count > 0)
            {
                string p = todo.Pop(); if (p.IndexOfAny(new[] { '\r', '\n' }) >= 0) throw new InvalidDataException("a key has a name that cannot be written down"); w.Write("[" + p + "]\r\n"); n++; foreach (RegVal v in Values(p)) { string s = RegText.Line(v.Name, v.Type, v.Data); if (s == null) throw new InvalidDataException("a value has a name that cannot be written down"); w.Write(s + "\r\n"); } w.Write("\r\n"); List<string> kids = Keys(p); for (int i = kids.Count - 1; i >= 0; i--) todo.Push(p + "\\" + kids[i]);
            }
            return n;
        }
        public static int Export(string file, string key)
        {
            string tmp = file + ".part"; int n; try { using (var w = new StreamWriter(tmp, false, new UnicodeEncoding(false, true))) { w.Write(RegText.Header + "\r\n\r\n"); n = Write(w, key); } if (File.Exists(file)) File.Delete(file); File.Move(tmp, file); return n; } catch { try { File.Delete(tmp); } catch (IOException) { } throw; }
        }
        // How much is below a key; stops at most.
        public static int Count(string p, int most) { int n = 0; var todo = new Stack<string>(); todo.Push(p); while (todo.Count > 0 && n < most) { string k = todo.Pop(); List<string> l; try { l = Keys(k); } catch (RegDenied) { continue; } n += l.Count; foreach (string s in l) todo.Push(k + "\\" + s); } return n; }
    }

    // Every change goes through here: first a .reg file with the way back, then the change. No backup, no change.
    class RegBack { public string File, What; public List<RegOp> Reverse; public DateTime When; }
    class RegDone { public string Bad; public bool Admin; public RegBack Back; }
    static class RegSafe
    {
        public static string Dir = Path.Combine(Config.Dir, "registry-backups"); public static readonly Stack<RegBack> Past = new Stack<RegBack>(); static readonly object gate = new object(); const int Kept = 400;
        // The .reg file that puts back what these steps change.
        public static void Undo(TextWriter w, List<RegOp> ops)
        {
            w.Write(RegText.Header + "\r\n\r\n"); var gone = new List<string>(); var saved = new List<string>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var tail = new StringWriter(); string at = null;
            foreach (RegOp o in ops)
            {
                if (o.Do == RegDo.Rename) { string now = RegText.Parent(o.Key) + "\\" + o.Name; if (!now.Equals(o.Key, StringComparison.OrdinalIgnoreCase)) gone.Add(now); if (!saved.Exists(k => RegText.Under(o.Key, k))) saved.Add(o.Key); continue; }
                if (saved.Exists(k => RegText.Under(o.Key, k)) || gone.Exists(k => RegText.Under(o.Key, k))) continue;   // comes back with something above it
                if (o.Do == RegDo.DropKey) { if (Hive.Exists(o.Key)) saved.Add(o.Key); continue; }
                if (!Hive.Exists(o.Key)) { if (o.Do == RegDo.Drop) continue; string top = o.Key; while (RegText.Parent(top).IndexOf('\\') >= 0 && !Hive.Exists(RegText.Parent(top))) top = RegText.Parent(top); gone.Add(top); continue; }
                if (o.Do == RegDo.MakeKey || !seen.Add(o.Key + "\n" + o.Name)) continue; RegVal was = Hive.Value(o.Key, o.Name); string s = was == null ? (o.Name == "" ? "@=-" : RegText.Line(o.Name, RegText.SZ, RegText.Bytes("")).Replace("=\"\"", "=-")) : RegText.Line(was.Name, was.Type, was.Data); if (s == null) throw new InvalidDataException("a value has a name that cannot be written down");
                if (at != o.Key) { tail.Write((at == null ? "" : "\r\n") + "[" + o.Key + "]\r\n"); at = o.Key; } tail.Write(s + "\r\n");
            }
            foreach (string k in gone) w.Write("[-" + k + "]\r\n\r\n"); foreach (string k in saved) { if (!gone.Contains(k)) w.Write("[-" + k + "]\r\n\r\n"); Hive.Write(w, k); } w.Write(tail.ToString());
        }
        // what: a few words for the name of the file. Not on the UI thread.
        public static RegDone Do(string what, List<RegOp> ops, List<RegOp> reverse, bool remember)
        {
            lock (gate)
            {
                string file; try { Directory.CreateDirectory(Dir); string name = Regex.Replace(what, "[^\\w .()-]+", " ").Trim(); if (name.Length > 80) name = name.Substring(0, 80); file = Path.Combine(Dir, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", CultureInfo.InvariantCulture) + " " + name.Trim(' ', '.') + ".reg"); using (var w = new StreamWriter(file, false, new UnicodeEncoding(false, true))) Undo(w, ops); }
                catch (RegDenied e) { return new RegDone { Admin = true, Bad = "Halo cannot read all of it (" + e.Message + "), so there would be no way back. Nothing was changed." }; } catch (Exception e) { Log.Write("registry backup: " + e.Message); return new RegDone { Bad = "The backup could not be made (" + e.Message + "). Nothing was changed." }; }
                int n = 0; var back = new RegBack { File = file, What = what, Reverse = reverse, When = DateTime.Now }; try { foreach (RegOp o in ops) { Hive.Do(o); n++; } if (remember) Past.Push(back); Prune(); Log.Write("registry: one change, backup kept"); return new RegDone { Back = back }; }
                catch (Exception e)
                {
                    bool deep = ops[n].Do == RegDo.DropKey, denied = e is RegDenied; if (n > 0 || deep) { if (remember) Past.Push(back); } else try { File.Delete(file); } catch (IOException) { }
                    if (!denied) Log.Write("registry: " + e.Message); string why = denied ? "Windows does not let you change " + e.Message + "." : "That did not work: " + e.Message + "."; return new RegDone { Admin = denied, Back = n > 0 || deep ? back : null, Bad = why + (n > 0 ? " " + n + " of " + ops.Count + " steps are done; Undo puts them back." : deep ? " A part of it may be gone; Undo puts it back." : " Nothing was changed.") };
                }
            }
        }
        public static RegDone Back(RegBack b)
        {
            List<RegOp> ops = b.Reverse; if (ops == null) { var bad = new List<int>(); try { ops = RegText.Parse(RegText.Read(File.ReadAllBytes(b.File)), bad); } catch (IOException e) { return new RegDone { Bad = "The backup cannot be read: " + e.Message }; } if (ops == null || bad.Count > 0) return new RegDone { Bad = "The backup is damaged, so nothing was changed." }; } if (ops.Count == 0) return new RegDone(); return Do("Before undo of " + b.What, ops, null, false);
        }
        public static List<RegBack> Kept2() { var d = new DirectoryInfo(Dir); if (!d.Exists) return new List<RegBack>(); return d.GetFiles("*.reg").OrderByDescending(f => f.Name).Select(f => new RegBack { File = f.FullName, When = f.LastWriteTime, What = Regex.Replace(Path.GetFileNameWithoutExtension(f.Name), @"\A\d{4}-\d\d-\d\d \d\d-\d\d-\d\d-\d{3} ", "") }).ToList(); }
        static void Prune() { try { foreach (FileInfo f in new DirectoryInfo(Dir).GetFiles("*.reg").OrderByDescending(f => f.Name).Skip(Kept)) f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // Looks through names and values on its own thread until it is told to stop.
    class RegFound { public string Key, Name, Text; public bool IsKey; }
    class RegSearch
    {
        public volatile bool Stopped; public int Looked; public bool Full; const int Most = 3000, Deep = 48;
        static string Twin() { try { using (var k = Registry.LocalMachine.OpenSubKey("SYSTEM\\Select")) { object v = k == null ? null : k.GetValue("Current"); return v is int ? "HKEY_LOCAL_MACHINE\\SYSTEM\\ControlSet" + ((int)v).ToString("000") : ""; } } catch (SecurityException) { return ""; } }   // the same keys as CurrentControlSet
        // from: a key, or "" for everything. found is called on this thread, with a few at a time.
        public void Run(string word, string from, Action<List<RegFound>> found)
        {
            string twin = from == "" ? Twin() : "", me = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; var todo = new Stack<string>(); if (from != "") todo.Push(from); else { todo.Push("HKEY_USERS"); todo.Push("HKEY_LOCAL_MACHINE"); todo.Push("HKEY_CURRENT_USER"); }
            var l = new List<RegFound>(); int all = 0; DateTime told = DateTime.UtcNow; Func<string, bool> has = s => s != null && s.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0; string number = null; ulong v; if (RegText.Number(word, false, true, out v)) number = v.ToString();
            while (todo.Count > 0 && !Stopped)
            {
                string p = todo.Pop(); Looked++; if (from == "" && (p.Equals(twin, StringComparison.OrdinalIgnoreCase) || p.StartsWith("HKEY_USERS\\" + me, StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    if (has(RegText.Last(p)) && p.IndexOf('\\') > 0) l.Add(new RegFound { Key = p, Name = "", Text = "", IsKey = true });
                    foreach (RegVal x in Hive.Values(p)) { string s = x.Type == RegText.SZ || x.Type == RegText.EXPAND || x.Type == RegText.MULTI ? RegText.Show(x.Type, x.Data) : ""; bool num = number != null && (x.Type == RegText.DWORD && x.Data.Length == 4 && BitConverter.ToUInt32(x.Data, 0).ToString() == number || x.Type == RegText.QWORD && x.Data.Length == 8 && BitConverter.ToUInt64(x.Data, 0).ToString() == number); if (has(x.Name) || has(s) || num) l.Add(new RegFound { Key = p, Name = x.Name, Text = RegText.Show(x.Type, x.Data) }); }
                    if (p.Count(c => c == '\\') < Deep) { List<string> kids = Hive.Keys(p); for (int i = kids.Count - 1; i >= 0; i--) todo.Push(p + "\\" + kids[i]); }
                }
                catch (RegDenied) { } catch (IOException) { } catch (System.ComponentModel.Win32Exception) { } catch (ArgumentException) { }
                if ((DateTime.UtcNow - told).TotalMilliseconds > 250) { told = DateTime.UtcNow; all += l.Count; if (all > Most) { Full = true; Stopped = true; } found(l); l = new List<RegFound>(); }
            }
            found(l);
        }
    }
}
