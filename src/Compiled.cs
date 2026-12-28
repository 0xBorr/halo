using System; using System.Reflection; using System.Runtime.CompilerServices; using System.Threading;
namespace Halo
{
    // .NET turns code into machine code the first time it runs, which made the first opening of a panel slow. This does it beforehand, quietly, for what you open most.
    static class Compiled
    {
        static int done; public static int Count;
        public static void Soon() { if (App.Preview || Interlocked.Exchange(ref done, 1) == 1) return; new Thread(Run) { IsBackground = true, Name = "compile", Priority = ThreadPriority.Lowest }.Start(); }
        public static void Run()
        {
            foreach (Type t in new[] { typeof(Flyout), typeof(GlassWindow), typeof(StartMenu), typeof(StartFlyout), typeof(StartView), typeof(StartPlate), typeof(StartFind), typeof(StartUse), typeof(DockPeek), typeof(Fold), typeof(FoldStage), typeof(ActScene), typeof(Shots), typeof(Sheets), typeof(FoldMath), typeof(Dock) }) { Of(t); foreach (Type n in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)) Of(n); }
        }
        static void Of(Type t) { if (t.ContainsGenericParameters) return; foreach (MethodBase m in Array.FindAll(t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly), x => x is MethodBase)) try { if (!m.IsAbstract && !m.ContainsGenericParameters && (m.Attributes & MethodAttributes.PinvokeImpl) == 0) { RuntimeHelpers.PrepareMethod(m.MethodHandle); Count++; } } catch { } }
    }
}
