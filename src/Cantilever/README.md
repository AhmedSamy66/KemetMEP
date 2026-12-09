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
Open a 3D view (not perspective) in which the walls are visible (the run refuses any other active view), click **Cantilever**, choose the family, select the ducts, pipes
and cable trays in Revit and click **Place supports** (old "Support Selected Elements by Cantilever"). For each support the nearest
wall on either side of the element is found (in a linked model or in the project itself).

The old second mode, **Picked element and wall** (old "Select Wall" + "Select Element" + "Start": one element, every support on one
picked wall), was **removed** (2026-12): one element per run, link walls only, and since *Max arm length* and the columns the
nearest wall is safe. To steer the supports away from a wall (a thin partition in front of the wanted wall), hide it in the 3D view
(Temporary Hide): rays only see what the active 3D view shows.

The window is **modeless** and one at a time, like the other tools: Revit stays usable while it is open (change the selection, then
Place supports again), clicking **Cantilever** again brings it to the front, it belongs to the project it was
opened in (refuses runs in another project, closes with its project). One Undo reverts a whole run. A progress
window with *Cancel* (keeps what is done). The counts (placed, skipped and why) and errors are shown at the bottom of the window.
The last values are remembered in `%LOCALAPPDATA%\MEPPanel\Cantilever.settings` (XML, `KemetKit.UserSettingsFile`).

### Rules (unchanged from the old add-in)
* Layout: element not longer than *Minimum length* (200 mm): no support; not longer than *Maximum length* (1400 mm): one support in
  the middle; otherwise first and last at *Distance from ends* (300 mm), the rest evenly spaced, never more than *Max spacing* (1200 mm) apart.
* The ray starts under the element: centre line lowered by half the height (pipes: half the diameter) plus the insulation.
* Nearest wall: rays square to the element on both sides, the nearer wall wins. On that wall the support goes on the face straight
  across (rays square to the wall, first one side, then the other), with its reference direction along the wall.
* Arm length `U length` = half the element width (pipes: half the diameter) + insulation + distance to the wall face, at least 140 mm.

### Rules added
* *Max arm length* (Arm card, 1000 mm, at least 140): a position whose arm would be longer is skipped and counted - the nearest
  wall can be across the room (old: a 4 m arm without a warning).
* Columns (structural and architectural, project and links) carry supports like walls: the nearest wall **or column** wins, and a
  column standing in front of the wall face (more than 10 mm; a flush column does not count) takes the support. The face of a column
  is found from its hand / facing axes. Round columns (a vertical cylindrical face) and steel columns (structural material Steel) are ignored: the rays go
  through them as if they were not there and no support goes on them. The result counts
  the supports placed on columns. Old: rays saw walls only, so an arm went through a column, or a support in front of a column went
  on a wall behind it.
* Element at an angle to the wall: the half width + insulation is divided by the cosine of the angle (the arm is square to the
  wall, so the far side of the element is farther along it); old: added as if the element ran parallel to the wall - arm too short.
* Speed: one transaction per element, each support in a sub-transaction (one failure does not undo the others); old: one per support.

## Built-in family
The family ships **inside Cantilever.dll** (`Families/Cantilever.rfa`), not in a shared folder: nobody can change it behind the
add-in's back, and nobody can pick a family the add-in was not made for. The window lists only it, with its picture (the preview
Revit saved in the `.rfa`; a `Families/Cantilever.png` next to it, when added, is shown instead). Opening the window changes nothing.
At the start of every run the add-in loads its copy into the project (`KemetKit.BuiltInFamilyLoader`): a missing family is added, an
existing one **with the same name** is overwritten - edits made in the project, its category included, go back to the original, and a
newer family shipped with a new setup reaches old projects. So the family name must stay `Cantilever` (= file name). Save the `.rfa`
in Revit 2023 (the oldest supported version) so every version loads it without upgrading.

## Family contract (names unchanged)
Face-based family with an instance length parameter `U length`. A family without it stops the run with a message
instead of placing supports with a wrong arm.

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
* The run was started from the window outside Revit's API context and any other error escaped as a Revit crash dialog; now runs
  go through an ExternalEvent handler and errors are shown in the window.

New: the design-system window (cards as the old groups), one Undo per run, progress + Cancel, a result summary, remembered values,
nothing happens silently (empty selection, wrong family).

## Structure
`Commands/` thin `IExternalCommand` (opens the window, one at a time) - `Handlers/` the ExternalEvent handler of the run (base class
from `src/Shared/Kit`) - `UI/Views`, `UI/ViewModels` (Kemet design system) - `Services/` Revit work (rays to walls and columns, placement, run) -
`Models/` data - `Helpers/` constants, element sizes (the layout maths is `KemetKit.SupportLayout`, shared with Hangers).

## Test in Revit
1. Place supports on ducts (rectangular and round, insulated), pipes and cable trays beside walls of a linked model; check the
   supports sit on the right face and `U length` reaches the far side of the element.
2. The same with walls of the project itself, a rotated link and a curved wall.
3. A thin wall in front of the wanted one: Temporary Hide it in the 3D view, Place supports (they go on the wall behind).
4. A pipe 3 m from the only wall (nothing placed, "farther than the max arm length"); a wall broken by columns (the support in
    front of a column goes on the column face, none on a wall behind it; a column between pipe and wall carries the support;
    a round or a steel column gets nothing, the rays go through it).
4a. Built-in family: a project without it (loaded on Place supports), a project with an edited copy / another category (back to the
   original after the run, no second copy), Undo after a run (the load goes with it).
5. Modeless: change the selection with the window open and place again; click Cantilever again (window comes to the front); switch
   project and place (refused); close the project (window closes). Cancel in a long run, then one Undo.
6. The window in Light and Dark.
