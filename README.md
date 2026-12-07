# Kemet MEP

One solution, one installer for the whole **Kemet MEP** ribbon tab.

```
KemetMEP/
  KemetMEP.slnx
  Directory.Build.props      settings shared by every project (Revit versions, frameworks, references, version)
  Directory.Build.targets    copies each built DLL to %APPDATA%\Autodesk\Revit\Addins\<version>
  build-installer.ps1        builds everything for every Revit version and creates the setup
  installer\KemetMEP.iss        Inno Setup script (do not run by hand)
  src\
    MEPPanel\                host add-in: ribbon tab + the only .addin manifest
    Shared\                  Kemet design system (Design, UI, Mvvm) + shared source (Common\DirectContext3D), linked into the add-ins
    <AddinName>\             one folder per stand-alone add-in (DLL only)
  docs\                     user guides (for example the MEP Wizard illustrated guide)
```

## Everyday development

Open `KemetMEP.slnx`. Pick the configuration: `Debug`/`Release` = Revit 2026, `Debug2024`/`Release2024` = Revit 2024
(or `dotnet build -p:RevitVersion=2025`). Every successful build copies the DLL (and for the host the `.addin`) to
`%APPDATA%\Autodesk\Revit\Addins\<version>`. Close Revit first, otherwise the copy only warns because the DLL is locked.

## Add a new add-in

1. Create the project in `src\<AddinName>` (Visual Studio: Add > New Project, location = the `src` folder; or run the skill's
   scaffold script). The csproj only needs `AssemblyName` and `RootNamespace`, everything else comes from `Directory.Build.props`.
2. Register it: `dotnet sln add src\<AddinName>\<AddinName>.csproj --solution-folder src`
   (for a `.slnx` this command needs .NET SDK 9.0.200 or newer; with an older SDK add the project in Visual Studio instead)
3. Add its button to `src\MEPPanel\Ribbon\ButtonCatalog.cs` (one line) and, optionally, its icon to `src\MEPPanel\Resources`.

## Build the installer

```
.\build-installer.ps1                       # 2023, 2024, 2025, 2026 (versions that are not installed are skipped)
.\build-installer.ps1 -Versions 2024,2026
.\build-installer.ps1 -NoInstaller          # only .\dist\<version>\
```
Needs the .NET SDK 8 and Inno Setup 6. Result: `installer\output\KemetMEP-Setup-<version>.exe`. Per-user install, no admin
rights: for every Revit version the user ticks, all DLLs and the manifest go to `%APPDATA%\Autodesk\Revit\Addins\<version>`.
The version of the setup is `<Version>` in `Directory.Build.props`. Keep the `AppId` in the `.iss` forever: it is what lets a
new setup upgrade the old one. If one project fails to build the script stops, so a broken add-in never ends up in a setup.
