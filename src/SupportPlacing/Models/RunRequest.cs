namespace SupportPlacing.Models
{
    /// <summary>What the window asks the run handler to do: Create or Update, with the values of the dialog at that moment.</summary>
    internal sealed class RunRequest
    {
        public RunRequest(RunMode mode, SupportSettings settings)
        {
            Mode = mode;
            Settings = settings;
        }

        public RunMode Mode { get; private set; }
        public SupportSettings Settings { get; private set; }
    }
}
