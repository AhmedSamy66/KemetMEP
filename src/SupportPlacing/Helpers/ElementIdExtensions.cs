using Autodesk.Revit.DB;

namespace SupportPlacing.Helpers
{
    /// <summary>Hides the ElementId API difference between Revit 2023 (int) and 2024+ (long).</summary>
    internal static class ElementIdExtensions
    {
        public static int ToInt(this ElementId id)
        {
#if REVIT2024_OR_GREATER
            return (int)id.Value;
#else
            return id.IntegerValue;
#endif
        }

        public static ElementId ToElementId(this int value)
        {
#if REVIT2024_OR_GREATER
            return new ElementId((long)value);
#else
            return new ElementId(value);
#endif
        }
    }
}
