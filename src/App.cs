using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using D = System.Drawing;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Yangi alifbo")]
[assembly: AssemblyProduct("Yangi alifbo")]
[assembly: AssemblyCompany("Ergashqulov Muhammadjon")]
[assembly: AssemblyCopyright("Ergashqulov Muhammadjon, Telegram va Instagram: @Ergashqulov_Muhammadjon")]

namespace YangiAlifbo
{
    static class Settings
    {
        public static volatile bool Enabled = true, FromCyrillic = true, FromRussian = true, FromLatin = true;
        static volatile int target;
        static volatile string excluded = "cmd, powershell, WindowsTerminal, Code, KeePass";
        public const string FileName = "sozlamalar.ini";
        static string file;

        public static Alifbo Target { get { return (Alifbo)target; } set { target = (int)value; } }
        public static string Excluded { get { return excluded; } set { excluded = value; } }

        public static bool IsExcluded(string process)
        {
            return excluded.Split(',', ';', ' ', '\n', '\r').Any(delegate(string s)
            {
                s = s.Trim();
                if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
                return s.Length > 0 && s.Equals(process, StringComparison.OrdinalIgnoreCase);
            });
        }

        public static void SaveTo(string dir) { file = Path.Combine(dir, FileName); Save(); }

        public static void Load(string dir)
        {
            file = Path.Combine(dir, FileName);
            try
            {
                if (!File.Exists(file)) return;
                foreach (string line in File.ReadAllLines(file))
                {
                    int p = line.IndexOf('=');
                    if (p < 0) continue;
                    string v = line.Substring(p + 1).Trim();
                    switch (line.Substring(0, p).Trim())
                    {
                        case "yoqilgan": Enabled = v == "1"; break;
                        case "kirill": FromCyrillic = v == "1"; break;
                        case "rus": FromRussian = v == "1"; break;
                        case "lotin": FromLatin = v == "1"; break;
                        case "istisno": excluded = v; break;
                        case "alifbo": int n; if (int.TryParse(v, out n) && n >= 0 && n <= 2) target = n; break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Save()
        {
            Func<bool, string> b = delegate(bool x) { return x ? "1" : "0"; };
            try
            {
                File.WriteAllLines(file, new[] {
                    "alifbo=" + target, "yoqilgan=" + b(Enabled), "kirill=" + b(FromCyrillic),
                    "rus=" + b(FromRussian), "lotin=" + b(FromLatin),
                    "istisno=" + excluded.Replace("\r", " ").Replace("\n", " ") });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    static class AutoStart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "YangiAlifbo";
        static string CommandFor(string exe) { return "\"" + exe + "\" --tray"; }
        static string Command { get { return CommandFor(Assembly.GetExecutingAssembly().Location); } }
        public static bool On
        {
            get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key)) return k != null && (k.GetValue(Name) as string) == Command; }
            set { Set(value, Assembly.GetExecutingAssembly().Location); }
        }
        public static void Set(bool on, string exe)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key))
                if (on) k.SetValue(Name, CommandFor(exe)); else k.DeleteValue(Name, false);
        }
    }

    class Program
    {
        Window win;
        KeyboardEngine engine;
        WF.NotifyIcon tray;
        WF.ToolStripMenuItem trayToggle;
        readonly WF.ToolStripMenuItem[] trayTargets = new WF.ToolStripMenuItem[3];
        readonly RadioButton[] cards = new RadioButton[3];
        readonly Dictionary<DependencyObject, string> labels = new Dictionary<DependencyObject, string>();
        System.Windows.Controls.Primitives.ToggleButton power;
        TextBox input, output, excluded;
        TextBlock status;
        string hotkeyError = "";
        bool quitting, updating;

        public const string QuitEvent = "YangiAlifbo.Quit";

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains(Installer.UninstallArg)) { Uninstall(); return; }
            if (!Installer.RunningInstalled) { new Program().RunSetup(); return; }

            // Yangilanishdan keyin eski nusxa yopilib ulgurishini kutamiz.
            if (args.Contains("--yangilandi"))
                for (int i = 0; i < 50; i++)
                {
                    Mutex m;
                    if (!Mutex.TryOpenExisting("YangiAlifbo.Single", out m)) break;
                    m.Dispose();
                    Thread.Sleep(200);
                }
            bool first;
            using (new Mutex(true, "YangiAlifbo.Single", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "YangiAlifbo.Show"))
            {
                if (!first) { show.Set(); return; }
                Settings.Load(Installer.Dir);
                new Program().Run(show, args.Contains("--tray"));
            }
        }

        void Quit(Application app)
        {
            quitting = true;
            win.Close();
            app.Shutdown();
        }

        // --- O'rnatish --------------------------------------------------------

        void RunSetup()
        {
            Settings.Load(Installer.FindSettingsDir());
            Settings.Enabled = true;
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            win = LoadXaml("Setup.xaml");
            win.Resources = LoadXaml("Window.xaml").Resources;      // ranglar va uslublar bitta joyda
            ApplyTheme(win.Resources, win);
            CollectLabels(win);
            Get<TextBlock>("VersionText").Text = Updater.Current.ToString(3);
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                var card = Get<RadioButton>("Card" + i);
                card.IsChecked = n == (int)Settings.Target;
                card.Checked += delegate { Settings.Target = (Alifbo)n; RefreshLabels(); };
            }
            Get<CheckBox>("FromCyrillic").IsChecked = Settings.FromCyrillic;
            Get<CheckBox>("FromRussian").IsChecked = Settings.FromRussian;
            Get<CheckBox>("FromLatin").IsChecked = Settings.FromLatin;
            RefreshLabels();

            var go = Get<Button>("Go");
            go.Click += delegate
            {
                Settings.FromCyrillic = Get<CheckBox>("FromCyrillic").IsChecked == true;
                Settings.FromRussian = Get<CheckBox>("FromRussian").IsChecked == true;
                Settings.FromLatin = Get<CheckBox>("FromLatin").IsChecked == true;
                bool desktop = Get<CheckBox>("Desktop").IsChecked == true, auto = Get<CheckBox>("Auto").IsChecked == true;
                go.IsEnabled = false;
                InBackground(delegate
                {
                    Installer.Install(desktop, auto);
                    System.Diagnostics.Process.Start(Installer.Exe);
                }, delegate(Exception e)
                {
                    if (e == null) { win.Close(); return; }
                    var m = Get<TextBlock>("Message");
                    m.Text = T("O'rnatib bo'lmadi: ") + e.Message;
                    m.Visibility = Visibility.Visible;
                    go.IsEnabled = true;
                });
            };
            app.MainWindow = win;
            app.Run(win);
        }

        static void Uninstall()
        {
            Settings.Load(Installer.Dir);
            if (MessageBox.Show(T("Yangi alifbo kompyuterdan o'chirilsinmi? Sozlamalari ham o'chadi."), Installer.AppName,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { Installer.Uninstall(); }
            catch (Exception e) { MessageBox.Show(T("O'chirib bo'lmadi: ") + e.Message, Installer.AppName); }
        }

        T Get<T>(string name) where T : class { return win.FindName(name) as T; }

        void Run(EventWaitHandle show, bool hidden)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            win = LoadXaml("Window.xaml");
            ApplyTheme(win.Resources, win);
            CollectLabels(win);
            labels[Get<TextBlock>("CheckText")] = Get<TextBlock>("CheckText").Text;     // havola ichidagi yozuv

            power = Get<System.Windows.Controls.Primitives.ToggleButton>("Power");
            status = Get<TextBlock>("Status");
            input = Get<TextBox>("Input");
            output = Get<TextBox>("Output");
            excluded = Get<TextBox>("Excluded");
            excluded.Text = Settings.Excluded;
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                cards[i] = Get<RadioButton>("Card" + i);
                cards[i].Checked += delegate { if (!updating) SetTarget((Alifbo)n); };
            }
            power.Click += delegate { SetEnabled(power.IsChecked == true); };
            Bind("FromCyrillic", Settings.FromCyrillic, delegate(bool v) { Settings.FromCyrillic = v; });
            Bind("FromRussian", Settings.FromRussian, delegate(bool v) { Settings.FromRussian = v; });
            Bind("FromLatin", Settings.FromLatin, delegate(bool v) { Settings.FromLatin = v; });
            Bind("Auto", AutoStart.On, delegate(bool v) { AutoStart.On = v; });
            excluded.LostKeyboardFocus += delegate { Settings.Excluded = excluded.Text; Settings.Save(); };
            input.TextChanged += delegate { output.Text = Core.Convert(input.Text, Settings.Target); };
            Get<Button>("Paste").Click += delegate { try { input.Text = Clipboard.GetText(); } catch (Exception) { } };
            Get<Button>("Copy").Click += delegate
            {
                try { if (output.Text.Length > 0) Clipboard.SetDataObject(output.Text, true); } catch (Exception) { }
            };

            Link("Telegram", "https://t.me/Ergashqulov_Muhammadjon");
            Link("Instagram", "https://www.instagram.com/Ergashqulov_Muhammadjon");

            win.Closing += delegate(object o, System.ComponentModel.CancelEventArgs e)
            {
                Settings.Excluded = excluded.Text; Settings.Save();
                if (!quitting) { e.Cancel = true; win.Hide(); }
            };

            engine = new KeyboardEngine();
            engine.Start();
            BuildTray(app);
            SetupHotkeys();
            Refresh();

            var listener = new Thread(delegate()
            {
                while (true) { show.WaitOne(); win.Dispatcher.BeginInvoke(new Action(ShowWindow)); }
            }) { IsBackground = true };
            listener.Start();

            var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
            new Thread(delegate()
            {
                quit.WaitOne();
                win.Dispatcher.BeginInvoke(new Action(delegate { Quit(app); }));
            }) { IsBackground = true }.Start();

            SetupUpdates(app);
            InBackground(Installer.Register, delegate { });      // yangilanishdan keyin versiya yozuvi
            if (!hidden) ShowWindow();
            app.Run();
            tray.Dispose();
        }

        // --- Yangilanish -----------------------------------------------------

        Version offered, declined;
        Action installNow;

        void SetupUpdates(Application app)
        {
            Get<TextBlock>("VersionText").Text = Updater.Current.ToString(3);
            var check = Get<System.Windows.Documents.Hyperlink>("CheckUpdate");
            if (!Updater.Configured) Get<TextBlock>("CheckBlock").Visibility = Visibility.Collapsed;
            check.Click += delegate { CheckUpdates(true); };
            Get<Button>("UpdateYes").Click += delegate { installNow(); };
            Get<Button>("UpdateNo").Click += delegate
            {
                declined = offered;
                Get<Border>("UpdateBar").Visibility = Visibility.Collapsed;
            };
            tray.BalloonTipClicked += delegate { ShowWindow(); };
            installNow = delegate
            {
                ShowUpdateBar("Yuklanmoqda...", false);
                InBackground(Updater.Install, delegate(Exception e)
                {
                    if (e != null) { ShowUpdateBar("Yangilab bo'lmadi. Eski versiya ishlayveradi. Keyinroq urinib ko'ring", true); return; }
                    try { Updater.Restart(); }
                    catch (Exception) { ShowUpdateBar("Yangilandi. Dasturni qayta oching", false); return; }
                    Quit(app);
                });
            };

            InBackground(Updater.CleanUp, delegate { });
            if (!Updater.Configured) return;
            CheckUpdates(false);
            var daily = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(12) };
            daily.Tick += delegate { CheckUpdates(false); };
            daily.Start();
        }

        void CheckUpdates(bool asked)
        {
            if (asked) ShowUpdateBar("Tekshirilmoqda...", false);
            Version found = null;
            InBackground(delegate { found = Updater.Check(); }, delegate(Exception e)
            {
                if (e != null || found == null)
                {
                    // Foydalanuvchi so'ramagan bo'lsa, internet yo'qligi bilan bezovta qilmaymiz.
                    if (asked) ShowUpdateBar(e != null ? "Tekshirib bo'lmadi. Internetni tekshiring" : "Sizda eng yangi versiya turibdi", false);
                    return;
                }
                if (!asked && found.Equals(declined)) return;
                offered = found;
                ShowUpdateBar("Yangi versiya bor: " + found + ". Yangilaysizmi?", true);
                if (!asked && !win.IsVisible) tray.ShowBalloonTip(8000, T("Yangi versiya bor"), T("Yangilash uchun shu yerni bosing"), WF.ToolTipIcon.Info);
            });
        }

        void ShowUpdateBar(string text, bool canInstall)
        {
            Get<Border>("UpdateBar").Visibility = Visibility.Visible;
            var message = Get<TextBlock>("UpdateText");
            labels[message] = text;
            message.Text = T(text);
            Get<Button>("UpdateYes").Visibility = canInstall ? Visibility.Visible : Visibility.Collapsed;
        }

        void InBackground(Action work, Action<Exception> after)
        {
            new Thread(delegate()
            {
                Exception error = null;
                try { work(); } catch (Exception e) { error = e; }
                win.Dispatcher.BeginInvoke(new Action(delegate { after(error); }));
            }) { IsBackground = true }.Start();
        }

        void Link(string name, string url)
        {
            Get<System.Windows.Documents.Hyperlink>(name).Click += delegate
            {
                try { System.Diagnostics.Process.Start(url); } catch (Exception) { }
            };
        }

        void Bind(string name, bool value, Action<bool> set)
        {
            var c = Get<CheckBox>(name);
            c.IsChecked = value;
            c.Click += delegate { set(c.IsChecked == true); engine.RequestReset(); Settings.Save(); };
        }

        void ShowWindow()
        {
            win.Show();
            if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
            win.Activate();
        }

        void SetTarget(Alifbo a) { Settings.Target = a; Changed(); }
        void SetEnabled(bool v) { Settings.Enabled = v; Changed(); }
        void Changed() { engine.RequestReset(); Settings.Save(); Refresh(); }

        void SetupHotkeys()
        {
            IntPtr h = new WindowInteropHelper(win).EnsureHandle();
            HwndSource.FromHwnd(h).AddHook(delegate(IntPtr hw, int msg, IntPtr w, IntPtr l, ref bool handled)
            {
                if (msg == 0x0312)
                {
                    handled = true;
                    if ((int)w == 1) SetEnabled(!Settings.Enabled); else SelectionConverter.Run();
                }
                return IntPtr.Zero;
            });
            const uint ctrlAlt = 0x4003;    // MOD_ALT | MOD_CONTROL | MOD_NOREPEAT
            if (!Native.RegisterHotKey(h, 1, ctrlAlt, 'Z')) hotkeyError = "Z";
            if (!Native.RegisterHotKey(h, 2, ctrlAlt, 'X')) hotkeyError += (hotkeyError == "" ? "" : ", ") + "X";
        }

        // --- Ko'rinish -------------------------------------------------------

        void CollectLabels(DependencyObject node)
        {
            foreach (object o in LogicalTreeHelper.GetChildren(node))
            {
                var d = o as DependencyObject;
                if (d == null) continue;
                var fe = d as FrameworkElement;
                if (fe != null && (fe.Tag as string) == "raw") continue;
                var tb = d as TextBlock;
                var cc = d as ContentControl;
                if (tb != null) { labels[tb] = tb.Text; continue; }
                if (cc != null && cc.Content is string) { labels[cc] = (string)cc.Content; continue; }
                CollectLabels(d);
            }
        }

        /// <summary>Ilova matnlari ham tanlangan alifboda ko'rinadi.</summary>
        static string T(string s) { return Core.Convert(s, Settings.Target); }

        void RefreshLabels()
        {
            foreach (var p in labels)
            {
                var tb = p.Key as TextBlock;
                if (tb != null) tb.Text = T(p.Value); else ((ContentControl)p.Key).Content = T(p.Value);
            }
        }

        void Refresh()
        {
            updating = true;
            cards[(int)Settings.Target].IsChecked = true;
            power.IsChecked = Settings.Enabled;
            updating = false;

            RefreshLabels();
            string msg = T(Settings.Enabled ? "Yoqilgan. Istalgan dasturda yozavering" : "O'chirilgan. Yozganingiz o'zgarmaydi");
            if (engine.Error != null) msg = T(engine.Error);
            else if (hotkeyError != "") msg += ". " + T("Band tugma: ") + "Ctrl+Alt+" + hotkeyError;
            status.Text = msg;
            output.Text = Core.Convert(input.Text, Settings.Target);

            var old = tray.Icon;
            tray.Icon = TrayIcon();
            if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
            tray.Text = T(Settings.Enabled ? "Yangi alifbo: yoqilgan" : "Yangi alifbo: o'chirilgan");
            trayToggle.Text = T(Settings.Enabled ? "O'chirish" : "Yoqish");
            for (int i = 0; i < 3; i++) trayTargets[i].Checked = i == (int)Settings.Target;
            tray.ContextMenuStrip.Items["open"].Text = T("Oynani ochish");
            tray.ContextMenuStrip.Items["exit"].Text = T("Dasturdan chiqish");
        }

        void BuildTray(Application app)
        {
            var menu = new WF.ContextMenuStrip();
            trayToggle = new WF.ToolStripMenuItem("", null, delegate { SetEnabled(!Settings.Enabled); });
            menu.Items.Add(trayToggle);
            menu.Items.Add(new WF.ToolStripSeparator());
            string[] names = { "Yangi alifbo (Ş Ç Ö Ğ)", "Eski alifbo (Sh Ch O‘ G‘)", "Кирилл (Ш Ч Ў Ғ)" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                trayTargets[i] = new WF.ToolStripMenuItem(names[i], null, delegate { SetTarget((Alifbo)n); });
                menu.Items.Add(trayTargets[i]);
            }
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add(new WF.ToolStripMenuItem("", null, delegate { ShowWindow(); }) { Name = "open" });
            menu.Items.Add(new WF.ToolStripMenuItem("", null, delegate { Quit(app); }) { Name = "exit" });
            tray = new WF.NotifyIcon { ContextMenuStrip = menu };
            tray.MouseClick += delegate(object o, WF.MouseEventArgs e) { if (e.Button == WF.MouseButtons.Left) ShowWindow(); };
            tray.Icon = TrayIcon();
            tray.Visible = true;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);

        static D.Icon TrayIcon()
        {
            string text = new[] { "Ş", "Sh", "Ш" }[(int)Settings.Target];
            using (var bmp = new D.Bitmap(32, 32))
            using (var g = D.Graphics.FromImage(bmp))
            using (var back = new D.SolidBrush(Settings.Enabled ? D.Color.FromArgb(0x1D, 0x4E, 0xB8) : D.Color.FromArgb(0x80, 0x88, 0x92)))
            using (var font = new D.Font("Segoe UI", text.Length > 1 ? 17 : 23, D.FontStyle.Bold, D.GraphicsUnit.Pixel))
            using (var fmt = new D.StringFormat(D.StringFormat.GenericTypographic) { Alignment = D.StringAlignment.Center, LineAlignment = D.StringAlignment.Center })
            {
                g.TextRenderingHint = D.Text.TextRenderingHint.AntiAliasGridFit;
                g.FillRectangle(back, 0, 0, 32, 32);
                g.DrawString(text, font, D.Brushes.White, new D.RectangleF(0, 0, 32, 32), fmt);
                return D.Icon.FromHandle(bmp.GetHicon());
            }
        }

        static Window LoadXaml(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return (Window)XamlReader.Load(s);
        }

        static void ApplyTheme(ResourceDictionary colors, Window win)
        {
            object v = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            if (!(v is int) || (int)v != 0) return;
            string[] dark = {
                "Bg", "#101A26", "Panel", "#182535", "Ink", "#EAF0F6", "Soft", "#9FB0C2",
                "Line", "#2C3D51", "Accent", "#6FA0FF", "AccentInk", "#0B1420", "Tint", "#1C3154" };
            for (int i = 0; i < dark.Length; i += 2)
                colors[dark[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark[i + 1]));
            win.SourceInitialized += delegate
            {
                int on = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(win).Handle, 20, ref on, 4);
            };
        }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    }
}
