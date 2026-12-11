# Changelog

Changes in this fork ([srxnvseid/GoodbyeDPI](https://github.com/srxnvseid/GoodbyeDPI)) on top of [ValdikSS/GoodbyeDPI](https://github.com/ValdikSS/GoodbyeDPI).

## 2026-12-11: ON-OFF launcher with autostart

### Added
- `launcher/GoodbyeDPI_Launcher.cs`: a source for `GoodbyeDPI ON-OFF.exe`, a no-console Windows program that:
  - checks that `goodbyedpi.exe` and the WinDivert files are present for this PC's architecture,
  - creates the `GoodbyeDPI` Windows service (starts with Windows, restarts on crash) on the first run, and repairs it when the folder is moved or renamed or the options change (one UAC prompt),
  - lets the signed-in user start and stop only this service without admin rights,
  - turns GoodbyeDPI on and off with a double-click and shows a 2-second ON/OFF popup, with no console window and no taskbar entry.
- `goodbyedpi_args.txt` support: optional options file next to the launcher. `%DIR%` expands to the folder path. The default is the `2_any_country_dnsredir.cmd` preset.
- `launcher/build.ps1`: builds the launcher with the C# compiler that ships with Windows. No SDK is needed.
- `launcher/README.md`: usage, options, build, removal and the security note.
- README: a "One-click autostart launcher" section linking to the above.

### Why
- The release `.cmd` scripts open a console window that stays in the taskbar while GoodbyeDPI runs, and they need "Run as administrator" each time.
- The `service_install_*.cmd` scripts store an absolute path. Moving or renaming the folder silently breaks autostart, and nothing tells the user.
- There was no simple way for non-technical users to turn GoodbyeDPI off temporarily (for example, for a banking site) and back on without admin rights.

### Not changed
- `goodbyedpi.exe` and everything in `src/` are unchanged. The launcher only manages the service.
