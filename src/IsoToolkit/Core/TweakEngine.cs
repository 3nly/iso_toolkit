using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace IsoToolkit.Core
{
    public sealed class TweakApplyResult
    {
        public int TweaksApplied { get; set; }
        public int TweaksSkipped { get; set; }
        public int ValuesWritten { get; set; }
        public List<string> Errors { get; private set; }

        public TweakApplyResult() { Errors = new List<string>(); }
    }

    /// <summary>Applies TweakDefinitions to the offline hives of a mounted image.</summary>
    public static class TweakEngine
    {
        public static TweakApplyResult Apply(string mountDir, IEnumerable<TweakDefinition> tweaks, int buildNumber, Action<string> log)
        {
            if (log == null) log = delegate { };
            var result = new TweakApplyResult();
            var requested = (tweaks ?? Enumerable.Empty<TweakDefinition>()).ToList();
            var list = requested.Where(t => t.AppliesTo(buildNumber)).ToList();
            result.TweaksSkipped = requested.Count - list.Count;

            if (list.Count == 0)
            {
                log(requested.Count == 0 ? "No registry tweaks selected." : "No selected tweak applies to this Windows version; nothing to do.");
                return result;
            }

            var hives = new Dictionary<HiveKind, OfflineHive>();
            var hiveErrors = new Dictionary<HiveKind, string>();
            try
            {
                foreach (var kind in list.SelectMany(t => t.Edits).Select(e => e.Hive).Distinct())
                {
                    try
                    {
                        hives[kind] = OfflineHive.Load(mountDir, kind, log);
                    }
                    catch (Exception ex)
                    {
                        hiveErrors[kind] = ex.Message;
                        log("ERROR loading " + OfflineHive.DisplayName(kind) + ": " + ex.Message);
                    }
                }

                foreach (var tweak in list)
                {
                    int written = 0;
                    string failure = null;
                    foreach (var edit in tweak.Edits)
                    {
                        OfflineHive hive;
                        if (!hives.TryGetValue(edit.Hive, out hive))
                        {
                            string reason;
                            hiveErrors.TryGetValue(edit.Hive, out reason);
                            failure = "hive unavailable: " + OfflineHive.DisplayName(edit.Hive) + (reason != null ? " (" + reason + ")" : "");
                            break;
                        }
                        try
                        {
                            using (var key = hive.OpenSubKey(edit.KeyPath, true))
                            {
                                if (key == null) { failure = "could not open key " + edit.KeyPath; break; }
                                key.SetValue(edit.ValueName ?? string.Empty, edit.Value, edit.Kind);
                                written++;
                            }
                        }
                        catch (Exception ex)
                        {
                            failure = string.Format("{0}\\{1}: {2}", edit.KeyPath, edit.ValueName, ex.Message);
                            break;
                        }
                    }

                    if (failure == null)
                    {
                        result.TweaksApplied++;
                        result.ValuesWritten += written;
                        log(string.Format("Tweak applied: {0} ({1} value(s))", tweak.Title, written));
                    }
                    else
                    {
                        result.Errors.Add(tweak.Title + ": " + failure);
                        log(string.Format("ERROR applying tweak '{0}': {1}", tweak.Title, failure));
                    }
                }
            }
            finally
            {
                foreach (var hive in hives.Values)
                {
                    try { hive.Dispose(); } catch { }
                }
            }

            return result;
        }
    }
}
