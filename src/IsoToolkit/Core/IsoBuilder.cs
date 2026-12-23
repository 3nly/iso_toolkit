using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace IsoToolkit.Core
{
    /// <summary>Builds a bootable BIOS + UEFI ISO from the workspace media using oscdimg.exe.</summary>
    public static class IsoBuilder
    {
        public static IEnumerable<string> CandidatePaths(string configured, string exeDir, string rootDir)
        {
            if (!string.IsNullOrWhiteSpace(configured)) yield return configured;
            if (!string.IsNullOrWhiteSpace(exeDir))
            {
                yield return Path.Combine(exeDir, "oscdimg.exe");
                yield return Path.Combine(exeDir, "Bin", "oscdimg.exe");
            }
            if (!string.IsNullOrWhiteSpace(rootDir))
            {
                yield return Path.Combine(rootDir, "Bin", "oscdimg.exe");
                yield return Path.Combine(rootDir, "bin", "oscdimg.exe");
            }
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] bases = { pf86, pf };
            string[] tools =
            {
                @"Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe",
                @"Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\x86\Oscdimg\oscdimg.exe",
                @"Windows Kits\8.1\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe",
                @"Windows Kits\8.1\Assessment and Deployment Kit\Deployment Tools\x86\Oscdimg\oscdimg.exe"
            };
            foreach (var b in bases)
                foreach (var t in tools)
                    if (!string.IsNullOrEmpty(b)) yield return Path.Combine(b, t);

            // PATH lookup
            string env = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in env.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                string candidate = null;
                try { candidate = Path.Combine(dir.Trim().Trim('"'), "oscdimg.exe"); } catch { }
                if (candidate != null) yield return candidate;
            }
        }

        public static string FindOscdimg(string configured, string exeDir, string rootDir)
        {
            foreach (var p in CandidatePaths(configured, exeDir, rootDir))
            {
                try { if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) return Path.GetFullPath(p); }
                catch { }
            }
            return null;
        }

        public static string SanitizeLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return "WIN_ITK";
            var sb = new StringBuilder();
            foreach (char c in label.Trim().ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-') sb.Append(c);
                else if (c == ' ') sb.Append('_');
            }
            string s = sb.ToString().Trim('_', '-');
            if (s.Length == 0) s = "WIN_ITK";
            if (s.Length > 32) s = s.Substring(0, 32);
            return s;
        }

        /// <summary>Builds the -bootdata argument; returns null when no boot files exist.</summary>
        public static string BuildBootDataArgument(string isoDir)
        {
            string bios = Path.Combine(isoDir, "boot", "etfsboot.com");
            string uefi = Path.Combine(isoDir, "efi", "microsoft", "boot", "efisys.bin");
            bool hasBios = File.Exists(bios);
            bool hasUefi = File.Exists(uefi);
            if (!hasBios && !hasUefi) return null;
            if (hasBios && hasUefi)
                return "-bootdata:2#p0,e,b\"" + bios + "\"#pEF,e,b\"" + uefi + "\"";
            if (hasBios)
                return "-bootdata:1#p0,e,b\"" + bios + "\"";
            return "-bootdata:1#pEF,e,b\"" + uefi + "\"";
        }

        public static string BuildArguments(string isoDir, string outputIso, string label)
        {
            isoDir = Path.GetFullPath(isoDir).TrimEnd('\\');
            outputIso = Path.GetFullPath(outputIso);
            string bootData = BuildBootDataArgument(isoDir);
            if (bootData == null)
                throw new InvalidOperationException("Boot sector files were not found (boot\\etfsboot.com and efi\\microsoft\\boot\\efisys.bin). The workspace media does not look like a bootable Windows ISO layout.");

            // oscdimg expects the -bootdata token with embedded quotes around each boot file,
            // so it is intentionally not passed through CommandRunner.Quote.
            return string.Format("{0} -m -o -u2 -udfver102 -h -l\"{1}\" \"{2}\" \"{3}\"",
                bootData, SanitizeLabel(label), isoDir, outputIso);
        }

        public static CommandResult Build(string oscdimgPath, string isoDir, string outputIso, string label, Action<string> log, CancellationToken ct, out string sha256)
        {
            sha256 = null;
            if (log == null) log = delegate { };
            if (string.IsNullOrWhiteSpace(oscdimgPath) || !File.Exists(oscdimgPath))
                throw new FileNotFoundException("oscdimg.exe was not found. Install the Windows ADK Deployment Tools or place oscdimg.exe in the Bin folder and set its path in the Build tab.", oscdimgPath ?? "oscdimg.exe");
            if (!Directory.Exists(isoDir)) throw new DirectoryNotFoundException("Workspace media folder not found: " + isoDir);
            if (!File.Exists(Path.Combine(isoDir, "sources", "install.wim")))
                throw new InvalidOperationException("sources\\install.wim was not found in the workspace media.");

            string outDir = Path.GetDirectoryName(Path.GetFullPath(outputIso));
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            if (File.Exists(outputIso))
            {
                log("Removing existing output file: " + outputIso);
                File.Delete(outputIso);
            }

            string args = BuildArguments(isoDir, outputIso, label);
            log("Building ISO with " + oscdimgPath);
            log("oscdimg.exe " + args);
            var res = CommandRunner.Run(oscdimgPath, args, line => log("  | " + line), ct);
            if (res.Success && File.Exists(outputIso))
            {
                sha256 = PathUtil.Sha256File(outputIso);
                log("ISO created: " + outputIso);
                log("Size: " + PathUtil.FormatBytes(new FileInfo(outputIso).Length));
                log("SHA256: " + sha256);
            }
            else
            {
                log("oscdimg.exe failed with exit code " + res.ExitCode + ". " + res.CombinedOutput.Trim());
            }
            return res;
        }
    }
}
