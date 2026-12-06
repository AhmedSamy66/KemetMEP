using System;
using System.Globalization;
using Autodesk.Revit.DB;

namespace FillParameters.Services
{
    /// <summary>Finds an instance parameter by name and writes text into it according to its storage type.</summary>
    internal static class ParameterWriter
    {
        /// <summary>
        /// Looks the parameter up on the element and checks it can be written.
        /// <paramref name="issue"/> is a short reason without element ids, so identical reasons can be counted in the report.
        /// </summary>
        public static bool TryGetWritableParameter(Element element, string parameterName, StorageType? requiredStorageType,
            out Parameter parameter, out string issue)
        {
            issue = null;
            parameter = element.LookupParameter(parameterName);

            if (parameter == null)
            {
                issue = string.Format("Parameter '{0}' not found", parameterName);
                return false;
            }

            if (parameter.IsReadOnly)
            {
                issue = string.Format("Parameter '{0}' is read-only", parameterName);
                return false;
            }

            if (requiredStorageType.HasValue && parameter.StorageType != requiredStorageType.Value)
            {
                issue = string.Format("Parameter '{0}' must be a text parameter (it is {1})", parameterName, parameter.StorageType);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Writes <paramref name="text"/> into the parameter.
        /// Text: as is. Yes/No: yes/no/true/false/1/0. Integer: whole number.
        /// Number/length/area...: parsed like the Properties palette does, in the units shown by the project
        /// (so "300" in a length parameter shown in mm is 300 mm).
        /// </summary>
        public static bool TrySetFromText(Parameter parameter, string text, out string issue)
        {
            issue = null;
            string name = parameter.Definition.Name;

            try
            {
                switch (parameter.StorageType)
                {
                    case StorageType.String:
                        if (parameter.Set(text))
                        {
                            return true;
                        }

                        issue = string.Format("Could not write parameter '{0}'", name);
                        return false;

                    case StorageType.Integer:
                        return TrySetInteger(parameter, name, text, out issue);

                    case StorageType.Double:
                        if (parameter.SetValueString(text.Trim()))
                        {
                            return true;
                        }

                        issue = string.Format("'{0}' is not a valid value for '{1}'", text, name);
                        return false;

                    default:
                        issue = string.Format("Parameter '{0}' ({1}) is not supported", name, parameter.StorageType);
                        return false;
                }
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                issue = string.Format("'{0}' is not a valid value for '{1}'", text, name);
                return false;
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            {
                issue = string.Format("Could not write parameter '{0}'", name);
                return false;
            }
        }

        private static bool TrySetInteger(Parameter parameter, string name, string text, out string issue)
        {
            issue = null;

            if (IsYesNo(parameter))
            {
                bool flag;
                if (TryParseYesNo(text, out flag))
                {
                    return parameter.Set(flag ? 1 : 0);
                }

                issue = string.Format("'{0}' is not Yes/No for '{1}'", text, name);
                return false;
            }

            int number;
            if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            {
                return parameter.Set(number);
            }

            issue = string.Format("'{0}' is not a whole number for '{1}'", text, name);
            return false;
        }

        private static bool IsYesNo(Parameter parameter)
        {
            try
            {
                return parameter.Definition.GetDataType() == SpecTypeId.Boolean.YesNo;
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            {
                return false;
            }
        }

        private static bool TryParseYesNo(string text, out bool value)
        {
            switch (text.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "y":
                case "نعم":
                    value = true;
                    return true;

                case "0":
                case "false":
                case "no":
                case "n":
                case "لا":
                    value = false;
                    return true;

                default:
                    value = false;
                    return false;
            }
        }
    }
}
