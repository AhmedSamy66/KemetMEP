using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SprinklersCounter.Models;
using SprinklersCounter.Services;

namespace SprinklersCounter.Commands
{
    /// <summary>
    /// The ribbon button of the Sprinklers counter (added by <see cref="App"/>). It picks the pipe and hands the two direction arrows to the
    /// DirectContext3D tool; the click on an arrow, the counting and the result window then run from the tool (Idling).
    /// When the result window is already open, the button only brings that window to the front.
    /// The tool never changes the model, so it opens no transaction.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class SprinklersCounterCommand : IExternalCommand
    {
        private const string DialogTitle = "Sprinklers counter";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                // the result window is still open (the user forgot it): show it, nothing else
                if (SprinklerCountWindowService.TryBringToFront()) return Result.Succeeded;

                new SprinklerCountWorkflowService().PickPipeAndShowArrows(commandData.Application.ActiveUIDocument);
                return Result.Succeeded;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Esc in the pipe pick: nothing to report.
                return Result.Cancelled;
            }
            catch (UserMessageException ex)
            {
                TaskDialog.Show(DialogTitle, ex.Message);
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
