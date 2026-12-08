# MEP Wizard

Two drawing tools for pipes, ducts, conduits and cable trays, drawn in the view with DirectContext3D:

* **Gizmo**: select MEP elements and an angle protractor appears at their free connectors. Click a tick, type or drag the
  length, and a new element is created with an elbow. Turned on and off with the **Gizmo ON / OFF** button.
* **Branch**: click **Branch**, then pick a point on a straight pipe, duct or cable tray. A radial gizmo appears at that point.
  Pick a direction, then a length, and the branch is created with a tee (a takeoff for ducts). The **Size Bar** sets the branch size.

**Drain mode** (pipes only, in both tools) draws the new pipe with a slope.

The user guide with pictures (Arabic) is [`docs/MepWizard-UserGuide.html`](../../docs/MepWizard-UserGuide.html).

## Registration in the host (already done in this repo)
* `src/MEPPanel/Modules/StartupModuleCatalog.cs` has the line
  `new StartupModuleDef("MEP Wizard", "MepWizard", "MepWizard.App", "MEP Wizard"),`
  This makes MEP Wizard a **start-with-Revit module**, because its DirectContext3D servers, the `SelectionChanged` / `Idling`
  events and the mouse hooks must exist from the start.
* There is no `ButtonCatalog.cs` line. `App.BuildRibbon` adds the Branch, Gizmo and Settings buttons to the "MEP Wizard"
  panel that the host hands over through `SetRibbonPanel`. The add-in never names the tab or the panel.
* Button names `MepWizardBranch`, `MepWizardGizmo` and `MepWizardSettings` must stay the same, because Revit keys shortcuts
  and the Quick Access Toolbar by them.

## Folders
| Folder | What is in it |
|---|---|
| `Commands/` | the three ribbon commands (Branch, Gizmo toggle, Settings) |
| `Branch/`, `Gizmo/` | each tool: builder (what to draw), handle, hit test, server (draws), creator (makes the Revit elements) |
| `Core/` | MEP Wizard's own interaction engine (`InteractionEngine`, `ToolBase`, `ToolServerBase`, mouse hook in `Native`), length session, Size Bar, length tooltip, view theme |
| `Config/` | settings model and `WizardConfig` (load / save / apply) |
| `UI/` | settings window (Kemet design system, MVVM: `Views/`, `ViewModels/`) and `RibbonIcons` |
| `Resources/` | ribbon icons (`*16.png` / `*32.png`), embedded in the DLL |

## Own DirectContext3D engine (on purpose)
MEP Wizard does **not** use the shared engine in `src/Shared/Common/DirectContext3D`. It keeps its own, older engine in `Core/`
because moving a proven tool onto the shared one would bring risk for little gain. The reasons, and what to do if MEP Wizard
and another drawing tool ever conflict over the mouse, are in the
[main README](../../README.md#directcontext3d-drawing-in-the-view). Do not copy files between the two engines.

## Design-system exceptions
The settings window uses the Kemet design system like every other window. Two overlays do not, on purpose:
`Core/SizeBar.cs` and `Core/LengthTooltip.cs` sit on top of the Revit view, so their colours follow the view background
(light or dark), not the window theme.

## Settings
`%APPDATA%\MepWizard\settings.xml`. This is an older location, kept so existing users do not lose their settings. Do not move it.
The window theme (Auto / Light / Dark) is the shared `%LOCALAPPDATA%\MEPPanel\theme.txt`, the same for every Kemet MEP window.

## Test in Revit after a change
1. Revit starts without an error dialog, and the MEP Wizard panel shows Branch, Gizmo and Settings with their icons.
2. Gizmo: select a pipe, a duct and a cable tray. The protractor appears at free connectors, and a click on a tick plus a length creates the element.
3. Gizmo ON / OFF: the icon and text switch, and the gizmo disappears and comes back.
4. Branch: pick a point on a straight pipe, choose direction, size and length. The tee and the branch are created. Esc cancels at every step.
5. Settings: change a value, Apply. It takes effect at once, and it is still there after restarting Revit. Check both window themes.
6. Use it together with Sprinklers Counter in the same session. The two tools must not take each other's clicks.
7. Close Revit: no crash on exit.

Last full test in Revit: 2026-12-08, all OK.
