# MEP Panel (Revit add-in)

Host add-in that builds the **Kemet MEP** ribbon tab (panels *Find / Calculate / Create / Modify*) and launches the
stand-alone add-ins (plain `.dll`, no `.addin`) from it. This is the only project of the family that needs a `.addin` manifest.

Supports Revit 2023 - 2026 from one source tree (2025+ = .NET 8, 2024 and older = .NET Framework 4.8).

## Files

| Path | Purpose |
|---|---|
| `MEPPanel.addin` | Revit manifest (same `AddInId` as the old version, so it replaces it). |
| `Plugin.cs` | `IExternalApplication` (`MEPPanel.Plugin`): creates the tab, panels and buttons. |
| `Ribbon\ButtonCatalog.cs` | **The list of buttons.** One line per add-in. |
| `Ribbon\ButtonDef.cs`, `Ribbon\PanelId.cs` | Button description and the four panels. |
| `Ribbon\IconProvider.cs` | Loads the PNG icons, falls back to a generated tile. |
| `Services\AddinLocator.cs` | Finds each add-in DLL (see below). |
| `Services\OpenGuard.cs` | Auto-dismisses dialogs and warnings while a document opens (for Files Cleaner / Navis Exporter). |
| `Infrastructure\Log.cs` | Log file: `%LOCALAPPDATA%\MEPPanel\MEPPanel.log`. |
| `Resources\` | Put the PNG icons here (see `Resources\README.txt`). |

Build, installer and the shared settings: see the README at the solution root.

## How the buttons find their DLLs

For every line in `ButtonCatalog.cs` the first existing file wins:

1. `%APPDATA%\Autodesk\Revit\Addins\<version>\<Name>.dll`  (where the stand-alone add-ins live)
2. the folder of `MEPPanel.dll` (the same folder in a normal install)

`C:\ProgramData\...` is no longer used.

If the DLL is not found anywhere the button is simply not shown (and the log says so).

## Add a new add-in to the ribbon

Add one line to `Ribbon\ButtonCatalog.cs` in the right panel, e.g.

```csharp
Cmd("Btn33", PanelId.Modify, "My\nTool", "MyTool", "MyTool.Commands.MyToolCommand", "mytool.png"),
```
(`Btn33` = new unique id, caption, DLL name without `.dll`, full command class name, icon file in `Resources\`),
then rebuild. Never rename an existing `BtnNN`: Revit keyboard shortcuts and the Quick Access Toolbar are saved by that id.

## What changed compared with the old version

* Same tab, panels, button ids, captions, order, icons, DLLs and classes (checked line by line against the old `Plugin.cs`).
* One data table (`Ribbon\ButtonCatalog.cs`) instead of 30 copy-pasted `try / goto` blocks.
* Revit version comes from the Revit API instead of being cut out of the assembly path (it broke when the folder layout changed).
* Buttons whose DLL is not installed are skipped instead of showing a dead button; DLLs are also searched next to `MEPPanel.dll`.
* An icon that is missing no longer crashes the whole add-in at startup: a generated tile is shown and the problem is logged.
* The dialog/warning suppression is registered once (it was registered twice), only deletes real warnings (deleting an
  error used to throw) and switches itself off even if opening a file fails or is cancelled (before, it could stay on until Revit was closed).
* Startup problems are logged and reported instead of being swallowed.
* Caption typos fixed: *Auto Taging -> Auto Tagging*, *Paramenters -> Parameters*, *Penterations -> Penetrations*.
* Buttons now have a tooltip.
