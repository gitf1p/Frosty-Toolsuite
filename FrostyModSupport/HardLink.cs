using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Frosty.ModSupport
{
    /// <summary>
    /// NTFS hard link helpers. Hard links need no elevation and are supported by Wine.
    /// A hard link shares its data with the original file, so a linked file must never be
    /// opened for writing; delete the link and create a new file instead.
    /// </summary>
    internal static class HardLink
    {
        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateHardLink(string fileName, string existingFileName, IntPtr securityAttributes);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(SafeHandle file, out FileInformation information);

        [StructLayout(LayoutKind.Sequential)]
        private struct FileInformation
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint VolumeSerialNumber;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint NumberOfLinks;
            public uint FileIndexHigh;
            public uint FileIndexLow;
        }

        /// <summary>
        /// True if dest already is a hard link to source.
        /// </summary>
        public static bool IsLinked(string dest, string source)
        {
            if (!File.Exists(dest) || !File.Exists(source))
                return false;

            // a symbolic link left over from older versions opens as its target, so rule it out first
            if (IsReparsePoint(dest) && !IsReparsePoint(source))
                return false;

            FileInformation a = GetInformation(dest);
            FileInformation b = GetInformation(source);

            return a.VolumeSerialNumber == b.VolumeSerialNumber
                && a.FileIndexHigh == b.FileIndexHigh
                && a.FileIndexLow == b.FileIndexLow;
        }

        /// <summary>
        /// Makes dest a hard link to source, replacing whatever file is at dest.
        /// </summary>
        public static void Create(string dest, string source)
        {
            if (!File.Exists(source))
                throw new FileNotFoundException("Cannot link to a missing file: " + source, source);

            if (IsLinked(dest, source))
                return;

            if (File.Exists(dest))
                Delete(dest);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dest)));

            if (!CreateHardLink(dest, source, IntPtr.Zero))
            {
                int error = Marshal.GetLastWin32Error();
                throw new IOException(string.Format("Failed to create hard link\r\n{0}\r\nto\r\n{1}\r\n{2} (error {3})", dest, source, new Win32Exception(error).Message, error));
            }
        }

        /// <summary>
        /// Recreates the directory tree of source at dest, hard linking every file.
        /// Directories cannot be hard linked, so each one is a real directory.
        /// </summary>
        public static void MirrorDirectory(string dest, string source)
        {
            DirectoryInfo sourceDir = new DirectoryInfo(source);
            if (!sourceDir.Exists)
                return;

            // replace a directory symbolic link left over from older versions. Non-recursive,
            // so only the link itself is removed
            DirectoryInfo destDir = new DirectoryInfo(dest);
            if (destDir.Exists && (destDir.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                try
                {
                    destDir.Delete(false);
                }
                catch (IOException ex)
                {
                    // Wine cannot remove a symbolic link which was made on the Linux side
                    throw new IOException("Remove this symbolic link by hand and launch again:\r\n" + destDir.FullName, ex);
                }
            }

            Directory.CreateDirectory(dest);

            foreach (FileInfo fi in sourceDir.GetFiles())
                Create(Path.Combine(dest, fi.Name), fi.FullName);

            foreach (DirectoryInfo di in sourceDir.GetDirectories())
                MirrorDirectory(Path.Combine(dest, di.Name), di.FullName);
        }

        /// <summary>
        /// Deletes a file or link, including one marked read-only.
        /// </summary>
        public static void Delete(string path)
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);

            File.Delete(path);
        }

        private static bool IsReparsePoint(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        private static FileInformation GetInformation(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (!GetFileInformationByHandle(stream.SafeFileHandle, out FileInformation information))
                    throw new IOException("Failed to query file information: " + path, new Win32Exception(Marshal.GetLastWin32Error()));
                return information;
            }
        }
    }
}
