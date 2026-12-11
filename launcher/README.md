# GoodbyeDPI ON-OFF launcher

A small Windows program (`GoodbyeDPI ON-OFF.exe`) that sets up GoodbyeDPI to start with Windows and turns it on and off with one double-click. It needs no console window, no taskbar entry and, after the first run, no admin prompt.

It is an optional extra for people who don't want to deal with `.cmd` scripts, `sc` commands or UAC every time.

## What it does

When you double-click `GoodbyeDPI ON-OFF.exe` (placed in the GoodbyeDPI release folder, next to `x86\` and `x86_64\`):

1. **Checks the files.** It makes sure `goodbyedpi.exe`, `WinDivert.dll` and `WinDivert64.sys` (plus `WinDivert32.sys` on 32-bit Windows) exist for this PC's architecture. If something is missing, it says which file and stops.
2. **Sets up or repairs autostart when needed.** If the `GoodbyeDPI` Windows service doesn't exist, points to a different folder (the folder was moved or renamed) or uses different options, it asks for admin **once** and then:
   - removes the "downloaded from the internet" mark from the folder's files,
   - removes the old `GoodbyeDPI` service, and any `WinDivert` driver service registered from another folder,
   - creates the `GoodbyeDPI` service for the current folder with `start= auto` and restart-on-crash,
   - lets the signed-in user start, stop and query **this one service** without admin rights,
   - starts it.
3. **Otherwise it toggles.** If GoodbyeDPI is running, it stops it; if it's stopped, it starts it. A small "GoodbyeDPI is ON/OFF" popup appears for 2 seconds.

Because it always uses its own location, the folder can live anywhere (Desktop, `C:\Program Files\...`, a USB drive). After moving it, just double-click the launcher again.

## Options

By default, it uses the same options as `2_any_country_dnsredir.cmd`:

```
-9 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253
```

To use other options, create `goodbyedpi_args.txt` next to the launcher. Its first non-empty line that doesn't start with `#` is used. `%DIR%` is replaced with the folder path, for example:

```
# Russia blacklist + DNS redirect
-9 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253 --blacklist "%DIR%\russia-blacklist.txt" --blacklist "%DIR%\russia-youtube.txt"
```

The service runs from `C:\Windows\System32`, so file paths must be absolute: use `%DIR%`. When the options change, the next double-click asks for admin once and recreates the service.

## Build

No SDK is needed. The launcher builds with the C# compiler that comes with Windows (.NET Framework 4):

```powershell
.\launcher\build.ps1                           # writes "GoodbyeDPI ON-OFF.exe" to the folder above launcher\
.\launcher\build.ps1 -OutDir C:\path\to\goodbyedpi-0.2.3rc2
```

To give the exe an icon, put an `icon.ico` in `launcher\` before building.

## Remove

Run `service_remove.cmd` from the release as administrator. It removes the `GoodbyeDPI` service and the WinDivert driver.

## Security note

The launcher adds one access rule to the `GoodbyeDPI` service: the user who set it up may start, stop and query it (`CCLCSWRPWPLO`). That user cannot change the service's configuration or delete it; those still need admin. In return, any program running as that user can also turn GoodbyeDPI on or off.
