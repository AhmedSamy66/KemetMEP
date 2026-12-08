namespace SupportPlacing.Models
{
    /// <summary>The kind of MEP element the supports are placed for. The numbers match the dialog's list order.</summary>
    public enum SupportCategory
    {
        Duct = 0,
        SinglePipe = 1,
        DoublePipe = 2,
        CableTray = 3
    }
}
