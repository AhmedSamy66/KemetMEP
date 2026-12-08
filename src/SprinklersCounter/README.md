# Sprinklers Counter

It follows the `revit-directcontext3d` skill: a tool (`Dc3D/SprinklerArrowsTool`), a server (`Dc3D/SprinklerArrowsServer`) and the shared
library (`src/Shared/Common/DirectContext3D`) linked as source. Because DirectContext3D needs a server registered at startup and an Idling loop,
this add-in is a **start-with-Revit module** of the host (like MepWizard), not an on-demand command.

## Registration in the host (already done in this repo)
* `src/MEPPanel/Modules/StartupModuleCatalog.cs` has the line
  `new StartupModuleDef("Sprinklers Counter", "SprinklersCounter", "SprinklersCounter.App", nameof(Ribbon.PanelId.Calculate)),`
* There is no `ButtonCatalog.cs` line: the module adds its own button to the host's "Calculate" panel (the panel title is set in `StartupModuleCatalog.cs`), the host must not add a second one.
* `src/Shared/Design` (`Tokens.xaml` + `Controls.xaml`) provide the display text token / style (`Font.Size.Display`, `Text.Display`) the result window uses.
* The `Dc3D/` folder inside the add-in is specific to DirectContext3D add-ins (the workflow skill has no rule for it yet; the DC3D skill suggests it).
* Its icon (`Resources/count16.png` / `count32.png`) is embedded in the DLL and set by `UI/RibbonIcons.cs`.

## How it works
Click **Count Sprinklers** -> pick a pipe of the fire network -> two arrows appear beside it (red toward the pipe's start, blue toward its end).
Move the mouse over an arrow: it highlights. Click it: the sprinklers in that direction (all branches) are counted and a small window shows the result.
Esc or a click on empty space removes the arrows (the arrows also disappear the moment you click one).
The result window is **modeless**: Revit stays fully usable while it is open. It has Close / Select sprinklers / Count another; "Count another"
starts a new pipe pick, and the next count replaces the result in the same window. If you click the ribbon button while the window is open,
the button only brings the window to the front (it does not start a new pick). A message (e.g. the sprinklers were counted in another
project) is shown in red inside the window when it is open, and in a Revit dialog only when it is not.
The window is opened by the arrows tool, not by a command, so it is owned by `Services/SprinklerCountWindowService` and its
ExternalEvent handler is created once at startup - the other add-ins open their window from the command. The handler base,
`UserFacingException` and the rest come from `src/Shared/Kit`, as in every add-in.

## What is counted
* Only sprinklers that are **connected** to the pipe network: a sprinkler placed near a pipe without a connection is not found.
* The walk goes through pipes, flexible pipes, placeholder pipes, fittings and accessories (valves...). Equipment and any other element end the walk.
* In a looped network everything reachable beyond the clicked end is counted, including what lies on the other side of the loop.
* "Select sprinklers" works only in the project where the count was made (in another project it shows a message in the window).

## Test in Revit after a change (send back what fails, with the [Dc3D] debug lines)
1. Revit starts without an error dialog; the "Count Sprinklers" button (with its icon) is in the Calculate panel of the Kemet MEP tab.
2. Click the button, pick a pipe: the two arrows appear in a plan AND in a 3D view.
3. Zoom in and out: the arrows keep their pixel size and do not disappear at extreme zoom.
4. Move over an arrow: it highlights at once and un-highlights when you leave, no flicker.
5. Click an arrow: the arrows disappear at once, Revit does not start a selection rectangle, the result window opens once and you can still pan, zoom and select in Revit.
6. "Count another": no old arrows on screen while you pick; the new count replaces the result in the same window. "Select sprinklers" selects them in the model and keeps the window open.
6b. With the window open, click the ribbon button: only the window comes to the front (also when it is minimized).
7. Resize / dock the window and switch views: arrows stay beside the pipe; switching view removes them.
8. Switch Revit theme / view background: arrows stay readable.
9. Open a dialog (Ctrl+P) while the arrows are shown, close it: clicks work normally again.
10. Close Revit: no crash on exit.

## Verified
- Tested in Revit on 2026-12-08: everything works.
- Not checked on its own: whether the pipe hides the arrows in shaded 3D views (they float beside the pipe, so it should not matter).
