using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    /// <summary>
    /// What the mouse is over / what was clicked. The base wraps a <see cref="ScreenShape"/>; a tool that needs more
    /// (a handle, a direction, a slope...) derives its own hit type and overrides <see cref="IsSameAs"/>.
    /// </summary>
    internal class Dc3DHit
    {
        public readonly ScreenShape Shape;
        public Dc3DHit(ScreenShape shape) { Shape = shape; }

        /// <summary>True when both hits are the same shape (hover change detection: a redraw is requested only when it changes).</summary>
        public virtual bool IsSameAs(Dc3DHit other) { return other != null && other.Shape == Shape; }

        /// <summary>Optional first line of the cursor tooltip while a session runs, or null.</summary>
        public virtual string Note { get { return null; } }
    }
}
