using MepWizard.Config;

namespace MepWizard.Core
{
    /// <summary>MEP curve families supported by the wizard tools.</summary>
    internal enum MepKind { Pipe, Duct, Conduit, CableTray }

    /// <summary>
    /// Normal = directions follow the element cross section.
    /// Drain (pipes only) = true horizontal (with slope) / true vertical directions.
    /// One mode is shared by every tool (the "Drain mode" switch in Settings).
    /// </summary>
    internal enum WizardMode { Normal, Drain }

    internal enum InputKind { Char, Back, Confirm, Cancel, Tab }

    internal struct InputEvt
    {
        public InputKind Kind;
        public char Ch;
    }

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
