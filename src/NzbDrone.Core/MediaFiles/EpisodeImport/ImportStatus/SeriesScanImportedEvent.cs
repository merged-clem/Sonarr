using System.Collections.Generic;
using NzbDrone.Common.Messaging;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus
{
    public class SeriesScanImportedEvent : IEvent
    {
        public Series Series { get; private set; }
        public List<ImportResult> ImportResults { get; private set; }

        public SeriesScanImportedEvent(Series series, List<ImportResult> importResults)
        {
            Series = series;
            ImportResults = importResults;
        }
    }
}
