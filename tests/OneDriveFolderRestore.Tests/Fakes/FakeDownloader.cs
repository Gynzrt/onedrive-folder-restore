using OneDriveFolderRestore.Core.Cloud;
using OneDriveFolderRestore.Core.IO;

namespace OneDriveFolderRestore.Tests.Fakes;

/// <summary>Simulates OneDrive downloading a placeholder: clears the cloud attribute bits.</summary>
internal sealed class FakeDownloader(FakeFileSystem fs) : ICloudFileDownloader
{
    public List<string> Downloaded { get; } = [];

    public HashSet<string> FailFor { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> LeaveCloudOnly { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Download(string path, CancellationToken cancellationToken)
    {
        if (FailFor.Contains(path))
        {
            throw new CloudDownloadException("simulated: cloud provider not running", unchecked((int)0x8007016A));
        }

        Downloaded.Add(path);
        if (!LeaveCloudOnly.Contains(path))
        {
            var file = fs.Files[path];
            file.Attributes &= ~(CloudAttributes.RecallOnDataAccess | CloudAttributes.Offline | CloudAttributes.Unpinned);
        }
    }
}
