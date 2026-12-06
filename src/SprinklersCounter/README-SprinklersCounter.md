# Sprinklers Counter (DirectContext3D version) - how to add it to the KemetMEP solution

It follows the `revit-directcontext3d` skill: a tool (`Dc3D/SprinklerArrowsTool`), a server (`Dc3D/SprinklerArrowsServer`) and the shared
library linked as source. Because DirectContext3D needs a server registered at startup and an Idling loop, this add-in is a
**start-with-Revit module** of the host (like MepWizard), not an on-demand command.

## Steps
1. Copy `src/SprinklersCounter` into your solution's `src` folder and register it (`dotnet sln add src/SprinklersCounter/SprinklersCounter.csproj --solution-folder src`).
2. Copy `src/Shared/Common/DirectContext3D` (the library, 13 files). If that folder already exists in your solution, compare first: a file you edited must be kept.
3. `src/Shared/Design/Tokens.xaml` + `Controls.xaml` only add ONE token (`Font.Size.Display`) and ONE style (`Text.Display`).
   Overwrite your two files if you did not edit them, otherwise paste just those two additions.
4. Host, `src/MEPPanel/Modules/StartupModuleCatalog.cs`: add one line
   `new StartupModuleDef("Sprinklers Counter", "SprinklersCounter", "SprinklersCounter.App", "Sprinklers Counter"),`
5. Host, `src/MEPPanel/Ribbon/ButtonCatalog.cs`: if you added the earlier line `Btn33 ... SprinklersCounterCommand`, DELETE it
   (the module adds its own button to its own panel "Sprinklers Counter", the host must not add a second one).
6. The `Dc3D/` folder inside the add-in is new: the workflow skill has no rule for it yet (the DC3D skill suggests it).
7. The button has no icon yet (Revit shows its text only). Add one later if you want.

## How it works
Click **Count Sprinklers** -> pick a pipe of the fire network -> two arrows appear beside it (red toward the pipe's start, blue toward its end).
Move the mouse over an arrow: it highlights. Click it: the sprinklers in that direction (all branches) are counted and a small window shows the result.
Esc or a click on empty space removes the arrows (the arrows also disappear the moment you click one).
The result window is **modeless**: Revit stays fully usable while it is open. It has Close / Select sprinklers / Count another; "Count another"
starts a new pipe pick, and the next count replaces the result in the same window. If you click the ribbon button while the window is open,
the button only brings the window to the front (it does not start a new pick).

## First run in Revit (not compiled, not run - please test in this order and send back what fails, with the [Dc3D] debug lines)
1. Revit starts without an error dialog; the Kemet MEP tab has the "Sprinklers Counter" panel.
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

## Not verified
- It was never compiled against the Revit API (only syntax + the skill's lint ran) and never run in Revit.
- Depth testing: whether the pipe hides the arrows in shaded 3D views (they float beside the pipe, so it should not matter).
- The module's static state must be the same one the button's command sees (host-panel note in the workflow skill): test on one net48 and one net8 Revit.
