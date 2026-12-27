using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace YangiAlifbo
{
    /// <summary>
    /// GitHub'dagi oxirgi relizni tekshiradi. Relizda ikki fayl bo'ladi:
    ///   versiya.txt      1-qator: versiya, 2-qator: exe faylning SHA-256 yig'indisi
    ///   YangiAlifbo.exe  ilovaning o'zi
    /// Foydalanuvchi rozi bo'lmaguncha hech narsa yuklanmaydi. Ilova hech qanday ma'lumot yubormaydi.
    /// </summary>
    static class Updater
    {
        public static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
        static readonly string baseUrl = ReadBase();
        static string sha;

        public static bool Configured { get { return baseUrl.Length > 0; } }
        static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }
        static string OldPath { get { return ExePath + ".eski"; } }
        static string NewPath { get { return ExePath + ".yangi"; } }

        static string ReadBase()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("manzil.txt"))
            {
                if (s == null) return "";
                using (var r = new StreamReader(s)) return r.ReadToEnd().Trim().TrimEnd('/');
            }
        }

        class TimedClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                var r = base.GetWebRequest(address);
                r.Timeout = 15000;      // internet yo'q bo'lsa uzoq kuttirmaslik uchun
                return r;
            }
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;     // TLS 1.2
            var c = new TimedClient { Encoding = Encoding.UTF8 };
            c.Headers[HttpRequestHeader.UserAgent] = "YangiAlifbo";
            c.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return c;
        }

        /// <summary>Yangiroq versiya bo'lsa uni, bo'lmasa null qaytaradi. Internet bo'lmasa WebException.</summary>
        public static Version Check()
        {
            string[] lines;
            using (var c = Client()) lines = c.DownloadString(baseUrl + "/versiya.txt").Split('\n');
            Version v;
            if (lines.Length < 2 || !Version.TryParse(lines[0].Trim(), out v)) throw new InvalidDataException("versiya.txt");
            string hash = lines[1].Trim();
            if (hash.Length != 64) throw new InvalidDataException("versiya.txt");
            sha = hash;
            return v > Current ? v : null;
        }

        /// <summary>Yuklaydi, tekshiradi va faylni almashtiradi. Xato bo'lsa eski fayl joyida qoladi.</summary>
        public static void Install()
        {
            using (var c = Client()) c.DownloadFile(baseUrl + "/YangiAlifbo.exe", NewPath);
            string got;
            using (var h = SHA256.Create())
            using (var f = File.OpenRead(NewPath)) got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
            if (!got.Equals(sha, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(NewPath);
                throw new InvalidDataException("SHA-256");
            }
            if (File.Exists(OldPath)) File.Delete(OldPath);
            File.Move(ExePath, OldPath);        // ishlab turgan exe'ni o'chirib bo'lmaydi, lekin nomini o'zgartirsa bo'ladi
            try { File.Move(NewPath, ExePath); }
            catch { File.Move(OldPath, ExePath); throw; }
        }

        public static void Restart() { Process.Start(new ProcessStartInfo(ExePath, "--yangilandi") { UseShellExecute = false }); }

        /// <summary>Oldingi yangilanishdan qolgan fayllarni tozalaydi.</summary>
        public static void CleanUp()
        {
            foreach (string f in new[] { OldPath, NewPath })
                for (int i = 0; i < 10 && File.Exists(f); i++)
                    try { File.Delete(f); }
                    catch (Exception) { Thread.Sleep(300); }
        }
    }
}
