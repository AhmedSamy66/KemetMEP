namespace Hangers.Models
{
    /// <summary>Why no support could be planned at a position (each reason has its own line in the result).</summary>
    internal enum PlacementSkip
    {
        None = 0,
        /// <summary>No slab or beam above the position.</summary>
        NoSlab,
        /// <summary>Two rods, but only one of them has a slab or beam above (edge of a slab, an opening).</summary>
        OneRodWithoutSlab,
        /// <summary>Double pipes: no second pipe beside the first one at this position.</summary>
        NoSister
    }
}
