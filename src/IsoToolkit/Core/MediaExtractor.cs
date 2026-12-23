using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace IsoToolkit.Core
{
    /// <summary>
    /// Copies installation media into the workspace so the original source is never
    /// modified. ISO files are read directly through the built-in UDF reader (no
    /// virtual disk, no elevation); extracted folders are copied as-is.
    /// </summary>
    public static class MediaExtractor
    {
        public sealed class CopyProgress
        {
            public long BytesDone;
            public long BytesTotal;
            public int FilesDone;
            public int FilesTotal;
            public string CurrentFile;
            public int Percent { get { return BytesTotal > 0 ? (int)Math.Min(100, BytesDone * 100 / BytesTotal) : 0; } }
        }

        /// <summary>Reads an ISO's UDF file system and writes its contents to workspace\iso.</summary>
        public static long ExtractIso(string isoPath, Workspace ws, Action<string> log, Action<CopyProgress> progress, CancellationToken ct)
        {
            if (log == null) log = delegate { };
            if (progress == null) progress = delegate { };
            isoPath = Path.GetFullPath(isoPath);
            if (!File.Exists(isoPath)) throw new FileNotFoundException("ISO file not found: " + isoPath, isoPath);

            using (var iso = new UdfIsoReader(isoPath))
            {
                log(string.Format("ISO file system: UDF (volume '{0}'), {1} files, {2}.", iso.VolumeLabel, iso.FileCount, PathUtil.FormatBytes(iso.TotalSize)));
                var files = iso.EnumerateFiles();
                long total = 0;
                foreach (var f in files) total += f.Value.Size;
                if (files.Count == 0) throw new InvalidOperationException("The ISO appears to be empty.");

                Directory.CreateDirectory(ws.Root);
                var drive = new DriveInfo(Path.GetPathRoot(ws.Root));
                const long reserve = 256L * 1024 * 1024;
                if (drive.AvailableFreeSpace < total + reserve)
                {
                    throw new InvalidOperationException(string.Format(
                        "Not enough free space on {0}: the copy needs about {1}, but only {2} is available. Free some space or change the workspace folder in settings.json.",
                        drive.Name, PathUtil.FormatBytes(total), PathUtil.FormatBytes(drive.AvailableFreeSpace)));
                }

                log(string.Format("Extracting {0} files ({1}) to {2}", files.Count, PathUtil.FormatBytes(total), ws.IsoDir));
                try
                {
                    PathUtil.DeleteDirectoryIfExists(ws.IsoDir);
                    Directory.CreateDirectory(ws.IsoDir);
                    string dstRootExt = PathUtil.Extend(ws.IsoDir);

                    // Create directories first so empty folders are preserved.
                    foreach (var f in files)
                    {
                        string dst = Path.Combine(dstRootExt, f.Key.Replace('/', '\\'));
                        string dir = Path.GetDirectoryName(dst);
                        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    }

                    long done = 0;
                    int filesDone = 0;
                    var sw = Stopwatch.StartNew();
                    var throttle = Stopwatch.StartNew();
                    string current = "";

                    Action report = () =>
                    {
                        if (throttle.ElapsedMilliseconds < 120) return;
                        throttle.Restart();
                        progress(new CopyProgress { BytesDone = done, BytesTotal = total, FilesDone = filesDone, FilesTotal = files.Count, CurrentFile = current });
                    };

                    foreach (var f in files)
                    {
                        ct.ThrowIfCancellationRequested();
                        current = f.Key;
                        string dst = Path.Combine(dstRootExt, f.Key.Replace('/', '\\'));
                        using (var outStream = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                        {
                            iso.CopyFileTo(f.Value, outStream, n => { done += n; report(); }, ct);
                        }
                        filesDone++;
                        report();
                    }
                    progress(new CopyProgress { BytesDone = done, BytesTotal = total, FilesDone = filesDone, FilesTotal = files.Count, CurrentFile = "" });

                    if (!File.Exists(ws.InstallWim) && !File.Exists(ws.InstallEsd))
                    {
                        throw new InvalidOperationException("The ISO does not contain sources\\install.wim or sources\\install.esd. Is this a Windows installation ISO?");
                    }

                    log(string.Format("Extracted {0} ({1} files) in {2}.", PathUtil.FormatBytes(done), filesDone, PathUtil.FormatDuration(sw.Elapsed)));
                    return done;
                }
                catch
                {
                    // Never leave a half-extracted workspace behind.
                    try { PathUtil.DeleteDirectoryIfExists(ws.IsoDir); } catch { }
                    throw;
                }
            }
        }

        /// <summary>Copies an already-extracted media folder into workspace\iso.</summary>
        public static long ExtractFolder(string folderPath, Workspace ws, Action<string> log, Action<CopyProgress> progress, CancellationToken ct)
        {
            if (log == null) log = delegate { };
            folderPath = Path.GetFullPath(folderPath);
            if (!Directory.Exists(folderPath)) throw new DirectoryNotFoundException("Source folder not found: " + folderPath);
            if (PathUtil.IsSameOrUnder(ws.IsoDir, folderPath) || PathUtil.IsSameOrUnder(folderPath, ws.IsoDir))
                throw new InvalidOperationException("The source folder must not be the workspace\\iso folder itself.");
            return CopyTree(folderPath, ws, log, progress, ct, "media folder");
        }

        private static List<KeyValuePair<string, long>> EnumerateFiles(string root, CancellationToken ct)
        {
            var files = new List<KeyValuePair<string, long>>();
            string rootExt = PathUtil.Extend(root);
            var stack = new Stack<string>();
            stack.Push(rootExt);
            while (stack.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                string dir = stack.Pop();
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    string rel = f.Substring(rootExt.Length).TrimStart('\\');
                    long len = new FileInfo(f).Length;
                    files.Add(new KeyValuePair<string, long>(rel, len));
                }
                foreach (var d in Directory.EnumerateDirectories(dir))
                {
                    var attr = File.GetAttributes(d);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                    stack.Push(d);
                }
            }
            return files;
        }

        private static long CopyTree(string sourceRoot, Workspace ws, Action<string> log, Action<CopyProgress> progress, CancellationToken ct, string what)
        {
            if (progress == null) progress = delegate { };
            string srcRootExt = PathUtil.Extend(sourceRoot);

            var files = EnumerateFiles(sourceRoot, ct);
            long total = 0;
            foreach (var f in files) total += f.Value;
            if (files.Count == 0) throw new InvalidOperationException("The source " + what + " appears to be empty.");

            Directory.CreateDirectory(ws.Root);
            var drive = new DriveInfo(Path.GetPathRoot(ws.Root));
            const long reserve = 256L * 1024 * 1024;
            if (drive.AvailableFreeSpace < total + reserve)
            {
                throw new InvalidOperationException(string.Format(
                    "Not enough free space on {0}: the copy needs about {1}, but only {2} is available. Free some space or change the workspace folder in settings.json.",
                    drive.Name, PathUtil.FormatBytes(total), PathUtil.FormatBytes(drive.AvailableFreeSpace)));
            }

            log(string.Format("Copying {0} files ({1}) from {2} to {3}", files.Count, PathUtil.FormatBytes(total), what, ws.IsoDir));
            try
            {
                PathUtil.DeleteDirectoryIfExists(ws.IsoDir);
                Directory.CreateDirectory(ws.IsoDir);
                string dstRootExt = PathUtil.Extend(ws.IsoDir);

                foreach (var f in files)
                {
                    string dir = Path.GetDirectoryName(Path.Combine(dstRootExt, f.Key));
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                }

                var buffer = new byte[1 << 20];
                long done = 0;
                int filesDone = 0;
                var sw = Stopwatch.StartNew();
                var reportThrottle = Stopwatch.StartNew();

                Action<string> report = current =>
                {
                    if (reportThrottle.ElapsedMilliseconds < 120) return;
                    reportThrottle.Restart();
                    progress(new CopyProgress { BytesDone = done, BytesTotal = total, FilesDone = filesDone, FilesTotal = files.Count, CurrentFile = current });
                };

                foreach (var f in files)
                {
                    ct.ThrowIfCancellationRequested();
                    string src = Path.Combine(srcRootExt, f.Key);
                    string dst = Path.Combine(dstRootExt, f.Key);
                    using (var fin = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length))
                    using (var fout = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length))
                    {
                        int n;
                        while ((n = fin.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            fout.Write(buffer, 0, n);
                            done += n;
                            report(f.Key);
                        }
                    }
                    filesDone++;
                }
                progress(new CopyProgress { BytesDone = done, BytesTotal = total, FilesDone = filesDone, FilesTotal = files.Count, CurrentFile = "" });

                if (!File.Exists(ws.InstallWim) && !File.Exists(ws.InstallEsd))
                {
                    throw new InvalidOperationException("The source does not contain sources\\install.wim or sources\\install.esd. Is this a Windows installation ISO?");
                }

                log(string.Format("Copied {0} ({1} files) in {2}.", PathUtil.FormatBytes(done), filesDone, PathUtil.FormatDuration(sw.Elapsed)));
                return done;
            }
            catch
            {
                try { PathUtil.DeleteDirectoryIfExists(ws.IsoDir); } catch { }
                throw;
            }
        }
    }
}
