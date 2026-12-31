namespace NzbDrone.Core.Download
{
    // Why a download is in its status, set by clients that can tell. Messages say the same in words, but are translated.
    public enum DownloadItemStatusDetail
    {
        FetchingMetadata,
        DhtDisabled,
        Checking,
        Moving,
        Stalled,
        MissingFiles,
        ClientError,
        PathError
    }
}
