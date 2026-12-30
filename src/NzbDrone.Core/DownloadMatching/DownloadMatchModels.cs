using System;
using System.Collections.Generic;
using NzbDrone.Common.Disk;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.History;
using NzbDrone.Core.MediaFiles.EpisodeImport.Manual;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.DownloadMatching
{
    // What the last check of the downloads folder found for an episode without a file
    public enum DownloadMatchState
    {
        // One file, and nothing is stopping it from being imported
        Ready,

        // There are files, but it's not certain that they are this episode
        Possible,

        // The file or release is there, but it can't be imported the way it is
        Blocked,
        InProgress,
        InLibrary,
        NotFound
    }

    public enum DownloadMatchConfidence
    {
        // The download client or the release name ties the file to what was grabbed for the episode
        Certain,

        // Only the file name says so, or it's not certain that the file is complete
        Likely,

        // Something contradicts the match, or more than one file fits
        Uncertain
    }

    public class DownloadMatchFile
    {
        public string Path { get; set; }

        // Relative to the downloads folder
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public FileIdentity Identity { get; set; }
        public Series Series { get; set; }
        public List<int> EpisodeIds { get; set; } = new();
        public DownloadMatchState State { get; set; }
        public DownloadMatchConfidence Confidence { get; set; }

        // Why the file is thought to be the episode
        public string Evidence { get; set; }

        // Why that could be wrong
        public List<string> Cautions { get; set; } = new();

        // Why it can't be imported the way it is
        public List<string> Rejections { get; set; } = new();
        public string LibraryPath { get; set; }

        // Null when nothing was grabbed that this file belongs to
        public EpisodeHistory Grab { get; set; }
        public CleanupDownload Download { get; set; }

        public void Doubt(DownloadMatchConfidence confidence, string caution)
        {
            Confidence = Confidence > confidence ? Confidence : confidence;
            Cautions.Add(caution);
        }
    }

    public class EpisodeDownloadMatch
    {
        public int EpisodeId { get; set; }
        public int SeriesId { get; set; }
        public DownloadMatchState State { get; set; }
        public List<DownloadMatchFile> Files { get; set; } = new();

        // Set when there is something to say that isn't about one of the files
        public string Message { get; set; }
    }

    public enum DownloadsFolderProblem
    {
        NoClient,
        ClientUnavailable,
        NotReadable,
        Empty,
        Other
    }

    public class DownloadsFolderStatus
    {
        public string Path { get; set; }

        // Null when the folder can be read
        public DownloadsFolderProblem? Problem { get; set; }
        public string Message { get; set; }
    }

    public class DownloadMatchScan
    {
        public DateTime ScannedAt { get; set; }
        public string DownloadsFolder { get; set; }

        // Parts that couldn't be read. "Not found" doesn't include those.
        public List<string> Problems { get; set; } = new();
        public IReadOnlyDictionary<int, EpisodeDownloadMatch> Matches { get; set; } = new Dictionary<int, EpisodeDownloadMatch>();
    }

    public class DownloadMatchStatus
    {
        public bool IsScanning { get; set; }
        public CleanupProgress Progress { get; set; }

        // Why the last check didn't happen
        public DownloadsFolderStatus Failure { get; set; }

        // Null when nothing was checked since startup
        public DownloadMatchScan Scan { get; set; }
    }

    public enum DownloadCopyMode
    {
        HardLink,
        Copy
    }

    public class DownloadMatchImportItem
    {
        public ManualImportItem Item { get; set; }
        public DownloadMatchFile File { get; set; }

        // Only a certain match that nothing speaks against may be selected without the user doing it
        public bool IsPreselected { get; set; }
        public string ClientName { get; set; }
        public bool IsSeeding { get; set; }

        // What happens when files are copied instead of moved
        public DownloadCopyMode CopyMode { get; set; }
    }
}
