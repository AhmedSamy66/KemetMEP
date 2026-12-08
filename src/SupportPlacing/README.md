# Hangers (SupportPlacing)

Stand-alone on-demand command (DLL only, **no .addin**). Places supports (hangers) hosted on the slab above under ducts, single pipes,
double pipes and cable trays.

## Registration in the host (already done in this repo)
* `src/MEPPanel/Ribbon/ButtonCatalog.cs`, Create panel:
  `Cmd("Btn24", PanelId.Create, "Hangers", "SupportPlacing", "SupportPlacing.Commands.SupportPlacingCommand", "drill.png")`.
  The id `Btn24`, caption and icon are unchanged; only the class name changed (it was `SupportPlacing.Main`), so the host DLL and
  `SupportPlacing.dll` must be deployed together.
* No licence check here: the host's startup gate covers it.

## Use
Open a 3D view (not perspective) in which the slabs are visible, click **Hangers**, choose the family type and the category, then **Create** or **Update**.
* **Create**: supports on the selected elements (or every element of the category, see *Elements*).
* **Update**: always checks every element of the category. New elements get supports, supports of deleted elements are deleted,
  supports of elements that moved (in plan, or up / down) are replaced, gaps longer than *Max spacing* are filled, and the size /
  insulation / slope parameters of the remaining supports are refreshed.
* One Undo reverts a whole run. A progress window shows the element being processed; *Cancel* keeps what is done so far.
* At the end a Revit dialog reports the counts (created, deleted, refreshed, skipped and why) and the errors, if any.
* The last dialog values are remembered in `%LOCALAPPDATA%\MEPPanel\SupportPlacing.settings` (XML).

### Rules of the layout
* Element not longer than *Minimum length*: no support.
* Element not longer than *One support up to*: one support in the middle.
* Otherwise: first and last support at *Distance from ends*, the rest evenly spaced, never more than *Max spacing* apart.
* Filters: dimension (ducts: larger side, cable trays: width, pipes: diameter), slope in % (ducts and pipes, sign ignored),
  angle in whole degrees (cable trays). Vertical risers and round ducts are skipped.
* Double pipes: two parallel pipes (within 0.5°) on the same reference level with the same insulated bottom share one support;
  the second pipe must be within *Max gap between pipes* (surface to surface).
* The support is hosted on the farther of the two slab hits (one at each rod); the other rod is shortened by the difference.

### Linked models
Tick *Linked file* to place supports for elements of a loaded link (the link transform is applied). Supports of linked elements
are **not locked** to them (Revit can not align to linked geometry); Update still finds them through the *Element Id* parameter.

## Family contract (names unchanged from the old add-in)
Face-based Generic Model family.
* Type parameters: `Inner Clearance` (ducts / trays), `rod clearance` and `round rod clearance` (double pipes).
* Instance parameters: `distance from slap`, `rod1`, `rod2`, `Element Id`; ducts / trays: `IsDuct`, `duct width`, `duct height`,
  `insulation thickness`, `slope` (duct) / `degree` (tray, radians); single pipes: `pipe diameter`, `pipe outside diameter`,
  `insulation thickness`; double pipes: `distanceToPipe2`, `insulation1`, `insulation2`, `pipe dia1`, `pipe dia2`.
* A missing parameter is reported by name instead of creating a half-filled support.

Locking a support to its element uses the family's reference geometry: the stable reference of the family's line ends in
`3:LINEAR`, and is turned into the reference planes `:SURFACE` / `49:SURFACE` (see `Services/AlignmentLockService.cs`). A family
built differently places supports but reports them as *not locked*.

## Structure
`Commands/` thin `IExternalCommand` - `UI/Views` (dialog + progress window, Kemet design system) - `UI/ViewModels` -
`Services/` Revit work (`Strategies/`: one class per kind of support) - `Models/` data - `Helpers/` constants, layout maths, parameter access.

## Test in Revit after a change
1. Create for each category (ducts, single pipes, double pipes, cable trays), with *Selected elements* and with *All elements in the file*.
2. Update after: moving an element sideways, moving it up / down, resizing it, deleting it, adding a new one.
3. Double pipes in particular (the second pipe is found geometrically), and that supports are locked (move a pipe: the support follows).
4. A linked model: supports are created at the right place, not locked.
5. Cancel in the middle of a long run, then one Undo.
6. The dialog in Light and Dark, and on a small screen (it scrolls).
