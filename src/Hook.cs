using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace YangiAlifbo
{
    static class Native
    {
        public static readonly IntPtr Mark = new IntPtr(0x5941);   // o'zimiz yuborgan tugmalar belgisi

        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)]
        public struct KbHook { public uint vk, scan, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)]
        public struct KeybdInput { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MouseInput { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion { [FieldOffset(0)] public MouseInput mi; [FieldOffset(0)] public KeybdInput ki; }
        [StructLayout(LayoutKind.Sequential)]
        public struct Input { public uint type; public InputUnion u; }
        [StructLayout(LayoutKind.Sequential)]
        public struct GuiInfo
        {
            public int size, flags; public IntPtr active, focus, capture, menu, move, caret;
            public int l, t, r, b;
        }

        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo i);
        [DllImport("user32.dll")] public static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern short GetKeyState(int vk);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int size, uint flags, IntPtr hkl);
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, Input[] i, int size);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);

        public static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        public static Input Key(ushort vk, ushort scan, uint flags)
        {
            var i = new Input { type = 1 };
            i.u.ki = new KeybdInput { vk = vk, scan = scan, flags = flags, extra = Mark };
            return i;
        }
        public static void Send(List<Input> list)
        {
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Input)));
        }
        public static void SendCtrl(char key)
        {
            Send(new List<Input> { Key(0x11, 0, 0), Key(key, 0, 0), Key(key, 0, 2), Key(0x11, 0, 2) });
        }
        public static string ProcessName(IntPtr hwnd)
        {
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName; }
            catch { return ""; }
        }
    }

    /// <summary>Fokus parol maydonidami — alohida oqimda tekshiradi (UI Automation sekin bo'lishi mumkin).</summary>
    class PasswordGuard
    {
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly AutoResetEvent moved = new AutoResetEvent(true);     // boshida ham bir marta "qizdiramiz"
        readonly ManualResetEvent done = new ManualResetEvent(true);
        volatile bool password;
        volatile bool stale = true, known;
        int request, last, timeouts;

        public PasswordGuard()
        {
            var t = new Thread(Loop) { IsBackground = true };
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
        }

        /// <summary>Fokus ko'chgan bo'lishi mumkin: javobni oldindan tayyorlab qo'yamiz.</summary>
        public void Stale() { stale = true; known = false; timeouts = 0; moved.Set(); }

        /// <summary>So'z boshida chaqiriladi. true — bu so'zga tegmaslik kerak.</summary>
        public bool MustSkip(IntPtr focus)
        {
            var cls = new StringBuilder(64);
            Native.GetClassName(focus, cls, 64);
            if (cls.ToString().IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (Native.GetWindowLong(focus, -16) & 0x20) != 0) return true;

            if (stale || Environment.TickCount - last > 1000)
            {
                stale = false;
                last = Environment.TickCount;
                done.Reset();
                Interlocked.Increment(ref request);
                wake.Set();
            }
            if (done.WaitOne(150)) { known = true; timeouts = 0; return password; }
            if (known) return password;      // shu maydon tekshirilgan, faqat qayta javob kechikdi
            // Javob yo'q: parol bo'lishi mumkin, tegmaymiz. Dastur umuman javob bermasa, 3 so'zdan keyin ishlayveramiz.
            return ++timeouts <= 3;
        }

        void Loop()
        {
            var both = new WaitHandle[] { wake, moved };
            while (true)
            {
                if (WaitHandle.WaitAny(both) == 1) wake.WaitOne(80);   // fokus ko'chib bo'lsin
                int id = Thread.VolatileRead(ref request);
                bool p = false;
                try
                {
                    var e = System.Windows.Automation.AutomationElement.FocusedElement;
                    p = e != null && e.Current.IsPassword;
                }
                catch { }
                if (id != Thread.VolatileRead(ref request)) continue;  // yangi so'rov kelgan, bu javob eskirgan
                password = p;
                done.Set();
            }
        }
    }

    /// <summary>Butun Windows bo'ylab terishni kuzatib, so'zni tanlangan alifboga o'giradi.</summary>
    class KeyboardEngine
    {
        readonly LiveWord word = new LiveWord();
        readonly HashSet<uint> swallowed = new HashSet<uint>();
        readonly PasswordGuard guard = new PasswordGuard();
        Native.HookProc keyProc, mouseProc;     // GC yig'ib ketmasligi uchun
        IntPtr lastFocus, lastWindow;
        bool windowBlocked, skipWord;
        string blockedFor;
        volatile bool resetRequested;
        public string Error;

        public void Start()
        {
            var ready = new ManualResetEvent(false);
            var t = new Thread(delegate()
            {
                keyProc = OnKey; mouseProc = OnMouse;
                IntPtr mod = Native.GetModuleHandle(null);
                if (Native.SetWindowsHookEx(13, keyProc, mod, 0) == IntPtr.Zero)
                    Error = "Klaviaturaga ulanib bo'lmadi, kod: " + Marshal.GetLastWin32Error();
                Native.SetWindowsHookEx(14, mouseProc, mod, 0);
                ready.Set();
                System.Windows.Forms.Application.Run();
            }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            ready.WaitOne();
        }

        void EndWord() { word.Reset(); skipWord = false; }

        /// <summary>Sozlama o'zgarganda chaqiriladi: eski alifbodagi yarim so'z davom ettirilmaydi.</summary>
        public void RequestReset() { resetRequested = true; }

        IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            int m = (int)w;
            if (code >= 0 && (m == 0x201 || m == 0x204 || m == 0x207)) { resetRequested = true; guard.Stale(); }
            return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (Native.KbHook)Marshal.PtrToStructure(l, typeof(Native.KbHook));
                if (k.extra != Native.Mark)
                {
                    bool up = ((int)w & 1) != 0;       // WM_KEYUP / WM_SYSKEYUP
                    bool eat = false;
                    try { eat = up ? swallowed.Remove(k.vk) : OnDown(k); }
                    catch { EndWord(); }
                    if (eat) return new IntPtr(1);
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        bool OnDown(Native.KbHook k)
        {
            uint vk = k.vk;
            if ((vk >= 0x10 && vk <= 0x12) || vk == 0x14 || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C) return false;
            if (resetRequested) { resetRequested = false; EndWord(); }

            if (!Settings.Enabled || vk == 0xE7 || Native.Down(0x11) || Native.Down(0x12) || Native.Down(0x5B) || Native.Down(0x5C))
            {
                EndWord();
                guard.Stale();
                return false;
            }
            Alifbo target = Settings.Target;
            if (vk == 0x08) { if (!word.Empty) word.Backspace(target); return false; }

            IntPtr win = Native.GetForegroundWindow();
            uint pid, thread = Native.GetWindowThreadProcessId(win, out pid);
            var gi = new Native.GuiInfo(); gi.size = Marshal.SizeOf(gi);
            IntPtr focus = Native.GetGUIThreadInfo(thread, ref gi) && gi.focus != IntPtr.Zero ? gi.focus : win;
            if (focus != lastFocus) { lastFocus = focus; EndWord(); guard.Stale(); }

            uint pid2;
            IntPtr hkl = Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(focus, out pid2));
            char c = Translate(k, hkl);

            bool apostrophe = Core.IsApostrophe(c);
            if (!char.IsLetter(c) && !(apostrophe && !word.Empty))
            {
                EndWord();
                if (vk == 0x09 || vk == 0x0D) guard.Stale();
                return false;
            }
            if (!apostrophe && !SourceEnabled(c, hkl)) { EndWord(); return false; }

            if (word.Empty)
            {
                if (win != lastWindow || !ReferenceEquals(blockedFor, Settings.Excluded))
                {
                    lastWindow = win;
                    blockedFor = Settings.Excluded;
                    windowBlocked = pid == (uint)Process.GetCurrentProcess().Id || Settings.IsExcluded(Native.ProcessName(win));
                }
                if (skipWord) return false;
                if (windowBlocked || guard.MustSkip(focus)) { skipWord = true; return false; }
            }

            Edit e = word.Type(c, target);
            if (e.Back == 0 && e.Add.Length == 1 && e.Add[0] == c) return false;

            var keys = new List<Native.Input>();
            for (int i = 0; i < e.Back; i++) { keys.Add(Native.Key(8, 0x0E, 0)); keys.Add(Native.Key(8, 0x0E, 2)); }
            foreach (char ch in e.Add) { keys.Add(Native.Key(0, ch, 4)); keys.Add(Native.Key(0, ch, 6)); }
            Native.Send(keys);
            swallowed.Add(vk);
            return true;
        }

        static bool SourceEnabled(char c, IntPtr hkl)
        {
            if (!Core.IsCyrillic(c)) return Settings.FromLatin;
            return ((long)hkl & 0xFFFF) == 0x0419 ? Settings.FromRussian : Settings.FromCyrillic;
        }

        static char Translate(Native.KbHook k, IntPtr hkl)
        {
            var state = new byte[256];
            if (Native.Down(0x10)) state[0x10] = 0x80;
            if ((Native.GetKeyState(0x14) & 1) != 0) state[0x14] = 1;
            var buf = new StringBuilder(8);
            // 4-bayroq: klaviatura holatini o'zgartirmaydi
            int n = Native.ToUnicodeEx(k.vk, k.scan, state, buf, 8, 4, hkl);
            return n == 1 ? buf[0] : '\0';
        }
    }

    /// <summary>Belgilangan matnni nusxalab, o'girib, o'rniga qo'yadi. Buferdagi eski narsa qaytariladi.</summary>
    static class SelectionConverter
    {
        static int busy;
        public static void Run()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            var t = new Thread(delegate()
            {
                try { Work(); } catch { }
                finally { Interlocked.Exchange(ref busy, 0); }
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        static void Work()
        {
            if (Settings.IsExcluded(Native.ProcessName(Native.GetForegroundWindow()))) return;
            for (int i = 0; i < 100 && (Native.Down(0x11) || Native.Down(0x12) || Native.Down(0x10) || Native.Down('X')); i++) Thread.Sleep(20);

            var backup = Backup();
            uint seq = Native.GetClipboardSequenceNumber();
            Native.SendCtrl('C');
            for (int i = 0; i < 40 && Native.GetClipboardSequenceNumber() == seq; i++) Thread.Sleep(20);
            if (Native.GetClipboardSequenceNumber() == seq) return;      // hech narsa belgilanmagan
            Thread.Sleep(50);

            string text = System.Windows.Forms.Clipboard.GetText();
            string result = Core.Convert(text, Settings.Target);
            if (text.Length > 0 && result != text)
            {
                System.Windows.Forms.Clipboard.SetDataObject(result, true, 10, 50);
                Native.SendCtrl('V');
                Thread.Sleep(500);
            }
            if (backup != null) System.Windows.Forms.Clipboard.SetDataObject(backup, true, 10, 50);
        }

        static System.Windows.Forms.DataObject Backup()
        {
            var old = System.Windows.Forms.Clipboard.GetDataObject();
            if (old == null) return null;
            var copy = new System.Windows.Forms.DataObject();
            bool any = false;
            foreach (string f in new[] { "UnicodeText", "HTML Format", "Rich Text Format", "FileDrop", "Bitmap" })
            {
                try
                {
                    object o = old.GetDataPresent(f) ? old.GetData(f) : null;
                    if (o != null) { copy.SetData(f, o); any = true; }
                }
                catch { }
            }
            return any ? copy : null;
        }
    }
}
