using System;
using System.Collections.Generic;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Download;
using NzbDrone.Core.DownloadCleanup;
using NzbDrone.Core.DownloadMatching;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.DownloadMatchingTests
{
    [TestFixture]
    [Platform(Exclude = "Win")]
    public class DownloadsFolderServiceFixture : CoreTest<DownloadsFolderService>
    {
        private CleanupDefaults _defaults;
        private CleanupClientSnapshot _snapshot;
        private List<DownloadClientDefinition> _clients;

        [SetUp]
        public void Setup()
        {
            _defaults = new CleanupDefaults();
            _snapshot = new CleanupClientSnapshot();
            _clients = new List<DownloadClientDefinition> { new() { Name = "qBittorrent", Enable = true } };

            Mocker.GetMock<IDownloadCleanupService>().Setup(s => s.GetDefaults()).Returns(_defaults);
            Mocker.GetMock<ICleanupClientService>().Setup(s => s.GetSnapshot()).Returns(_snapshot);
            Mocker.GetMock<IDownloadClientFactory>().Setup(s => s.All()).Returns(_clients);
            Mocker.GetMock<IFileIdentityProvider>().SetupGet(s => s.IsSupported).Returns(true);
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetRealPath(It.IsAny<string>())).Returns<string>(p => p);
            Mocker.GetMock<ILocalizationService>().Setup(s => s.GetLocalizedString(It.IsAny<string>(), It.IsAny<Dictionary<string, object>>())).Returns<string, Dictionary<string, object>>((k, _) => k);
        }

        private void GivenFolder(string path, params string[] entries)
        {
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetIdentity(path)).Returns(new FileIdentity(1, 1, 1, 0, 1, 1, FileIdentityType.Folder));
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetEntries(path)).Returns(new List<string>(entries));
        }

        private void ShouldBe(DownloadsFolderStatus status, DownloadsFolderProblem? problem, string path, string message)
        {
            status.Problem.Should().Be(problem);
            status.Path.Should().Be(path);
            status.Message.Should().Be(message);
        }

        [Test]
        public void should_use_the_folder_of_the_client()
        {
            _defaults.DownloadsFolder = "/downloads";
            GivenFolder("/downloads", "/downloads/a");

            ShouldBe(Subject.GetStatus(null), null, "/downloads", null);
        }

        [Test]
        public void should_say_which_folder_of_the_client_cannot_be_opened()
        {
            _snapshot.OutputFolders.Add("/data/downloads");

            ShouldBe(Subject.GetStatus(null), DownloadsFolderProblem.NotReadable, "/data/downloads", "DownloadMatchClientFolderUnreadable");
        }

        [Test]
        public void should_not_treat_an_empty_folder_as_checked()
        {
            GivenFolder("/chosen");

            ShouldBe(Subject.GetStatus("/chosen"), DownloadsFolderProblem.Empty, "/chosen", "DownloadMatchFolderEmpty");
        }

        [Test]
        public void should_report_chosen_folder_without_permission()
        {
            GivenFolder("/chosen");
            Mocker.GetMock<IFileIdentityProvider>().Setup(s => s.GetEntries("/chosen")).Throws(new UnauthorizedAccessException());

            ShouldBe(Subject.GetStatus("/chosen"), DownloadsFolderProblem.NotReadable, "/chosen", "DownloadMatchChosenFolderUnreadable");
        }

        [Test]
        public void should_say_when_no_client_is_turned_on()
        {
            _clients[0].Enable = false;

            ShouldBe(Subject.GetStatus(null), DownloadsFolderProblem.NoClient, null, "DownloadMatchNoClient");
        }

        [Test]
        public void should_say_when_client_did_not_answer()
        {
            ShouldBe(Subject.GetStatus(null), DownloadsFolderProblem.ClientUnavailable, null, "DownloadMatchClientUnavailable");
        }
    }
}
