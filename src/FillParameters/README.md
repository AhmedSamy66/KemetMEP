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

## Host (src/MEPPanel/Ribbon/ButtonCatalog.cs)

The button is already registered there (same line, `Btn70`, panel Modify):

    Cmd("Btn70", PanelId.Modify, "Fill\nParameters", "FillParameters", "FillParameters.Commands.FillParametersCommand", "transfer.png"),

If an old `GetRooms.dll` is still installed in `%APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel`, delete it
(redeploy MEPPanel.dll + FillParameters.dll together).
Remembered values: `%LOCALAPPDATA%\MEPPanel\FillParameters.settings`.
