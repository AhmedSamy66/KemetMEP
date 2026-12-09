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
falls back to another 3D view, whose hidden links could silently skip supports), click **Hangers**, choose the category and the family, then **Create** or **Update**.
The window is **modeless**: Revit stays usable while it is open, so you can change the selection (or the view) and click Create again
without closing it. Clicking **Hangers** again brings the open window to the front instead of opening a second one. The window belongs
to the project it was opened in (its family and link lists come from there): it closes with that project, and a run asked for while
another project is active is refused with a message.
* **Create**: supports on the selected elements (or every element of the category, see *Elements*). A straight run that already
  has supports (of any family of the category) is skipped and counted - Update completes it; old add-in: a second set on top.
* **Update**: on the selected elements, or every element of the category (*Run on*, like Create; the old add-in always took every
  element). New elements get supports, supports of deleted elements are deleted (only with *All elements in the file*: a deleted
  element can not be selected), supports of elements that moved (in plan, or up / down) are replaced, gaps longer than *Max spacing* are filled, and the size /
  insulation / slope parameters of the remaining supports are refreshed.
  * It finds the supports of **every family of the category** (single pipes: all three), not only the chosen one; new supports on
    a run that has supports take the family most used on it (the chosen family only goes on bare runs).
  * Ends of a run that grew: a support goes at *Distance from ends* from the new end, then the gap is filled (old: the last support
    could stay up to *Max spacing* from the end) - not when it would come closer than that distance (min 100 mm) to an existing one.
  * Double pipes: the second pipe is checked too - moved sideways (or no longer the nearest): the support is replaced; new size or
    insulation: `pipe dia2` / `insulation2` are refreshed. Supports of two different pipe sizes made before 2026-12 stored a slanted
    distance to the second pipe, so the first Update replaces them once.
* Speed: one transaction per straight run (each support in a sub-transaction, so one failure does not undo the others) and one
  temporary section per run (old: a transaction per support and per lock, a section per element).
* One Undo reverts a whole run. A progress window shows the element being processed; *Cancel* keeps what is done so far.
* At the end the window shows the counts (created, deleted, refreshed, skipped and why: no slab above, filters, too short, vertical,
  curved / round duct; positions without a slab or beam, with only one rod under one, or - double pipes - without a second pipe
  there; supports hung from a beam) and the errors, if any, under the cards. A slope Revit leaves empty is taken from the element axis.
  While a run is working the window is disabled and Revit does not take clicks in the model.
* The last dialog values are remembered in `%LOCALAPPDATA%\MEPPanel\Hangers.settings` (XML, `KemetKit.UserSettingsFile`).

### Rules of the layout
* The layout is made per **straight run**: elements that continue each other on one line - joined directly or through a coupling,
  union, concentric reducer, the straight way of a tee or an inline accessory - are spaced as one line (`Models/StraightRun.cs`,
  `Services/StraightRunService.cs`). A bend, a branch, an offset or an element that is not supported ends the run. Each support is
  placed on and locked to the element under it; one that would fall on a fitting moves to the nearer element end. Double pipes are
  still laid out pipe by pipe (a support belongs to a pair there).
* Run not longer than *Minimum length*: no support.
* Run not longer than *One support up to*: one support in the middle.
* Otherwise: first and last support at *Distance from ends*, the rest evenly spaced, never more than *Max spacing* apart.
* Filters: dimension (ducts: larger side, cable trays: width, pipes: diameter), slope in % (ducts and pipes, sign ignored),
  angle in whole degrees (cable trays). Vertical risers and round ducts are skipped.
* Double pipes: two parallel pipes (within 0.5°) share a support where, straight across at that support, their insulated bottoms
  are level (within 5 mm) and the gap between them (pipe surface to pipe surface, in plan) is at most *Max gap between pipes*.
  Their reference levels and sizes do not matter.
* Rods hang from the nearest slab (Floors) **or beam** (Structural Framing) above them, in the project or a link, visible in the
  3D view: a rod never runs through a beam (the old add-in only saw floors).
* The support is hosted on the farther of the two hits (one at each rod); the other rod is shortened by the difference. When only
  one rod finds a slab or beam (slab edge, opening) the position is skipped and counted (old: the second rod hung in the air).
  Update keeps an existing support in that case instead of deleting it.

### Linked models
In the *Source* card, *Elements are in*: **This project** or **A linked MEP model** (shown only when the project has loaded
links). The list of links appears only with the second choice and offers only the links that hold elements of the chosen category,
with their count (e.g. `MEP-HVAC.rvt (1245 ducts)`), so the structural model is never offered - users took the old *Linked file*
box for the file the supports hang from. A note under the list says so: slabs and beams are found in every link visible in the 3D
view. No link with that category: the choice is off, with the reason next to it. The link transform is applied. Supports of linked elements
are **not locked** to them (Revit can not align to linked geometry); Update still finds them through the *Element Id* parameter.

## Built-in families
The families ship **inside Hangers.dll** (`Families/*.rfa`), not in a shared folder: nobody can change them behind the add-in's back,
and nobody can pick a family the add-in was not made for. The window lists only the ones that fit the chosen category, with the
picture of the chosen one (the preview Revit saved in the `.rfa`; a `Families/<name>.png`, when added, is shown instead):

| Category | Families |
|---|---|
| Ducts, Cable trays | Hanger Unistrut Channel |
| Single pipes | Clevis Clamp, Double Bolt Single Rod, Double Bolt Single Rod & Base Plate |
| Double pipes | Chilled Support |

Opening the window changes nothing. At the start of every run the add-in loads the chosen family into the project
(`KemetKit.BuiltInFamilyLoader`): a missing family is added, an existing one **with the same name** is overwritten - edits made in the
project, its category included, go back to the original, and a newer family shipped with a new setup reaches old projects. So the
family names must stay the file names (`Helpers/HangersFamilies.cs`). Update finds the supports by the family type, not the category.
Save the `.rfa` files in Revit 2023 (the oldest supported version) so every version loads them without upgrading.

## Family contract (names unchanged from the old add-in)
Face-based family.
* Type parameters: `Inner Clearance` (ducts / trays), `rod clearance` and `round rod clearance` (double pipes).
* Instance parameters: `distance from slap`, `rod1`, `rod2`, `Element Id`; ducts / trays: `IsDuct`, `duct width`, `duct height`,
  `insulation thickness`, `slope` (duct) / `degree` (tray, radians); single pipes: `pipe diameter`, `pipe outside diameter`,
  `insulation thickness`; double pipes: `distanceToPipe2`, `insulation1`, `insulation2`, `pipe dia1`, `pipe dia2`.
* A missing parameter is reported by name instead of creating a half-filled support.

Locking a support to its element uses the family's reference geometry: the stable reference of the family's line ends in
`3:LINEAR`, and is turned into the reference planes `:SURFACE` / `49:SURFACE` (see `Services/AlignmentLockService.cs`). A family
built differently places supports but reports them as *not locked*.
The vertical lock is made in a temporary elevation section that is deleted right after; the lock **stays** (tested in Revit,
2026-12-09): a support follows its element up and down as well as sideways. Keep the section - it is not dead code.

## Compared with the old add-in (`SupportPlacing 2022`, `wpfMain.xaml.cs`)
Same: the four categories, the layout rules (ends / max spacing / one-support range), the filters and their defaults, the rod offsets,
the "host on the farther slab, shorten the other rod" rule, the family parameters, the plan + section alignment lock.

Fixed:
* A rod with no slab above it was created anyway, hanging in the air; rods ran through beams under the slab.
* Layout element by element: short pieces between fittings got no support and every piece restarted *Distance from ends*; the
  layout now follows the whole straight run.
* Double pipes were paired only on the same reference level and with the same lowest point of the whole pipe (sloped pairs never
  matched), and the "ray hits the other pipe" test failed from a large pipe to a small one. The distance to the second pipe was
  the slanted 3D distance. "Pipes without a sister" also counted the second pipe of every pair.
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
`Services/` Revit work (`Strategies/`: one class per kind of support) - `Models/` data - `Helpers/` constants, parameter access (the layout maths is `KemetKit.SupportLayout`, shared with Cantilever).

## Test in Revit after a change
1. Create for each category (ducts, single pipes, double pipes, cable trays), with *Selected elements* and with *All elements in the file*.
2. Update after: moving an element sideways, moving it up / down, resizing it, deleting it, adding a new one.
2b. Create twice on the same elements: the second time nothing is placed and the result says the runs already have supports.
    Lock check after the speed change: move a duct sideways and up - its supports must follow (locks are now made in the same
    transaction as the supports).
2a. Straight runs: a long pipe split by couplings / tees / valves gets one even layout (no piece without a support, no
   restart at every fitting); a bend ends the run. Update on such a run fills only real gaps.
3. Double pipes in particular (the second pipe is found geometrically), and that supports are locked (move a pipe: the support follows).
4. A linked model: supports are created at the right place, not locked. The question is hidden in a project without links; the list
   shows only MEP links with the count, follows the category (Ducts / Pipes / Cable trays), and the choice is off when no link has
   that category.
5. Cancel in the middle of a long run, then one Undo.
6. Modeless: with the window open, select other elements in Revit and Create again; click Hangers again (the open window comes to the
   front); switch to another open project and click Create (refused with a message); close the project (the window closes).
7. The dialog in Light and Dark: switch the category and check that only its groups show (slope or degree range, max gap between pipes).
