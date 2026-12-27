# Raises the version, builds, and puts the two files for a GitHub release into the "reliz" folder.
param([string]$Version, [string]$Base)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $Base -and -not ([IO.File]::ReadAllText("$root\github.txt")).Trim()) { throw 'Avval github.txt ichiga foydalanuvchi/repozitoriy nomini yozing' }
$old = ([IO.File]::ReadAllText("$root\versiya.txt")).Trim()
if (-not $Version) { $v = [version]$old; $Version = "$($v.Major).$($v.Minor).$($v.Build + 1)" }
$rel = "$root\reliz"
New-Item -ItemType Directory -Force $rel | Out-Null
[IO.File]::WriteAllText("$root\versiya.txt", $Version)
try { & "$root\build.ps1" -Out "$rel\YangiAlifbo.exe" -Base $Base }
catch { [IO.File]::WriteAllText("$root\versiya.txt", $old); throw }
$hash = (Get-FileHash "$rel\YangiAlifbo.exe" -Algorithm SHA256).Hash
[IO.File]::WriteAllText("$rel\versiya.txt", "$Version`n$hash`n")
Write-Output "Tayyor: $Version. GitHub relizga 'reliz' papkasidagi 2 faylni yuklang."