using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    /// <summary>
    /// A modal "preview while the mouse moves" interaction that starts after a click (choose a length, drag a handle, place
    /// a point...). While a session runs the engine routes keys and clicks to it: left click / Enter = confirm,
    /// right click / Esc = cancel, digits / Backspace = <see cref="OnInput"/>.
    /// </summary>
    internal interface IDc3DSession
    {
        /// <summary>Runs every idle. Returns true when the preview changed (the engine then redraws the view).</summary>
        bool Update(UIDocument uidoc, CameraSnapshot cam, double mx, double my, double w, double h, bool cursorInView);

        /// <summary>A typed character or Backspace (Confirm / Cancel are handled by the engine).</summary>
        void OnInput(InputEvt e);

        /// <summary>Big line of the cursor tooltip (for example "850 mm"), or null for no tooltip.</summary>
        string TooltipMain { get; }

        /// <summary>Small lines under it (hints, snap description), or null.</summary>
        string TooltipSub { get; }
    }
}
