# Roblox Accounts

A small Windows app for playing Roblox with several accounts at once.

- **One list for all accounts.** Each has its own browser and its own saved login.
- **Live previews.** "All games" shows every running game at once. Click one to play it inside the app; minimize it to send it back.
- **Several games at the same time**, without one closing another.
- **Phone view.** Watch all running games live from a phone on the same Wi-Fi. Watch only, off by default.
- **Low graphics and FPS limit.** Less heat and lag when many games are open.
- **Light.** About 65 MB while you play, because its browser closes when a game is showing. Each Roblox itself still needs about 1 GB.

This is an unofficial tool and is not connected to Roblox. Roblox does not officially support running several copies, and each game has its own rules about alts, so check them first.

## Build

You need Windows 10 or 11 (64-bit) with the Microsoft Edge WebView2 Runtime, which Windows 11 already has.

1. Download the [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) package from NuGet. It is a zip file: rename `.nupkg` to `.zip` and open it.
2. Copy these files next to `Build.ps1`:
   - `Microsoft.Web.WebView2.Core.dll` and `Microsoft.Web.WebView2.WinForms.dll` from the `lib\net4…` folder
   - `WebView2Loader.dll` from `runtimes\win-x64\native`
3. Run `powershell -ExecutionPolicy Bypass -File Build.ps1`

Keep the three `.dll` files next to `RobloxAccounts.exe`. Built with WebView2 version 1.0.3240.44.

## Logins

You sign in on the real roblox.com page. The app does not read or send passwords or login cookies. The browser engine stores each login in `%USERPROFILE%\RobloxAccounts-Data`. **Never share that folder**: whoever has it may get into your accounts.

## Phone view

Click **Phone view**, open the shown address in the phone's browser and type the 6-digit code. If Windows asks about network access, choose Allow.

- The phone gets live pictures of the Roblox windows and can do nothing else.
- Each time it is turned on there is a new code. Five wrong codes mean a one-minute wait, and 25 turn it off.
- Only private network addresses are accepted, and Tailscale addresses if the PC uses it. The connection is plain HTTP, so use it on a network you trust, not on public Wi-Fi.
- The PC has to stay on and awake.

### Android app

`phone-app` holds a small Android app (Android 8 or newer) that opens phone view full screen, finds the PC on the same Wi-Fi and keeps the screen on. It is a window onto the PC's own page, needs only the internet permission and opens private network addresses only. `phone-app/Build.ps1` builds it without Android Studio and says which downloads it needs.

The signing key is made outside this folder, in `RobloxAccounts-PhoneKey`. Back it up and never share it: without it, phones can't update the app, and with it, someone else could.

### Two Roblox (phone only, no PC)

`two-app` is a separate Android app that makes a work profile on the phone, where a second, unchanged Roblox from the Play Store runs with its own login. Android allows one such profile, so it is two accounts at most. It asks for no permissions. Build it with `phone-app/Build.ps1 -App <path to two-app> -Out <path>\TwoRoblox.apk` and the same downloads. Not yet tried on a real phone.

## Low graphics and FPS limit

These are Roblox's own settings, the ones in its in-game menu. Roblox reads them from `%LOCALAPPDATA%\Roblox\GlobalBasicSettings_<number>.xml` when a game starts and writes them back when it closes, so the app sets them again before every Play.

- They apply to the next game you open, not to games already open. A Roblox opened without this app uses them too while they are on.
- Your own values are kept in `RobloxAccounts-Data\settings.txt` and put back when you turn the options off.
- Only `FramerateCap`, `GraphicsQualityLevel` and `SavedQualityLevel` are ever changed.

## How it works

- Roblox checks a named lock to see whether it is already running. The app holds that lock, so each copy starts normally.
- Games stay their own normal windows. The app only moves them and shows Windows' own live thumbnails. It puts nothing into the game and never sends clicks or keys.
- Games that are not on screen keep running beside the visible desktop. If the app crashes, open it again and they come back as previews.
- "Live previews: off" really minimizes them instead, which uses less power.

## Tests

`tests/test_app.py` drives the real app with a fake local site and stand-in 3D windows, never real Roblox. It needs Python 3 and uses the mouse focus for about 4 minutes.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /out:tests\StandInGame.exe tests\StandInGame.cs
python tests\test_app.py "$PWD\RobloxAccounts.exe" "$PWD\tests\StandInGame.exe" "$PWD\tests\shot.ps1"
python tests\test_phone.py "$PWD\RobloxAccounts.exe" "$PWD\tests\StandInGame.exe"
python tests\test_graphics.py "$PWD\RobloxAccounts.exe" "$PWD\tests\StandInGame.exe"
```
