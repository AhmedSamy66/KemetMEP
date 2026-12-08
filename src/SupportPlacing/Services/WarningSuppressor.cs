using Autodesk.Revit.DB;

namespace SupportPlacing.Services
{
    /// <summary>
    /// Hides the one warning that placing a support normally raises: "instance is outside the face boundary"
    /// (the support's rod point lies just past the edge of the slab face). Any other warning - for example
    /// "identical instances in the same place" - is left for Revit to show, as in the old add-in.
    /// </summary>
    internal sealed class WarningSuppressor : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            foreach (FailureMessageAccessor failure in failuresAccessor.GetFailureMessages())
            {
                if (failure.GetSeverity() == FailureSeverity.Warning &&
                    failure.GetFailureDefinitionId() == BuiltInFailures.FamilyFailures.InstOutsideFaceBoundary)
                {
                    failuresAccessor.DeleteWarning(failure);
                }
            }
            return FailureProcessingResult.Continue;
        }
    }
}
