using System.Collections.Generic;

namespace MEPPanel.Modules
{
    /// <summary>
    /// Stand-alone add-ins that need to start with Revit (as opposed to the on-demand commands of
    /// <see cref="Ribbon.ButtonCatalog"/>). Each one gets a ribbon panel of the "Kemet MEP" tab from the host.
    /// Order = start order. A panel title that is not one of the host's panels becomes a new panel after the four host panels;
    /// the title of a host panel (e.g. Calculate) puts the module's buttons into that panel, after the host's own buttons.
    /// </summary>
    internal static class StartupModuleCatalog
    {
        public static IReadOnlyList<StartupModuleDef> All { get; } = new List<StartupModuleDef>
        {
            // Branch + Gizmo tools, panel "MEP Wizard"
            new StartupModuleDef("MEP Wizard", "MepWizard", "MepWizard.App", "MEP Wizard"),
            // Count Sprinklers button, in the host's Calculate panel (next to Duct Weight and BOQ)
            new StartupModuleDef("Sprinklers Counter", "SprinklersCounter", "SprinklersCounter.App", nameof(Ribbon.PanelId.Calculate)),
        };
    }
}
