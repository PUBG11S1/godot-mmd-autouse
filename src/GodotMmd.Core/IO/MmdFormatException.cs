namespace GodotMmd.Core.IO;

public sealed class MmdFormatException : IOException
{
    public MmdFormatException(string message) : base(message) { }

    public MmdFormatException(string message, Exception innerException)
        : base(message, innerException) { }
}
