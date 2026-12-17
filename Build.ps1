# Builds RobloxAccounts.exe with the C# compiler that comes with Windows.
# Needs three WebView2 files from Microsoft next to this script (see README.md).
$ErrorActionPreference = "Stop"
$need = "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll", "WebView2Loader.dll"
$missing = $need | Where-Object { -not (Test-Path "$PSScriptRoot\$_") }
if ($missing) { throw "Missing next to Build.ps1: $($missing -join ', '). README.md says where to get them." }
$refs = $need[0..1] | ForEach-Object { "/r:$PSScriptRoot\$_" }
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
# A running RobloxAccounts.exe can't be overwritten: close it first.
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$PSScriptRoot\RobloxAccounts.exe" "/win32icon:$PSScriptRoot\src\app.ico" $refs `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.VisualBasic.dll "$PSScriptRoot\src\RobloxAccounts.cs"
if ($LASTEXITCODE) { throw "Build failed" }
"Built RobloxAccounts.exe"
