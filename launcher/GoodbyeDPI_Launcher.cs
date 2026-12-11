// GoodbyeDPI ON-OFF launcher (2_any_country_dnsredir settings).
// Double-click from wherever the goodbyedpi folder is:
//   1. Checks that the goodbyedpi files next to it are intact.
//   2. If autostart is missing, points to another folder (folder moved/renamed) or uses
//      other options (goodbyedpi_args.txt changed), asks for admin once and sets up the
//      Windows service for THIS folder.
//   3. Otherwise turns GoodbyeDPI on/off with no admin prompt, no window, no taskbar entry.
// Build: launcher\build.ps1

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Launcher
{
    const string Svc = "GoodbyeDPI";
    // Same options as 2_any_country_dnsredir.cmd. Override with goodbyedpi_args.txt next to this exe.
    const string DefaultArgs = "-9 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253";
    const string ArgsFile = "goodbyedpi_args.txt";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool DeleteFile(string path);

    static string Dir { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }
    static string Arch { get { return Environment.Is64BitOperatingSystem ? "x86_64" : "x86"; } }
    static string GdExe { get { return Path.Combine(Path.Combine(Dir, Arch), "goodbyedpi.exe"); } }
    static string BinPath { get { return "\"" + GdExe + "\" " + GdArgs(); } }

    // First non-empty line of goodbyedpi_args.txt that isn't a # comment.
    // %DIR% is replaced with this folder, e.g. --blacklist "%DIR%\russia-blacklist.txt"
    static string GdArgs()
    {
        string file = Path.Combine(Dir, ArgsFile);
        if (File.Exists(file))
        {
            foreach (string raw in File.ReadAllLines(file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                return line.Replace("%DIR%", Dir);
            }
        }
        return DefaultArgs;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        try { return Run(args); }
        catch (Exception e) { Error(e.Message); return 1; }
    }

    static int Run(string[] args)
    {
        List<string> missing = MissingFiles();
        if (missing.Count > 0)
        {
            Error("GoodbyeDPI files are missing in:\n" + Dir + "\n\n" + string.Join("\n", missing.ToArray()) +
                  "\n\nExtract the GoodbyeDPI archive again into this folder.");
            return 1;
        }

        if (args.Length > 0 && args[0] == "--install")
        {
            Install(args.Length > 1 ? args[1] : null);
            Toast("GoodbyeDPI is ON\nAutostart set for this folder");
            return 0;
        }

        string current = ServiceImagePath(Svc);
        if (current == null || !SamePath(current, BinPath))
            return SetupElevated();

        try { Toggle(); }
        catch (InvalidOperationException e)
        {
            // Access denied etc. -> permissions lost, set up again
            if (e.InnerException is System.ComponentModel.Win32Exception &&
                ((System.ComponentModel.Win32Exception)e.InnerException).NativeErrorCode == 5)
                return SetupElevated();
            throw;
        }
        return 0;
    }

    // ---------- checks ----------

    static List<string> MissingFiles()
    {
        var need = new List<string> { "goodbyedpi.exe", "WinDivert.dll", "WinDivert64.sys" };
        if (Arch == "x86") need.Add("WinDivert32.sys");
        var missing = new List<string>();
        foreach (string f in need)
        {
            string p = Path.Combine(Path.Combine(Dir, Arch), f);
            if (!File.Exists(p)) missing.Add(Arch + "\\" + f);
        }
        return missing;
    }

    static string ServiceImagePath(string name)
    {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name))
        {
            if (k == null) return null;
            object v = k.GetValue("ImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return v == null ? null : v.ToString();
        }
    }

    static bool SamePath(string a, string b)
    {
        return string.Equals(Collapse(a), Collapse(b), StringComparison.OrdinalIgnoreCase);
    }

    static string Collapse(string s)
    {
        return System.Text.RegularExpressions.Regex.Replace(s.Trim(), @"\s+", " ");
    }

    static bool IsAdmin()
    {
        return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    }

    // ---------- setup ----------

    static int SetupElevated()
    {
        string sid = WindowsIdentity.GetCurrent().User.Value;
        if (IsAdmin())
        {
            Install(sid);
            Toast("GoodbyeDPI is ON\nAutostart set for this folder");
            return 0;
        }
        var psi = new ProcessStartInfo(Application.ExecutablePath, "--install " + sid);
        psi.UseShellExecute = true;
        psi.Verb = "runas";
        try { Process.Start(psi); }
        catch (System.ComponentModel.Win32Exception)
        {
            Error("Admin permission is needed once to set up GoodbyeDPI autostart for this folder.");
            return 1;
        }
        return 0;
    }

    static void Install(string userSid)
    {
        if (string.IsNullOrEmpty(userSid)) userSid = WindowsIdentity.GetCurrent().User.Value;

        // Remove "downloaded from the internet" marks
        foreach (string f in Directory.GetFiles(Dir, "*", SearchOption.AllDirectories))
            DeleteFile(f + ":Zone.Identifier");

        // Remove old service (it may point to an old folder)
        if (ServiceImagePath(Svc) != null)
        {
            Sc("stop " + Svc);
            WaitStopped(Svc, 15);
            Sc("delete " + Svc);
            for (int i = 0; i < 40 && ServiceImagePath(Svc) != null; i++) Thread.Sleep(250);
            if (ServiceImagePath(Svc) != null)
                throw new Exception("Could not remove the old GoodbyeDPI service. Close the Services window (if open) or restart Windows, then try again.");
        }

        // Old WinDivert driver registered from another folder blocks startup
        foreach (string d in new[] { "WinDivert", "WinDivert14" })
        {
            string p = ServiceImagePath(d);
            if (p != null && p.IndexOf(Dir, StringComparison.OrdinalIgnoreCase) < 0)
            {
                Sc("stop " + d);
                Sc("delete " + d);
            }
        }

        string create = Sc("create " + Svc + " binPath= \"" + BinPath.Replace("\"", "\\\"") + "\" start= auto DisplayName= GoodbyeDPI");
        if (ServiceImagePath(Svc) == null) throw new Exception("Could not create the GoodbyeDPI service:\n" + create);

        Sc("description " + Svc + " \"GoodbyeDPI (any country + DNS redirect). Starts with Windows.\"");
        Sc("failure " + Svc + " reset= 86400 actions= restart/5000/restart/5000/restart/30000");

        // Let this user start/stop/query THIS service without an admin prompt
        string sddl = Sc("sdshow " + Svc).Trim();
        string ace = "(A;;CCLCSWRPWPLO;;;" + userSid + ")";
        if (sddl.StartsWith("D:") && sddl.IndexOf(userSid, StringComparison.OrdinalIgnoreCase) < 0)
        {
            int s = sddl.IndexOf("S:");
            sddl = s >= 0 ? sddl.Insert(s, ace) : sddl + ace;
            Sc("sdset " + Svc + " " + sddl);
        }

        StartAndCheck();
    }

    static string Sc(string arguments)
    {
        var psi = new ProcessStartInfo("sc.exe", arguments);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        using (Process p = Process.Start(psi))
        {
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return o;
        }
    }

    static void WaitStopped(string name, int seconds)
    {
        try
        {
            using (var sc = new ServiceController(name))
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(seconds));
        }
        catch { }
    }

    // ---------- toggle ----------

    static void Toggle()
    {
        using (var sc = new ServiceController(Svc))
        {
            if (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                Toast("GoodbyeDPI is OFF");
                return;
            }
        }
        StartAndCheck();
        Toast("GoodbyeDPI is ON");
    }

    static void StartAndCheck()
    {
        using (var sc = new ServiceController(Svc))
        {
            if (sc.Status != ServiceControllerStatus.Running) sc.Start();
            sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
            Thread.Sleep(1500);
            sc.Refresh();
            if (sc.Status != ServiceControllerStatus.Running)
                throw new Exception("GoodbyeDPI started but stopped right away. An antivirus may be blocking WinDivert.");
        }
    }

    // ---------- UI ----------

    static void Toast(string text)
    {
        var f = new Form();
        f.FormBorderStyle = FormBorderStyle.None;
        f.StartPosition = FormStartPosition.Manual;
        f.ShowInTaskbar = false;
        f.TopMost = true;
        f.BackColor = Color.FromArgb(32, 32, 32);
        f.Size = new Size(300, 72);
        var l = new Label();
        l.Text = text;
        l.ForeColor = Color.White;
        l.Dock = DockStyle.Fill;
        l.TextAlign = ContentAlignment.MiddleCenter;
        l.Font = new Font("Segoe UI", 11f);
        l.Click += delegate { f.Close(); };
        f.Controls.Add(l);
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        f.Location = new Point(wa.Right - f.Width - 16, wa.Bottom - f.Height - 16);
        var t = new System.Windows.Forms.Timer();
        t.Interval = 2000;
        t.Tick += delegate { t.Stop(); f.Close(); };
        t.Start();
        Application.Run(f);
    }

    static void Error(string text)
    {
        MessageBox.Show(text, "GoodbyeDPI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
