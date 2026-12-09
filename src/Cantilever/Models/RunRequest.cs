namespace Cantilever.Models
{
    /// <summary>What the window asks the run handler to do, with the values of the dialog at that moment.</summary>
    public sealed class RunRequest
    {
        public RunRequest(CantileverSettings settings)
        {
            Settings = settings;
        }

        public CantileverSettings Settings { get; private set; }
    }
}
