# Yangi alifbo

Windows uchun ilova: istalgan dasturda yozayotganingizda matnni tanlangan o'zbek alifbosiga o'giradi.

| Yozasiz | Yangi alifbo | Eski alifbo | Kirill |
|---|---|---|---|
| шаҳар / shahar | şahar | shahar | шаҳар |
| Ўзбекистон / O'zbekiston | Özbekiston | O‘zbekiston | Ўзбекистон |
| чой / choy | çoy | choy | чой |
| ғоя / g'oya | ğoya | g‘oya | ғоя |

## Yuklab olish

**[YangiAlifbo.exe](https://github.com/MuhammadjonMVP/yangi-alifbo/releases/latest/download/YangiAlifbo.exe)** faylini oching va "O'rnatish" ni bosing. Windows 10 va 11, administrator huquqi kerak emas.

Yangi versiya chiqsa, ilova o'zi xabar beradi va rozi bo'lsangiz yangilanadi.

## Imkoniyatlari

- Kirill, rus va lotin klaviaturasida terilgan matnni darrov o'girish
- `Ctrl + Alt + Z`: yoqish yoki o'chirish
- `Ctrl + Alt + X`: belgilangan matnni o'girish
- Tayyor matnni ilova oynasida o'girish
- Tanlangan dasturlarda ishlamaslik; parol maydonlariga tegmaslik

Yozganlaringiz hech qayerga yuborilmaydi va saqlanmaydi. Internet faqat yangi versiyani tekshirish va yuklash uchun ishlatiladi.

## Koddan yig'ish

Qo'shimcha dastur kerak emas, Windows'dagi C# kompilyatori yetadi:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Kod `src` papkasida: `Core.cs` o'girish qoidalari, `Hook.cs` klaviatura, `App.cs` oyna, `Installer.cs` o'rnatish, `Updater.cs` yangilanish, `Tests.cs` testlar.

## Dasturchi

Ergashqulov Muhammadjon. Telegram va Instagram: @Ergashqulov_Muhammadjon
