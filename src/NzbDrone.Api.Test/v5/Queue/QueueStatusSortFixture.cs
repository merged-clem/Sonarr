using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Datastore;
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
    public class QueueStatusSortFixture : TestBase<QueueController>
    {
        [SetUp]
        public void Setup()
        {
            // The order of QueueStatus and of its names both differ from the order of the words that are shown
            var queue = new List<NzbDrone.Core.Queue.Queue>
            {
                GivenItem(1, QueueStatus.Downloading),
                GivenItem(2, QueueStatus.Completed, TrackedDownloadState.ImportBlocked, TrackedDownloadStatus.Warning),
                GivenItem(3, QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Ok),
                GivenItem(4, QueueStatus.Completed, TrackedDownloadState.ImportPending, TrackedDownloadStatus.Warning),
                GivenItem(5, QueueStatus.Paused),
                GivenItem(6, QueueStatus.Warning),
                GivenItem(7, QueueStatus.Queued)
            };

            Mocker.GetMock<IQueueService>().Setup(s => s.GetQueue()).Returns(queue);
            Mocker.GetMock<IPendingReleaseService>().Setup(s => s.GetPendingQueue()).Returns([GivenItem(8, QueueStatus.Delay)]);
        }

        private static NzbDrone.Core.Queue.Queue GivenItem(int id, QueueStatus status, TrackedDownloadState? state = null, TrackedDownloadStatus? trackedStatus = null)
        {
            return new NzbDrone.Core.Queue.Queue
            {
                Id = id,
                Status = status,
                TrackedDownloadState = state,
                TrackedDownloadStatus = trackedStatus,
                Series = new Series { Id = 1 },
                Episodes = []
            };
        }

        private List<QueueResource> GetPage(SortDirection sortDirection, int page)
        {
            var paging = new PagingRequestResource { Page = page, PageSize = 4, SortKey = "status", SortDirection = sortDirection };

            return Subject.GetQueue(paging, includeSubresources: []).Value.Records;
        }

        [Test]
        public void should_sort_by_shown_status_across_pages()
        {
            var records = GetPage(SortDirection.Descending, 1).Concat(GetPage(SortDirection.Descending, 2)).ToList();

            records.Select(r => r.DisplayStatus).Should().Equal(
                EpisodeDisplayStatus.ImportBlocked,
                EpisodeDisplayStatus.NotImported,
                EpisodeDisplayStatus.DownloadProblem,
                EpisodeDisplayStatus.WaitingToImport,
                EpisodeDisplayStatus.Downloading,
                EpisodeDisplayStatus.Queued,
                EpisodeDisplayStatus.Paused,
                EpisodeDisplayStatus.Pending);
        }

        [Test]
        public void should_reverse_shown_status_order_when_ascending()
        {
            GetPage(SortDirection.Ascending, 1).Select(r => r.Id).Should().Equal(8, 5, 7, 1);
        }
    }
}
