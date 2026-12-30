using System;
using System.Collections.Generic;
using NzbDrone.Common.Disk;

namespace NzbDrone.Windows.Disk
{
    // Hardlinks can't be recognised here, so callers must treat every file as unverified
    public class FileIdentityProvider : IFileIdentityProvider
    {
        public bool IsSupported => false;

        public FileIdentity GetIdentity(string path)
        {
            throw new NotSupportedException();
        }

        public string GetRealPath(string path)
        {
            throw new NotSupportedException();
        }

        public List<string> GetEntries(string folder)
        {
            throw new NotSupportedException();
        }

        public void DeleteFile(string path)
        {
            throw new NotSupportedException();
        }

        public void DeleteEmptyFolder(string path)
        {
            throw new NotSupportedException();
        }
    }
}
