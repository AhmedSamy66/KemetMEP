namespace FillParameters.Models
{
    /// <summary>
    /// Everything the ExternalEvent handler needs, captured on the UI side so the handler never reads the window.
    /// Only the options that belong to <see cref="Operation"/> are filled.
    /// </summary>
    internal sealed class FillRequest
    {
        public FillOperation Operation { get; set; }

        public RoomFillOptions Rooms { get; set; }

        public GuidFillOptions Guid { get; set; }

        public CsvFillOptions Csv { get; set; }
    }
}
