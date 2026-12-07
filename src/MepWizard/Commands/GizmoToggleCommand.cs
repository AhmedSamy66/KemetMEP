using System;
using System.Collections.Generic;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using MepWizard.Branch;
using MepWizard.Gizmo;
using MepWizard.UI;

namespace MepWizard.Commands
{
    /// <summary>Ribbon "Gizmo ON / OFF".</summary>
    [Transaction(TransactionMode.Manual)]
    public class GizmoToggleCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            GizmoTool tool = GizmoTool.Instance;
            tool.Enabled = !tool.Enabled;
            tool.Rebuild(data.Application.ActiveUIDocument);   // builds from the selection when turned on, clears when off
            RibbonIcons.ApplyGizmo(App.GizmoButton, tool.Enabled);
            return Result.Succeeded;
        }
    }
}
