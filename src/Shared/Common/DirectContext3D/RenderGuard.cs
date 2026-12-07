using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    /// <summary>Counts skipped frames so a camera that never becomes consistent is accepted after a few retries.</summary>
    internal sealed class RenderGuard
    {
        public int RenderCount, RetryCount;
        public void Reset() { RenderCount = 0; RetryCount = 0; }
    }
}
