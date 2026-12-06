using System;

namespace FillParameters.Models
{
    /// <summary>An expected, user-facing failure (missing input, link not loaded, bad CSV...). The message is shown as is.</summary>
    internal sealed class FillParametersException : Exception
    {
        public FillParametersException(string message)
            : base(message)
        {
        }
    }
}
