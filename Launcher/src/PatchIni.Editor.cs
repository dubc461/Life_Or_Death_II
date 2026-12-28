using System;
using System.Collections.Generic;
using System.Linq;

namespace Lord2Shared
{
    // Only the setup launcher edits INI files. Parsing stays in PatchIni.cs.
    internal static partial class PatchIni
    {
        private static string Encode(string value)
        {
            return value.IndexOf(';') >= 0 || value.Trim() != value ? "\"" + value + "\"" : value;
        }

        internal static string Update(string text, IDictionary<string, string> updates)
        {
            if (updates == null || updates.Count == 0) return text;
            text = text ?? "";
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in updates)
            {
                if (!Sections.ContainsKey(pair.Key)) throw new ArgumentException("Unknown setting: " + pair.Key);
                string value = pair.Value ?? "";
                if (value.IndexOfAny(new[] { '"', '\0', '\r', '\n' }) >= 0)
                    throw new ArgumentException("Unexpected quote or line break in setting: " + pair.Key);
                values[pair.Key] = value;
            }

            string[] lines = text.Split('\n');
            var headers = new Dictionary<string, int>();
            var missing = new HashSet<string>(values.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (Entry entry in Read(lines, headers))
            {
                string value;
                if (!values.TryGetValue(entry.Key, out value)) continue;
                missing.Remove(entry.Key);
                if (value == entry.Value) continue;
                string line = lines[entry.Line];
                lines[entry.Line] = line.Substring(0, entry.Start) + (entry.Quoted ? value : Encode(value)) +
                                    line.Substring(entry.End);
            }

            if (missing.Count == 0) return string.Join("\n", lines);

            // Insert missing keys below their existing header. Only create
            // new sections if required, including for the in-memory handoff.
            string newline = text.Contains("\n") && !text.Contains("\r\n") ? "\n" : "\r\n";
            var added = new List<string>();
            foreach (var group in values.Keys.Where(missing.Contains).GroupBy(k => Sections[k]))
            {
                string block = string.Join(newline, group.Select(k => k + " = " + Encode(values[k])));
                int index;
                if (headers.TryGetValue(group.Key, out index))
                {
                    string line = lines[index];
                    lines[index] = line.TrimEnd('\r') + newline + block + (line.EndsWith("\r") ? "\r" : "");
                }
                else added.Add("[" + group.Key + "]" + newline + block);
            }
            string result = string.Join("\n", lines);
            if (added.Count == 0) return result;
            if (result.Length > 0 && !result.EndsWith("\n")) result += newline;
            return result + string.Join(newline + newline, added) + newline;
        }
    }
}
