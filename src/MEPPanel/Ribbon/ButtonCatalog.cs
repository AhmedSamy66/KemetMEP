using System.Collections.Generic;

namespace MEPPanel.Ribbon
{
    /// <summary>
    /// The one place that lists every button of the "Kemet MEP" tab.
    /// To add an add-in: add one line below (order = order on the ribbon, per panel).
    /// </summary>
    internal static class ButtonCatalog
    {
        public static IReadOnlyList<ButtonDef> All { get; } = Build();

        private static List<ButtonDef> Build()
        {
            return new List<ButtonDef>
            {
                // ---------------------------------------------------------------- Find
                Cmd("Btn01", PanelId.Find, "Zero Flow\nDuct", "HighlightElement", "HighlightElement.Main", "search1.png"),
                Cmd("Btn02", PanelId.Find, "Find Tag", "HighlightTag", "HighlightTag.Main", "search2.png"),
                Cmd("Btn03", PanelId.Find, "Zero Flow\nLinked Tag", "HighlightLinkedTag", "HighlightLinkedTag.Main", "search3.png"),

                // ----------------------------------------------------------- Calculate
                Cmd("Btn40", PanelId.Calculate, "Duct Weight", "DuctWeight", "DuctWeight.Main", "weight.png"),
                Cmd("Btn41", PanelId.Calculate, "BOQ", "BOQ", "BOQ.Main", "iconCsharp.png").Available("BOQ.Availability"),

                // --------------------------------------------------------------- Create
                Cmd("Btn20", PanelId.Create, "Auto Tagging", "AutomateTaging", "AutomateTaging.Main", "click.png"),
                Pulldown("Btn21", PanelId.Create, "Start Edit", "tag.png",
                    Cmd("Btn21-1", PanelId.Create, "One Select", "AutomateTaging", "AutomateTaging.RegisterUpdaterCommandOne", "add.png"),
                    Cmd("Btn21-2", PanelId.Create, "Multi Select", "AutomateTaging", "AutomateTaging.RegisterUpdaterCommandMulti", "multi.png")),
                Cmd("Btn22", PanelId.Create, "End Edit", "AutomateTaging", "AutomateTaging.UnRegisterUpdaterCommand", "tag.png")
                    .Disabled().SeparatorBelow(),
                Cmd("Btn23", PanelId.Create, "Riser Diagram", "RiserDiagram", "RiserDiagram.Main", "diagram.png"),
                Cmd("Btn24", PanelId.Create, "Hangers", "Hangers", "Hangers.Commands.HangersCommand", "drill.png")
                    .Tip("Place supports hosted on the slab above under ducts, pipes and cable trays, or update them after the model "
                       + "changed. Open a 3D view in which the slabs are visible first."),
                Cmd("Btn25", PanelId.Create, "Cantilever", "Cantilever", "Cantilever.Commands.CantileverCommand", "drill.png")
                    .Tip("Place wall-mounted cantilever supports beside ducts, pipes and cable trays: on the nearest wall of each "
                       + "selected element, or on a picked wall. Open a 3D view in which the walls are visible first."),
                Cmd("Btn26", PanelId.Create, "HVAC Room\nShopDrawing", "HVACRoomShopDrawing", "HVACRoomShopDrawing.Main", "chat.png"),
                Cmd("Btn27", PanelId.Create, "Sheet Creation", "SheetCreation", "SheetCreation.Main", "sheets.png"),
                Cmd("Btn28", PanelId.Create, "Fcu\nSchedule", "FcuSchedule", "FcuSchedule.Main", "dataTable.png"),
                Cmd("Btn29", PanelId.Create, "CAD Host", "CADHost", "CADHost.Main", "socket.png"),
                Cmd("Btn30", PanelId.Create, "Conduit\nModeling", "ConduitsModeling", "ConduitsModeling.Main", "cable.png"),
                Cmd("Btn31", PanelId.Create, "Cable Tray\nSection", "CableTraySection", "CableTraySection.Main", "draw.png"),

                // --------------------------------------------------------------- Modify
                Cmd("Btn60", PanelId.Modify, "Move Labels", "MoveLabels", "MoveLabels.Main", "move.png"),
                Cmd("Btn61", PanelId.Modify, "Connect\nSprinklers", "ConnectSprinklers", "ConnectSprinklers.Main", "sprinkler.png"),
                Cmd("Btn62", PanelId.Modify, "Files\nCleaner", "CleanFiles", "CleanFiles.Main", "broom.png")
                    .Available("CleanFiles.Availability").OpenGuard(),
                Cmd("Btn63", PanelId.Modify, "Navis\nExporter", "NavisExporter", "NavisExporter.Main", "export.png")
                    .Available("NavisExporter.Availability").OpenGuard(),
                Cmd("Btn64", PanelId.Modify, "Linked Id", "LinkedElementId", "LinkedElementId.Main", "fingerprint.png"),
                Cmd("Btn65", PanelId.Modify, "Replace\nFamilies", "ReplaceFamilies", "ReplaceFamilies.Main", "swap.png"),
                Cmd("Btn66", PanelId.Modify, "Bottom\nElevation", "BottomElevation", "BottomElevation.Main", "elevation.png"),
                Cmd("Btn67", PanelId.Modify, "Delete\nImported", "DeleteImported", "DeleteImported.Main", "iconCsharp.png"),
                Cmd("Btn68", PanelId.Modify, "Transfer\nValues", "TransferValues", "TransferValues.Main", "transfer.png"),
                Cmd("Btn69", PanelId.Modify, "Adjust\nLevels", "AdjustLevels", "AdjustLevels.Main", "adjust.png"),
                Cmd("Btn70", PanelId.Modify, "Fill\nParameters", "FillParameters", "FillParameters.Commands.FillParametersCommand", "transfer.png")
                    .Tip("Fill parameters of elements: room name and number from the architectural link, each element's GUID, "
                       + "or values from a CSV file."),
                Cmd("Btn71", PanelId.Modify, "Cut\nPenetrations", "BleacherOpenings", "BleacherOpenings.Main", "bleacher.png"),
                Cmd("Btn72", PanelId.Modify, "Scale\nTags", "ScaleTags", "ScaleTags.Main", "scale.png"),
                Cmd("Btn73", PanelId.Modify, "Support\nAdjust", "SupportAdjust", "SupportAdjust.Main", "iconCsharp.png"),
                Cmd("Btn74", PanelId.Modify, "Read\nElementIds", "ReadElementIds", "ReadElementIds.Main", "iconCsharp.png"),
                Cmd("Btn75", PanelId.Modify, "One Parameter", "OneParameter", "OneParameter.Main", "iconCsharp.png"),
            };
        }

        /// <param name="assembly">DLL name without the ".dll" extension.</param>
        private static ButtonDef Cmd(string name, PanelId panel, string text, string assembly, string className, string icon)
        {
            return new ButtonDef
            {
                Name = name,
                Panel = panel,
                Text = text,
                Dll = assembly + ".dll",
                ClassName = className,
                Icon = icon
            };
        }

        private static ButtonDef Pulldown(string name, PanelId panel, string text, string icon, params ButtonDef[] children)
        {
            var pulldown = new ButtonDef { Name = name, Panel = panel, Text = text, Icon = icon };
            pulldown.Children.AddRange(children);
            return pulldown;
        }
    }
}
