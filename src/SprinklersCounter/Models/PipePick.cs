using Autodesk.Revit.DB;

namespace SprinklersCounter.Models
{
    /// <summary>The pipe the user clicked and the point where it was clicked (null when Revit gave no point).</summary>
    internal sealed class PipePick
    {
        public PipePick(MEPCurve pipe, XYZ pickPoint)
        {
            Pipe = pipe;
            PickPoint = pickPoint;
        }

        public MEPCurve Pipe { get; private set; }

        public XYZ PickPoint { get; private set; }
    }
}
