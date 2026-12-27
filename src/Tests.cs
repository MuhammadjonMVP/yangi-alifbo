using System;
using System.Text;
using YangiAlifbo;

static class Tests
{
    static int fail, total;
    static void Eq(string what, string got, string want)
    {
        total++;
        if (got == want) return;
        fail++;
        Console.WriteLine("XATO " + what + ": chiqdi [" + got + "], kerak [" + want + "]");
    }
    static void All(Alifbo t, params string[] p)
    {
        for (int i = 0; i < p.Length; i += 2)
        {
            Eq(t + " " + p[i], Core.Convert(p[i], t), p[i + 1]);
            // Terishda so'z oxiridagi yopuvchi qo'shtirnoqni oldindan bilib bo'lmaydi, shuning uchun 'kino' bu yerda tekshirilmaydi.
            if (p[i][0] != '\'' && p[i].IndexOfAny(" .:/@,!".ToCharArray()) < 0) Eq("terish " + t + " " + p[i], TypeAll(p[i], t), p[i + 1]);
        }
    }
    // '<' = Backspace
    static string TypeAll(string s, Alifbo t)
    {
        var w = new LiveWord(); var screen = new StringBuilder();
        foreach (char c in s)
        {
            if (c == '<') { if (screen.Length > 0) screen.Length--; if (!w.Empty) w.Backspace(t); continue; }
            Edit e = w.Type(c, t);
            screen.Length -= e.Back; screen.Append(e.Add);
        }
        return screen.ToString();
    }

    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        All(Alifbo.Yangi,
            "Ўзбекистон", "Özbekiston", "шаҳар", "şahar", "чой", "çoy", "ғалаба", "ğalaba", "ер", "yer", "кема", "kema",
            "юлдуз", "yulduz", "Юлдуз", "Yulduz", "ЮЛДУЗ", "YULDUZ", "ёз", "yoz", "яшил", "yaşil", "цирк", "sirk", "лицей", "litsey",
            "маъно", "maʼno", "Исҳоқ", "Isʼhoq", "объект", "obyekt", "поэма", "poema", "оила", "oila", "қоида", "qoida",
            "сентябрь", "sentabr", "октябрь", "oktabr", "бульон", "bulyon", "премьера", "premyera", "акция", "aksiya", "тонг", "tong",
            "O'zbekiston", "Özbekiston", "o‘zbek", "özbek", "Shahar", "Şahar", "SHAHAR", "ŞAHAR", "choy", "çoy", "g'oya", "ğoya",
            "Is'hoq", "Is'hoq", "san'at", "san'at", "mo'jiza", "möjiza", "özbekça", "özbekça",
            "https://shop.uz va shahar", "https://shop.uz va şahar", "ali@choy.uz", "ali@choy.uz", "'kino'", "'kino'", "Шу ерда, чой!", "Şu yerda, çoy!");
        All(Alifbo.Eski,
            "Ўзбекистон", "O‘zbekiston", "шаҳар", "shahar", "Шаҳар", "Shahar", "ШАҲАР", "SHAHAR", "ғоя", "g‘oya", "маъно", "ma’no",
            "Şahar", "Shahar", "ŞAHAR", "SHAHAR", "çoy", "choy", "Özbekiston", "O‘zbekiston", "Shahar", "Shahar", "o'zbek", "o‘zbek");
        All(Alifbo.Kirill,
            "O'zbekiston", "Ўзбекистон", "Özbekiston", "Ўзбекистон", "şahar", "шаҳар", "shahar", "шаҳар", "choy", "чой", "yo'l", "йўл",
            "yöl", "йўл", "yoz", "ёз", "yer", "ер", "erkin", "эркин", "kema", "кема", "poema", "поэма", "ma'no", "маъно", "Is'hoq", "Исҳоқ",
            "militsiya", "милиция", "aksiya", "акция", "sentabr", "сентябрь", "SENTABR", "СЕНТЯБРЬ", "noyabrda", "ноябрьда", "ноябрь", "ноябрь",
            "YULDUZ", "ЮЛДУЗ", "Yulduz", "Юлдуз", "maktab", "мактаб", "ketsa", "кетса", "g'oya", "ғоя", "САЛОМ", "САЛОМ");

        Eq("backspace 1", TypeAll("ol<'zbek", Alifbo.Yangi), "özbek");
        Eq("backspace 2", TypeAll("sho<ahar", Alifbo.Yangi), "şahar");
        Eq("backspace 3", TypeAll("Исҳоқ<қ", Alifbo.Yangi), "Isʼhoq");
        Eq("backspace 4", TypeAll("sh<s", Alifbo.Yangi), "s");
        Eq("backspace 5", TypeAll("юл<<лдуз", Alifbo.Yangi), "yldʼuz".Replace("ʼ", ""));

        string sample = "Ўзбекистон Республикасида чиройли шаҳарлар кўп, ғозлар учади, ёшлар ўқийди.";
        string cyc = Core.Convert(Core.Convert(Core.Convert(sample, Alifbo.Yangi), Alifbo.Eski), Alifbo.Kirill);
        Eq("aylanma", cyc, sample);

        Console.WriteLine((total - fail) + "/" + total + " o'tdi");
        return fail == 0 ? 0 : 1;
    }
}
