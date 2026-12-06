using System;

namespace SprinklersCounter.Models
{
    /// <summary>
    /// A situation the user can fix (wrong view, hidden category, no connector...). The message is shown to the user as it is,
    /// so it is written for people, not for developers.
    /// </summary>
    internal sealed class UserMessageException : Exception
    {
        public UserMessageException(string message)
            : base(message)
        {
        }
    }
}
