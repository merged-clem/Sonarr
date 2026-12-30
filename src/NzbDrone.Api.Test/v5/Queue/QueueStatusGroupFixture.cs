using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Download.Pending;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Queue;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;
using Sonarr.Api.V5.Queue;
using Sonarr.Http;

namespace NzbDrone.Api.Test.v5.Queue
{
    [TestFixture]
    public class QueueStatusGroupFixture : TestBase<QueueController>
    {
        private List<NzbDrone.Core.Queue.Queue> _queue;
        private List<NzbDrone.Core.Queue.Queue> _pending;

        [SetUp]
        public void Setup()
        {
            _queue = [];
            _pending = [];

            Mocker.GetMock<IQueueService>().Setup(s => s.GetQueue()).Returns(_queue);
            Mocker.GetMock<IPendingReleaseService>().Setup(s => s.GetPendingQueue()).Returns(_pending);
        }

        private static NzbDrone.Core.Queue.Queue GivenItem(QueueStatus status, TrackedDownloadState? state = null, TrackedDownloadStatus? trackedStatus = null, bool unknownSeries = false)
        {
            return new NzbDrone.Core.Queue.Queue
            {
                Status = status,
                TrackedDownloadState = state,
                TrackedDownloadStatus = trackedStatus,
                Series = unknownSeries ? null : new Series { Id = 1 },
                Episodes = []
            };
        }

        private void GivenItems(int count, Func<NzbDrone.Core.Queue.Queue> create)
        {
            for (var i = 0; i < count; i++)
            {
                var item = create();
                item.Id = _queue.Count + 1;
                item.Title = $"Item {item.Id:0000}";
                _queue.Add(item);
            }
        }

        private PagingResource<QueueResource> GetPage(QueueStatusGroup? group, int page = 1, int pageSize = 20, bool includeUnknown = true)
        {
            var paging = new PagingRequestResource { Page = page, PageSize = pageSize, SortKey = "title" };

            return Subject.GetQueue(paging, includeUnknown, includeSubresources: [], statusGroup: group).Value;
        }

        [TestCase(QueueStatus.Delay, null, null, QueueStatusGroup.Pending)]
        [TestCase(QueueStatus.DownloadClientUnavailable, null, null, QueueStatusGroup.Pending)]
        [TestCase(QueueStatus.Queued, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.Queued)]
        [TestCase(QueueStatus.Paused, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.Paused)]
        [TestCase(QueueStatus.Downloading, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.Downloading)]
        [TestCase(QueueStatus.Downloading, TrackedDownloadState.Downloading, TrackedDownloadStatus.Warning, QueueStatusGroup.Downloading)]
        [TestCase(QueueStatus.Unknown, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.Downloading)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.WaitingToImport)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Ok, QueueStatusGroup.WaitingToImport)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.Importing, TrackedDownloadStatus.Ok, QueueStatusGroup.WaitingToImport)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.Importing, TrackedDownloadStatus.Warning, QueueStatusGroup.WaitingToImport)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning, QueueStatusGroup.ImportBlocked)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Warning, QueueStatusGroup.ImportBlocked)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Warning, QueueStatusGroup.ImportBlocked)]
        [TestCase(QueueStatus.Completed, TrackedDownloadState.FailedPending, TrackedDownloadStatus.Error, QueueStatusGroup.Failed)]
        [TestCase(QueueStatus.Failed, TrackedDownloadState.Downloading, TrackedDownloadStatus.Warning, QueueStatusGroup.Failed)]
        [TestCase(QueueStatus.Failed, TrackedDownloadState.FailedPending, TrackedDownloadStatus.Ok, QueueStatusGroup.Failed)]
        [TestCase(QueueStatus.Warning, TrackedDownloadState.Downloading, TrackedDownloadStatus.Ok, QueueStatusGroup.Failed)]
        public void should_map_item_to_group(QueueStatus status, TrackedDownloadState? state, TrackedDownloadStatus? trackedStatus, QueueStatusGroup expected)
        {
            GivenItem(status, state, trackedStatus).GetStatusGroup().Should().Be(expected);
        }

        [Test]
        public void should_page_within_group()
        {
            GivenItems(45, () => GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning));
            GivenItems(100, () => GivenItem(QueueStatus.Downloading, TrackedDownloadState.Downloading));

            var pages = Enumerable.Range(1, 3).Select(p => GetPage(QueueStatusGroup.ImportBlocked, p)).ToList();

            pages.Should().OnlyContain(p => p.TotalRecords == 45);
            pages.Select(p => p.Records.Count).Should().Equal(20, 20, 5);
            pages.SelectMany(p => p.Records).Select(r => r.Id).Should().BeEquivalentTo(Enumerable.Range(1, 45));
        }

        [Test]
        public void should_return_last_page_when_page_is_past_the_end()
        {
            GivenItems(45, () => GivenItem(QueueStatus.Paused));

            var result = GetPage(QueueStatusGroup.Paused, 4);

            result.Page.Should().Be(3);
            result.Records.Should().HaveCount(5);
        }

        [Test]
        public void should_return_everything_without_group()
        {
            GivenItems(3, () => GivenItem(QueueStatus.Paused));
            GivenItems(4, () => GivenItem(QueueStatus.Queued));

            GetPage(null).TotalRecords.Should().Be(7);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void should_have_counts_matching_pages(bool includeUnknown)
        {
            GivenItems(2, () => GivenItem(QueueStatus.Queued));
            GivenItems(3, () => GivenItem(QueueStatus.Downloading));
            GivenItems(4, () => GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning));
            GivenItems(5, () => GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning, true));
            GivenItems(6, () => GivenItem(QueueStatus.Completed, TrackedDownloadState.ImportPending));
            _pending.Add(GivenItem(QueueStatus.Delay, unknownSeries: true));

            var status = Mocker.Resolve<QueueStatusController>().GetQueueStatus();

            status.StatusGroups.Select(g => g.Group).Should().Equal(Enum.GetValues<QueueStatusGroup>());
            status.StatusGroups.Sum(g => g.TotalCount).Should().Be(status.TotalCount);
            status.StatusGroups.Sum(g => g.Count).Should().Be(status.Count);

            foreach (var group in status.StatusGroups)
            {
                GetPage(group.Group, includeUnknown: includeUnknown).TotalRecords.Should().Be(includeUnknown ? group.TotalCount : group.Count);
            }
        }
    }
}
