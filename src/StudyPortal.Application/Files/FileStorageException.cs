namespace StudyPortal.Application.Files;

/// <summary>The store couldn't be reached or refused the request. The message is safe to show.</summary>
public sealed class FileStorageException : Exception
{
    public FileStorageException()
    {
    }

    public FileStorageException(string message)
        : base(message)
    {
    }

    public FileStorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}