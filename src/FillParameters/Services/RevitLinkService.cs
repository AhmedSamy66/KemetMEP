using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using FillParameters.Helpers;

namespace FillParameters.Services
{
    /// <summary>
    /// Lists the loaded Revit links of a project. A link is shown by its type name (the file name);
    /// when the same link type is placed more than once the instance id is appended to tell them apart.
    /// The window only stores this display text, so it keeps working after the active document changes.
    /// </summary>
    internal static class RevitLinkService
    {
        private sealed class LinkEntry
        {
            public string DisplayName;
            public RevitLinkInstance Instance;
        }

        public static IList<string> GetLoadedLinkNames(Document hostDocument)
        {
            return CollectLoadedLinks(hostDocument).Select(entry => entry.DisplayName).ToList();
        }

        /// <summary>The loaded link instance with this display name, or null (not found / unloaded).</summary>
        public static RevitLinkInstance FindLoadedLink(Document hostDocument, string displayName)
        {
            LinkEntry entry = CollectLoadedLinks(hostDocument)
                .FirstOrDefault(candidate => string.Equals(candidate.DisplayName, displayName, StringComparison.Ordinal));
            return entry == null ? null : entry.Instance;
        }

        private static List<LinkEntry> CollectLoadedLinks(Document hostDocument)
        {
            List<RevitLinkInstance> loadedLinks = new FilteredElementCollector(hostDocument)
                .OfClass(typeof(RevitLinkInstance))
                .Cast<RevitLinkInstance>()
                .Where(link => link.GetLinkDocument() != null)
                .ToList();

            Dictionary<string, int> countByTypeName = loadedLinks
                .GroupBy(link => GetTypeName(hostDocument, link))
                .ToDictionary(group => group.Key, group => group.Count());

            return loadedLinks
                .Select(link =>
                {
                    string typeName = GetTypeName(hostDocument, link);
                    string displayName = countByTypeName[typeName] > 1
                        ? string.Format("{0} [{1}]", typeName, link.Id.GetIdValue())
                        : typeName;
                    return new LinkEntry { DisplayName = displayName, Instance = link };
                })
                .OrderBy(entry => entry.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static string GetTypeName(Document hostDocument, RevitLinkInstance link)
        {
            Element linkType = hostDocument.GetElement(link.GetTypeId());
            return linkType != null ? linkType.Name : link.Name;
        }
    }
}
