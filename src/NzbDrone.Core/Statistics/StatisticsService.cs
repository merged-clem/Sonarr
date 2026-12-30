using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;

namespace NzbDrone.Core.Statistics;

public interface IStatisticsService
{
    LibraryStatistics GetLibraryStatistics(StatisticsFilter filter = null);
}

public class StatisticsService : IStatisticsService
{
    private readonly IStatisticsRepository _statisticsRepository;
    private readonly IQueueService _queueService;
    private readonly IPendingReleaseService _pendingReleaseService;
    private readonly IQualityProfileService _qualityProfileService;
    private readonly IUpgradableSpecification _upgradableSpecification;

    public StatisticsService(IStatisticsRepository statisticsRepository,
                             IQueueService queueService,
                             IPendingReleaseService pendingReleaseService,
                             IQualityProfileService qualityProfileService,
                             IUpgradableSpecification upgradableSpecification)
    {
        _statisticsRepository = statisticsRepository;
        _queueService = queueService;
        _pendingReleaseService = pendingReleaseService;
        _qualityProfileService = qualityProfileService;
        _upgradableSpecification = upgradableSpecification;
    }

    public LibraryStatistics GetLibraryStatistics(StatisticsFilter filter = null)
    {
        var statistics = _statisticsRepository.GetLibraryStatistics(filter);

        statistics.DownloadStatusStatistics = GetDownloadStatusStatistics(filter);

        return statistics;
    }

    private List<DownloadStatusStatistics> GetDownloadStatusStatistics(StatisticsFilter filter)
    {
        var queue = _queueService.GetQueue().Concat(_pendingReleaseService.GetPendingQueue());
        var profiles = _qualityProfileService.All().ToDictionary(p => p.Id);

        var episodeCounts = _statisticsRepository.GetDownloadStatusCounts(QueuedEpisodeStatus.ByEpisodeId(queue), filter)
                                                 .GroupBy(c => IsBelowCutoff(c, profiles) ? EpisodeDownloadStatus.DownloadedBelowCutoff : c.DownloadStatus)
                                                 .ToDictionary(g => g.Key, g => g.Sum(c => c.EpisodeCount));

        return Enum.GetValues<EpisodeDownloadStatus>()
                   .Select(status => new DownloadStatusStatistics
                   {
                       Status = status,
                       EpisodeCount = episodeCounts.GetValueOrDefault(status)
                   })
                   .ToList();
    }

    private bool IsBelowCutoff(DownloadStatusCounts counts, Dictionary<int, QualityProfile> profiles)
    {
        return counts.DownloadStatus == EpisodeDownloadStatus.Downloaded &&
               counts.QualityId.HasValue &&
               profiles.TryGetValue(counts.QualityProfileId, out var profile) &&
               _upgradableSpecification.QualityCutoffNotMet(profile, new QualityModel(Quality.FindById(counts.QualityId.Value)));
    }
}
