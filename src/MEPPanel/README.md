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

1. the folder of `MEPPanel.dll` (in a normal install this is `%APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel`, where every DLL lives)
2. `%APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel` (only differs from 1 when `MEPPanel.dll` runs from somewhere else)

`MEPPanel.addin` sits one level up, in `%APPDATA%\Autodesk\Revit\Addins\<version>`. `C:\ProgramData\...` is no longer used.

If the DLL is not found anywhere the button is simply not shown (and the log says so).

## Add a new add-in to the ribbon

Add one line to `Ribbon\ButtonCatalog.cs` in the right panel, e.g.

```csharp
Cmd("Btn76", PanelId.Modify, "My\nTool", "MyTool", "MyTool.Commands.MyToolCommand", "mytool.png")
    .Tip("What the tool does and how to start it, in one or two sentences."),
```
(`Btn76` = new unique id, caption, DLL name without `.dll`, full command class name, icon file in `Resources\`;
`.Tip` = the tooltip - every add-in gets one, without it the caption is shown), then rebuild.

**Button ids are numbered per panel** - take the next free number inside the range of the panel the button goes to:

| Panel | Ids |
|---|---|
| Find | `Btn01` - `Btn19` |
| Create | `Btn20` - `Btn39` |
| Calculate | `Btn40` - `Btn59` |
| Modify | `Btn60` - `Btn79` |

Never renumber an existing button: Revit keyboard shortcuts and the Quick Access Toolbar are saved by that id.

## What changed compared with the old version

* Same tab, panels, captions, order, icons and classes as the old `Plugin.cs`. Two deliberate differences: *Get Room Parameters*
  (`GetRooms`) is now *Fill Parameters* (`FillParameters.Commands.FillParametersCommand`), and *Hangers* points to `Hangers.dll` (`Hangers.Commands.HangersCommand`) instead of `SupportPlacingN.dll` (the project was renamed from `SupportPlacing` to `Hangers`).
* Button ids were renumbered once, on purpose, so that every panel has its own range (table above; the old ids were `Btn1` - `Btn32`).
  Shortcuts / Quick Access Toolbar entries saved under an old id no longer apply, and an old add-in DLL that finds one of the buttons by its id
  must use the new id (for example *End Edit* of AutomateTaging was `Btn7`, now `Btn22`).
* One data table (`Ribbon\ButtonCatalog.cs`) instead of 30 copy-pasted `try / goto` blocks.
* Revit version comes from the Revit API instead of being cut out of the assembly path (it broke when the folder layout changed).
* Buttons whose DLL is not installed are skipped instead of showing a dead button; DLLs are also searched next to `MEPPanel.dll`.
* An icon that is missing no longer crashes the whole add-in at startup: a generated tile is shown and the problem is logged.
* The dialog/warning suppression is registered once (it was registered twice), only deletes real warnings (deleting an
  error used to throw) and switches itself off even if opening a file fails or is cancelled (before, it could stay on until Revit was closed).
* Startup problems are logged and reported instead of being swallowed.
* Caption typos fixed: *Auto Taging -> Auto Tagging*, *Paramenters -> Parameters*, *Penterations -> Penetrations*.
* Buttons now have a tooltip.
