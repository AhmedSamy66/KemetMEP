namespace MepWizard.Core
{
    /// <summary>
    /// Normal = directions follow the element cross section.
    /// Drain (pipes only) = true horizontal (with slope) / true vertical directions.
    /// One mode is shared by every tool (the "Drain mode" switch in Settings).
    /// </summary>
    internal enum WizardMode { Normal, Drain }
}
