# Cantilever

Stand-alone on-demand command (DLL only, **no .addin**). Places wall-mounted cantilever supports (a face-based Generic Model family)
on the wall beside ducts, pipes and cable trays, and sets the arm length of each support.

## Registration in the host (already done in this repo)
* `src/MEPPanel/Ribbon/ButtonCatalog.cs`, Create panel:
  `Cmd("Btn25", PanelId.Create, "Cantilever", "Cantilever", "Cantilever.Commands.CantileverCommand", "drill.png")`.
  The id `Btn25`, caption and icon are unchanged; only the class name changed (it was `Cantilever.Main`), so the host DLL and
  `Cantilever.dll` must be deployed together.
* No licence check here: the old add-in read a file on a network share and checked the Windows domain; the host's startup gate covers it.

## Use
Open a 3D view (not perspective) in which the walls are visible (the run refuses any other active view), click **Cantilever**, choose the family type, then pick a mode next
to the button and click **Place supports**:
* **Selected elements** (old "Support Selected Elements by Cantilever"): every selected duct, pipe and cable tray. For each support
  the nearest wall on either side of the element is found (in a linked model or in the project itself).
* **Picked element and wall** (old "Select Wall" + "Select Element" + "Start"): *Pick wall* (a wall in a linked model), *Pick element*,
  then *Place supports*: every support of that element goes on that wall. The picks stay, so the run can be repeated.

The window is **modeless** and one at a time, like the other tools: Revit stays usable while it is open (change the selection, then
Place supports again), clicking **Cantilever** again brings it to the front, it hides while a pick runs, it belongs to the project it was
opened in (refuses runs in another project, closes with its project). One Undo reverts a whole run. *Selected elements* shows a progress
window with *Cancel* (keeps what is done). The counts (placed, skipped and why) and errors are shown at the bottom of the window.
The last values are remembered in `%LOCALAPPDATA%\MEPPanel\Cantilever.settings` (XML, `KemetKit.UserSettingsFile`).

### Rules (unchanged from the old add-in)
* Layout: element not longer than *Minimum length* (200 mm): no support; not longer than *Maximum length* (1400 mm): one support in
  the middle; otherwise first and last at *Distance from ends* (300 mm), the rest evenly spaced, never more than *Max spacing* (1200 mm) apart.
* The ray starts under the element: centre line lowered by half the height (pipes: half the diameter) plus the insulation.
* Nearest wall: rays square to the element on both sides, the nearer wall wins. On that wall the support goes on the face straight
  across (rays square to the wall, first one side, then the other), with its reference direction along the wall.
* Arm length `U length` = half the element width (pipes: half the diameter) + insulation + distance to the wall face, at least 140 mm.

## Family contract (names unchanged)
Face-based Generic Model family with an instance length parameter `U length`. A type without it stops the run with a message
instead of placing supports with a wrong arm. The list offers every Generic Model type, as before; a type whose name contains
"cantilever" is chosen first when nothing is remembered.

## Compared with the old add-in (`Cantilever 2022`)
Same: both modes, the layout rules and their defaults, the ray rules, the arm length and its 140 mm minimum, the family parameter.

Fixed:
* Round ducts crashed (the duct height / width were read); they now use the diameter.
* A wall of the project itself (not linked) found as the nearest wall crashed; such walls are used now.
* Rotated links: the wall direction was taken in the link's own coordinates; the link transform is applied now. Curved walls crashed
  (their location is not a line); the tangent at the support is used.
* After one support failed, the old code disposed its transaction and silently failed every later support of the run.
* Vertical elements in *Selected elements* crashed (the side ray had no length); they are skipped and counted.
* *Distance from ends* larger than half the element crashed; the element then gets one support in the middle.
* Not in a 3D view: crash. Now a message asks for a 3D view (not perspective); the walls are always found in the active view, never in
  another 3D view picked silently (`KemetKit.ActiveView3DHelper`, the same rule as Hangers).
* Insulation and the Generic Models category were read by English names; now through the API.
* The picks were made from the window outside Revit's API context and any other error escaped as a Revit crash dialog; now picks
  and runs go through ExternalEvent handlers and errors are shown in the window.
* Rays matched the picked wall by its id only; a second copy of the same link could be hit. Now link instance and wall both must match.

New: the design-system window (cards as the old groups), one Undo per run, progress + Cancel, a result summary, remembered values,
nothing happens silently (empty selection, missing pick, wrong family).

## Structure
`Commands/` thin `IExternalCommand` (opens the window, one at a time) - `Handlers/` ExternalEvent handlers: pick and run (base class
from `src/Shared/Kit`) - `UI/Views`, `UI/ViewModels` (Kemet design system) - `Services/` Revit work (wall rays, placement, run) -
`Models/` data - `Helpers/` constants, layout maths, element sizes, selection filters.

## Test in Revit
1. *Selected elements* on ducts (rectangular and round, insulated), pipes and cable trays beside walls of a linked model; check the
   supports sit on the right face and `U length` reaches the far side of the element.
2. The same with walls of the project itself, a rotated link and a curved wall.
3. *Picked element and wall*: pick a wall and an element, Place supports; pick a wall that is not beside the element (positions skipped).
4. A family type without `U length` (message, nothing placed). Esc during a pick (previous pick stays).
5. Modeless: change the selection with the window open and place again; click Cantilever again (window comes to the front); switch
   project and place (refused); close the project (window closes). Cancel in a long run, then one Undo.
6. The window in Light and Dark.
