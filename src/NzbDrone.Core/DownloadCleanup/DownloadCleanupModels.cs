using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Exceptions;

namespace NzbDrone.Core.DownloadCleanup
{
    public enum CleanupStatus
    {
        Linked,
        Copy,
        NotInLibrary,
        Downloading,
        NeedsChecking
    }

    public enum CleanupFileStatus
    {
        Linked,
        Copy,
        NotInLibrary,

        // Release notes, artwork and samples, which can be lost without losing an episode
        Extra,
        Incomplete,
        Archive,
        SymbolicLink,
        Unreadable,
        Unverified
    }

    public enum CleanupReason
    {
        Unreadable,
        SymbolicLink,
        Archive,
        NoVideo,
        Incomplete,
        ClientNotFinished,
        MissingFromLibrary,
        Unverified,
        ClientUnavailable,
        OtherCategory,
        OwnershipUnclear,
        SeveralClientItems,
        ClientFilesDiffer,
        Changed,
        LibraryChanged,
        OutsideDownloads,
        ScanIncomplete,
        DeleteFailed
    }

    public class CleanupReasonDetail
    {
        public CleanupReason Reason { get; set; }
        public string Message { get; set; }
    }

    public class CleanupFile
    {
        public string Path { get; set; }
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public CleanupFileStatus Status { get; set; }
        public string LibraryPath { get; set; }
        public FileIdentity Identity { get; set; }

        // Library files that could be a copy, only filled in when the scan didn't compare the contents
        public List<string> SameSizeLibraryPaths { get; set; } = new();

        public bool IsVerified => Status is CleanupFileStatus.Linked or CleanupFileStatus.Copy;
    }

    public class CleanupDownload
    {
        // Path relative to the downloads folder
        public string Id { get; set; }
        public string Path { get; set; }
        public CleanupStatus Status { get; set; }
        public long Size { get; set; }
        public bool CanRemove { get; set; }

        // What deleting this download alone would free, hardlinked data only counts when its last name goes
        public long BytesFreed { get; set; }
        public List<CleanupReasonDetail> Reasons { get; set; } = new();
        public List<CleanupFile> Files { get; set; } = new();
        public CleanupClientItem ClientItem { get; set; }
    }

    public class CleanupClientItem
    {
        public int ClientId { get; set; }
        public string ClientName { get; set; }
        public string DownloadId { get; set; }
        public string Category { get; set; }
        public bool IsOwn { get; set; }
        public bool IsFinished { get; set; }
        public bool IsSeeding { get; set; }
        public double? Ratio { get; set; }
        public string Title { get; set; }
        public List<string> Paths { get; set; } = new();
    }

    public class CleanupScan
    {
        public string Id { get; set; }
        public DateTime ScannedAt { get; set; }
        public string DownloadsFolder { get; set; }
        public List<string> LibraryFolders { get; set; } = new();

        // False when part of a library folder couldn't be read, nothing can be removed then
        public bool IsComplete { get; set; }
        public List<string> Problems { get; set; } = new();
        public List<CleanupDownload> Downloads { get; set; } = new();

        // What the download clients said when the scan was made
        public CleanupClientSnapshot Client { get; set; } = new();
    }

    public class CleanupProgress
    {
        public string Path { get; set; }
        public int Checked { get; set; }

        // Zero while the library folders are listed
        public int Total { get; set; }
    }

    public class CleanupPreview
    {
        public List<CleanupDownload> Downloads { get; set; } = new();
        public List<CleanupDownload> Refused { get; set; } = new();
        public long BytesFreed { get; set; }
    }

    public class CleanupRemovalResult
    {
        public string Id { get; set; }
        public bool IsRemoved { get; set; }
        public int FilesDeleted { get; set; }
        public int FilesTotal { get; set; }
        public long BytesFreed { get; set; }
        public CleanupReasonDetail Problem { get; set; }
    }

    public class CleanupState
    {
        public bool IsScanning { get; set; }
        public bool IsRemoving { get; set; }
        public string Error { get; set; }
        public CleanupProgress Progress { get; set; }
        public CleanupScan Scan { get; set; }
        public List<CleanupRemovalResult> LastRemoval { get; set; }
    }

    public class CleanupDefaults
    {
        public string DownloadsFolder { get; set; }
        public List<string> LibraryFolders { get; set; } = new();
        public List<string> OtherFolders { get; set; } = new();
    }

    public class DownloadCleanupException : NzbDroneException
    {
        public DownloadCleanupException(string message)
            : base(message)
        {
        }

        public DownloadCleanupException(CleanupReasonDetail reason)
            : base(reason.Message ?? reason.Reason.ToString())
        {
            Reason = reason;
        }

        public CleanupReasonDetail Reason { get; }
    }

    public static class CleanupSizes
    {
        // Deleting a name only frees space when no other name for the same data is left
        public static long GetBytesFreed(IEnumerable<FileIdentity> deleted)
        {
            return deleted.GroupBy(f => (f.Device, f.Inode))
                          .Where(g => (ulong)g.Count() >= g.Max(f => f.LinkCount))
                          .Sum(g => g.First().Size);
        }
    }
}
