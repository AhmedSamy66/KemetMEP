using System;

namespace SupportPlacing.Helpers
{
    /// <summary>An error that is shown to the user as a plain message (not as a crash).</summary>
    internal sealed class UserFacingException : Exception
    {
        public UserFacingException(string message) : base(message)
        {
        }
    }
}
