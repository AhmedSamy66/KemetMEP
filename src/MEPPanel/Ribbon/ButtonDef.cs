using System.Collections.Generic;

namespace MEPPanel.Ribbon
{
    internal sealed class ButtonDef
    {
        /// <summary>
        /// Revit's internal id of the ribbon item. Keyboard shortcuts, Quick Access Toolbar entries and
        /// some of the stand-alone add-ins identify the button by it, so never change an existing one.
        /// </summary>
        public string Name { get; set; }

        public PanelId Panel { get; set; }

        /// <summary>Button caption; "\n" makes a two-line caption.</summary>
        public string Text { get; set; }

        /// <summary>DLL file name, e.g. "DuctWeight.dll".</summary>
        public string Dll { get; set; }

        /// <summary>Full class name of the IExternalCommand inside that DLL.</summary>
        public string ClassName { get; set; }

        /// <summary>
        /// What the command does, shown when the mouse rests on the button (one or two sentences, how to start it).
        /// Every add-in brought into the repo gets one; without it the caption is shown.
        /// </summary>
        public string ToolTip { get; set; }

        /// <summary>PNG file name in the Resources folder.</summary>
        public string Icon { get; set; }

        /// <summary>Optional IExternalCommandAvailability class (full name, same DLL).</summary>
        public string AvailabilityClass { get; set; }

        public bool StartsDisabled { get; set; }
        public bool SeparatorAfter { get; set; }

        /// <summary>The command opens many models unattended, so the OpenGuard must be on.</summary>
        public bool NeedsOpenGuard { get; set; }

        /// <summary>When not empty this item is a pulldown and the children are its commands.</summary>
        public List<ButtonDef> Children { get; } = new List<ButtonDef>();

        public bool IsPulldown
        {
            get { return Children.Count > 0; }
        }

        public ButtonDef Available(string availabilityClass)
        {
            AvailabilityClass = availabilityClass;
            return this;
        }

        public ButtonDef Tip(string toolTip)
        {
            ToolTip = toolTip;
            return this;
        }

        public ButtonDef Disabled()
        {
            StartsDisabled = true;
            return this;
        }

        public ButtonDef SeparatorBelow()
        {
            SeparatorAfter = true;
            return this;
        }

        public ButtonDef OpenGuard()
        {
            NeedsOpenGuard = true;
            return this;
        }
    }
}
