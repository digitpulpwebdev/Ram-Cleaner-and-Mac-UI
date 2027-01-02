// One-file installer. Needs no administrator rights, downloads nothing, and removes itself cleanly.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly: AssemblyTitle("Glassvo UI Setup")]
[assembly: AssemblyProduct("Glassvo UI")]
[assembly: AssemblyDescription("A glass dock and menu bar for Windows")]
[assembly: AssemblyCompany("Digitpulp")]
[assembly: AssemblyCopyright("Developed by Fizz. In collaboration with and authorised by Digitpulp.")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Setup
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    const string Name = "Glassvo UI", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", OutKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Glassvo UI";
    // Everything the installer or the dock itself puts in the folder. Nothing else is ever deleted.
    static readonly string[] Ours = { "Glassvo UI.exe", "Glassvo UI.exe.old", "Glasvo.exe.old", "Files.exe", "Files.exe.old", "Uninstall.exe", "seal.dat", "dock-apps.txt", "dock-autohide.txt", "ram-autoclean-off.txt", "mac-buttons-off.txt", "winkey-off.txt", "light-on.txt", "light-off.txt", "mac-desktop-off.txt", "folders-off.txt", "window-animation-on.txt", "auto-update-off.txt", "update-tried.txt", "desktop-layout.txt", "taskbar-was-autohide.txt", "last-restart.txt", "errors.txt", "files-errors.txt" };
    public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Name);
    static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
    static string Link { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk"); } }

    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDPIAware(); bool quiet = false, remove = string.Equals(Path.GetFileName(Me), "Uninstall.exe", StringComparison.OrdinalIgnoreCase);
        foreach (string a in args) { if (a == "/quiet") quiet = true; else if (a == "/remove") remove = true; else if (a == "/update") update = true; else if (a.StartsWith("/dir=")) Dir = Path.GetFullPath(a.Substring(5)); }
        // A program cannot delete its own file, so removal runs from a copy.
        if (remove && string.Equals(Path.GetDirectoryName(Me).TrimEnd('\\'), Dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            string t = Path.Combine(Path.GetTempPath(), "Glassvo UI Uninstall.exe"); File.Copy(Me, t, true);
            using (Process p = Process.Start(new ProcessStartInfo(t, "/remove " + (quiet ? "/quiet " : "") + "\"/dir=" + Dir + "\"") { UseShellExecute = false })) { } return 0;
        }
        if (quiet) try { if (remove) Remove(); else { string no = Problem(); if (no != null) throw new Exception(no); if (update && !File.Exists(Path.Combine(Dir, Name + ".exe"))) throw new Exception("Nothing to update here."); Install(); } return 0; } catch (Exception e) { Console.Error.WriteLine(e.Message); if (update) Restart(); return 1; }
        Application.EnableVisualStyles(); Application.Run(new Page(remove)); return 0;
    }
    static bool update;   // an installed copy is updating itself: the person's own choices stay as they are
    // An update that failed leaves the dock stopped. Start the one that is there again.
    static void Restart() { try { string exe = Path.Combine(Dir, Name + ".exe"); if (File.Exists(exe)) using (Process p = Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + exe + "\"")) { } } catch { } }
    static int Number(RegistryKey root, string key, string name) { using (RegistryKey k = root.OpenSubKey(key)) { int n; return k != null && int.TryParse(Convert.ToString(k.GetValue(name)), out n) ? n : 0; } }
    // Why this PC cannot run it, or null.
    public static string Problem()
    {
        if (!Environment.Is64BitOperatingSystem) return "This needs 64-bit Windows 10 or 11.";
        if (Number(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber") < 17763) return "This needs Windows 10 (version 1809 or newer) or Windows 11. This PC has an older Windows.";
        if (Number(Registry.LocalMachine, @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release") < 461808) return "Please run Windows Update first (.NET Framework 4.7.2 is missing).";
        return null;
    }
    // This install belongs to this PC: a folder copied to another one does not run.
    static string Seal()
    {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
        using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes("Glassvo UI|" + (k == null ? "" : Convert.ToString(k.GetValue("MachineGuid")))))).Replace("-", "");
    }
    static void Stop()
    {
        IntPtr h = FindWindow("RamCleanerDock", "RAM Cleaner Loop"); if (h != IntPtr.Zero) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        for (int i = 0; i < 100; i++)
        {
            int left = 0; foreach (string n in Names) foreach (Process p in Process.GetProcessesByName(n)) { left++; p.Dispose(); } if (left == 0 && FindWindow("RamCleanerDock", "RAM Cleaner Loop") == IntPtr.Zero) break;
            if (i == 99) throw new Exception("The dock is still running. Please close it (arrow at the bottom right, Quit Glassvo UI) and try again."); Thread.Sleep(150);
        }
        foreach (Process p in Process.GetProcessesByName("Files")) using (p) try { if (string.Equals(p.MainModule.FileName, Path.Combine(Dir, "Files.exe"), StringComparison.OrdinalIgnoreCase)) for (int i = 0; i < 15 && !p.HasExited; i++)
        {
            p.Refresh(); if (p.MainWindowHandle == IntPtr.Zero) { p.Kill(); p.WaitForExit(2000); } else { p.CloseMainWindow(); p.WaitForExit(200); }   // it waits a while without a window; one that still shows something, like a copy, is left alone
        } } catch { }
    }
    // The app had other names before. Settings are kept, the old version's own files go away.
    static readonly string[] Earlier = { "Glasvo", "Mac UI by Fizz" };
    static readonly string[] Names = { Name, "Glasvo", "Mac UI by Fizz" };
    static void Upgrade()
    {
        foreach (string before in Earlier)
        {
            string old = null, key = OutKey.Replace(Name, before); using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) if (k != null) old = k.GetValue("InstallLocation") as string;
            if (string.IsNullOrEmpty(old) || !File.Exists(Path.Combine(old, before + ".exe"))) continue;
            bool same = string.Equals(old.TrimEnd('\\'), Dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (!same) foreach (string f in Ours) if (f.EndsWith(".txt") && !f.Contains("errors")) try { string from = Path.Combine(old, f), to = Path.Combine(Dir, f); if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to); } catch { }
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(before, false); Registry.CurrentUser.DeleteSubKey(key, false); try { File.Delete(Link.Replace(Name + ".lnk", before + ".lnk")); } catch { }
            if (!same) Clear(old, before + ".exe"); else for (int i = 0; i < 20; i++) try { File.Delete(Path.Combine(old, before + ".exe")); break; } catch (Exception) { Thread.Sleep(150); }
        }
    }
    static void Clear(string dir, string exe)
    {
        List<string> all = new List<string>(Ours); all.Add(exe); foreach (string f in all) for (int i = 0; i < 20; i++) try { File.Delete(Path.Combine(dir, f)); break; } catch (Exception) { if (i == 19) throw; Thread.Sleep(150); }
        string icons = Path.Combine(dir, "icons"); if (Directory.Exists(icons)) { foreach (string f in Directory.GetFiles(icons, "????????????????.png")) try { File.Delete(f); } catch { } try { Directory.Delete(icons, false); } catch { } }
        string wall = Path.Combine(dir, "wallpapers"); if (Directory.Exists(wall)) try { Directory.Delete(wall, true); } catch { }
        try { Directory.Delete(dir, false); } catch { }   // only when nothing of the person's own is left inside
    }
    static void Unpack(string name)
    {
        string to = Path.Combine(Dir, name), old = to + ".old"; try { File.Delete(old); } catch { } try { File.Delete(to); } catch { File.Move(to, old); }   // a program in use can be moved, not replaced
        UnpackTo(name, to);
    }
    static void UnpackTo(string resource, string to)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) using (DeflateStream d = new DeflateStream(s, CompressionMode.Decompress)) using (FileStream f = File.Create(to)) d.CopyTo(f);
    }
    static void UnpackWallpapers()
    {
        string wall = Path.Combine(Dir, "wallpapers"); Directory.CreateDirectory(wall);
        foreach (string res in Assembly.GetExecutingAssembly().GetManifestResourceNames()) if (res.StartsWith("wall-")) try { UnpackTo(res, Path.Combine(wall, res.Substring(5))); } catch { }
    }
    public static void Install()
    {
        Stop(); Directory.CreateDirectory(Dir); Upgrade(); Unpack("Glassvo UI.exe"); Unpack("Files.exe"); UnpackWallpapers(); string exe = Path.Combine(Dir, Name + ".exe"), un = Path.Combine(Dir, "Uninstall.exe");
        if (!string.Equals(Me, un, StringComparison.OrdinalIgnoreCase)) File.Copy(Me, un, true);
        File.WriteAllText(Path.Combine(Dir, "seal.dat"), Seal());
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (!update || k.GetValue(Name) != null) k.SetValue(Name, "\"" + exe + "\"");
        if (!update) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true)) if (k != null) k.DeleteValue(Name, false);   // an earlier "disabled" does not carry over
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(OutKey))
        {
            k.SetValue("DisplayName", Name); k.SetValue("DisplayIcon", exe); k.SetValue("DisplayVersion", "0.1." + Release.Build); k.SetValue("Publisher", "Digitpulp"); k.SetValue("URLInfoAbout", "https://github.com/digitpulpwebdev/Ram-Cleaner-and-Mac-UI"); k.SetValue("InstallLocation", Dir); k.SetValue("UninstallString", "\"" + un + "\" \"/dir=" + Dir + "\"");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord); k.SetValue("EstimatedSize", (int)((new FileInfo(exe).Length + new FileInfo(un).Length + new FileInfo(Path.Combine(Dir, "Files.exe")).Length) / 1024), RegistryValueKind.DWord);
        }
        try { Type t = Type.GetTypeFromProgID("WScript.Shell"); object w = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, w, new object[] { Link }); l.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { exe }); l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null); } catch { }
        using (Process p = Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + exe + "\"")) { }   // through Explorer, so it never runs with administrator rights
    }
    public static void Remove()
    {
        Stop(); string exe = Path.Combine(Dir, Name + ".exe");
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null && Convert.ToString(k.GetValue(Name)).Trim('"').Equals(exe, StringComparison.OrdinalIgnoreCase)) k.DeleteValue(Name, false);
        if (File.Exists(exe) && File.Exists(Path.Combine(Dir, "desktop-layout.txt"))) try { using (Process p = Process.Start(new ProcessStartInfo(exe, "--restore-desktop") { UseShellExecute = false })) p.WaitForExit(8000); } catch { }   // desktop icons go back to their old places
        Registry.CurrentUser.DeleteSubKey(OutKey, false); try { File.Delete(Link); } catch { }
        Clear(Dir, Name + ".exe");
    }
}

class Page : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    readonly Label title = new Label(), text = new Label(); readonly Button go = new Button(), no = new Button(); readonly bool remove; readonly float k; bool done;
    public Page(bool remove)
    {
        this.remove = remove; using (Graphics g = CreateGraphics()) k = g.DpiX / 96f; Text = "Glassvo UI"; ClientSize = new Size(P(460), P(440)); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.FromArgb(24, 26, 36); ForeColor = Color.White;
        try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }
        title.SetBounds(P(32), P(26), P(400), P(40)); title.Font = new Font("Segoe UI Semibold", 17); text.SetBounds(P(34), P(76), P(396), P(296)); text.Font = new Font("Segoe UI", 10); text.ForeColor = Color.FromArgb(205, 210, 225);
        Look(go, P(286), Color.FromArgb(52, 120, 246)); Look(no, P(142), Color.FromArgb(58, 62, 78)); go.Click += delegate { Act(); }; no.Click += delegate { Close(); }; no.Text = "Cancel"; Controls.AddRange(new Control[] { title, text, go, no }); AcceptButton = go; CancelButton = no;
        string bad = remove ? null : Setup.Problem();
        if (bad != null) { title.Text = "Can't install here"; text.Text = bad; go.Visible = false; no.Text = "Close"; }
        else if (remove) { title.Text = "Remove Glassvo UI?"; text.Text = "The dock closes. The Windows taskbar and your old desktop icon places come back.\n\nYour own files are not touched."; go.Text = "Remove"; }
        else { title.Text = "Glassvo UI"; text.Text = "A glass dock, menu bar and Launchpad for Windows. Free.\n\n\u2022  Takes the place of the Windows taskbar\n\u2022  Windows stay above the dock, never behind it\n\u2022  Shows notifications in its own glass card\n\u2022  Glass desktop icons, and folders open in Files\n\u2022  Updates itself\n\u2022  The Windows key opens Launchpad\n\u2022  Starts together with Windows\n\nIt goes online only to look for a new version. You can remove it any time in Settings, Apps.\n\nDeveloped by Fizz\nIn collaboration with and authorised by Digitpulp"; go.Text = "Install"; }
    }
    int P(double v) { return (int)Math.Round(v * k); }
    void Look(Button b, int x, Color c) { b.SetBounds(x, P(384), P(136), P(36)); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = c; b.ForeColor = Color.White; b.Font = new Font("Segoe UI Semibold", 10); b.UseVisualStyleBackColor = false; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4); }
    void Act()
    {
        if (done) { Close(); return; }
        go.Enabled = no.Enabled = false; go.Text = "Please wait"; Refresh();
        ThreadPool.QueueUserWorkItem(delegate
        {
            Exception bad = null; Thread t = new Thread(delegate() { try { if (remove) Setup.Remove(); else Setup.Install(); } catch (Exception e) { bad = e; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
            BeginInvoke((Action)delegate { go.Enabled = no.Enabled = true; if (bad != null) { title.Text = "That didn't work"; text.Text = bad.Message; go.Text = "Try again"; return; } done = true; no.Visible = false; go.Text = "Done"; title.Text = remove ? "Removed" : "Ready"; text.Text = remove ? "The normal Windows taskbar is back." : "The dock is at the bottom of your screen.\n\nPress the Windows key to open Launchpad."; });
        });
    }
}
