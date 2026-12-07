namespace MepWizard.UI.ViewModels
{
    /// <summary>Read-only row: a label and an explanation, no control (Info page).</summary>
    internal sealed class TextSettingViewModel : SettingRowViewModel
    {
        public TextSettingViewModel(string label, string hint)
            : base(label, hint)
        {
        }
    }
}
