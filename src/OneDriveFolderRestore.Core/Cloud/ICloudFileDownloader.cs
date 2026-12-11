namespace OneDriveFolderRestore.Core.Cloud;

/// <summary>Makes the content of a cloud-only placeholder available on the local disk.</summary>
public interface ICloudFileDownloader
{
    /// <summary>Blocks until the whole file is local. Throws <see cref="CloudDownloadException"/> on failure.</summary>
    void Download(string path, CancellationToken cancellationToken);
}

public sealed class CloudDownloadException : IOException
{
    public CloudDownloadException()
    {
    }

    public CloudDownloadException(string message)
        : base(message)
    {
    }

    public CloudDownloadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CloudDownloadException(string message, int hresult)
        : base(message, hresult)
    {
    }
}
