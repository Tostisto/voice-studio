namespace VoiceStudio.Domain.Cloning;

public sealed class CloningException : Exception
{
    public CloningException()
    {
    }

    public CloningException(string message)
        : base(message)
    {
    }

    public CloningException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
