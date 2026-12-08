using System;

namespace KemetKit
{
    /// <summary>
    /// Something the user has to fix (no 3D view, nothing selected, wrong project...). Its message is shown as it is - inline in the
    /// window when there is one, otherwise in a TaskDialog - never as a crash. Any other exception is a bug or a Revit failure.
    /// </summary>
    internal sealed class UserFacingException : Exception
    {
        public UserFacingException(string message) : base(message)
        {
        }
    }
}
