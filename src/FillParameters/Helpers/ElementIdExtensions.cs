using Autodesk.Revit.DB;

namespace FillParameters.Helpers
{
    internal static class ElementIdExtensions
    {
        /// <summary>Numeric value of an ElementId: 64-bit from Revit 2024, 32-bit before.</summary>
        public static long GetIdValue(this ElementId elementId)
        {
#if REVIT2024_OR_GREATER
            return elementId.Value;
#else
            return elementId.IntegerValue;
#endif
        }
    }
}
