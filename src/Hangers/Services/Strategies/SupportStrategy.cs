using System.Collections.Generic;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services.Strategies
{
    /// <summary>
    /// One strategy per kind of support. A strategy knows how to (1) work out the placement by casting
    /// rays at the slab and (2) create the family instance and fill in its parameters.
    /// </summary>
    internal abstract class SupportStrategy
    {
        protected Document Document { get; private set; }
        protected FamilySymbol Symbol { get; private set; }
        protected SlabProbeService SlabProbe { get; private set; }

        protected SupportStrategy(Document document, FamilySymbol symbol, SlabProbeService slabProbe)
        {
            Document = document;
            Symbol = symbol;
            SlabProbe = slabProbe;
        }

        public static SupportStrategy Create(SupportSettings settings, Document document, FamilySymbol symbol, SlabProbeService slabProbe)
        {
            switch (settings.Category)
            {
                case SupportCategory.Duct: return new RectangularSupportStrategy(document, symbol, slabProbe, true);
                case SupportCategory.CableTray: return new RectangularSupportStrategy(document, symbol, slabProbe, false);
                case SupportCategory.SinglePipe: return new SinglePipeSupportStrategy(document, symbol, slabProbe);
                default: return new DoublePipeSupportStrategy(document, symbol, slabProbe, settings.MaxSisterDistance);
            }
        }

        /// <summary>Casts the rays and returns the placement, or null with the reason in <paramref name="skip"/>.</summary>
        /// <param name="requireBothRods">
        /// True for a new support: both rods must find a slab or beam. False when Update checks an existing support, which may come
        /// from a version that hung the second rod in the air: it is kept rather than deleted with nothing in its place.
        /// </param>
        public abstract SupportPlacement PlanPlacement(SupportTarget target, XYZ basePoint, bool requireBothRods, out PlacementSkip skip);

        /// <summary>Creates the instance and sets its parameters. Must run inside an open transaction.</summary>
        public abstract FamilyInstance CreateSupport(SupportTarget target, SupportPlacement placement);

        /// <summary>The parameter values an existing support should have for this target (used by Update).</summary>
        /// <param name="placement">The placement planned for the support now (double pipes: its second pipe).</param>
        public abstract IList<KeyValuePair<string, double>> GetExpectedValues(SupportTarget target, SupportPlacement placement);

        /// <summary>How far (in plan) an existing support may be from the element axis and still count as in place.</summary>
        public virtual double GetPlanTolerance(SupportTarget target)
        {
            return SupportConstants.PlanPositionTolerance;
        }

        protected FamilyInstance PlaceInstance(SupportPlacement placement)
        {
            return Document.Create.NewFamilyInstance(placement.HostFace, placement.Location, placement.Direction, Symbol);
        }

        protected static KeyValuePair<string, double> Pair(string name, double value)
        {
            return new KeyValuePair<string, double>(name, value);
        }

        /// <summary>
        /// Two rays were cast, one on each side of the element. The support is hosted on the slab (or beam) that is
        /// furthest away and the other rod gets the difference - exactly as the old add-in did. When only one ray found
        /// something, the old add-in hung the other rod in the air; now that position is skipped (unless requireBothRods is false).
        /// </summary>
        protected static bool TryChooseHostSlab(SlabHit hit1, SlabHit hit2, bool requireBothRods, out SlabHit host,
                                                out double distance, out double rod1Reduction, out double rod2Reduction, out PlacementSkip skip)
        {
            skip = PlacementSkip.None;
            if (hit1 == null && hit2 == null) skip = PlacementSkip.NoSlab;
            else if (requireBothRods && (hit1 == null || hit2 == null)) skip = PlacementSkip.OneRodWithoutSlab;
            if (skip != PlacementSkip.None)
            {
                host = null;
                distance = rod1Reduction = rod2Reduction = 0.0;
                return false;
            }

            double distance1 = hit1 != null ? hit1.Distance : 0.0;
            double distance2 = hit2 != null ? hit2.Distance : 0.0;
            host = null;
            distance = 0.0;
            rod1Reduction = 0.0;
            rod2Reduction = 0.0;

            if (distance1 != 0.0 && distance1 >= distance2)
            {
                host = hit1;
                distance = distance1;
                rod2Reduction = distance2 == 0.0 ? 0.0 : distance1 - distance2;
                return true;
            }
            if (distance2 != 0.0 && distance2 > distance1)
            {
                host = hit2;
                distance = distance2;
                rod1Reduction = distance1 == 0.0 ? 0.0 : distance2 - distance1;
                return true;
            }
            skip = PlacementSkip.NoSlab;
            return false;
        }
    }
}
