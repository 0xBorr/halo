using System; using System.Collections.Generic; using System.IO; using System.Text; using System.Web.Script.Serialization;
namespace Halo
{
    // --preview <folder> safe-check: settings survive power cuts, damage and odd texts. Works in its own folder only.
    static class SafeFileTest
    {
        public static void Checks(Dictionary<string, Action> all) { all["safe-check"] = () => File.WriteAllText(Path.Combine(App.outDir, "safe-check.txt"), Run(Path.Combine(App.outDir, "safe"))); }
        internal static string Run(string dir)
        {
            var o = new StringBuilder(); int bad = 0; Action<string, bool> ok = (n, r) => { if (!r) bad++; o.AppendLine((r ? "ok    " : "FAIL  ") + n); };
            Directory.CreateDirectory(dir); string f = Path.Combine(dir, "t-" + Guid.NewGuid().ToString("N") + ".json"), from; Func<string, bool> json = t => SafeFile.Whole(t) && new JavaScriptSerializer().DeserializeObject(t) != null;
            ok("nothing there", SafeFile.Read(f, json, out from) == null && from == null); SafeFile.Write(f, "{\"a\":1}"); SafeFile.Write(f, "{\"a\":2}"); ok("newest first", SafeFile.Read(f, json, out from) == "{\"a\":2}" && from == f);
            File.WriteAllBytes(f, new byte[300]); ok("zeros after a power cut: the one before", SafeFile.Read(f, json, out from) == "{\"a\":1}" && from == f + ".last");
            File.WriteAllText(f, "{\"a\":"); ok("half a file: the one before", SafeFile.Read(f, json, out from) == "{\"a\":1}"); File.Delete(f); ok("file gone: the one before", SafeFile.Read(f, json, out from) == "{\"a\":1}");
            File.WriteAllText(f, "x"); File.WriteAllText(f + ".last", ""); ok("two damaged: the one of the day", SafeFile.Read(f, json, out from) == "{\"a\":1}" && from == f + ".day"); ok("nothing left behind", Directory.GetFiles(dir, Path.GetFileName(f) + "*.tmp").Length == 0);
            var odd = new Dictionary<string, object> { { "path", "D:\\" }, { "q", "say \"hi\", {ok} [1]" }, { "both", "a\\\"b," }, { "list", new[] { "C:\\", "x,y" } } }; string raw = new JavaScriptSerializer().Serialize(odd), nice = SafeFile.Indent(raw);
            ok("paths and quotes come back the same", new JavaScriptSerializer().Serialize(new JavaScriptSerializer().DeserializeObject(nice)) == raw); ok("one per line", nice.Split('\n').Length > 5);
            Config c = Config.Parse("{\"City\":\"Utrecht\",\"Workspaces\":\"many\",\"DockIcon\":50}"); ok("one wrong value costs only that value", c != null && c.City == "Utrecht" && c.DockIcon == 50 && c.Workspaces == new Config().Workspaces); ok("no settings at all", Config.Parse("[]") == null);
            o.AppendLine(bad == 0 ? "ALL PASSED" : bad + " FAILED"); return o.ToString();
        }
    }
}
