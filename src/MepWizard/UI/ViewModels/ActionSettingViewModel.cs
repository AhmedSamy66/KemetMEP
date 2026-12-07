using System.Windows.Input;

namespace MepWizard.UI.ViewModels
{
    /// <summary>Row with a text button on the right (for example "Open folder").</summary>
    internal sealed class ActionSettingViewModel : SettingRowViewModel
    {
        public ActionSettingViewModel(string label, string hint, string buttonText, ICommand command)
            : base(label, hint)
        {
            ButtonText = buttonText;
            Command = command;
        }

        public string ButtonText { get; }

        public ICommand Command { get; }
    }
}
