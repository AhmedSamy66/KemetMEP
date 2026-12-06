namespace MEPPanel.Modules
{
    /// <summary>
    /// A stand-alone add-in that must run code when Revit starts (events, Idling, DirectContext3D servers, its own ribbon panel).
    /// It has no .addin file: the host loads its DLL and calls its <c>IExternalApplication</c> class.
    /// </summary>
    internal sealed class StartupModuleDef
    {
        public StartupModuleDef(string displayName, string assemblyName, string className, string panelTitle)
        {
            DisplayName = displayName;
            Dll = assemblyName + ".dll";
            ClassName = className;
            PanelTitle = panelTitle;
        }

        /// <summary>Name used in the log.</summary>
        public string DisplayName { get; }

        /// <summary>DLL file name, e.g. "MepWizard.dll".</summary>
        public string Dll { get; }

        /// <summary>Full name of the class that implements IExternalApplication, e.g. "MepWizard.App".</summary>
        public string ClassName { get; }

        /// <summary>
        /// Title of the ribbon panel the module gets in the "Kemet MEP" tab. The host owns the tab and panel names:
        /// it creates the panel and hands it to the module's <c>SetRibbonPanel(RibbonPanel)</c> method before OnStartup.
        /// </summary>
        public string PanelTitle { get; }
    }
}
