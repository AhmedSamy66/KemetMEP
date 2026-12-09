using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.Revit.DB;

namespace KemetKit
{
    /// <summary>
    /// The support families of the tab live inside the add-in DLL (Families\*.rfa, embedded by Directory.Build.targets), not in a shared
    /// folder where anyone could change them. Before every run the add-in loads its copy into the project: a missing family is added,
    /// an existing one with the same name is overwritten, so a family edited by hand goes back to the original and a newer family shipped
    /// with a new setup reaches old projects. The family is found by its name, which must stay the name of the .rfa file.
    /// The category is the one of the original family: a category changed in the project goes back on the next run.
    /// </summary>
    internal static class BuiltInFamilyLoader
    {
        /// <summary>Logical name prefix of the embedded families (set in Directory.Build.targets).</summary>
        public const string ResourcePrefix = "KemetFamilies.";
        private const string FileExtension = ".rfa";
        private const string TempFolderName = "KemetMEP";

        /// <summary>
        /// Loads (or reloads) the built-in family and returns its type, active and ready to place. Opens its own transaction, so call it
        /// outside any transaction (inside a TransactionGroup is fine).
        /// </summary>
        /// <param name="familyName">Family name = file name of the embedded .rfa without extension.</param>
        public static FamilySymbol LoadIntoProject(Document document, string familyName)
        {
            string filePath = ExtractToTempFile(familyName);
            try
            {
                using (Transaction transaction = new Transaction(document, "Load " + familyName))
                {
                    transaction.Start();
                    Family family;
                    document.LoadFamily(filePath, new OverwriteFamilyLoadOptions(), out family);

                    // LoadFamily gives no family back when the project copy is already the same: find it by its name then.
                    if (family == null) family = FindFamily(document, familyName);
                    if (family == null)
                        throw new UserFacingException("Revit could not load the built-in family \"" + familyName + "\" into the project.");

                    FamilySymbol symbol = family.GetFamilySymbolIds().Select(document.GetElement).OfType<FamilySymbol>().FirstOrDefault();
                    if (symbol == null)
                        throw new UserFacingException("The built-in family \"" + familyName + "\" has no type.");
                    if (!symbol.IsActive) symbol.Activate();

                    if (transaction.Commit() != TransactionStatus.Committed)
                        throw new UserFacingException("Revit rolled back the loading of the built-in family \"" + familyName + "\".");
                    return symbol;
                }
            }
            finally
            {
                TryDelete(filePath);
            }
        }

        /// <summary>The raw bytes of the embedded .rfa (also used for its preview picture); null when the DLL does not carry it.</summary>
        public static byte[] ReadEmbeddedFile(string familyName)
        {
            Assembly assembly = typeof(BuiltInFamilyLoader).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream(ResourcePrefix + familyName + FileExtension))
            {
                if (stream == null) return null;
                using (MemoryStream buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    return buffer.ToArray();
                }
            }
        }

        private static string ExtractToTempFile(string familyName)
        {
            byte[] content = ReadEmbeddedFile(familyName);
            if (content == null)
                throw new UserFacingException("The built-in family \"" + familyName + "\" is missing from the add-in. Reinstall Kemet MEP.");

            // The file name becomes the family name when Revit loads it, so it must be exactly the family name.
            string folder = Path.Combine(Path.GetTempPath(), TempFolderName, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string filePath = Path.Combine(folder, familyName + FileExtension);
            File.WriteAllBytes(filePath, content);
            return filePath;
        }

        private static Family FindFamily(Document document, string familyName)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(Family))
                .Cast<Family>()
                .FirstOrDefault(family => string.Equals(family.Name, familyName, StringComparison.OrdinalIgnoreCase));
        }

        private static void TryDelete(string filePath)
        {
            try
            {
                File.Delete(filePath);
                Directory.Delete(Path.GetDirectoryName(filePath));
            }
            catch (IOException) { }                 // a leftover temp file is harmless
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>The project copy is always replaced by the add-in's copy, type parameter values included.</summary>
        private sealed class OverwriteFamilyLoadOptions : IFamilyLoadOptions
        {
            public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
            {
                overwriteParameterValues = true;
                return true;
            }

            public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
            {
                source = FamilySource.Family;
                overwriteParameterValues = true;
                return true;
            }
        }
    }
}
