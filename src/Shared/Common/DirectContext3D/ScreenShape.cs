using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
    /// <summary>
    /// A shape that can be hovered / clicked. It is NOT what gets drawn: the server draws whatever it wants; the tool keeps a
    /// parallel list of ScreenShapes (same geometry) and asks them how far the mouse is, in PIXELS. Testing in screen space
    /// makes hover feel the same at every zoom level and in perspective views.
    /// </summary>
    internal abstract class ScreenShape
    {
        /// <summary>Whatever the tool needs to know about the shape (an id, a model object, a spoke...).</summary>
        public object Tag;

        /// <summary>Higher wins when several shapes are inside the pick radius (handles over lines, say).</summary>
        public int Priority;

        /// <summary>Own pick radius in pixels; 0 = use <see cref="Dc3DOptions.PickRadiusPx"/>.</summary>
        public double RadiusPx;

        /// <summary>
        /// Distance in pixels from the mouse to the shape (0 when inside a filled shape). Return
        /// <see cref="double.PositiveInfinity"/> when the shape cannot be tested (behind the camera). depth = distance of the
        /// nearest point along the view direction, used to prefer the closer shape when two overlap.
        /// </summary>
        public abstract double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth);
    }
}
