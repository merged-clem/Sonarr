using System.Collections.Generic;

namespace NzbDrone.Common.Disk
{
    public enum FileIdentityType
    {
        File,
        Folder,
        SymbolicLink,
        Other
    }

    public record FileIdentity(ulong Device, ulong Inode, ulong LinkCount, long Size, long Modified, long Changed, FileIdentityType Type)
    {
        public bool IsFile => Type == FileIdentityType.File;
        public bool IsFolder => Type == FileIdentityType.Folder;

        // Same data on disk, so the same file under another name when the paths differ
        public bool IsSameFile(FileIdentity other)
        {
            return other != null && Device == other.Device && Inode == other.Inode;
        }

        // Adding or removing a hardlink changes the link count and changed time, but not the contents
        public bool HasSameContents(FileIdentity other)
        {
            return IsSameFile(other) && Type == other.Type && Size == other.Size && Modified == other.Modified;
        }
    }

    // Everything here looks at the path itself, symbolic links are never followed unless stated
    public interface IFileIdentityProvider
    {
        bool IsSupported { get; }

        // Null when the path doesn't exist, throws when it can't be read
        FileIdentity GetIdentity(string path);

        // Follows symbolic links and removes ".." from the path
        string GetRealPath(string path);

        // Throws when the folder can't be read, unlike IDiskProvider which skips inaccessible folders
        List<string> GetEntries(string folder);

        void DeleteFile(string path);

        // Only ever removes an empty folder
        void DeleteEmptyFolder(string path);
    }
}
