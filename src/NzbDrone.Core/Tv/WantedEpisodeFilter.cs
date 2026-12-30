using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.Parser;

namespace NzbDrone.Core.Tv
{
    // Filters shared by the Missing and Cutoff Unmet lists and the searches started from them
    public class WantedEpisodeFilter
    {
        // Overrides the monitored filter, returning monitored and unmonitored episodes
        public bool IncludeUnmonitored { get; set; }
        public bool? InQueue { get; set; }
        public bool? Searched { get; set; }
        public List<int> SeasonNumbers { get; set; } = [];
        public string SeriesTitle { get; set; }

        // Applied by the repository, the status comes from more than the episode. See EpisodeStatusQuery.
        public List<EpisodeDisplayStatus> Statuses { get; set; } = [];

        // What the last check of the downloads folder found, see IDownloadMatchService.GetEpisodeIds
        public List<DownloadMatchState> DownloadMatches { get; set; } = [];

        // Inclusive
        public DateTime? AiredAfter { get; set; }

        // Exclusive
        public DateTime? AiredBefore { get; set; }

        // Asking for season 0 is asking for specials, even in lists that leave them out by default
        public bool HasSpecials()
        {
            return SeasonNumbers?.Contains(0) == true;
        }

        public void Apply(PagingSpec<Episode> pagingSpec, bool monitored, List<int> queuedEpisodeIds, List<int> matchedEpisodeIds = null)
        {
            var filters = pagingSpec.FilterExpressions;

            if (!IncludeUnmonitored)
            {
                if (monitored)
                {
                    filters.Add(e => e.Monitored == true && e.Series.Monitored == true);
                }
                else
                {
                    filters.Add(e => e.Monitored == false || e.Series.Monitored == false);
                }
            }

            if (InQueue.HasValue)
            {
                // Id 0 never exists, it keeps the SQL valid when the queue is empty
                var queuedIds = queuedEpisodeIds.Append(0).ToList();
                var inQueue = InQueue.Value;

                filters.Add(e => queuedIds.Contains(e.Id) == inQueue);
            }

            if (DownloadMatches?.Any() == true)
            {
                var matchedIds = (matchedEpisodeIds ?? []).Append(0).ToList();

                filters.Add(e => matchedIds.Contains(e.Id));
            }

            if (Searched == true)
            {
                filters.Add(e => e.LastSearchTime != null);
            }
            else if (Searched == false)
            {
                filters.Add(e => e.LastSearchTime == null);
            }

            if (SeasonNumbers?.Any() == true)
            {
                var seasonNumbers = SeasonNumbers;

                filters.Add(e => seasonNumbers.Contains(e.SeasonNumber));
            }

            if (SeriesTitle.IsNotNullOrWhiteSpace())
            {
                var title = SeriesTitle.Trim();
                var cleanTitle = title.CleanSeriesTitle();

                if (cleanTitle.IsNullOrWhiteSpace())
                {
                    filters.Add(e => e.Series.Title.Contains(title));
                }
                else
                {
                    filters.Add(e => e.Series.Title.Contains(title) || e.Series.CleanTitle.Contains(cleanTitle));
                }
            }

            if (AiredAfter.HasValue)
            {
                var airedAfter = AiredAfter.Value.ToUniversalTime();

                filters.Add(e => e.AirDateUtc >= airedAfter);
            }

            if (AiredBefore.HasValue)
            {
                var airedBefore = AiredBefore.Value.ToUniversalTime();

                filters.Add(e => e.AirDateUtc < airedBefore);
            }
        }
    }
}
