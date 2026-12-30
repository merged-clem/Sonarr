using System;
using System.Collections.Generic;

namespace NzbDrone.Core.MediaFiles.EpisodeImport.ImportStatus
{
    public class UnimportedFile
    {
        public int SeriesId { get; set; }
        public string Path { get; set; }
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public List<int> EpisodeIds { get; set; } = new();

        // Null when the file hasn't been checked since startup
        public DateTime? Checked { get; set; }

        // Empty for a checked file means nothing is stopping it from being imported
        public List<string> Reasons { get; set; } = new();
    }
}
