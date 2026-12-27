using System; using System.Collections.Generic; using System.Data.OleDb; using System.Diagnostics; using System.IO; using System.Text; using System.Threading;
namespace Halo
{
    // The index of Windows costs more than 100 MB as soon as a program asks it something, and it never gives that back. So a small second Halo asks, and leaves again when nobody searches.
    static class FindHelper
    {
        const int Idle = 40000, Patience = 12000; static readonly object gate = new object(); static Process child; static Timer rest; static int asked;
        static string Pack(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); } static string Open(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        // One question. "." ends the answers, "!" and a text says that it went wrong.
        public static void Ask(string sql, Func<string, bool> each)
        {
            if (App.Preview) { Query(sql, each); return; }
            lock (gate)
            {
                int me = ++asked; if (rest != null) rest.Change(Timeout.Infinite, Timeout.Infinite); try
                {
                    if (child == null || child.HasExited) { Drop(); child = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--find") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true }); }
                    Process p = child; bool want = true; using (var late = new Timer(delegate { try { p.Kill(); } catch (Exception) { } }, null, Patience, Timeout.Infinite))
                    {
                        p.StandardInput.WriteLine(Pack(sql)); p.StandardInput.Flush(); string l; while ((l = p.StandardOutput.ReadLine()) != ".") { if (l == null) throw new IOException("no answer in time"); if (l.StartsWith("!")) throw new IOException(Open(l.Substring(1))); if (want && !each(Open(l))) want = false; }
                    }
                }
                catch (Exception) { Drop(); throw; }
                finally { if (rest == null) rest = new Timer(delegate { if (!Monitor.TryEnter(gate)) return; try { Drop(); } finally { Monitor.Exit(gate); } }, null, Timeout.Infinite, Timeout.Infinite); rest.Change(Idle, Timeout.Infinite); }
            }
        }
        static void Drop() { Process p = child; child = null; if (p == null) return; try { p.StandardInput.Close(); if (!p.WaitForExit(300)) p.Kill(); } catch (Exception) { } p.Dispose(); }
        // Halo.exe --find: answers until its input closes, also when the first Halo is gone.
        public static int Serve()
        {
            var o = new StreamWriter(Console.OpenStandardOutput(), new ASCIIEncoding()) { AutoFlush = false }; var i = new StreamReader(Console.OpenStandardInput(), new ASCIIEncoding()); string l;
            while ((l = i.ReadLine()) != null) { try { Query(Open(l), s => { o.WriteLine(Pack(s)); return true; }); o.WriteLine("."); } catch (Exception e) { o.WriteLine("!" + Pack(e.Message)); } o.Flush(); } return 0;
        }
        static void Query(string sql, Func<string, bool> each)
        {
            using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';OLE DB Services=-4;")) { c.Open(); using (var k = new OleDbCommand(sql, c) { CommandTimeout = 10 }) using (OleDbDataReader r = k.ExecuteReader()) while (r.Read()) { string s = r.IsDBNull(0) ? null : r.GetValue(0) as string; if (s != null && !each(s)) break; } }
        }
    }
}
