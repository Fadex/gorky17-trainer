# Builds Gorky17Trainer.exe with the C# compiler that ships with Windows (.NET Framework 4).
# -Zip also makes the release file in release\, named after the version in src\AssemblyInfo.cs.
param([switch]$Zip)

$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$out = Join-Path $PSScriptRoot 'Gorky17Trainer.exe'

& $csc /nologo /target:winexe /optimize+ "/out:$out" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    (Get-ChildItem (Join-Path $PSScriptRoot 'src') -Recurse -Filter *.cs | ForEach-Object FullName)

if ($LASTEXITCODE -ne 0) { throw "Build failed." }
"Built $out"

if ($Zip) {
    $version = [Reflection.AssemblyName]::GetAssemblyName($out).Version.ToString(2)
    $folder = Join-Path $PSScriptRoot 'release'
    New-Item -ItemType Directory -Force $folder | Out-Null
    $file = Join-Path $folder "Gorky17Trainer-$version.zip"
    $content = 'Gorky17Trainer.exe', 'README.md', 'LICENSE', 'docs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
    Compress-Archive -Path $content -DestinationPath $file -Force
    "Packed $file"
}