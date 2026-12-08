# Hangers

Stand-alone on-demand command (DLL only, **no .addin**). Places supports (hangers) hosted on the slab above under ducts, single pipes,
double pipes and cable trays.

## Registration in the host (already done in this repo)
* `src/MEPPanel/Ribbon/ButtonCatalog.cs`, Create panel:
  `Cmd("Btn24", PanelId.Create, "Hangers", "Hangers", "Hangers.Commands.HangersCommand", "drill.png")`.
  The id `Btn24`, caption and icon are unchanged. The project was called `SupportPlacing` (old command `SupportPlacing.Main`); it was
  renamed to `Hangers` everywhere (folder, project, DLL, namespace, classes), so the host DLL and `Hangers.dll` must be deployed together.
  A `SupportPlacing.dll` left in `...\Addins\<version>\MEPPanel\` by an earlier build is no longer used and can be deleted
  (the installer clears that folder itself).
* No licence check here: the host's startup gate covers it.

## Use
The dialog keeps the groups of the old one, as cards: *Source*, *Spacing*, *Range of dimensions*, *Range for one support* and
*Slope range* (ducts, pipes) or *Degree range* (cable trays). Groups that do not apply to the chosen category are hidden
(*Max gap between pipes* only with double pipes). *Create on* (selected / all elements) sits next to the buttons.

Open a 3D view (not perspective) in which the slabs are visible (the run refuses any other active view; it no longer
falls back to another 3D view, whose hidden links could silently skip supports), click **Hangers**, choose the family type and the category, then **Create** or **Update**.
The window is **modeless**: Revit stays usable while it is open, so you can change the selection (or the view) and click Create again
without closing it. Clicking **Hangers** again brings the open window to the front instead of opening a second one. The window belongs
to the project it was opened in (its family and link lists come from there): it closes with that project, and a run asked for while
another project is active is refused with a message.
* **Create**: supports on the selected elements (or every element of the category, see *Elements*).
* **Update**: always checks every element of the category. New elements get supports, supports of deleted elements are deleted,
  supports of elements that moved (in plan, or up / down) are replaced, gaps longer than *Max spacing* are filled, and the size /
  insulation / slope parameters of the remaining supports are refreshed.
* One Undo reverts a whole run. A progress window shows the element being processed; *Cancel* keeps what is done so far.
* At the end the window shows the counts (created, deleted, refreshed, skipped and why) and the errors, if any, under the cards.
  While a run is working the window is disabled and Revit does not take clicks in the model.
* The last dialog values are remembered in `%LOCALAPPDATA%\MEPPanel\Hangers.settings` (XML, `KemetKit.UserSettingsFile`).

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

## Compared with the old add-in (`SupportPlacing 2022`, `wpfMain.xaml.cs`)
Same: the four categories, the layout rules (ends / max spacing / one-support range), the filters and their defaults, the rod offsets,
the "host on the farther slab, shorten the other rod" rule, the family parameters, the plan + section alignment lock.

Fixed:
* Double pipes: the parallel test used a tolerance of `Math.Pow(1, -8)` = 1, so pipes up to ~45° apart counted as parallel. Now 0.5°.
* Sloped elements: the side direction was not normalized, so the rods came out too close to the element.
* Update deleted the supports of elements of *another* category that use the same family type.
* Update kept a support only if it was within 0.00001 ft (ducts / trays) or D/4 (pipes) of the element axis in 3D, but a support sits on
  the slab, so in practice it deleted and re-created every support. Now a support is kept when it is on the axis **in plan** and its
  distance to the slab is unchanged; it is then only refreshed.
* Linked models: the link transform was ignored, the selection only looked at host elements, and locking failed silently.
* Errors (missing parameter, no 3D view, bad number, first plan view being a template) crashed or failed silently; they are reported now.
* Parameters of the MEP elements and the "Generic Models" category were read by their English names.

New: a modeless window (old: modal, closed by each run), one Undo per run, progress + Cancel, a result summary, Update also handles double pipes, the double-pipe distance (old: fixed 4 ft)
is editable, the dialog remembers its values. Removed: "Reverse Direction" (it was not used by any code path).

## Structure
`Commands/` thin `IExternalCommand` (opens the window, one at a time) - `Handlers/` ExternalEvent handler that runs Create / Update (base class from `src/Shared/Kit`) - `UI/Views` (dialog, Kemet design system; the progress window is the kit's `ProgressRun`) - `UI/ViewModels` -
`Services/` Revit work (`Strategies/`: one class per kind of support) - `Models/` data - `Helpers/` constants, layout maths, parameter access.

## Test in Revit after a change
1. Create for each category (ducts, single pipes, double pipes, cable trays), with *Selected elements* and with *All elements in the file*.
2. Update after: moving an element sideways, moving it up / down, resizing it, deleting it, adding a new one.
3. Double pipes in particular (the second pipe is found geometrically), and that supports are locked (move a pipe: the support follows).
4. A linked model: supports are created at the right place, not locked.
5. Cancel in the middle of a long run, then one Undo.
6. Modeless: with the window open, select other elements in Revit and Create again; click Hangers again (the open window comes to the
   front); switch to another open project and click Create (refused with a message); close the project (the window closes).
7. The dialog in Light and Dark: switch the category and check that only its groups show (slope or degree range, max gap between pipes).
