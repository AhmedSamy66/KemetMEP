namespace SprinklersCounter.Models
{
    /// <summary>
    /// The two ends of a pipe. The numeric values are the end indexes of the pipe's location curve
    /// (0 = start, 1 = end), so <c>curve.GetEndPoint((int)end)</c> returns that end.
    /// Counting goes away from the picked point through the chosen end.
    /// </summary>
    internal enum PipeEnd
    {
        Start = 0,
        End = 1
    }
}
