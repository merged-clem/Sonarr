using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.History;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.DownloadCleanupTests
{
    [TestFixture]
    public class CleanupClientServiceFixture : CoreTest<CleanupClientService>
    {
        private List<DownloadClientDefinition> _definitions;
        private List<IDownloadClient> _clients;

        [SetUp]
        public void Setup()
        {
            _definitions = new List<DownloadClientDefinition>();
            _clients = new List<IDownloadClient>();

            Mocker.GetMock<IDownloadClientFactory>().Setup(s => s.All()).Returns(_definitions);
            Mocker.GetMock<IDownloadClientFactory>().Setup(s => s.GetAvailableProviders()).Returns(_clients);
            Mocker.GetMock<IHistoryService>().Setup(s => s.FindByDownloadId(It.IsAny<string>())).Returns(new List<EpisodeHistory>());
            Mocker.GetMock<ILocalizationService>().Setup(s => s.GetLocalizedString(It.IsAny<string>())).Returns<string>(k => k);
            Mocker.GetMock<ILocalizationService>().Setup(s => s.GetLocalizedString(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>())).Returns<string, Dictionary<string, object>>((k, _) => k);
        }

        private Mock<IDownloadClient> GivenClient(bool canList = true, params ListedDownload[] downloads)
        {
            var definition = new DownloadClientDefinition { Id = 1, Name = "Client", Enable = true };
            var client = new Mock<IDownloadClient>();

            client.SetupGet(c => c.Definition).Returns(definition);
            client.Setup(c => c.GetStatus()).Returns(new DownloadClientInfo());

            if (canList)
            {
                client.As<IListAllDownloads>().Setup(c => c.GetAllDownloads()).Returns(downloads.ToList());
            }

            _definitions.Add(definition);
            _clients.Add(client.Object);

            return client;
        }

        [Test]
        public void should_report_problem_without_clients()
        {
            Subject.GetSnapshot().Problems.Should().Equal("DownloadCleanupNoClient");
        }

        [Test]
        public void should_report_problem_for_disabled_client()
        {
            GivenClient();
            _definitions.Add(new DownloadClientDefinition { Id = 2, Name = "Other", Enable = false });

            Subject.GetSnapshot().Problems.Should().Equal("DownloadCleanupClientDisabled");
        }

        [Test]
        public void should_report_problem_for_client_with_invalid_settings()
        {
            _definitions.Add(new DownloadClientDefinition { Id = 2, Name = "Other", Enable = true });

            Subject.GetSnapshot().Problems.Should().Equal("DownloadCleanupClientUnreachable");
        }

        [Test]
        public void should_report_problem_for_client_that_only_lists_own_downloads()
        {
            GivenClient(false);

            Subject.GetSnapshot().Problems.Should().Equal("DownloadCleanupClientUnsupported");
        }

        [Test]
        public void should_report_problem_for_unreachable_client()
        {
            GivenClient().As<IListAllDownloads>().Setup(c => c.GetAllDownloads()).Throws(new InvalidOperationException());

            Subject.GetSnapshot().Problems.Should().Equal("DownloadCleanupClientUnreachable");
            ExceptionVerification.IgnoreWarns();
        }

        [TestCase("tv", true, false, false, true)]
        [TestCase("radarr", false, false, true, false)]
        [TestCase("done", false, true, false, false)]
        [TestCase("done", false, true, true, true)]
        [TestCase("", false, false, false, false)]
        [TestCase("", false, false, true, true)]
        public void should_decide_ownership(string category, bool isSonarrCategory, bool isImportedCategory, bool isGrabbed, bool expected)
        {
            GivenClient(true, new ListedDownload { DownloadId = "A", Category = category, IsSonarrCategory = isSonarrCategory, IsImportedCategory = isImportedCategory });

            if (isGrabbed)
            {
                Mocker.GetMock<IHistoryService>().Setup(s => s.FindByDownloadId("A")).Returns(new List<EpisodeHistory> { new() });
            }

            Subject.GetSnapshot().Items.Single().IsOwn.Should().Be(expected);
        }

        [Test]
        public void should_remove_with_data()
        {
            var client = GivenClient();

            Subject.RemoveWithData(new CleanupClientItem { ClientId = 1, DownloadId = "A" });

            client.Verify(c => c.RemoveItem(It.Is<DownloadClientItem>(i => i.DownloadId == "A"), true), Times.Once());
        }
    }
}
