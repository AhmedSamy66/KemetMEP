using Autodesk.Revit.DB;

namespace Cantilever.Models
{
    /// <summary>What the window asks the run handler to do, with the values of the dialog at that moment.</summary>
    public sealed class RunRequest
    {
        public RunRequest(RunMode mode, CantileverSettings settings, WallTarget pickedWall, ElementId pickedElementId)
        {
            Mode = mode;
            Settings = settings;
            PickedWall = pickedWall;
            PickedElementId = pickedElementId;
        }

        public RunMode Mode { get; private set; }
        public CantileverSettings Settings { get; private set; }

        /// <summary>Only for <see cref="RunMode.PickedWallAndElement"/>.</summary>
        public WallTarget PickedWall { get; private set; }

        /// <summary>Only for <see cref="RunMode.PickedWallAndElement"/>.</summary>
        public ElementId PickedElementId { get; private set; }
    }
}
