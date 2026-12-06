using System;
using System.Diagnostics;
using Autodesk.Revit.UI;
using FillParameters.Models;
using FillParameters.Services;

namespace FillParameters.Handlers
{
    /// <summary>
    /// Runs the fill operations in a valid Revit API context and reports the outcome back to the window.
    /// Whatever happens (Esc, a user mistake, an unexpected error) <see cref="Completed"/> is raised exactly once,
    /// so the window can never stay locked.
    /// </summary>
    internal sealed class FillParametersHandler : ExternalEventHandlerBase<FillRequest>
    {
        private readonly RoomParameterService _roomService = new RoomParameterService();
        private readonly GuidParameterService _guidService = new GuidParameterService();
        private readonly CsvParameterService _csvService = new CsvParameterService();

        public event Action<FillReport> Completed;

        protected override void HandleRequest(UIApplication application, FillRequest request)
        {
            FillReport report;

            try
            {
                report = Run(application, request);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                report = FillReport.Cancelled(DescribeOperation(request));
            }
            catch (FillParametersException ex)
            {
                report = FillReport.Failed(ex.Message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                report = FillReport.Failed("Unexpected error: " + ex.Message);
            }

            Action<FillReport> completed = Completed;
            if (completed != null)
            {
                completed(report);
            }
        }

        private FillReport Run(UIApplication application, FillRequest request)
        {
            // The active document at this moment, not the one that was active when the window was opened.
            UIDocument uiDocument = application.ActiveUIDocument;
            if (uiDocument == null)
            {
                throw new FillParametersException("There is no active project document.");
            }

            switch (request.Operation)
            {
                case FillOperation.RoomsAutomatic:
                    return _roomService.FillAutomatically(uiDocument, request.Rooms);

                case FillOperation.RoomsBySelection:
                    return _roomService.FillBySelection(uiDocument, request.Rooms);

                case FillOperation.Guid:
                    return _guidService.Fill(uiDocument, request.Guid);

                case FillOperation.CsvCurrentSelection:
                    return _csvService.Fill(uiDocument, request.Csv, true);

                case FillOperation.CsvPickedElements:
                    return _csvService.Fill(uiDocument, request.Csv, false);

                default:
                    throw new FillParametersException("Unknown operation: " + request.Operation);
            }
        }

        private static string DescribeOperation(FillRequest request)
        {
            switch (request.Operation)
            {
                case FillOperation.RoomsAutomatic:
                    return "Rooms (automatic)";
                case FillOperation.RoomsBySelection:
                    return "Rooms (by selection)";
                case FillOperation.Guid:
                    return "GUID";
                default:
                    return "CSV";
            }
        }
    }
}
