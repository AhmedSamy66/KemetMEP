using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    internal struct InputEvt
    {
        public InputKind Kind;
        public char Ch;
    }
}
