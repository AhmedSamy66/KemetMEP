using Autodesk.Revit.DB;

namespace SprinklersCounter.Dc3D
{
    /// <summary>
    /// What the direction arrows are attached to: one pipe, one point on it and the way the pipe runs there. Immutable: the tool replaces
    /// the whole object under its lock, so the render thread can read it without being disturbed.
    /// </summary>
    internal sealed class PipeArrowsState
    {
        private PipeArrowsState(ElementId pipeId, ElementId viewId, double anchorParameter, XYZ anchor, XYZ tangent, double pipeRadius)
        {
            PipeId = pipeId;
            ViewId = viewId;
            AnchorParameter = anchorParameter;
            Anchor = anchor;
            Tangent = tangent;
            PipeRadius = pipeRadius;
        }

        public ElementId PipeId { get; private set; }

        /// <summary>The view the arrows belong to: they are drawn and can be clicked only there.</summary>
        public ElementId ViewId { get; private set; }

        /// <summary>Position of the anchor on the pipe's location curve, 0 = start, 1 = end.</summary>
        public double AnchorParameter { get; private set; }

        public XYZ Anchor { get; private set; }

        /// <summary>Unit vector along the pipe at the anchor, from the pipe's start toward its end.</summary>
        public XYZ Tangent { get; private set; }

        /// <summary>Outer radius of the pipe in feet (the arrows float beside the pipe wall).</summary>
        public double PipeRadius { get; private set; }

        public static PipeArrowsState Create(MEPCurve pipe, ElementId viewId, double anchorParameter)
        {
            Curve curve = ((LocationCurve)pipe.Location).Curve;
            XYZ anchor = curve.Evaluate(anchorParameter, true);
            XYZ tangent = curve.ComputeDerivatives(anchorParameter, true).BasisX.Normalize();
            return new PipeArrowsState(pipe.Id, viewId, anchorParameter, anchor, tangent, Helpers.PipeNetworkHelper.GetPipeRadius(pipe));
        }

        /// <summary>The same arrows after the model changed (the pipe moved or was resized), or null when the pipe is gone.</summary>
        public PipeArrowsState Refresh(Document document)
        {
            MEPCurve pipe = document.GetElement(PipeId) as MEPCurve;
            if (pipe == null || !pipe.IsValidObject || !(pipe.Location is LocationCurve)) return null;
            return Create(pipe, ViewId, AnchorParameter);
        }
    }
}
