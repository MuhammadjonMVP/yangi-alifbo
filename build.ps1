# Builds YangiAlifbo.exe (installer and app in one file) with the C# compiler that ships with Windows.
# Version comes from versiya.txt, the update address from github.txt (user/repository).
param([string]$Out, [string]$Base)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $Out) { $Out = "$root\YangiAlifbo.exe" }
$version = ([IO.File]::ReadAllText("$root\versiya.txt")).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "versiya.txt must look like 1.2.3" }
if (-not $Base) {
    $repo = ([IO.File]::ReadAllText("$root\github.txt")).Trim() -replace '^https?://github\.com/', '' -replace '(\.git)?/?$', ''
    if ($repo -match '^[\w.-]+/[\w.-]+$') { $Base = "https://github.com/$repo/releases/latest/download" }
    elseif ($repo) { throw 'github.txt must look like user/repository' }
    else { Write-Output 'NOTE: github.txt is empty, updates are switched off in this build' }
}
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$tmp = Join-Path $env:TEMP 'YangiAlifboBuild'
New-Item -ItemType Directory -Force $tmp | Out-Null

# Icon: one 256px PNG inside an ICO container
Add-Type -AssemblyName System.Drawing
$bmp = New-Object Drawing.Bitmap 256, 256
$g = [Drawing.Graphics]::FromImage($bmp)
$g.TextRenderingHint = 'AntiAlias'
$g.Clear([Drawing.Color]::FromArgb(0x1D, 0x4E, 0xB8))
$font = New-Object Drawing.Font 'Segoe UI', 190, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
$fmt = New-Object Drawing.StringFormat
$fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
$g.DrawString([string][char]0x15E, $font, [Drawing.Brushes]::White, (New-Object Drawing.RectangleF 0, 0, 256, 256), $fmt)
$ms = New-Object IO.MemoryStream
$bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
$png = $ms.ToArray()
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$tmp\app.ico"))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]1)
$w.Write([byte[]](0, 0, 0, 0)); $w.Write([uint16]1); $w.Write([uint16]32)
$w.Write([uint32]$png.Length); $w.Write([uint32]22); $w.Write($png)
$w.Close(); $g.Dispose(); $bmp.Dispose()

& "$fw\csc.exe" /nologo /codepage:65001 /target:exe "/out:$tmp\tests.exe" "$root\src\Core.cs" "$root\src\Tests.cs"
if ($LASTEXITCODE) { throw 'Test build failed' }
& "$tmp\tests.exe"
if ($LASTEXITCODE) { throw 'Tests failed' }

[IO.File]::WriteAllText("$tmp\Version.cs", "[assembly: System.Reflection.AssemblyVersion(`"$version.0`")]")
[IO.File]::WriteAllText("$tmp\manzil.txt", "$Base")
$refs = 'PresentationCore', 'PresentationFramework', 'WindowsBase', 'UIAutomationClient', 'UIAutomationTypes' | ForEach-Object { "/r:$fw\WPF\$_.dll" }
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ "/win32icon:$tmp\app.ico" $refs `
    /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/resource:$root\src\Window.xaml,Window.xaml" "/resource:$root\src\Setup.xaml,Setup.xaml" "/resource:$tmp\manzil.txt,manzil.txt" `
    "/out:$Out" "$root\src\Core.cs" "$root\src\Hook.cs" "$root\src\App.cs" "$root\src\Updater.cs" "$root\src\Installer.cs" "$tmp\Version.cs"
if ($LASTEXITCODE) { throw 'App build failed' }
Write-Output "OK: $Out ($version)"
