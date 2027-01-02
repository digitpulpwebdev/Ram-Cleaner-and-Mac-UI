// What the right end of the menu bar shows: memory, sound, network and battery. Read in the background.
using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

static class Sound
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices { void All(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate([In] ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume { void a(); void b(); void c(); void d(); [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx); void f(); [PreserveSig] int GetMasterVolumeLevelScalar(out float v); void h(); void i(); void j(); void k(); [PreserveSig] int SetMute(int on, ref Guid ctx); [PreserveSig] int GetMute(out int on); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { [PreserveSig] int GetPeakValue(out float v); }
    public static volatile float Level = -1; public static volatile bool Mute;
    static object Open(Guid iid)
    {
        IDevices e = (IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); IDevice d; object o = null; if (e.GetDefaultAudioEndpoint(0, 1, out d) == 0 && d != null) { if (d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) o = null; Marshal.ReleaseComObject(d); } Marshal.ReleaseComObject(e); return o;
    }
    // Reads the volume. Returns true while something is being played.
    // Each call opens a fresh COM device (there is no cheap way to keep one open across the default device changing),
    // and that alone measured 20-90ms on a real PC; while a window is still settling this is asked for as often as
    // every 160ms, so without a floor it becomes real, repeated background cost right when the PC is busiest.
    static DateTime asked = DateTime.MinValue; static bool last;
    public static bool Read()
    {
        if ((DateTime.Now - asked).TotalMilliseconds < (Lite.On || Power.OnBattery ? 2500 : 1500)) return last; asked = DateTime.Now;
        try
        {
            IVolume v = Open(typeof(IVolume).GUID) as IVolume; if (v == null) { Level = -1; return last = false; } float l; int m; v.GetMasterVolumeLevelScalar(out l); v.GetMute(out m); Level = l; Mute = m != 0; Marshal.ReleaseComObject(v);
            IMeter p = Open(typeof(IMeter).GUID) as IMeter; float x = 0; if (p != null) { p.GetPeakValue(out x); Marshal.ReleaseComObject(p); } return last = x > 0.0003f;
        }
        catch { Level = -1; return last = false; }
    }
    public static void Set(float v) { Level = v; Mute = false; ThreadPool.QueueUserWorkItem(delegate { try { IVolume a = Open(typeof(IVolume).GUID) as IVolume; if (a == null) return; Guid g = Guid.Empty; a.SetMute(0, ref g); a.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, v)), ref g); Marshal.ReleaseComObject(a); } catch { } }); }
    public static void Quiet(bool on) { Mute = on; ThreadPool.QueueUserWorkItem(delegate { try { IVolume a = Open(typeof(IVolume).GUID) as IVolume; if (a == null) return; Guid g = Guid.Empty; a.SetMute(on ? 1 : 0, ref g); Marshal.ReleaseComObject(a); } catch { } }); }
    public static string Glyph { get { float v = Level; return v < 0 || Mute ? "\uE74F" : v < 0.01f ? "\uE992" : v < 0.34f ? "\uE993" : v < 0.67f ? "\uE994" : "\uE995"; } }
}

// True during calls, and while anything is playing. The dock then stays out of the way: no cleaning, no animations
// that copy the screen, and it looks at the windows less often.
static class Call
{
    public static volatile bool On; static DateTime heard = DateTime.MinValue, asked = DateTime.MinValue; static bool mic, titled;
    // A meeting or a recording. The dock then goes quiet: nothing is drawn over windows and nothing reads the screen.
    public static volatile bool Meeting;
    // A meeting window counts as soon as it opens, before the microphone does.
    public static void Titles(System.Collections.Generic.IEnumerable<string> open)
    {
        bool found = false;
        foreach (string t in open) if (t.StartsWith("Meet - ") || t.StartsWith("Meet \u2013 ") || t.Contains("Google Meet") || t.StartsWith("Zoom Meeting") || t.StartsWith("Zoom Webinar") || t.Contains("Meeting | Microsoft Teams")) found = true;
        titled = found; Meeting = mic || titled; if (Meeting) On = true;
    }
    // Programs that record the screen or the voice without saying so to Windows.
    static readonly string[] Recorders = { "obs64", "obs32", "bdcam", "CamtasiaStudio", "CamRecorder", "ScreenRecorder", "voicerecorder", "soundrec" };
    static bool Recording()
    {
        foreach (string n in Recorders) { Process[] l = Process.GetProcessesByName(n); foreach (Process p in l) p.Dispose(); if (l.Length > 0) return true; } return false;
    }
    static bool Used(string what)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + what)) return k != null && Any(k, 0);
    }
    static bool Any(RegistryKey k, int deep)
    {
        foreach (string n in k.GetSubKeyNames()) using (RegistryKey s = k.OpenSubKey(n)) { if (s == null) continue; object a = s.GetValue("LastUsedTimeStart"), b = s.GetValue("LastUsedTimeStop"); if (a is long && b is long && (long)a > 0 && (long)b == 0) return true; if (deep == 0 && n == "NonPackaged" && Any(s, 1)) return true; } return false;
    }
    public static void Look()
    {
        DateTime n = DateTime.Now; if (Sound.Read()) heard = n;
        if ((n - asked).TotalSeconds > 5) { asked = n; try { mic = Used("microphone") || Used("webcam") || Used("graphicsCaptureProgrammatic") || Used("graphicsCaptureWithoutBorder") || Recording(); } catch { mic = false; } }
        Meeting = mic || titled; On = Meeting || (n - heard).TotalSeconds < 20;
    }
}

static class Net
{
    static volatile string glyph = ""; static volatile bool stale = true; static bool hooked;
    public static volatile bool Wireless;
    public static string Glyph { get { return glyph; } }
    public static void Look()
    {
        if (!hooked) { hooked = true; try { NetworkChange.NetworkAddressChanged += delegate { stale = true; }; } catch { } } if (!stale) return; stale = false; bool wifi = false, wire = false;
        try { foreach (NetworkInterface i in NetworkInterface.GetAllNetworkInterfaces()) { if (i.OperationalStatus != OperationalStatus.Up || i.GetIPProperties().GatewayAddresses.Count == 0) continue; if (i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true; else if (i.NetworkInterfaceType == NetworkInterfaceType.Ethernet || i.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet) wire = true; } } catch { }
        Wireless = wifi; glyph = wifi ? "\uE701" : wire ? "\uE839" : "\uF384";
    }
}

static class Power
{
    [StructLayout(LayoutKind.Sequential)] struct STATUS { public byte Line, Flag, Percent, Saver; public int Left, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out STATUS s);
    // Empty on a PC without a battery.
    public static string Glyph(out string text)
    {
        STATUS s; text = ""; 
#if TEST
        if (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-battery.txt"))) { text = "82%"; return "\uE858"; }
#endif
        if (!GetSystemPowerStatus(out s) || (s.Flag & 128) != 0 || s.Percent > 100) return ""; text = s.Percent + "%"; int n = Math.Min(10, (s.Percent + 5) / 10); bool on = s.Line == 1; return n == 10 ? on ? "\uEA93" : "\uE83F" : ((char)((on ? 0xE85A : 0xE850) + n)).ToString();
    }
    // A laptop running on its battery is usually also running slower (Windows itself throttles it), so background
    // work waits longer between looks there. True on a desktop with no battery at all: nothing to be gentle about.
    public static bool OnBattery { get { STATUS s; return GetSystemPowerStatus(out s) && (s.Flag & 128) == 0 && s.Line == 0; } }
}

// Live memory. A click cleans; it also cleans by itself when memory is nearly full and the PC is not busy.
static class Ram
{
    public static string Text = ""; public static uint Load; public static bool Busy; public static Action Changed; static DateTime noteUntil, nextAuto = DateTime.Now.AddSeconds(60), nextTrim = DateTime.Now.AddSeconds(40); static double pause = 10; static string lastApp = "";
    static readonly string AutoFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ram-autoclean-off.txt"); static bool auto = !File.Exists(AutoFile);
    public static bool Auto { get { return auto; } set { auto = value; try { if (value) File.Delete(AutoFile); else File.WriteAllText(AutoFile, "off"); } catch { } } }
    const uint High = 92;   // below this Windows does better on its own; cleaning too early only makes apps load their memory again
    public static void Tick()
    {
        string app = Sys.FrontApp(); if (app != "" && app != "explorer" && app != Program.Me) lastApp = app; if (Busy || DateTime.Now < noteUntil) return;
        // Every few minutes the app gives its own idle memory back to Windows.
        if (!Call.On && DateTime.Now > nextTrim) { nextTrim = DateTime.Now.AddMinutes(3); using (Process me = Process.GetCurrentProcess()) Sys.EmptyWorkingSet(me.Handle); }
        uint l = Sys.Memory().Load; if (auto && l >= High && !Call.On && !Cleaner.Working() && DateTime.Now > nextAuto) { Clean(true); return; } string t = l + "%"; if (t == Text) return; Load = l; Text = t; Changed();
    }
    public static void Clean(bool self)
    {
        if (Busy) return; Busy = true; Text = ""; Changed(); Stopwatch t = Stopwatch.StartNew(); string keep = lastApp;
        ThreadPool.QueueUserWorkItem(delegate
        {
            long freed = 0; try { freed = Cleaner.Run(keep, self); } catch (Exception e) { Program.Log(e); } int wait = 1300 - (int)t.ElapsedMilliseconds; if (wait > 0) Thread.Sleep(wait);
            Loop.Post(delegate
            {
                double mb = freed / 1048576.0; Busy = false; noteUntil = DateTime.Now.AddSeconds(5); Load = Sys.Memory().Load; if (self) pause = mb < 300 ? Math.Min(60, pause * 2) : 10; nextAuto = DateTime.Now.AddMinutes(pause);
                Text = mb >= 1024 ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "+{0:0.0}G", mb / 1024) : mb >= 20 ? string.Format("+{0:0}M", mb) : "OK"; Changed();
            });
        });
    }
}
