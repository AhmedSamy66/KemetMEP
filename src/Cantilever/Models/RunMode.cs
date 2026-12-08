namespace Cantilever.Models
{
    /// <summary>The two ways of the old add-in, chosen next to the Place button.</summary>
    public enum RunMode
    {
        /// <summary>Every selected duct / pipe / cable tray, each support on the nearest wall beside it (old "Support Selected Elements by Cantilever").</summary>
        SelectedElements,

        /// <summary>One picked element, every support on one picked wall (old "Select Wall" + "Select Element" + "Start").</summary>
        PickedWallAndElement
    }
}
