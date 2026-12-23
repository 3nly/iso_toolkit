using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace IsoToolkit.Core
{
    /// <summary>Result of an external command invocation.</summary>
    public sealed class CommandResult
    {
        public string FileName { get; set; }
        public string Arguments { get; set; }
        public int ExitCode { get; set; }
        public string StandardOutput { get; set; }
        public string StandardError { get; set; }
        public bool Canceled { get; set; }

        public bool Success
        {
            get { return !Canceled && (ExitCode == 0 || ExitCode == 3010); }
        }

        public string CombinedOutput
        {
            get
            {
                var sb = new StringBuilder();
                if (!string.IsNullOrEmpty(StandardOutput)) sb.Append(StandardOutput);
                if (!string.IsNullOrEmpty(StandardError))
                {
                    if (sb.Length > 0) sb.AppendLine();
                    sb.Append(StandardError);
                }
                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// Runs console tools (dism.exe, oscdimg.exe, reg.exe) with streamed output.
    /// No shell is involved: arguments are passed directly to CreateProcess, so
    /// there is no cmd.exe metacharacter interpretation.
    /// </summary>
    public static class CommandRunner
    {
        public static CommandResult Run(string fileName, string arguments, Action<string> onLine = null, CancellationToken ct = default(CancellationToken))
        {
            var result = new CommandResult { FileName = fileName, Arguments = arguments };
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            var gate = new object();

            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(fileName) ?? Environment.CurrentDirectory
            };

            using (var process = new Process())
            {
                process.StartInfo = psi;
                process.OutputDataReceived += (s, e) => Collect(e.Data, stdout, onLine, gate);
                process.ErrorDataReceived += (s, e) => Collect(e.Data, stderr, onLine, gate);

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                using (ct.Register(() =>
                {
                    try { if (!process.HasExited) process.Kill(); }
                    catch { /* already gone */ }
                }))
                {
                    process.WaitForExit();
                }

                // Flush asynchronous readers.
                process.WaitForExit();
                result.Canceled = ct.IsCancellationRequested;
                result.ExitCode = result.Canceled ? -1 : process.ExitCode;
            }

            result.StandardOutput = stdout.ToString();
            result.StandardError = stderr.ToString();
            return result;
        }

        private static void Collect(string data, StringBuilder sink, Action<string> onLine, object gate)
        {
            if (data == null) return;
            lock (gate)
            {
                sink.AppendLine(data);
            }
            if (onLine == null) return;
            // DISM progress lines use carriage returns without line feeds.
            foreach (var piece in data.Split(new[] { '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = Clean(piece);
                if (line.Length > 0) onLine(line);
            }
        }

        /// <summary>Strips ANSI escapes and control characters from a tool output line.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\x1b')
                {
                    // Skip a complete ANSI escape sequence: ESC [ params... final-byte
                    if (i + 1 < text.Length && text[i + 1] == '[')
                    {
                        i += 2;
                        while (i < text.Length && (text[i] < '@' || text[i] > '~')) i++;
                    }
                    continue;
                }
                if (c == '\b')
                {
                    if (sb.Length > 0) sb.Length--;
                    continue;
                }
                if (char.IsControl(c) && c != '\t') continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        /// <summary>Quotes one argument for a standard Windows command line parser.</summary>
        public static string Quote(string arg)
        {
            if (arg == null) return "\"\"";
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"', '&', '|', '<', '>', '^', '(', ')' }) < 0)
                return arg;
            var sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                    continue;
                }
                if (backslashes > 0) { sb.Append('\\', backslashes); backslashes = 0; }
                sb.Append(c);
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string JoinArgs(params string[] args)
        {
            var sb = new StringBuilder();
            foreach (var a in args)
            {
                if (a == null) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Quote(a));
            }
            return sb.ToString();
        }
    }
}
