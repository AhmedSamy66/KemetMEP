namespace SupportPlacing.Services
{
    /// <summary>Lets a long run show its progress and be cancelled, without knowing about any window.</summary>
    internal interface IProgressReporter
    {
        bool IsCancelled { get; }

        void Report(int done, int total, string text);
    }
}
