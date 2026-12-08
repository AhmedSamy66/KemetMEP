using Autodesk.Revit.DB;
using KemetKit;

namespace SupportPlacing.Helpers
{
    /// <summary>Reads and writes the parameters of the support family.</summary>
    internal static class FamilyParameterHelper
    {
        public static Parameter RequireParameter(Element element, string name)
        {
            Parameter parameter = element.LookupParameter(name);
            if (parameter == null)
                throw new UserFacingException("The selected family does not contain the parameter '" + name + "'.");
            return parameter;
        }

        public static double ReadTypeLength(FamilySymbol symbol, string name)
        {
            return RequireParameter(symbol, name).AsDouble();
        }

        public static void SetValue(Element element, string name, double value)
        {
            if (!RequireParameter(element, name).Set(value))
                throw new UserFacingException("Could not set the parameter '" + name + "'.");
        }

        public static void SetValue(Element element, string name, int value)
        {
            if (!RequireParameter(element, name).Set(value))
                throw new UserFacingException("Could not set the parameter '" + name + "'.");
        }

        /// <summary>Sets the parameter only when the family has it (older families may not).</summary>
        public static void SetValueIfPresent(Element element, string name, int value)
        {
            Parameter parameter = element.LookupParameter(name);
            if (parameter != null && !parameter.IsReadOnly) parameter.Set(value);
        }
    }
}
