# Fill Parameters

Stand-alone Revit add-in (DLL only, no .addin). Started from the "Kemet MEP" ribbon (MEP Panel host), button `Btn70` (panel Modify).
Replaces the old **GetRooms** add-in. Window with three tabs:

* **Rooms** - copies room name / room number from the architectural link into two text parameters of the picked elements
  (*Auto*: room found at the element location; *by Selection*: pick elements, then click a room, repeat, Esc to finish).
* **GUID** - writes each picked element's UniqueId into a text parameter.
* **CSV** - fills instance parameters of the selected elements from a CSV file.
  One column is the Element ID (ElementId or UniqueId), every other ticked column is a parameter (header = parameter name).
  Comma / semicolon / tab separated, UTF-8 / UTF-16 / ANSI. Numbers are read in the units the project displays.
  See `Samples/FillParameters-sample.csv`.

The window is modeless (Revit stays usable; a second click on the button brings it to the front). It belongs to the project it was
opened in: its link list is that project's, a fill asked for while another project is active is refused with a message, and the
window closes with its project. Each tab has one card per
meaning: *Architectural link* / *Parameters to fill* (Rooms), *Parameter to fill* (GUID), *CSV file*, *Match elements* and
*Parameters to fill* (CSV; the column list takes the free height, a bigger window shows more columns). The result of the last
run appears under the tabs only after a run.

## Host (src/MEPPanel/Ribbon/ButtonCatalog.cs)

The button is already registered there (same line, `Btn70`, panel Modify):

    Cmd("Btn70", PanelId.Modify, "Fill\nParameters", "FillParameters", "FillParameters.Commands.FillParametersCommand", "transfer.png"),

If an old `GetRooms.dll` is still installed in `%APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel`, delete it
(redeploy MEPPanel.dll + FillParameters.dll together).
Remembered values: `%LOCALAPPDATA%\MEPPanel\FillParameters.settings` (XML, `KemetKit.UserSettingsFile`). The file used to be
`key=value` text: an old file is ignored once (the window starts with its defaults) and replaced at the next close.
