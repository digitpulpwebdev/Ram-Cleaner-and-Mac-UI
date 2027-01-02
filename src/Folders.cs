// Folder windows that Windows opens by itself ("Show in folder", a double click, Win+E) are shown in Files instead.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.IO.Pipes;

static class Folders
{
    static readonly string OffFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "folders-off.txt");
    static volatile bool on = !File.Exists(OffFile); static DateTime pass;
    public static bool On { get { return on; } set { on = value; try { if (value) File.Delete(OffFile); else File.WriteAllText(OffFile, ""); } catch (Exception e) { Program.Log(e); } } }
    public static void Pass() { pass = DateTime.Now.AddSeconds(6); }   // Files asked for a Windows window
    public static bool Send(string path, string pick)
    {
        try { using (NamedPipeClientStream p = new NamedPipeClientStream(".", "RamCleanerFiles", PipeDirection.Out)) { p.Connect(70); byte[] b = Encoding.UTF8.GetBytes(path + "|" + pick + "\n"); p.Write(b, 0, b.Length); } return true; }
        catch (Exception) { return false; }   // Files is not running yet: Process.Start will open it fresh
    }
    public static string Quote(string p) { return "\"" + p + (p.EndsWith("\\") ? "\\" : "") + "\""; }   // "F:\" would swallow its own quote

    public static void Opened(IntPtr h)
    {
        if (!on || DateTime.Now < pass || !File.Exists(Program.Files)) return;
        StringBuilder c = new StringBuilder(40); Sys.GetClassName(h, c, 40); if (c.ToString() != "CabinetWClass" || Sys.Admin(h)) return;
        IntPtr style = Sys.GetLong(h, -20); Sys.SetLong(h, -20, new IntPtr(style.ToInt64() | 0x80000)); Sys.SetLayeredWindowAttributes(h, 0, 0, 2);   // not seen while we look
        Thread t = new Thread(delegate()
        {
            bool moved = false; try { moved = Move(h); } catch (Exception e) { Program.Log(e); }
            if (!moved) { Sys.SetLayeredWindowAttributes(h, 0, 255, 2); Sys.SetLong(h, -20, style); }
        });
        t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
    }
    static object Get(object o, string name, params object[] a) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty | BindingFlags.InvokeMethod, null, o, a); }
    static bool Move(IntPtr h)
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        for (int i = 0; i < 50; i++, Thread.Sleep(60))
        {
            object view = null; int tabs = 0; string path = null; object all = Get(shell, "Windows"); int n = Convert.ToInt32(Get(all, "Count"));
            for (int j = 0; j < n; j++)
                try { object w = Get(all, "Item", j); if (w == null || Convert.ToInt32(Get(w, "HWND")) != (int)h.ToInt64()) continue; tabs++; view = Get(w, "Document"); path = (string)Get(Get(Get(view, "Folder"), "Self"), "Path"); }
                catch (Exception) { }   // not ready yet
            if (tabs > 1) return false;   // the person's own tabs
            if (string.IsNullOrEmpty(path)) continue;
            // Home and Quick access become the person's own folder; Control Panel, searches and the like stay as they are.
            if (path.StartsWith("::{f874310e", StringComparison.OrdinalIgnoreCase) || path.StartsWith("::{679f85cb", StringComparison.OrdinalIgnoreCase)) path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            else if (!(Directory.Exists(path) || path.StartsWith("::{20D04FE0", StringComparison.OrdinalIgnoreCase) || path.StartsWith("::{645FF040", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".library-ms", StringComparison.OrdinalIgnoreCase) || (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && File.Exists(path)))) return false;
            string pick = "";
            for (int k = 0; k < 4 && pick == ""; k++)   // the file that "Show in folder" points at
            {
                try { object s = Get(view, "SelectedItems"); if (Convert.ToInt32(Get(s, "Count")) > 0) pick = (string)Get(Get(s, "Item", 0), "Path"); } catch (Exception) { }
                if (pick == "") Thread.Sleep(50);
            }
            WinKey.Nudge(); Sys.AllowSetForegroundWindow(-1);
            // Files is probably already open from an earlier folder: hand it the path over the pipe it already listens
            // on, instead of starting a whole new .NET process just to relay one line (that was most of the lag).
            if (!Send(path, pick)) { using (Process p = Process.Start(Program.Files, Quote(path) + (pick == "" ? "" : " " + Quote(pick)))) { } Thread.Sleep(450); }
            Sys.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); return true;
        }
        return false;
    }
}
