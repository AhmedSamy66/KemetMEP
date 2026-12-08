using Autodesk.Revit.DB;
using FillParameters.Models;
using KemetKit;

namespace FillParameters.Helpers
{
    internal static class TransactionStatusExtensions
    {
        /// <summary>
        /// Commit() and Assimilate() report a failure through their result, not through an exception: Revit can roll the change back
        /// when it cannot resolve an error. Without this check the report would say "updated" for a change that was not kept.
        /// </summary>
        public static void ThrowIfNotCommitted(this TransactionStatus status)
        {
            if (status != TransactionStatus.Committed)
            {
                throw new UserFacingException("Revit could not complete the change and rolled it back, so nothing was written to the model.");
            }
        }
    }
}
