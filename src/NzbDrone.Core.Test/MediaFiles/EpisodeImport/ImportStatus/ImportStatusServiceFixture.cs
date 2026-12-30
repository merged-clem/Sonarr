using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.History;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.EpisodeImport;
using NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MediaFiles.EpisodeImport.ImportStatus
{
    [TestFixture]
    public class ImportStatusServiceFixture : CoreTest<ImportStatusService>
    {
        private Series _series;
        private string _rootFolder;
        private List<string> _videoFiles;
        private List<EpisodeFile> _episodeFiles;

        [SetUp]
        public void Setup()
        {
            _rootFolder = @"C:\Test\TV".AsOsAgnostic();
            _series = new Series { Id = 1, Title = "Series", Path = @"C:\Test\TV\Series".AsOsAgnostic() };
            _videoFiles = new List<string>();
            _episodeFiles = new List<EpisodeFile>();

            Mocker.GetMock<ISeriesService>().Setup(s => s.GetSeries(1)).Returns(_series);
            Mocker.GetMock<IMediaFileService>().Setup(s => s.GetFilesBySeries(1)).Returns(() => _episodeFiles);
            Mocker.GetMock<IRootFolderService>().Setup(s => s.GetBestRootFolderPath(It.IsAny<string>())).Returns(_rootFolder);

            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderExists(It.IsAny<string>())).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFileSize(It.IsAny<string>())).Returns(100);

            Mocker.GetMock<IDiskScanService>().Setup(s => s.GetVideoFiles(_series.Path, true)).Returns(() => _videoFiles.ToArray());
            Mocker.GetMock<IDiskScanService>()
                  .Setup(s => s.FilterPaths(_series.Path, It.IsAny<IEnumerable<string>>(), true))
                  .Returns<string, IEnumerable<string>, bool>((_, files, _) => files.ToList());

            Mocker.GetMock<IMakeImportDecision>()
                  .Setup(s => s.GetImportDecisions(It.IsAny<List<string>>(), _series, false))
                  .Returns<List<string>, Series, bool>((files, _, _) => files.Select(f => GivenDecision(f, "Checked on demand")).ToList());
        }

        private string GivenFile(string name)
        {
            var path = Path.Combine(_series.Path, name);
            _videoFiles.Add(path);

            return path;
        }

        private ImportDecision GivenDecision(string path, params string[] rejections)
        {
            var localEpisode = new LocalEpisode
            {
                Series = _series,
                Path = path,
                Size = 100,
                Episodes = new List<Episode> { new Episode { Id = 5 } }
            };

            return new ImportDecision(localEpisode, rejections.Select(r => new ImportRejection(ImportRejectionReason.Unknown, r)).ToArray());
        }

        private void GivenScan(params ImportResult[] results)
        {
            Subject.Handle(new SeriesScanImportedEvent(_series, results.ToList()));
        }

        private void VerifyChecked(int count, Times times)
        {
            Mocker.GetMock<IMakeImportDecision>()
                  .Verify(v => v.GetImportDecisions(It.Is<List<string>>(l => l.Count == count), _series, false), times);
        }

        private EpisodeHistory GivenHistory(int episodeId, EpisodeHistoryEventType eventType, int daysAgo)
        {
            return new EpisodeHistory { Id = 100 - daysAgo, SeriesId = 1, EpisodeId = episodeId, EventType = eventType, Date = DateTime.UtcNow.AddDays(-daysAgo) };
        }

        [Test]
        public void should_return_reasons_of_last_scan_without_checking_again()
        {
            var path = GivenFile("one.mkv");
            GivenScan(new ImportResult(GivenDecision(path, "Sample", "No audio"), "Sample", "No audio"));

            var file = Subject.GetFilesStatus(1).UnimportedFiles.Single();

            file.RelativePath.Should().Be("one.mkv");
            file.Reasons.Should().Equal("Sample", "No audio");
            file.EpisodeIds.Should().Equal(5);
            file.Checked.Should().NotBeNull();

            Mocker.GetMock<IMakeImportDecision>()
                  .Verify(v => v.GetImportDecisions(It.IsAny<List<string>>(), It.IsAny<Series>(), It.IsAny<bool>()), Times.Never());
        }

        [Test]
        public void should_return_error_of_approved_file_that_failed_to_import()
        {
            var path = GivenFile("one.mkv");
            GivenScan(new ImportResult(GivenDecision(path), "Failed to import episode", "Disk is full"));

            Subject.GetFilesStatus(1).UnimportedFiles.Single().Reasons.Should().Equal("Failed to import episode", "Disk is full");
        }

        [Test]
        public void should_check_files_that_were_not_scanned_only_once()
        {
            GivenFile("one.mkv");

            Subject.GetFilesStatus(1).UnimportedFiles.Single().Reasons.Should().Equal("Checked on demand");
            Subject.GetFilesStatus(1).UnimportedFiles.Single().Reasons.Should().Equal("Checked on demand");

            VerifyChecked(1, Times.Once());
        }

        [Test]
        public void should_check_again_if_file_size_changed()
        {
            var path = GivenFile("one.mkv");
            GivenScan(new ImportResult(GivenDecision(path, "Sample"), "Sample"));

            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFileSize(path)).Returns(200);

            Subject.GetFilesStatus(1).UnimportedFiles.Single().Reasons.Should().Equal("Checked on demand");
        }

        [Test]
        public void should_limit_files_to_check_and_report_the_rest_as_not_checked()
        {
            for (var i = 0; i < 30; i++)
            {
                GivenFile($"{i}.mkv");
            }

            var files = Subject.GetFilesStatus(1).UnimportedFiles;

            files.Should().HaveCount(30);
            files.Count(f => f.Checked == null).Should().Be(5);
            files.Where(f => f.Checked == null).Should().OnlyContain(f => f.Reasons.Count == 0);

            VerifyChecked(25, Times.Once());
        }

        [Test]
        public void should_not_return_files_that_are_imported_or_gone()
        {
            var imported = GivenFile("imported.mkv");
            var gone = Path.Combine(_series.Path, "gone.mkv");

            GivenScan(new ImportResult(GivenDecision(imported, "Sample"), "Sample"),
                      new ImportResult(GivenDecision(gone, "Sample"), "Sample"));

            _episodeFiles.Add(new EpisodeFile { RelativePath = "imported.mkv" });

            Subject.GetFilesStatus(1).UnimportedFiles.Should().BeEmpty();
        }

        [Test]
        public void should_report_missing_root_folder()
        {
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderExists(It.IsAny<string>())).Returns(false);

            var status = Subject.GetFilesStatus(1);

            status.ScanSkippedReason.Should().Be(SeriesScanSkippedReason.RootFolderDoesNotExist);
            status.RootFolderPath.Should().Be(_rootFolder);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void should_only_report_empty_root_folder_if_series_has_files(bool hasFiles)
        {
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderExists(_series.Path)).Returns(false);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderEmpty(_rootFolder)).Returns(true);

            if (hasFiles)
            {
                _episodeFiles.Add(new EpisodeFile { RelativePath = "one.mkv" });
            }

            Subject.GetFilesStatus(1).ScanSkippedReason.Should().Be(hasFiles ? SeriesScanSkippedReason.RootFolderIsEmpty : null);
        }

        [Test]
        public void should_return_last_relevant_history_of_episodes_without_file()
        {
            Mocker.GetMock<IEpisodeService>()
                  .Setup(s => s.GetEpisodeBySeries(1))
                  .Returns(new List<Episode> { new Episode { Id = 1 }, new Episode { Id = 2, EpisodeFileId = 1 }, new Episode { Id = 3 } });

            Mocker.GetMock<IHistoryService>()
                  .Setup(s => s.GetBySeries(1, null))
                  .Returns(new List<EpisodeHistory>
                  {
                      GivenHistory(1, EpisodeHistoryEventType.Grabbed, 3),
                      GivenHistory(1, EpisodeHistoryEventType.DownloadFailed, 2),
                      GivenHistory(1, EpisodeHistoryEventType.EpisodeFileRenamed, 1),
                      GivenHistory(2, EpisodeHistoryEventType.Grabbed, 1)
                  });

            var history = Subject.GetLastHistoryBySeries(1);

            history.Should().ContainSingle();
            history.Single().EpisodeId.Should().Be(1);
            history.Single().EventType.Should().Be(EpisodeHistoryEventType.DownloadFailed);
        }
    }
}
