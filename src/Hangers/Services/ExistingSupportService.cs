using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Hangers.Helpers;

namespace Hangers.Services
{
    /// <summary>Finds the supports already in the project, grouped by the element they belong to (their "Element Id" parameter).</summary>
    internal static class ExistingSupportService
    {
        /// <summary>
        /// The supports of any of these families (all the families of a category), by element. Old Update looked at the chosen
        /// family only, so a pipe whose supports were of another family looked bare and got a second set.
        /// </summary>
        public static Dictionary<int, List<FamilyInstance>> ByFamilies(Document document, IEnumerable<string> familyNames)
        {
            HashSet<string> names = new HashSet<string>(familyNames);
            return GroupByElement(new FilteredElementCollector(document)
                .OfClass(typeof(FamilyInstance))
                .OfType<FamilyInstance>()
                .Where(instance => instance.Symbol != null && names.Contains(instance.Symbol.FamilyName)));
        }

        private static Dictionary<int, List<FamilyInstance>> GroupByElement(IEnumerable<FamilyInstance> supports)
        {
            Dictionary<int, List<FamilyInstance>> supportsByElement = new Dictionary<int, List<FamilyInstance>>();
            foreach (FamilyInstance support in supports)
            {
                Parameter idParameter = support.LookupParameter(SupportParameterNames.SourceElementId);
                if (idParameter == null || idParameter.StorageType != StorageType.Integer) continue;

                int elementId = idParameter.AsInteger();
                List<FamilyInstance> list;
                if (!supportsByElement.TryGetValue(elementId, out list))
                {
                    list = new List<FamilyInstance>();
                    supportsByElement[elementId] = list;
                }
                list.Add(support);
            }
            return supportsByElement;
        }
    }
}
