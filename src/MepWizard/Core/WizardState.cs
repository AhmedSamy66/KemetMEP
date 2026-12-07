using MepWizard.Config;

namespace MepWizard.Core
{
    /// <summary>State that is shared between all tools.</summary>
    internal static class WizardState
    {
        /// <summary>The "Drain mode" switch in Settings > General (saved with the settings, shared by every tool).</summary>
        public static WizardMode Mode
        {
            get { return WizardConfig.General.DrainMode ? WizardMode.Drain : WizardMode.Normal; }
        }
    }
}
