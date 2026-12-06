using System;
using System.Collections.Generic;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using MepWizard.Branch;
using MepWizard.Config;
using MepWizard.Core;
using MepWizard.Gizmo;
using MepWizard.UI;

namespace MepWizard.Commands
{
    /// <summary>Ribbon "Branch": pick a point on a pipe / duct / cable tray, then the radial gizmo appears there.</summary>
    [Transaction(TransactionMode.Manual)]
    public class BranchCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIDocument uidoc = data.Application.ActiveUIDocument;
            if (uidoc == null) return Result.Cancelled;

            BranchTool.Instance.SetHandle(null);   // clear a previous gizmo

            Reference pick;
            InteractionEngine.Suspended = true;    // the Gizmo hooks must not swallow the pick clicks
            try
            {
                pick = uidoc.Selection.PickObject(ObjectType.PointOnElement, new BranchPickFilter(),
                                                  "Pick a point on a pipe, duct or cable tray (Esc to cancel)");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            finally
            {
                InteractionEngine.Suspended = false;
                InteractionEngine.RequestRefresh();
            }

            MEPCurve curve = uidoc.Document.GetElement(pick.ElementId) as MEPCurve;
            MepKind? kind = curve == null ? null : BranchBuilder.GetKind(curve);
            if (curve == null || kind == null) return Result.Cancelled;

            BranchHandle handle = BranchBuilder.Build(curve, kind.Value, pick.GlobalPoint);
            if (handle == null)
            {
                message = "Only straight elements are supported.";
                return Result.Failed;
            }

            BranchTool.Instance.SetHandle(handle);

            // Revit orbits (Shift + middle-drag) around the selected element, so selecting the picked element makes
            // the 3D view pivot around it instead of around the centre of the whole model
            if (WizardConfig.Branch.SelectPickedElement)
                uidoc.Selection.SetElementIds(new List<ElementId> { curve.Id });

            return Result.Succeeded;
        }
    }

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

    /// <summary>Ribbon "Settings": opens the settings window.</summary>
    [Transaction(TransactionMode.Manual)]
    public class SettingsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIApplication uiapp = data.Application;
            try
            {
                var window = new SettingsWindow(() => App.OnSettingsChanged(uiapp));
                new WindowInteropHelper(window) { Owner = uiapp.MainWindowHandle };
                window.ShowDialog();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
