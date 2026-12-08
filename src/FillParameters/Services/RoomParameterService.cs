using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using FillParameters.Helpers;
using FillParameters.Models;
using KemetKit;

namespace FillParameters.Services
{
    /// <summary>
    /// "Rooms" section: copies room name and room number from the architectural link into two text parameters of MEP elements.
    /// Must run inside a Revit API context (ExternalEvent handler).
    /// </summary>
    internal sealed class RoomParameterService
    {
        private const string PromptSelectElements = "Select elements (drag a rectangle)";
        private const string PromptSelectRoom = "Select a room in the linked model (Esc to finish)";
        private const string TransactionName = "Fill Room Parameters";
        private const string TransactionGroupName = "Fill Room Parameters (selection)";

        /// <summary>Pick elements once; each one gets the room found at (or below) its location in the selected link.</summary>
        public FillReport FillAutomatically(UIDocument uiDocument, RoomFillOptions options)
        {
            ValidateParameterNames(options);
            if (string.IsNullOrWhiteSpace(options.LinkName))
            {
                throw new UserFacingException("Select the architectural link first.");
            }

            Document document = uiDocument.Document;

            // Built before picking so a missing / unloaded link is reported immediately.
            LinkedRoomLocator locator = LinkedRoomLocator.Create(document, options.LinkName);

            IList<Element> pickedElements = uiDocument.Selection.PickElementsByRectangle(new FamilyInstanceSelectionFilter(), PromptSelectElements);
            var report = new FillReport { Title = "Rooms (automatic)", ElementsPicked = pickedElements.Count };

            using (var transaction = new Transaction(document, TransactionName))
            {
                transaction.Start();

                foreach (Element element in pickedElements)
                {
                    Parameter nameParameter;
                    Parameter numberParameter;
                    if (!TryGetRoomParameters(element, options, report, out nameParameter, out numberParameter))
                    {
                        continue;
                    }

                    XYZ point;
                    if (!ElementLocationHelper.TryGetReferencePoint(element, out point))
                    {
                        report.AddIssue("Element has no location");
                        continue;
                    }

                    Room room = locator.FindRoom(point);
                    if (room == null)
                    {
                        report.AddIssue("No room found at the element location");
                        continue;
                    }

                    if (TryWriteRoomValues(room, nameParameter, numberParameter, report))
                    {
                        report.ElementsUpdated++;
                        report.ValuesWritten += 2;
                    }
                }

                transaction.Commit().ThrowIfNotCommitted();
            }

            return report;
        }

        /// <summary>
        /// Repeats "pick elements, then click a room in any link" until the user presses Esc.
        /// All batches form one undo step.
        /// </summary>
        public FillReport FillBySelection(UIDocument uiDocument, RoomFillOptions options)
        {
            ValidateParameterNames(options);

            Document document = uiDocument.Document;
            var report = new FillReport { Title = "Rooms (by selection)" };

            using (var group = new TransactionGroup(document, TransactionGroupName))
            {
                group.Start();

                try
                {
                    while (true)
                    {
                        IList<Element> elements = uiDocument.Selection.PickElementsByRectangle(new FamilyInstanceSelectionFilter(), PromptSelectElements);
                        Room room = PickRoomFromLink(uiDocument);
                        if (room == null)
                        {
                            report.AddIssue("The clicked object is not a room");
                            continue;
                        }

                        report.ElementsPicked += elements.Count;
                        FillBatch(document, elements, room, options, report);
                    }
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    // Esc is how the user finishes this mode.
                }
                catch (Exception ex)
                {
                    report.AddIssue("Stopped by an error: " + ex.Message);
                }

                if (report.ElementsUpdated > 0)
                {
                    group.Assimilate().ThrowIfNotCommitted();
                }
                else
                {
                    group.RollBack();
                }
            }

            return report;
        }

        private static void FillBatch(Document document, IList<Element> elements, Room room, RoomFillOptions options, FillReport report)
        {
            int updated = 0;

            using (var transaction = new Transaction(document, TransactionName))
            {
                transaction.Start();

                foreach (Element element in elements)
                {
                    Parameter nameParameter;
                    Parameter numberParameter;
                    if (!TryGetRoomParameters(element, options, report, out nameParameter, out numberParameter))
                    {
                        continue;
                    }

                    if (TryWriteRoomValues(room, nameParameter, numberParameter, report))
                    {
                        updated++;
                    }
                }

                transaction.Commit().ThrowIfNotCommitted();
            }

            // counted only after Revit really kept the change (a failed batch is rolled back and must not be reported as updated)
            report.ElementsUpdated += updated;
            report.ValuesWritten += updated * 2;
        }

        private static Room PickRoomFromLink(UIDocument uiDocument)
        {
            Document document = uiDocument.Document;
            Reference reference = uiDocument.Selection.PickObject(ObjectType.LinkedElement, new LinkedRoomSelectionFilter(document), PromptSelectRoom);

            RevitLinkInstance linkInstance = document.GetElement(reference) as RevitLinkInstance;
            Document linkDocument = linkInstance == null ? null : linkInstance.GetLinkDocument();
            return linkDocument == null ? null : linkDocument.GetElement(reference.LinkedElementId) as Room;
        }

        /// <summary>An element is only processed when it has both parameters (same rule as the original add-in).</summary>
        private static bool TryGetRoomParameters(Element element, RoomFillOptions options, FillReport report,
            out Parameter nameParameter, out Parameter numberParameter)
        {
            numberParameter = null;
            string issue;

            if (!ParameterWriter.TryGetWritableParameter(element, options.RoomNameParameter, StorageType.String, out nameParameter, out issue))
            {
                report.AddIssue(issue);
                return false;
            }

            if (!ParameterWriter.TryGetWritableParameter(element, options.RoomNumberParameter, StorageType.String, out numberParameter, out issue))
            {
                report.AddIssue(issue);
                return false;
            }

            return true;
        }

        private static bool TryWriteRoomValues(Room room, Parameter nameParameter, Parameter numberParameter, FillReport report)
        {
            // ROOM_NAME is the plain "Name" column; Room.Name can carry the number in some Revit versions.
            Parameter roomNameSource = room.get_Parameter(BuiltInParameter.ROOM_NAME);
            string roomName = roomNameSource != null ? roomNameSource.AsString() : room.Name;
            string roomNumber = room.Number;

            if (nameParameter.Set(roomName ?? string.Empty) && numberParameter.Set(roomNumber ?? string.Empty))
            {
                return true;
            }

            report.AddIssue("Could not write the room values");
            return false;
        }

        private static void ValidateParameterNames(RoomFillOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.RoomNameParameter) || string.IsNullOrWhiteSpace(options.RoomNumberParameter))
            {
                throw new UserFacingException("Enter the parameter names for the room name and the room number.");
            }
        }
    }
}
