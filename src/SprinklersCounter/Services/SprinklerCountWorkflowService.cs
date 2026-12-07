using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Kemet.Dc3D;
using SprinklersCounter.Dc3D;
using SprinklersCounter.Handlers;
using SprinklersCounter.Helpers;
using SprinklersCounter.Models;

namespace SprinklersCounter.Services
{
    /// <summary>
    /// The user flow around the direction arrows:
    /// <see cref="PickPipeAndShowArrows"/> (ribbon button, and "Count another") picks a pipe and hands the arrows to the DirectContext3D tool;
    /// <see cref="HandleArrowClick"/> (the tool calls it when an arrow is clicked) counts and shows the result in the modeless window,
    /// whose buttons post their Revit work back through <see cref="ExternalRequestHandler"/>.
    /// </summary>
    internal sealed class SprinklerCountWorkflowService
    {
        private const double EdgeOnLimit = 0.9;   // |pipe . toward-viewer| above this = pipe seen end-on, its arrows would be invisible

        private readonly PipePickService _pipePickService = new PipePickService();
        private readonly SprinklerCountService _countService = new SprinklerCountService();

        /// <summary>Throws OperationCanceledException when the user presses Esc, UserMessageException when the user must fix something.</summary>
        public void PickPipeAndShowArrows(UIDocument uiDocument)
        {
            if (uiDocument == null) throw new UserMessageException("Open a project first.");

            View view = uiDocument.Document.ActiveView;
            EnsureViewCanShowArrows(view);

            PipePick pick;
            Dc3DEngine.Suspended = true;   // a Revit pick is running: the DirectContext3D hooks must let every click through
            try
            {
                pick = _pipePickService.PickPipe(uiDocument);
            }
            finally
            {
                Dc3DEngine.Suspended = false;
            }

            Curve curve = ((LocationCurve)pick.Pipe.Location).Curve;
            double anchorParameter = PipeCurveHelper.GetNormalizedParameter(curve, pick.PickPoint);
            PipeArrowsState state = PipeArrowsState.Create(pick.Pipe, view.Id, anchorParameter);

            // Right x Up is the direction from the model toward the person looking at the view (the view's own Z axis).
            XYZ towardViewer = view.RightDirection.CrossProduct(view.UpDirection).Normalize();
            if (Math.Abs(state.Tangent.DotProduct(towardViewer)) > EdgeOnLimit)
            {
                throw new UserMessageException(
                    "The pipe points straight at the view, so its direction arrows cannot be seen. " +
                    "Open a section, an elevation or a 3D view where the pipe is visible along its length, and try again.");
            }

            SprinklerArrowsTool.Instance.ShowArrows(state);
        }

        /// <summary>Counts the sprinklers beyond the clicked end of the pipe and shows the result in the window. Runs in Idling; does not wait for the window.</summary>
        public void HandleArrowClick(UIDocument uiDocument, ElementId pipeId, PipeEnd direction)
        {
            MEPCurve pipe = uiDocument.Document.GetElement(pipeId) as MEPCurve;
            if (pipe == null) return;

            SprinklerCountResult result = _countService.CountDownstream(pipe, direction);
            SprinklerCountWindowService.ShowResult(
                result,
                uiDocument.Application.MainWindowHandle,
                () => ExternalRequestHandler.Instance.Post(application => SelectSprinklers(application.ActiveUIDocument, result)),
                () => ExternalRequestHandler.Instance.Post(application => PickPipeAndShowArrows(application.ActiveUIDocument)));
        }

        /// <summary>The window's "Select sprinklers": runs in a Revit API context (posted by the window).</summary>
        private static void SelectSprinklers(UIDocument uiDocument, SprinklerCountResult result)
        {
            if (uiDocument == null) throw new UserMessageException("Open a project first.");

            // ElementIds repeat from one project to another: never select by id in a project other than the one that was counted
            if (DocumentIdentity.Of(uiDocument.Document) != result.DocumentKey)
            {
                throw new UserMessageException("These sprinklers were counted in another project. Make that project active again, or count again here.");
            }

            // the user may have changed the document since the count: select only what still exists
            var existing = new List<ElementId>();
            foreach (ElementId id in result.SprinklerIds)
            {
                if (uiDocument.Document.GetElement(id) != null) existing.Add(id);
            }

            if (existing.Count == 0)
            {
                throw new UserMessageException("These sprinklers are not in the open document any more. Count again to select them.");
            }
            uiDocument.Selection.SetElementIds(existing);
        }

        private static void EnsureViewCanShowArrows(View view)
        {
            switch (view.ViewType)
            {
                case ViewType.FloorPlan:
                case ViewType.CeilingPlan:
                case ViewType.EngineeringPlan:
                case ViewType.Elevation:
                case ViewType.Section:
                case ViewType.Detail:
                case ViewType.ThreeD:
                    return;
                default:
                    throw new UserMessageException(
                        "Open a plan, a section, an elevation or a 3D view that shows the fire protection pipes, then run the tool again.");
            }
        }
    }
}
