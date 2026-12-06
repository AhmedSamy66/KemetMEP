using Kemet.Dc3D;
using SprinklersCounter.Models;

namespace SprinklersCounter.Dc3D
{
    /// <summary>The arrow under the mouse: which end of the pipe it points to.</summary>
    internal sealed class ArrowHit : Dc3DHit
    {
        public readonly PipeEnd End;

        public ArrowHit(PipeEnd end, ScreenShape shape)
            : base(shape)
        {
            End = end;
        }

        public override bool IsSameAs(Dc3DHit other)
        {
            ArrowHit hit = other as ArrowHit;
            return hit != null && hit.End == End;
        }

        public override string Note
        {
            get { return "Count the sprinklers in this direction"; }
        }
    }
}
