# Builds RobloxAccounts-Phone.apk without Android Studio. With -App ..\two-app -Out ..\TwoRoblox.apk it builds the other one.
# Needs three folders, unzipped from the official downloads:
#   -Jdk         a Java 17 JDK            https://learn.microsoft.com/java/openjdk/download
#   -BuildTools  Android build-tools 36   https://dl.google.com/android/repository/build-tools_r36_windows.zip
#   -Platform    Android platform 36      https://dl.google.com/android/repository/platform-36_r02.zip
# The signing key is made on the first run. Keep it: Android only accepts an update signed with the same key.
param([Parameter(Mandatory)][string]$Jdk, [Parameter(Mandatory)][string]$BuildTools, [Parameter(Mandatory)][string]$Platform,
    [string]$KeyFolder = "$env:USERPROFILE\RobloxAccounts-PhoneKey", [string]$App, [string]$Out)
$ErrorActionPreference = "Stop"
if (-not $App) { $App = $PSScriptRoot }
if (-not $Out) { $Out = [IO.Path]::GetFullPath("$PSScriptRoot\..\RobloxAccounts-Phone.apk") }
$env:JAVA_HOME = $Jdk; $env:PATH = "$Jdk\bin;$env:PATH"; $jar = "$Platform\android.jar"
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("phoneapp" + [guid]::NewGuid().ToString("N").Substring(0, 8)); New-Item -ItemType Directory "$tmp\classes", "$tmp\dex" | Out-Null
function Step($name) { if ($LASTEXITCODE) { throw "$name failed" } }
try {
    & "$BuildTools\aapt2.exe" compile --dir "$App\res" -o "$tmp\res.zip"; Step "Compiling resources"
    & "$BuildTools\aapt2.exe" link -I $jar --manifest "$App\AndroidManifest.xml" -o "$tmp\app.apk" "$tmp\res.zip"; Step "Linking resources"
    $src = Get-ChildItem "$App\src" -Recurse -Filter *.java | ForEach-Object { $_.FullName }
    & "$Jdk\bin\javac.exe" -nowarn -Xlint:-options -source 11 -target 11 -encoding UTF-8 -classpath "$jar;$BuildTools\core-lambda-stubs.jar" -d "$tmp\classes" $src; Step "Compiling"
    $cls = Get-ChildItem "$tmp\classes" -Recurse -Filter *.class | ForEach-Object { $_.FullName }
    & "$Jdk\bin\java.exe" -cp "$BuildTools\lib\d8.jar" com.android.tools.r8.D8 --release --min-api 26 --lib $jar --output "$tmp\dex" $cls; Step "Converting for Android"
    Push-Location "$tmp\dex"; & "$Jdk\bin\jar.exe" uf "$tmp\app.apk" classes.dex; Pop-Location; Step "Packing"
    & "$BuildTools\zipalign.exe" -f 4 "$tmp\app.apk" "$tmp\aligned.apk"; Step "Aligning"
    $key = "$KeyFolder\phone-app.p12"; $pass = "$KeyFolder\password.txt"
    if (-not (Test-Path $key)) {
        New-Item -ItemType Directory -Force $KeyFolder | Out-Null
        $b = New-Object byte[] 24; $r = New-Object Security.Cryptography.RNGCryptoServiceProvider; $r.GetBytes($b); [IO.File]::WriteAllText($pass, ([BitConverter]::ToString($b) -replace "-", ""))
        & "$Jdk\bin\keytool.exe" -genkeypair -keystore $key -storetype PKCS12 -storepass:file $pass -alias phone -keyalg RSA -keysize 3072 -validity 12000 -dname "CN=paraiso3d"; Step "Making the signing key"
    }
    & "$Jdk\bin\java.exe" -jar "$BuildTools\lib\apksigner.jar" sign --ks $key --ks-key-alias phone --ks-pass "file:$pass" --v4-signing-enabled false --out $Out "$tmp\aligned.apk"; Step "Signing"
    & "$Jdk\bin\java.exe" -jar "$BuildTools\lib\apksigner.jar" verify --min-sdk-version 26 $Out; Step "Checking the signature"
    "Built $([IO.Path]::GetFullPath($Out))"
}
finally { Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue }
