using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Core.MediaFiles;

namespace NzbDrone.Core.DownloadCleanup
{
    public static class CleanupFileTypes
    {
        private const long MaximumExtraSize = 20 * 1024 * 1024;
        private const long MaximumSampleSize = 200 * 1024 * 1024;

        private static readonly string[] IncompleteSuffixes = { ".!qb", ".part", ".partial", ".crdownload", ".!ut", ".bc!", ".aria2", ".dctmp" };

        private static readonly HashSet<string> ExtraExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".nfo", ".txt", ".jpg", ".jpeg", ".png", ".gif", ".url", ".website", ".htm", ".html", ".sfv", ".md5", ".srr", ".srs", ".torrent", ".nzb"
        };

        // Folders a NAS or desktop keeps deleted files, snapshots and thumbnails in. A copy in there is not a library copy.
        private static readonly string[] SystemFolders = { "#recycle", "@recycle", "#snapshot", "@eadir", "@tmp", "$recycle.bin", ".recycle", ".snapshot", ".zfs", "lost+found", "system volume information" };

        private static readonly Regex ArchiveRegex = new(@"\.(r\d{2,3}|z\d{2}|\d{3}|zipx|arj|lzh|xz|zst)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SampleRegex = new(@"^sample(?:[-._ ]|$)|[-._ ]sample$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool IsSystemFolder(string name)
        {
            return SystemFolders.Contains(name, StringComparer.OrdinalIgnoreCase) || name.StartsWith(".trash", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsIncomplete(string relativePath)
        {
            return IncompleteSuffixes.Any(s => relativePath.EndsWith(s, StringComparison.OrdinalIgnoreCase)) ||
                   relativePath.Split('/').Any(p => p.StartsWith("_UNPACK_", StringComparison.OrdinalIgnoreCase));
        }

        // The name a file gets once it's finished, "Show.S01E01.mkv.!qB" becomes "Show.S01E01.mkv"
        public static string GetFinishedPath(string path)
        {
            var suffix = IncompleteSuffixes.FirstOrDefault(s => path.EndsWith(s, StringComparison.OrdinalIgnoreCase));

            return suffix == null ? path : path.Substring(0, path.Length - suffix.Length);
        }

        public static bool IsArchive(string path)
        {
            return FileExtensions.ArchiveExtensions.Contains(Path.GetExtension(path)) || ArchiveRegex.IsMatch(path);
        }

        public static bool IsVideo(string path)
        {
            return MediaFileExtensions.Extensions.Contains(Path.GetExtension(path));
        }

        public static bool IsExtra(string relativePath, long size)
        {
            return size <= MaximumExtraSize &&
                   (ExtraExtensions.Contains(Path.GetExtension(relativePath)) ||
                    Path.GetFileName(relativePath) is ".DS_Store" or "Thumbs.db" ||
                    relativePath.Split('/').Contains("@eaDir"));
        }

        public static bool IsNamedSample(string relativePath)
        {
            return SampleRegex.IsMatch(Path.GetFileNameWithoutExtension(relativePath)) ||
                   relativePath.Split('/').SkipLast(1).Any(p => p.ToLowerInvariant() is "sample" or "samples");
        }

        // The size is compared too, so an episode with "sample" in its title isn't mistaken for a sample
        public static bool IsSample(string relativePath, long size, long largestVerifiedVideo)
        {
            return IsNamedSample(relativePath) && size <= MaximumSampleSize && size <= largestVerifiedVideo / 5;
        }
    }
}
