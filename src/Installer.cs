using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace YangiAlifbo
{
    /// <summary>
    /// Bitta exe: o'rnatilmagan joydan ochilsa o'rnatish oynasi chiqadi, o'rnatilgan joydan ochilsa ilova ishlaydi.
    /// Faqat joriy foydalanuvchi uchun o'rnatiladi, administrator huquqi kerak emas.
    /// </summary>
    static class Installer
    {
        public const string AppName = "Yangi alifbo";
        public const string UninstallArg = "--olib-tashlash";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\YangiAlifbo";

        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
        public static readonly string Exe = Path.Combine(Dir, AppName + ".exe");
        static string Self { get { return Assembly.GetExecutingAssembly().Location; } }
        static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); } }
        static string MenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); } }

        public static bool RunningInstalled
        {
            get { return string.Equals(Path.GetDirectoryName(Self), Dir, StringComparison.OrdinalIgnoreCase); }
        }

        /// <summary>Sozlamalar qayerdan olinadi: avval o'rnatilgan nusxa, keyin ishlab turgan eski nusxa.</summary>
        public static string FindSettingsDir()
        {
            if (File.Exists(Path.Combine(Dir, Settings.FileName))) return Dir;
            string near = Path.GetDirectoryName(Self);
            if (File.Exists(Path.Combine(near, Settings.FileName))) return near;
            foreach (var p in Others())
                using (p)
                {
                    string d = Path.GetDirectoryName(p.MainModule.FileName);
                    if (File.Exists(Path.Combine(d, Settings.FileName))) return d;
                }
            return Dir;
        }

        public static void Install(bool desktop, bool autoStart)
        {
            StopOthers();
            Directory.CreateDirectory(Dir);
            File.Copy(Self, Exe, true);
            Settings.SaveTo(Dir);
            Shortcut(MenuLink);
            if (desktop) Shortcut(DesktopLink); else File.Delete(DesktopLink);
            AutoStart.Set(autoStart, Exe);
            Register();
        }

        /// <summary>"O'rnatilgan ilovalar" ro'yxatidagi yozuv. Yangilanishdan keyin versiya ham shu yerda yangilanadi.</summary>
        public static void Register()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", Updater.Current.ToString(3));
                k.SetValue("Publisher", "Ergashqulov Muhammadjon");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" " + UninstallArg);
                k.SetValue("URLInfoAbout", "https://t.me/Ergashqulov_Muhammadjon");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Self).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        public static void Uninstall()
        {
            StopOthers();
            AutoStart.Set(false, Exe);
            File.Delete(DesktopLink);
            File.Delete(MenuLink);
            Registry.CurrentUser.DeleteSubKey(UninstallKey, false);
            foreach (string f in new[] { Settings.FileName, AppName + ".exe.eski", AppName + ".exe.yangi" })
                File.Delete(Path.Combine(Dir, f));
            // Ishlab turgan exe o'zini o'chira olmaydi: biz yopilgach cmd o'chiradi. Papka faqat bo'sh bo'lsa o'chadi.
            Process.Start(new ProcessStartInfo("cmd.exe",
                "/d /c \"for /l %i in (1,1,15) do @if exist \"" + Exe + "\" (ping -n 2 127.0.0.1 >nul & del /q \"" + Exe + "\") & rmdir \"" + Dir + "\"\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        /// <summary>Shu ilovaning boshqa ishlab turgan nusxalari (fayl nomi emas, ichidagi ilova nomi bo'yicha).</summary>
        static List<Process> Others()
        {
            var list = new List<Process>();
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                bool ours = false;
                try
                {
                    ours = p.Id != me && p.ProcessName.IndexOf("alifbo", StringComparison.OrdinalIgnoreCase) >= 0
                        && p.MainModule.FileVersionInfo.ProductName == AppName;
                }
                catch (Exception) { }
                if (ours) list.Add(p); else p.Dispose();
            }
            return list;
        }

        static void StopOthers()
        {
            // Avval yaxshilikcha: ilova o'zi yopilsa, soat yonidagi belgisi ham yo'qoladi.
            EventWaitHandle quit;
            if (EventWaitHandle.TryOpenExisting(Program.QuitEvent, out quit)) using (quit) quit.Set();
            foreach (var p in Others())
                using (p)
                    if (!p.WaitForExit(3000)) { p.Kill(); p.WaitForExit(3000); }
        }

        static void Shortcut(string path)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            object link = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            Type l = link.GetType();
            l.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
            l.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Dir });
            l.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
    }
}
