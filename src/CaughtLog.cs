using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace SpiderCocoon
{
    // For a catch that must not let an error through (a hook into the game or another mod, a per-frame visual): the error is
    // written to the log the first time each place catches that type of error, so a real bug can be found. Search for [CAUGHT].
    internal static class CaughtLog
    {
        // a value tuple, so a catch that fires every frame allocates nothing here once its line is written
        private static readonly ConcurrentDictionary<(string, int, Type), bool> seen = new ConcurrentDictionary<(string, int, Type), bool>();

        // places caught since the last play-stats report that had room for them: the place and the error type only
        private static readonly ConcurrentDictionary<(string file, int line, Type type), string> unsent =
            new ConcurrentDictionary<(string file, int line, Type type), string>();

        // nothing is kept for the play stats without a Yes
        internal static void Forget() { if (!unsent.IsEmpty) unsent.Clear(); }

        // Up to "most" report keys, such as "caught Plugin.Postfix:14384 NullReferenceException", and empties the list.
        // Never the message or "what": either can hold a player's name or a file path.
        internal static List<string> Take(int most)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<(string file, int line, Type type), string> kv in unsent)
            {
                if (keys.Count >= most) break;
                string type = kv.Key.type.Name;
                keys.Add("caught " + Path.GetFileNameWithoutExtension(kv.Key.file) + "." + kv.Value + ":" + kv.Key.line
                    + (type.EndsWith("Exception", StringComparison.Ordinal) ? " " + type : ""));
            }
            unsent.Clear();
            return keys;
        }

        // the project's PathMap makes the file path relative, so no folder of this machine ends up in the released DLL
        internal static void Once(Exception e, string what = null, [CallerMemberName] string member = "", [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        {
            var place = (file, line, e.GetType());
            unsent.TryAdd(place, member);   // every time, so a later round's report has it too
            if (seen.TryAdd(place, true))
                Plugin.Log?.LogWarning("[CAUGHT] " + Path.GetFileName(file) + " " + member + " (line " + line + "), logged once: " + (what == null ? "" : what + ": ") + e);
        }
    }
}
