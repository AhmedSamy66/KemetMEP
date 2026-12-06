using System.Collections.Generic;

namespace MEPPanel.Modules
{
    /// <summary>
    /// Stand-alone add-ins that need to start with Revit (as opposed to the on-demand commands of
    /// <see cref="Ribbon.ButtonCatalog"/>). Each one gets a ribbon panel of the "Kemet MEP" tab from the host.
    /// Order = start order = order of their panels after the four host panels.
    /// </summary>
    internal static class StartupModuleCatalog
    {
        public static IReadOnlyList<StartupModuleDef> All { get; } = new List<StartupModuleDef>
        {
            // Branch + Gizmo tools, panel "MEP Wizard"
            new StartupModuleDef("MEP Wizard", "MepWizard", "MepWizard.App", "MEP Wizard"),
            new StartupModuleDef("Sprinklers Counter", "SprinklersCounter", "SprinklersCounter.App", "Sprinklers Counter"),
        };
    }
}
