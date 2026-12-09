# Kemet MEP

One solution, one installer for the whole **Kemet MEP** ribbon tab.

```
KemetMEP/
  KemetMEP.slnx
  Directory.Build.props      settings shared by every project (Revit versions, frameworks, references, version)
  Directory.Build.targets    copies each built DLL to %APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel
  build-installer.ps1        builds everything for every Revit version and creates the setup
  installer\KemetMEP.iss        Inno Setup script (do not run by hand)
  src\
    MEPPanel\                host add-in: ribbon tab + the only .addin manifest
    Shared\                  Kemet design system (Design, UI, Mvvm), add-in kit (Kit) + shared source (Common\DirectContext3D),
                             linked into the add-ins
    <AddinName>\             one folder per stand-alone add-in (DLL only)
  docs\                     user guides (for example the MEP Wizard illustrated guide)
```

## Everyday development

Open `KemetMEP.slnx`. Pick the configuration: `Debug`/`Release` = Revit 2026, `Debug2024`/`Release2024` = Revit 2024
(or `dotnet build -p:RevitVersion=2025`). Every successful build copies the DLL to
`%APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel\` and, for the host, `MEPPanel.addin` to `...\Addins\<version>\`.
Close Revit first, otherwise the copy only warns because the DLL is locked.

## Add a new add-in

1. Create the project in `src\<AddinName>` (Visual Studio: Add > New Project, location = the `src` folder; or run the skill's
   scaffold script). The csproj only needs `AssemblyName` and `RootNamespace`, everything else comes from `Directory.Build.props`.
2. Register it: `dotnet sln add src\<AddinName>\<AddinName>.csproj --solution-folder src`
   (for a `.slnx` this command needs .NET SDK 9.0.200 or newer; with an older SDK add the project in Visual Studio instead)
3. Hook it into the host - pick the kind:
   - **On-demand command** (`IExternalCommand` only): one line in `src\MEPPanel\Ribbon\ButtonCatalog.cs` and, optionally,
     its icon in `src\MEPPanel\Resources`.
   - **Start-with-Revit tool** (it has an `IExternalApplication`: events, `Idling`, DirectContext3D servers, own buttons):
     one line in `src\MEPPanel\Modules\StartupModuleCatalog.cs`. The host starts it and hands it a ribbon panel through
     `SetRibbonPanel`; the add-in never names a tab or panel itself (examples: `MepWizard`, `SprinklersCounter`).
   No add-in except the host has a `.addin` file.

## DirectContext3D (drawing in the view)

The shared engine is `src\Shared\Common\DirectContext3D` (namespace `Kemet.Dc3D`), linked as source into the add-ins that
draw in the view (for example `SprinklersCounter`). New tools use it.
`MepWizard` keeps its own, older engine in `src\MepWizard\Core` on purpose: moving it onto the shared one would touch a
proven tool for little gain. Linking the same source does not make two add-ins share one engine anyway - each DLL gets its own
copy, with its own mouse hook. If testing in Revit ever shows two tools fighting over the mouse, the fix is a small
cross-DLL arbiter added to both engines, not a merge.

## Build the installer

```
.\build-installer.ps1                       # 2023, 2024, 2025, 2026 (versions that are not installed are skipped)
.\build-installer.ps1 -Versions 2024,2026
.\build-installer.ps1 -NoInstaller          # only .\dist\<version>\
```
Needs the .NET SDK 8 and Inno Setup 6. Result: `installer\output\KemetMEP-Setup-<version>.exe`. Per-user install, no admin
rights: for every Revit version the user ticks, `MEPPanel.addin` goes to `%APPDATA%\Autodesk\Revit\Addins\<version>\` and
all DLLs to the folder next to it, `...\<version>\MEPPanel\` (old DLLs in that folder are removed first, so an add-in that
was dropped from the solution does not stay installed).
The version of the setup is `<Version>` in `Directory.Build.props`. Keep the `AppId` in the `.iss` forever: it is what lets a
new setup upgrade the old one. If one project fails to build the script stops, so a broken add-in never ends up in a setup.

## Where the add-ins keep their settings

These locations are part of the user's data: do not move or rename them (users would lose their settings). The setup does
not remove them on uninstall (only the log).

| File | Written by |
|---|---|
| `%LOCALAPPDATA%\MEPPanel\theme.txt` | every window (Kemet design system): Auto / Light / Dark, shared by the whole tab |
| `%LOCALAPPDATA%\MEPPanel\MEPPanel.log` | the host (removed by the uninstaller) |
| `%LOCALAPPDATA%\MEPPanel\FillParameters.settings` | FillParameters |
| `%LOCALAPPDATA%\MEPPanel\Hangers.settings` | Hangers |
| `%LOCALAPPDATA%\MEPPanel\Cantilever.settings` | Cantilever |
| `%APPDATA%\MepWizard\settings.xml` | MEP Wizard (older location, kept so existing settings survive) |

A new add-in that needs a settings file puts it in `%LOCALAPPDATA%\MEPPanel\<AddinName>.settings`, through `KemetKit.UserSettingsFile<T>`
(XML; FillParameters and Hangers use it).

## Add-in kit (`src\Shared\Kit`, namespace `KemetKit`)

Linked as source into every add-in that sets `UseKemetDesign`, like the design system, so every add-in does these the same way:

| Type | Use |
|---|---|
| `ExternalEventHandlerBase<TRequest>` | base of every ExternalEvent handler: a window hands a request to `TryRaise`, `HandleRequest` runs in Revit's API context |
| `UserFacingException` | something the user has to fix; its message is shown as it is (inline in the window, a TaskDialog only when there is no window) |
| `UserSettingsFile<T>` | remembered values in `%LOCALAPPDATA%\MEPPanel\<name>.settings` (XML); never fails the add-in |
| `BuiltInFamilyLoader` + `BuiltInFamily`, `BuiltInFamilyPreview` | families shipped inside the add-in DLL (`src/<Addin>/Families/*.rfa`, embedded by `Directory.Build.targets`): loaded over the project copy before each run, listed with their picture (Hangers, Cantilever) |
| `ActiveView3DHelper` | the active 3D view for ray tools, or a message - never another 3D view picked silently (Hangers, Cantilever) |
| `ProgressRun` + `ProgressWindow`, `IProgressReporter` | a long run inside a handler: progress window with Cancel, Revit's main window disabled meanwhile (Hangers, Cantilever) |
| `SupportLayout` | where supports go along an element: `Create` (none / one in the middle / from the ends, max spacing) and `FillGaps` (an update completing existing supports) - one copy of the rules (Hangers, Cantilever) |
