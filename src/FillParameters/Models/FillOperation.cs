namespace FillParameters.Models
{
    /// <summary>The action the user started from the window.</summary>
    internal enum FillOperation
    {
        /// <summary>Pick MEP elements; each gets the room found below it in the architectural link.</summary>
        RoomsAutomatic,

        /// <summary>Pick MEP elements, then click a room in the link; repeated until Esc.</summary>
        RoomsBySelection,

        /// <summary>Pick elements; their UniqueId is written into a text parameter.</summary>
        Guid,

        /// <summary>Fill the elements that are already selected in Revit from the CSV file.</summary>
        CsvCurrentSelection,

        /// <summary>Pick elements by rectangle, then fill them from the CSV file.</summary>
        CsvPickedElements
    }
}
