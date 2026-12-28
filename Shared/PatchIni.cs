using System;
using System.Collections.Generic;

namespace Lord2Shared
{
    // Lexical rules shared by the configuration loader and the INI editor.
    internal static partial class PatchIni
    {
        private static readonly Dictionary<string, string> Sections = CreateSections();

        private static void Add(Dictionary<string, string> map, string section, string names)
        {
            foreach (string name in names.Split(' ')) map.Add(name, section);
        }

        private static Dictionary<string, string> CreateSections()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Add(map, "display", "windowed scale keep_aspect resolution fps_cap high_res_timer async_present present_coalesce_ms smooth_scale");
            Add(map, "gameplay", "idle_tick_ms edge_scroll_fix scroll_max_step scroll_interval_ms arrow_key_scroll arrow_scroll_step help_new_units_first keyboard_skip_only");
            Add(map, "clock", "max_dt_ms pause_on_unfocus game_speed");
            Add(map, "paths", "cd_dir bgm_file");
            Add(map, "compat", "single_instance peek_msg_fix no_alttab_kill skip_avi skip_avi_on_error fix_cd_path cp936_hooks font_fallback");
            foreach (var fix in Lord2Patch.PatchConfig.Fixes)
                map.Add(fix.Key, fix.Value.Section);
            Add(map, "saves", "quick_save_enable quick_save_dir quick_save_key quick_load_key mission_briefing");
            Add(map, "debug", "debug_log log_file");
            return map;
        }

        internal sealed class Entry
        {
            internal string Key, Value;
            internal int Line, Start, End;
            internal bool Quoted;
        }

        // Offsets refer to the original line, excluding surrounding quotes.
        // Both the reader and the editor ignore unknown or misplaced keys.
        internal static IEnumerable<Entry> Read(string[] lines, Dictionary<string, int> headers = null)
        {
            string section = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i], trimmed = line.TrimStart();
                if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#') continue;
                if (trimmed[0] == '[')
                {
                    section = "";
                    int endHeader = trimmed.IndexOf(']');
                    if (endHeader < 2) continue;
                    string tail = trimmed.Substring(endHeader + 1).TrimStart();
                    if (tail.Length != 0 && tail[0] != ';' && tail[0] != '#') continue;
                    section = trimmed.Substring(1, endHeader - 1).Trim().ToLowerInvariant();
                    if (headers != null) headers[section] = i;
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string scope;
                if (!Sections.TryGetValue(key, out scope) || scope != section) continue;

                int start = eq + 1;
                while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
                bool quoted = start < line.Length && line[start] == '"';
                int end;
                if (quoted)
                {
                    start++;
                    end = line.IndexOf('"', start);
                    if (end < 0) continue;
                    string tail = line.Substring(end + 1).TrimStart();
                    if (tail.Length != 0 && tail[0] != ';' && tail[0] != '#') continue;
                }
                else
                {
                    end = line.IndexOf(';', start);
                    if (end < 0) end = line.Length;
                    while (end > start && char.IsWhiteSpace(line[end - 1])) end--;
                    if (line.IndexOf('"', start, end - start) >= 0) continue;
                    // Insert a previously empty value before the padding/comment.
                    if (start == end)
                    {
                        start = eq + 1;
                        if (start < line.Length && line[start] == ' ') start++;
                        end = start;
                    }
                }
                yield return new Entry { Key = key, Value = line.Substring(start, end - start),
                    Line = i, Start = start, End = end, Quoted = quoted };
            }
        }
    }
}
