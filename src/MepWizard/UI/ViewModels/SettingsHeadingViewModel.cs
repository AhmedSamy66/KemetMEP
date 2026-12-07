namespace MepWizard.UI.ViewModels
{
    /// <summary>A heading that starts a group of cards inside one page (Appearance: Gizmo, Branch, Size bar).</summary>
    internal sealed class SettingsHeadingViewModel
    {
        public SettingsHeadingViewModel(string text)
        {
            Text = text;
        }

        public string Text { get; }
    }
}
