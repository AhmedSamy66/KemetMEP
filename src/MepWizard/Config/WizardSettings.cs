namespace MepWizard.Config
{
    /// <summary>Everything that is persisted to %APPDATA%\MepWizard\settings.xml.</summary>
    public sealed class WizardSettings
    {
        public int Version { get; set; } = 1;
        public GeneralSettings General { get; set; } = new GeneralSettings();
        public GizmoSettings Gizmo { get; set; } = new GizmoSettings();
        public BranchSettings Branch { get; set; } = new BranchSettings();
    }
}
