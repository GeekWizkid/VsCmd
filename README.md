# VSCmdShell

A Visual Studio add-in that hosts a real **cmd.exe** console inside a dockable
tool window, so you can run shell commands without leaving the IDE. It targets
**Visual Studio 2005** (and works in **2008**), .NET Framework 2.0.

This is a maintained copy of Microsoft's *Power Toys for Visual Studio –
VSCmdShell*, originally published on CodePlex under the
[Microsoft Public License (Ms-PL)](LICENSE).

## What was fixed in this copy

The original add-in still built, but broke in a few ways on modern Windows.
This copy fixes:

1. **Garbled output / wrong code page.** Console output such as `2 653` no
   longer comes through mojibaked. The host now encodes redirected I/O with the
   system **OEM code page** returned by `GetOEMCP()` (866, 850, …), and uses a
   BOM-less UTF-8 when the machine runs the "UTF-8 worldwide" beta
   (code page 65001) — so it is correct on any locale, not just one.
2. **Startup junk / double prompt.** A stray UTF-8 BOM that .NET flushes onto
   cmd's stdin at `Process.Start` used to corrupt the first command (`´┐¢dir`).
   It is now silently consumed by an in-line `set /p`, with no extra prompt.
3. **Docked window position lost after Debug + restart.** The tool window is
   closed at shutdown (which makes VS persist a clean docked anchor) and
   re-opened on startup if it was open last session, so it comes back docked —
   exactly as if you had clicked the menu item.
4. **Installer wired into the build.** A normal **Release** build now produces a
   ready-to-run `VSCmdShellSetup.msi` (see below).

## Building

Requirements:

* **Visual Studio 2005** or **2008** (for the add-in itself and the COM
  references EnvDTE / EnvDTE80 / Microsoft.VisualStudio.CommandBars).
* **.NET Framework 2.0**.
* For the installer only: **WiX 2.0** (`candle.exe` / `light.exe`), which ships
  inside the **Visual Studio 2008 SDK** at
  `…\Microsoft Visual Studio 2008 SDK\VisualStudioIntegration\Tools\Wix\`.
  The path is set in [`VSCmdShell.Settings.targets`](VSCmdShell.Settings.targets)
  (`WiXDir`) — edit it if your SDK lives elsewhere.

Then:

* **Debug** — builds the add-in DLL only (fast inner loop; no installer).
* **Release** — builds the add-in **and** runs the post-build step that compiles
  the installer. The result lands at:

  ```
  CommandShell\VSCmdShell Installer\VSCmdShellSetup.msi
  ```

Command line:

```bat
"C:\Program Files (x86)\Microsoft Visual Studio 8\Common7\IDE\devenv.com" VSCmdShell.sln /build Release
```

## Notes

* **PowerShellHost** is excluded from the Release solution build: it needs
  `System.Management.Automation` (the PowerShell SDK reference) to compile, which
  isn't present on a stock machine. The installer instead bundles the prebuilt
  `Microsoft.VSPowerToys.VSCmdShell.PowerShellHost.dll` checked in under
  `CommandShell\VSCmdShell Installer\VSCmdShell bin\`. Add the reference and
  re-enable the project in the Release configuration if you want to rebuild it.
* Generated output (`bin/`, `obj/`, the `.msi`, `.wixobj`, and the assemblies
  the post-build copies into `VSCmdShell bin\`) is not tracked — see
  [`.gitignore`](.gitignore).

## License

[Microsoft Public License (Ms-PL)](LICENSE).
