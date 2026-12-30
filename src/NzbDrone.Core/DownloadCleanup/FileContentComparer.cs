using System;
using System.IO;

namespace NzbDrone.Core.DownloadCleanup
{
    public static class FileContentComparer
    {
        private const int BufferSize = 1024 * 1024;

        // Compares every byte, the same name or size proves nothing
        public static bool AreIdentical(Stream first, Stream second)
        {
            var firstBuffer = new byte[BufferSize];
            var secondBuffer = new byte[BufferSize];

            while (true)
            {
                var firstRead = first.ReadAtLeast(firstBuffer, BufferSize, false);
                var secondRead = second.ReadAtLeast(secondBuffer, BufferSize, false);

                if (!firstBuffer.AsSpan(0, firstRead).SequenceEqual(secondBuffer.AsSpan(0, secondRead)))
                {
                    return false;
                }

                if (firstRead == 0)
                {
                    return true;
                }
            }
        }

        public static FileStream Open(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
        }
    }
}
