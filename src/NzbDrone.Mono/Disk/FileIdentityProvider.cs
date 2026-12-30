using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Unix.Native;
using NzbDrone.Common.Disk;

namespace NzbDrone.Mono.Disk
{
    public class FileIdentityProvider : IFileIdentityProvider
    {
        private readonly ISymbolicLinkResolver _symbolicLinkResolver;

        public FileIdentityProvider(ISymbolicLinkResolver symbolicLinkResolver)
        {
            _symbolicLinkResolver = symbolicLinkResolver;
        }

        public bool IsSupported => true;

        public FileIdentity GetIdentity(string path)
        {
            if (Syscall.lstat(path, out var stat) != 0)
            {
                var error = Stdlib.GetLastError();

                if (error is Errno.ENOENT or Errno.ENOTDIR)
                {
                    return null;
                }

                throw CreateException(error, path);
            }

            return new FileIdentity(stat.st_dev,
                stat.st_ino,
                stat.st_nlink,
                stat.st_size,
                ToNanoseconds(stat.st_mtime, stat.st_mtime_nsec),
                ToNanoseconds(stat.st_ctime, stat.st_ctime_nsec),
                GetFileType(stat.st_mode));
        }

        public string GetRealPath(string path)
        {
            return _symbolicLinkResolver.GetCompleteRealPath(Path.GetFullPath(path));
        }

        public List<string> GetEntries(string folder)
        {
            return Directory.EnumerateFileSystemEntries(folder, "*", new EnumerationOptions
            {
                IgnoreInaccessible = false,
                AttributesToSkip = 0,
                RecurseSubdirectories = false
            }).ToList();
        }

        public void DeleteFile(string path)
        {
            if (Syscall.unlink(path) != 0)
            {
                throw CreateException(Stdlib.GetLastError(), path);
            }
        }

        public void DeleteEmptyFolder(string path)
        {
            if (Syscall.rmdir(path) != 0)
            {
                throw CreateException(Stdlib.GetLastError(), path);
            }
        }

        private static long ToNanoseconds(long seconds, long nanoseconds)
        {
            return unchecked((seconds * 1000000000) + nanoseconds);
        }

        private static FileIdentityType GetFileType(FilePermissions mode)
        {
            return (mode & FilePermissions.S_IFMT) switch
            {
                FilePermissions.S_IFREG => FileIdentityType.File,
                FilePermissions.S_IFDIR => FileIdentityType.Folder,
                FilePermissions.S_IFLNK => FileIdentityType.SymbolicLink,
                _ => FileIdentityType.Other
            };
        }

        private static Exception CreateException(Errno error, string path)
        {
            var message = $"{Stdlib.strerror(error)}: '{path}'";

            return error is Errno.EACCES or Errno.EPERM
                ? new UnauthorizedAccessException(message)
                : new IOException(message);
        }
    }
}
