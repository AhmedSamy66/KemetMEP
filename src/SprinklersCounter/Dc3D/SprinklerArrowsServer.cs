using System;
using Autodesk.Revit.DB;
using Kemet.Dc3D;

namespace SprinklersCounter.Dc3D
{
    /// <summary>
    /// Draws the two direction arrows of <see cref="SprinklerArrowsTool"/>. It only READS the tool (under Sync), takes the camera of this frame,
    /// sizes everything in pixels and returns a fresh batch; the base class draws and disposes it.
    /// </summary>
    internal sealed class SprinklerArrowsServer : Dc3DServerBase
    {
        // fixed GUID of THIS server: never change it and never reuse it in another add-in
        public static readonly Guid Id = new Guid("ded128fa-977c-4b60-a060-411604ef310d");

        private const double MinBoxMarginFt = 10.0;
        private const double BoxMarginFactor = 2.0;

        // colours: (dark background, light background) pairs; the hover colour is the same hue with more contrast
        private static ColorWithTransparency StartColor { get { return Dc3DTheme.Pick(Dc3DTheme.Rgb(255, 99, 99), Dc3DTheme.Rgb(204, 34, 34)); } }
        private static ColorWithTransparency StartHoverColor { get { return Dc3DTheme.Highlighted(255, 99, 99); } }
        private static ColorWithTransparency EndColor { get { return Dc3DTheme.Pick(Dc3DTheme.Rgb(79, 170, 255), Dc3DTheme.Rgb(0, 95, 204)); } }
        private static ColorWithTransparency EndHoverColor { get { return Dc3DTheme.Highlighted(79, 170, 255); } }
        private static ColorWithTransparency AnchorColor { get { return Dc3DTheme.Pick(Dc3DTheme.Rgb(210, 210, 210), Dc3DTheme.Rgb(70, 70, 70)); } }

        // written by the render, read by GetBoundingBox: how far the arrows reach in feet at the current zoom
        private double _reachFt = MinBoxMarginFt;

        protected override Guid ServerId { get { return Id; } }
        protected override string ServerName { get { return "Kemet - Sprinklers counter direction arrows"; } }
        protected override string ServerDescription { get { return "Two arrows beside a pipe: the user clicks one to count the sprinklers in that direction."; } }
        protected override Dc3DTool Tool { get { return SprinklerArrowsTool.Instance; } }

        /// <summary>The arrows belong to the view where the pipe was picked.</summary>
        protected override bool SupportsView(View view)
        {
            if (!base.SupportsView(view)) return false;

            PipeArrowsState state = SprinklerArrowsTool.Instance.CurrentState;
            return state != null && state.ViewId == view.Id;
        }

        public override Outline GetBoundingBox(View view)
        {
            PipeArrowsState state = SprinklerArrowsTool.Instance.CurrentState;
            if (state == null) return EmptyBox();

            double margin = Math.Max(MinBoxMarginFt, BoxMarginFactor * _reachFt);   // pixel-sized shapes grow in feet when zooming out
            return new OutlineBuilder().Grow(state.Anchor, margin).ToOutline();
        }

        protected override DrawBatch BuildFrame(View view)
        {
            SprinklerArrowsTool tool = SprinklerArrowsTool.Instance;
            PipeArrowsState state = tool.CurrentState;               // copied under Sync
            if (state == null) return null;

            CameraSnapshot cam = BeginFrame(view);                   // also stores the camera for hover; null = transitional frame
            if (cam == null) return null;

            ArrowLayout layout = ArrowLayout.Compute(cam, state);
            if (layout == null) return null;

            _reachFt = (ArrowLayout.GapPx + ArrowLayout.LengthPx + ArrowLayout.SideMarginPx) * layout.WorldPerPixel;

            ArrowHit hover = tool.Hover as ArrowHit;
            bool startHot = hover != null && hover.End == Models.PipeEnd.Start;
            bool endHot = hover != null && hover.End == Models.PipeEnd.End;

            var batch = new DrawBatch();
            double wpp = layout.WorldPerPixel;

            batch.Diamond(layout.Anchor, cam, ArrowLayout.AnchorMarkerPx * wpp, AnchorColor);
            DrawArrow(batch, cam, layout.StartTail, layout.StartTip, wpp, startHot, startHot ? StartHoverColor : StartColor);
            DrawArrow(batch, cam, layout.EndTail, layout.EndTip, wpp, endHot, endHot ? EndHoverColor : EndColor);
            return batch;
        }

        private static void DrawArrow(DrawBatch batch, CameraSnapshot cam, XYZ tail, XYZ tip, double wpp, bool hot, ColorWithTransparency color)
        {
            double grow = hot ? ArrowLayout.HoverGrow : 1.0;
            batch.Arrow(tail, tip, cam,
                ArrowLayout.ShaftHalfPx * grow * wpp,
                ArrowLayout.HeadLengthPx * grow * wpp,
                ArrowLayout.HeadHalfPx * grow * wpp,
                color);
        }
    }
}
