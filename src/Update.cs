// New versions arrive by themselves. Only a setup signed with the developer's own key is ever run.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

static class Update
{
    const string Home = "https://raw.githubusercontent.com/digitpulpwebdev/Ram-Cleaner-and-Mac-UI/media/update/";
    const string Key = "<RSAKeyValue><Modulus>0UECzQONsAoxj2AXiX1BsjgGT6Rl5N+TxnMvtcFqErIqhEBHXpHnvnFWO5o1uoqc8vRRpOmOO9kZZYBkDbON8RR2VJxn6k+V5GvKY1dsmAN/rMDq2NFR98GDLS5UV9pbpm9Z0AW2tJT8iVzElKp0GWzk524EyahdZ0G6jvd53DB0HU+9I8M7bPOpqSSMHa+lXptTKAnskJ+ZHhv9a/CfvtCe6nO4bk4m3UkrZuQVZmsNVIEsRXdfjcyRfcZYXv4rPSEjpFzPRp026t28LBuBMAbQl7JTboV/si5lC2fdWtQfiyHCJhbPo+WxZtLPaKMfeKDpBCqZ9RN0NIX9WPUyb1fD0MuMJ2VfMY7kBnJlYQVmVg5nszVCTII8JwojldXmX9M5n24QrjMgbo5LiS4rrzC2J654iBm3Y2eL3nAasSQMq3Ua3rCkKCVLch6dYIbGlSzK1UcfUTcvrMKQQh2fV9xWpim6Apx1LLp8v/bd5mJS7DoNqysSdNwo1+FTPs55</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";   // checks the signature; it cannot make one
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory, OffFile = Path.Combine(Dir, "auto-update-off.txt"), TriedFile = Path.Combine(Dir, "update-tried.txt");
    static volatile bool on = !File.Exists(OffFile), busy; static volatile string ready; static string hash; static int build; static readonly DateTime born = DateTime.Now;
    public static bool On { get { return on; } set { on = value; try { if (value) File.Delete(OffFile); else File.WriteAllText(OffFile, ""); } catch (Exception e) { Program.Log(e); } } }

    public static void Start()
    {
        Loop.After(40000, delegate { if (on) Check(false, false); }); Loop.Every(4 * 60 * 60 * 1000, delegate { if (on) Check(false, false); });
        Loop.Every(15000, delegate { if (ready != null && on && Calm() && !asking) { asking = true; Loop.Post(AskInstall); } });
    }
    static volatile bool asking;
    // A silent, unattended install is exactly the shape security software watches for (download an exe, run it with
    // no one asked); one click fixes that without sending anyone back to GitHub.
    static void AskInstall()
    {
        int b = build; Thread t = new Thread(delegate()
        {
            try { int r = MessageBox(IntPtr.Zero, "A new, signed version of Glassvo UI (build " + b + ") is ready.\n\nInstall it now? Glassvo UI will close and reopen in a few seconds.", "Glassvo UI", 0x40024); if (r == 6) Install(); else ready = null; }
            catch (Exception e) { Program.Log(e); }
            finally { asking = false; }
        });
        t.IsBackground = true; t.Start();
    }
    [StructLayout(LayoutKind.Sequential)] struct LAST { public int Size; public uint At; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l);
    // Not in a meeting, nothing full screen, and either nobody is at the PC or it has only just started.
    static bool Calm()
    {
        if (Call.Meeting || Program.Main_.FullScreen) return false; LAST l = new LAST { Size = 8 }; GetLastInputInfo(ref l);
        return (uint)(Environment.TickCount - (int)l.At) > 90000 || (DateTime.Now - born).TotalMinutes < 3;
    }
    // asked: the person pressed "Check for Updates" and gets an answer. now: install without waiting for a calm moment.
    public static void Check(bool asked, bool now)
    {
        if (busy) return; busy = true;
        Thread t = new Thread(delegate()
        {
            try
            {
                if (!Fetch()) { if (asked) Say("Glassvo UI is up to date."); }
                else if (asked) { Say("A new version is ready. Glassvo UI will close and come back in a few seconds."); Loop.Post(Install); }
                else if (now || Tried(build) >= 2) { if (now) Loop.Post(Install); else ready = null; }   // it failed twice: wait to be asked
            }
            catch (Exception e) { Program.Log(e); if (asked) Say("Could not check for updates. Please check your internet connection and try again."); }
            finally { busy = false; }
        });
        t.IsBackground = true; t.Start();
    }
    static void Say(string s) { MessageBox(IntPtr.Zero, s, "Glassvo UI", 0x40040); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr owner, string text, string title, uint kind);
    static byte[] Get(string url, int most)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        WebRequest q = WebRequest.Create(url); q.Timeout = 30000; HttpWebRequest h = q as HttpWebRequest; if (h != null) h.UserAgent = "Glassvo-UI";
        using (WebResponse r = q.GetResponse()) using (Stream s = r.GetResponseStream()) using (MemoryStream m = new MemoryStream())
        {
            byte[] b = new byte[16384]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > most) throw new Exception("The update is larger than it should be."); }
            return m.ToArray();
        }
    }
    static string Sha(Stream s) { using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", ""); }
    // True when a newer, properly signed setup has been downloaded.
    static bool Fetch()
    {
        string home = Home;
#if TEST
        string other = Path.Combine(Dir, "test-update-home.txt"); if (!File.Exists(other)) return false; home = File.ReadAllText(other).Trim();
#endif
        Dictionary<string, string> m = new Dictionary<string, string>();
        foreach (string line in Encoding.UTF8.GetString(Get(home + "latest.txt", 4096)).Split('\n')) { int at = line.IndexOf('='); if (at > 0) m[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim(); }
        int b = int.Parse(m["build"]); string sha = m["sha256"].ToUpperInvariant();
        using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
        {
            rsa.PersistKeyInCsp = false; rsa.FromXmlString(Key);
            if (!rsa.VerifyData(Encoding.UTF8.GetBytes("Glassvo UI|" + b + "|" + sha), CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(m["sig"]))) throw new Exception("The update is not signed by the developer. It was not used.");
        }
        if (b <= Release.Build) return false;
        byte[] setup = Get(home + "setup-" + b + ".exe", 20 * 1024 * 1024);
        using (MemoryStream s = new MemoryStream(setup)) if (Sha(s) != sha) throw new Exception("The downloaded update is damaged. It was not used.");
        string folder = Path.Combine(Path.GetTempPath(), "Glassvo UI Update"); Directory.CreateDirectory(folder); string file = Path.Combine(folder, "setup-" + b + ".exe"); File.WriteAllBytes(file, setup);
        build = b; hash = sha; ready = file; return true;
    }
    static int Tried(int b) { try { string[] p = File.ReadAllText(TriedFile).Split(' '); return int.Parse(p[0]) == b ? int.Parse(p[1]) : 0; } catch { return 0; } }
    static void Install()
    {
        string file = ready; if (file == null) return; ready = null;
        try
        {
            // held open from the check until it has started, so nothing can swap the file in between
            using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (Sha(s) != hash) return; File.WriteAllText(TriedFile, build + " " + (Tried(build) + 1));
#if TEST
                File.WriteAllText(Path.Combine(Dir, "test-update-would-run.txt"), file);
#else
                using (Process p = Process.Start(new ProcessStartInfo(file, "/quiet /update \"/dir=" + Dir.TrimEnd('\\') + "\"") { UseShellExecute = false })) { }
#endif
            }
        }
        catch (Exception e) { Program.Log(e); }
    }
}
