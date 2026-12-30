using System.Collections.Generic;

namespace NzbDrone.Core.Download
{
    // GetItems only returns the downloads in Sonarr's own category. A client that implements this can also
    // list what other apps are downloading, so files that belong to them can be recognised.
    public interface IListAllDownloads
    {
        List<ListedDownload> GetAllDownloads();
        List<string> GetDownloadFilePaths(string downloadId);

        // Local path of the folder downloads are in until they're finished, null when there is none
        string GetIncompleteFolder();
    }

    public class ListedDownload
    {
        public string DownloadId { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public bool IsSonarrCategory { get; set; }
        public bool IsImportedCategory { get; set; }
        public bool IsFinished { get; set; }
        public bool IsSeeding { get; set; }
        public double? Ratio { get; set; }

        // Local paths of the folder or files that hold the download
        public List<string> Paths { get; set; } = new();
    }
}
