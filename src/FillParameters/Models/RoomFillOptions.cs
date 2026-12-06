namespace FillParameters.Models
{
    /// <summary>Inputs of the "Rooms" section, copied from the window when the user clicks a button.</summary>
    internal sealed class RoomFillOptions
    {
        /// <summary>Display name of the architectural Revit link (see RevitLinkService).</summary>
        public string LinkName { get; set; }

        public string RoomNameParameter { get; set; }

        public string RoomNumberParameter { get; set; }
    }
}
