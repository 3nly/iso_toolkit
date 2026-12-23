using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace IsoToolkit.Core
{
    public static class PathUtil
    {
        /// <summary>
        /// Returns the extended-length form (\\?\...) of an absolute path, but only when the
        /// path is long enough to need it; ordinary paths are returned unchanged so that
        /// callers without long-path configuration keep working.
        /// </summary>
        public static string Extend(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;

            // Long paths are converted without calling Path.GetFullPath, which itself throws
            // in processes that do not have long-path support enabled.
            bool unc = path.StartsWith(@"\\", StringComparison.Ordinal);
            bool rooted = path.Length >= 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
            if (path.Length >= 240 && (unc || rooted))
                return unc ? @"\\?\UNC\" + path.Substring(2) : @"\\?\" + path;

            string full = Path.GetFullPath(path);
            bool fullUnc = full.StartsWith(@"\\", StringComparison.Ordinal);
            if (full.Length < 240) return full;
            if (fullUnc) return @"\\?\UNC\" + full.Substring(2);
            return @"\\?\" + full;
        }

        public static void EnsureDirectory(string dir)
        {
            if (!Directory.Exists(Extend(dir))) Directory.CreateDirectory(Extend(dir));
        }

        public static void DeleteDirectoryIfExists(string dir)
        {
            if (Directory.Exists(Extend(dir))) Directory.Delete(Extend(dir), true);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "-";
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int u = 0;
            while (v >= 1024 && u < units.Length - 1) { v /= 1024; u++; }
            return u == 0 ? string.Format("{0} {1}", bytes, units[u]) : string.Format("{0:0.##} {1}", v, units[u]);
        }

        public static string FormatDuration(TimeSpan t)
        {
            if (t.TotalHours >= 1) return string.Format("{0}h {1}m {2}s", (int)t.TotalHours, t.Minutes, t.Seconds);
            if (t.TotalMinutes >= 1) return string.Format("{0}m {1}s", t.Minutes, t.Seconds);
            return string.Format("{0:0.0}s", t.TotalSeconds);
        }

        public static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(Extend(path), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        public static bool LooksLikeDriveRoot(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string full;
            try { full = Path.GetFullPath(path); } catch { return false; }
            return string.Equals(full.TrimEnd('\\'), Path.GetPathRoot(full).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when child is inside parent (or equal to it).</summary>
        public static bool IsSameOrUnder(string child, string parent)
        {
            if (string.IsNullOrEmpty(child) || string.IsNullOrEmpty(parent)) return false;
            string c = Path.GetFullPath(child).TrimEnd('\\') + "\\";
            string p = Path.GetFullPath(parent).TrimEnd('\\') + "\\";
            return c.StartsWith(p, StringComparison.OrdinalIgnoreCase);
        }
    }
}
