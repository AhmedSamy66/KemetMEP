using System.Collections.Generic;
using System.Linq;
using Hangers.Models;
using KemetKit;

namespace Hangers.Helpers
{
    /// <summary>
    /// The families that ship inside Hangers.dll (Families\*.rfa) and the categories each one is made for. Names must stay the file
    /// names: the add-in finds the family in the project by it, and old projects that already hold the family under this name get it
    /// updated instead of a second copy.
    /// </summary>
    internal static class HangersFamilies
    {
        public const string UnistrutChannel = "Hanger Unistrut Channel";
        public const string ChilledSupport = "Chilled Support";
        public const string ClevisClamp = "Clevis Clamp";
        public const string DoubleBoltSingleRod = "Double Bolt Single Rod";
        public const string DoubleBoltSingleRodBasePlate = "Double Bolt Single Rod & Base Plate";

        /// <summary>Every built-in family once, with its picture (read once when the window opens).</summary>
        public static IList<BuiltInFamily> CreateAll()
        {
            return new[] { UnistrutChannel, ChilledSupport, ClevisClamp, DoubleBoltSingleRod, DoubleBoltSingleRodBasePlate }
                .Select(name => new BuiltInFamily(name))
                .ToList();
        }

        /// <summary>The families the window offers for a category, in this order (the first is the default).</summary>
        public static IList<BuiltInFamily> ForCategory(IList<BuiltInFamily> all, SupportCategory category)
        {
            string[] names = NamesFor(category);
            return names.Select(name => all.First(family => family.Name == name)).ToList();
        }

        /// <summary>Names of the families made for a category (the window's list, and what Create checks for existing supports).</summary>
        public static string[] NamesFor(SupportCategory category)
        {
            switch (category)
            {
                case SupportCategory.SinglePipe: return new[] { ClevisClamp, DoubleBoltSingleRod, DoubleBoltSingleRodBasePlate };
                case SupportCategory.DoublePipe: return new[] { ChilledSupport };
                default: return new[] { UnistrutChannel };   // ducts and cable trays
            }
        }
    }
}
