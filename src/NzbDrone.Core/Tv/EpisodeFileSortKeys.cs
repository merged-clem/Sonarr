using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.MediaInfo;
using NzbDrone.Core.Parser;

namespace NzbDrone.Core.Tv
{
    // Sort keys for file columns whose displayed text is worked out in code, so the database can't order by them
    public static class EpisodeFileSortKeys
    {
        private static readonly Dictionary<string, Func<EpisodeFile, string>> Selectors = new(StringComparer.OrdinalIgnoreCase)
        {
            ["languages"] = GetLanguages,
            ["audioInfo"] = GetAudioInfo,
            ["audioLanguages"] = f => GetLanguageNames(f.MediaInfo?.AudioStreams?.Select(s => s.Language)),
            ["subtitleLanguages"] = f => GetLanguageNames(f.MediaInfo?.SubtitleStreams?.Select(s => s.Language)),
            ["videoCodec"] = f => MediaInfoFormatter.FormatVideoCodec(f.MediaInfo, f.SceneName),
            ["videoDynamicRangeType"] = f => f.MediaInfo == null ? string.Empty : MediaInfoFormatter.FormatVideoDynamicRangeType(f.MediaInfo)
        };

        public static IReadOnlyCollection<string> Names => Selectors.Keys;

        public static Func<EpisodeFile, string> Find(string sortKey)
        {
            return sortKey == null ? null : Selectors.GetValueOrDefault(sortKey);
        }

        private static string GetLanguages(EpisodeFile file)
        {
            var names = file.Languages?.Select(l => l.Name).ToList() ?? [];

            // More than one language is shown as "Multi-Languages", keep those together
            return names.Count > 1 ? $"Multi-Languages {names.Join(", ")}" : names.FirstOrDefault() ?? string.Empty;
        }

        private static string GetAudioInfo(EpisodeFile file)
        {
            var stream = file.MediaInfo?.PrimaryAudioStream;

            return stream == null
                ? string.Empty
                : $"{MediaInfoFormatter.FormatAudioCodec(stream, file.SceneName)} - {MediaInfoFormatter.FormatAudioChannels(stream):00.0}";
        }

        private static string GetLanguageNames(IEnumerable<string> codes)
        {
            return (codes ?? [])
                .Select(code => code?.Split('_')[0])
                .Select(code => code.IsNullOrWhiteSpace() || code == "und" ? "Unknown" : IsoLanguages.Find(code)?.Language.Name ?? code)
                .Distinct()
                .Join(", ");
        }
    }
}
