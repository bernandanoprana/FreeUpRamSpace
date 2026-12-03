# Free Up RAM Space (Windows 10/11)

A lightweight Windows GUI tool to inspect memory usage and reclaim RAM by trimming process working sets.

## Files

- `FreeUpRamSpace.exe` - compiled GUI app (ready to run on Windows 10/11)
- `RamCleaner.cs` - C# WinForms source
- `build.ps1` - rebuild script using the built-in .NET Framework compiler
- `bern.ico` - multi-resolution app icon (bold blue **BERN**) embedded in the exe
- `make-icon.ps1` - regenerates `bern.ico`

## Run

On Windows, double-click:

`E:\My_Program\FreeUpRamSpace.exe`

Or from PowerShell:

```powershell
& "E:\My_Program\FreeUpRamSpace.exe"
```

For best results, run **as Administrator** so the tool can trim more system/process working sets.

## What it does

- **Memory dashboard**: total/used/available RAM, memory load, page file, kernel/cache stats.
- **Process list**: shows processes with Working Set, Private memory, PID, session, path; sortable by column.
- **Trim Selected**: asks Windows to reduce working sets for selected processes.
- **Quick Clean (Trim All)**: trims accessible processes in one click.
- **Extreme Free RAM**: deeper safe cleanup - enables extra privileges, trims all accessible processes in two passes, and (as Administrator) releases standby/cached memory. It never closes apps or deletes data.
- **End Selected Task**: closes a selected app (use with care; unsaved work may be lost).
- **Clear Clipboard**: clears clipboard data that may hold large images/content in memory.
- **Auto-refresh**: memory stats refresh periodically; manual refresh button included.

## Safety notes

- **Working-set trim is reversible/safe**: Windows can reclaim trimmed memory, but apps may reallocate it when needed and can feel briefly slower after a trim.
- **Extreme Free RAM is still safe**: it only trims working sets and releases discardable cached/standby memory. It does not close apps, delete files, or change settings. Expect a brief slowdown while Windows reloads caches; the standby release needs Administrator rights.
- **Not a driver/registry hack**: uses standard Windows APIs (`GlobalMemoryStatusEx`, `EmptyWorkingSet`, `SetProcessWorkingSetSize`).
- **End Task can lose unsaved work**: confirm before closing apps.
- **Access denied**: some protected/system processes cannot be trimmed without Administrator privileges.

## Rebuild

From Windows PowerShell in `E:\My_Program`:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The build uses `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, which is included with Windows/.NET Framework.
