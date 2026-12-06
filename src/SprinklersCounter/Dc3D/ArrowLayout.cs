using Autodesk.Revit.DB;
using Kemet.Dc3D;

namespace SprinklersCounter.Dc3D
{
    /// <summary>
    /// Where the two direction arrows are for ONE camera. The arrows keep a constant size on screen (pixels), so their size in feet depends on
    /// the zoom: the server (to draw) and the tool (to hit-test) both call <see cref="Compute"/> with the camera of the frame, and so always agree.
    /// The arrows float beside the pipe, in the plane of the view, one pointing toward each end of the pipe.
    /// </summary>
    internal sealed class ArrowLayout
    {
        // all sizes are screen pixels
        public const double GapPx = 14.0;          // free space between the two arrow tails
        public const double LengthPx = 72.0;       // arrow length
        public const double SideMarginPx = 16.0;   // distance from the pipe wall to the arrow axis
        public const double ShaftHalfPx = 2.5;
        public const double HeadLengthPx = 18.0;
        public const double HeadHalfPx = 9.0;
        public const double HoverGrow = 1.4;       // hovered arrow: thicker and bigger head, same axis (so the hit area does not move)
        public const double PickRadiusPx = 14.0;
        public const double AnchorMarkerPx = 4.0;

        public XYZ Anchor;
        public XYZ StartTail, StartTip, EndTail, EndTip;
        public double WorldPerPixel;

        /// <summary>Null when the arrows cannot be placed for this camera (anchor behind the camera, pipe pointing straight at the camera).</summary>
        public static ArrowLayout Compute(CameraSnapshot cam, PipeArrowsState state)
        {
            double wpp = cam.WorldPerPixel(state.Anchor);
            if (!(wpp > 0) || double.IsInfinity(wpp)) return null;

            XYZ side = cam.Forward.CrossProduct(state.Tangent);
            if (side.GetLength() < 1e-6) return null;
            side = side.Normalize();

            XYZ centre = state.Anchor + side * (state.PipeRadius + SideMarginPx * wpp);
            XYZ along = state.Tangent;

            return new ArrowLayout
            {
                Anchor = state.Anchor,
                WorldPerPixel = wpp,
                StartTail = centre - along * (GapPx * wpp),
                StartTip = centre - along * ((GapPx + LengthPx) * wpp),
                EndTail = centre + along * (GapPx * wpp),
                EndTip = centre + along * ((GapPx + LengthPx) * wpp)
            };
        }
    }
}
