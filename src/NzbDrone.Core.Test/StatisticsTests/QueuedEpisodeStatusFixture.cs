using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Statistics;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.StatisticsTests;

[TestFixture]
public class QueuedEpisodeStatusFixture
{
    private static Queue.Queue GivenItem(QueueStatus status,
                                         TrackedDownloadState? state = TrackedDownloadState.Downloading,
                                         TrackedDownloadStatus? trackedStatus = TrackedDownloadStatus.Ok,
                                         params int[] episodeIds)
    {
        return new Queue.Queue
        {
            Status = status,
            TrackedDownloadState = state,
            TrackedDownloadStatus = trackedStatus,
            Episodes = episodeIds.Select(id => new Episode { Id = id }).ToList()
        };
    }

    [TestCase(QueueStatus.Downloading, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.Downloading)]
    [TestCase(QueueStatus.Queued, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.Queued)]
    [TestCase(QueueStatus.Paused, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.Queued)]
    [TestCase(QueueStatus.Delay, null, null, EpisodeDownloadStatus.Queued)]
    [TestCase(QueueStatus.DownloadClientUnavailable, null, null, EpisodeDownloadStatus.Queued)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.WaitingToImport)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.WaitingToImport)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Warning, EpisodeDownloadStatus.ImportBlocked)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.Importing, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.WaitingToImport)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning, EpisodeDownloadStatus.ImportBlocked)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Warning, EpisodeDownloadStatus.ImportBlocked)]
    [TestCase(QueueStatus.Downloading, TrackedDownloadState.Downloading, TrackedDownloadStatus.Warning, EpisodeDownloadStatus.Downloading)]
    [TestCase(QueueStatus.Warning, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.FailedOrWarning)]
    [TestCase(QueueStatus.Failed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, EpisodeDownloadStatus.FailedOrWarning)]
    [TestCase(QueueStatus.Completed, TrackedDownloadState.FailedPending, TrackedDownloadStatus.Error, EpisodeDownloadStatus.FailedOrWarning)]
    public void should_map_queue_item(QueueStatus status, TrackedDownloadState? state, TrackedDownloadStatus? trackedStatus, EpisodeDownloadStatus expected)
    {
        var statuses = QueuedEpisodeStatus.ByEpisodeId([GivenItem(status, state, trackedStatus, 1, 2)]);

        statuses.Should().BeEquivalentTo(new Dictionary<int, EpisodeDownloadStatus> { { 1, expected }, { 2, expected } });
    }

    [TestCase(TrackedDownloadState.Imported)]
    [TestCase(TrackedDownloadState.Ignored)]
    public void should_leave_finished_items_to_the_library(TrackedDownloadState state)
    {
        QueuedEpisodeStatus.ByEpisodeId([GivenItem(QueueStatus.Completed, state, TrackedDownloadStatus.Ok, 1)]).Should().BeEmpty();
    }

    [Test]
    public void should_ignore_items_without_episodes()
    {
        QueuedEpisodeStatus.ByEpisodeId([GivenItem(QueueStatus.Downloading), new Queue.Queue()]).Should().BeEmpty();
    }

    [Test]
    public void should_use_the_status_that_needs_the_most_attention_when_queued_more_than_once()
    {
        var failed = GivenItem(QueueStatus.Failed, episodeIds: [1]);
        var blocked = GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, episodeIds: [1, 2]);
        var importing = GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportPending, episodeIds: [1, 2, 3]);
        var downloading = GivenItem(QueueStatus.Downloading, episodeIds: [1, 2, 3, 4]);
        var queued = GivenItem(QueueStatus.Queued, episodeIds: [1, 2, 3, 4, 5]);

        QueuedEpisodeStatus.ByEpisodeId([queued, downloading, importing, blocked, failed])
            .Should().BeEquivalentTo(new Dictionary<int, EpisodeDownloadStatus>
            {
                { 1, EpisodeDownloadStatus.FailedOrWarning },
                { 2, EpisodeDownloadStatus.ImportBlocked },
                { 3, EpisodeDownloadStatus.WaitingToImport },
                { 4, EpisodeDownloadStatus.Downloading },
                { 5, EpisodeDownloadStatus.Queued }
            });
    }
}
