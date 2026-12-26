using System;

/// <summary>A save file that cannot be read: damaged, edited, or from an unknown version.</summary>
public class SaveFormatException : Exception
{
    public SaveFormatException(string message) : base(message) { }
    public SaveFormatException(string message, Exception inner) : base(message, inner) { }
}
