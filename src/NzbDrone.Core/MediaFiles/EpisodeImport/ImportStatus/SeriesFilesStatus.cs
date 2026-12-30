using System.Collections.Generic;
using NzbDrone.Core.MediaFiles.Events;

namespace NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus
{
    public class SeriesFilesStatus
    {
        public SeriesScanSkippedReason? ScanSkippedReason { get; set; }
        public string RootFolderPath { get; set; }
        public List<UnimportedFile> UnimportedFiles { get; set; } = new();
    }
}
