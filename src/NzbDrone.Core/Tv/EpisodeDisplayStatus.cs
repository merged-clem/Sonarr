namespace NzbDrone.Core.Tv
{
    // The words in the status column of the queue and the Missing and Cutoff Unmet lists. The values are the sort order: the lists
    // sort descending until told otherwise, so problems have the highest ones. The names are the localization keys of
    // the words, so every status has its own.
    public enum EpisodeDisplayStatus
    {
        // Has a file and isn't in the queue, shown as the quality of the file
        EpisodeDownloaded = 1,
        Unmonitored = 2,
        Missing = 3,
        Unknown = 4,
        Pending = 5,
        Paused = 6,
        Queued = 7,
        Downloaded = 8,
        Downloading = 9,
        WaitingToImport = 10,
        Importing = 11,
        DownloadProblem = 12,
        DownloadFailed = 13,
        NotImported = 14,
        ImportBlocked = 15
    }
}
