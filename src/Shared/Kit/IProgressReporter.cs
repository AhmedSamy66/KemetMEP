namespace KemetKit
{
    /// <summary>Lets a long run show its progress and be cancelled, without knowing about any window.</summary>
    internal interface IProgressReporter
    {
        /// <summary>The user asked to stop: the run should finish the current item and stop (what is done is kept).</summary>
        bool IsCancelled { get; }

        void Report(int done, int total, string text);
    }
}
