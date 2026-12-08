using Autodesk.Revit.DB;

namespace KemetKit
{
    /// <summary>
    /// Tools that find things with rays (ReferenceIntersector) need a 3D view, and what is hidden in that view is not found.
    /// The one rule of the tab: the user's active view is used, and only that one - never another 3D view picked silently,
    /// because its hidden links or categories would quietly skip elements.
    /// </summary>
    internal static class ActiveView3DHelper
    {
        /// <param name="whatMustBeVisible">For the message, e.g. "the walls" or "the slabs".</param>
        /// <exception cref="UserFacingException">The active view is not a 3D view, is a template or is a perspective view.</exception>
        public static View3D GetActiveView3D(Document document, string whatMustBeVisible)
        {
            View3D view = document.ActiveView as View3D;
            if (view == null || view.IsTemplate || view.IsPerspective)
            {
                throw new UserFacingException("The active view is not a 3D view. Open a 3D view (not perspective) in which "
                    + whatMustBeVisible + " are visible, then try again.");
            }

            return view;
        }
    }
}
