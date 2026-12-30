using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.DecisionEngine.Specifications;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Statistics;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.StatisticsTests;

[TestFixture]
public class StatisticsServiceFixture : CoreTest<StatisticsService>
{
    private List<DownloadStatusCounts> _counts;
    private Dictionary<int, EpisodeDownloadStatus> _queuedEpisodes;

    [SetUp]
    public void Setup()
    {
        _counts = new List<DownloadStatusCounts>();

        Mocker.SetConstant<IUpgradableSpecification>(Mocker.Resolve<UpgradableSpecification>());

        Mocker.GetMock<IStatisticsRepository>()
              .Setup(s => s.GetLibraryStatistics(It.IsAny<StatisticsFilter>()))
              .Returns(() => new LibraryStatistics());

        Mocker.GetMock<IStatisticsRepository>()
              .Setup(s => s.GetDownloadStatusCounts(It.IsAny<Dictionary<int, EpisodeDownloadStatus>>(), It.IsAny<StatisticsFilter>()))
              .Callback<Dictionary<int, EpisodeDownloadStatus>, StatisticsFilter>((queued, _) => _queuedEpisodes = queued)
              .Returns(() => _counts);

        Mocker.GetMock<IQueueService>().Setup(s => s.GetQueue()).Returns(new List<Queue.Queue>());
        Mocker.GetMock<IPendingReleaseService>().Setup(s => s.GetPendingQueue()).Returns(new List<Queue.Queue>());

        Mocker.GetMock<IQualityProfileService>()
              .Setup(s => s.All())
              .Returns(new List<QualityProfile>
              {
                  new QualityProfile { Id = 1, UpgradeAllowed = true, Cutoff = Quality.Bluray1080p.Id, Items = Qualities.QualityFixture.GetDefaultQualities() }
              });
    }

    private void GivenCount(EpisodeDownloadStatus status, int count, Quality quality = null, int profileId = 1)
    {
        _counts.Add(new DownloadStatusCounts { DownloadStatus = status, QualityProfileId = profileId, QualityId = quality?.Id, EpisodeCount = count });
    }

    private Dictionary<EpisodeDownloadStatus, int> GetStatuses()
    {
        return Subject.GetLibraryStatistics().DownloadStatusStatistics.ToDictionary(s => s.Status, s => s.EpisodeCount);
    }

    [Test]
    public void should_return_every_status_in_order_when_empty()
    {
        var statuses = Subject.GetLibraryStatistics().DownloadStatusStatistics;

        statuses.Select(s => s.Status).Should().Equal(Enum.GetValues<EpisodeDownloadStatus>());
        statuses.Should().OnlyContain(s => s.EpisodeCount == 0);
    }

    [Test]
    public void should_split_downloaded_episodes_by_quality_cutoff()
    {
        GivenCount(EpisodeDownloadStatus.Downloaded, 10, Quality.Bluray1080p);
        GivenCount(EpisodeDownloadStatus.Downloaded, 5, Quality.HDTV720p);
        GivenCount(EpisodeDownloadStatus.Downloaded, 3, Quality.SDTV);
        GivenCount(EpisodeDownloadStatus.Downloaded, 2);
        GivenCount(EpisodeDownloadStatus.Downloaded, 1, Quality.SDTV, profileId: 99);

        var statuses = GetStatuses();

        statuses[EpisodeDownloadStatus.DownloadedBelowCutoff].Should().Be(8);
        statuses[EpisodeDownloadStatus.Downloaded].Should().Be(13);
        statuses.Values.Sum().Should().Be(21);
    }

    [Test]
    public void should_not_move_queued_upgrades_below_cutoff()
    {
        GivenCount(EpisodeDownloadStatus.Downloading, 4, Quality.SDTV);

        var statuses = GetStatuses();

        statuses[EpisodeDownloadStatus.Downloading].Should().Be(4);
        statuses[EpisodeDownloadStatus.DownloadedBelowCutoff].Should().Be(0);
    }

    [Test]
    public void should_use_queue_and_pending_releases()
    {
        Mocker.GetMock<IQueueService>()
              .Setup(s => s.GetQueue())
              .Returns([new Queue.Queue { Status = QueueStatus.Downloading, Episodes = [new Episode { Id = 1 }] }]);

        Mocker.GetMock<IPendingReleaseService>()
              .Setup(s => s.GetPendingQueue())
              .Returns([new Queue.Queue { Status = QueueStatus.Delay, Episodes = [new Episode { Id = 1 }, new Episode { Id = 2 }] }]);

        GetStatuses();

        _queuedEpisodes.Should().BeEquivalentTo(new Dictionary<int, EpisodeDownloadStatus>
        {
            { 1, EpisodeDownloadStatus.Downloading },
            { 2, EpisodeDownloadStatus.Queued }
        });
    }
}
