using System.Collections.Generic;
using KemetKit;

namespace Cantilever.Helpers
{
    /// <summary>
    /// The families that ship inside Cantilever.dll (Families\*.rfa). Names must stay the file names: the add-in finds the family in the
    /// project by it, and old projects that already hold the family under this name get it updated instead of a second copy.
    /// </summary>
    internal static class CantileverFamilies
    {
        public const string Cantilever = "Cantilever";

        /// <summary>What the window offers, in this order.</summary>
        public static IList<BuiltInFamily> CreateList()
        {
            return new List<BuiltInFamily> { new BuiltInFamily(Cantilever) };
        }
    }
}
