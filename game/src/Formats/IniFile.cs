using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ScpcbD.Formats;

/// <summary>
/// INI parser matching SCP:CB's GetINIString behaviour: sections and keys are
/// case-insensitive, values are trimmed, ';' starts a comment line. Section order is kept,
/// because the map generator iterates room templates in file order.
/// </summary>
public sealed class IniFile
{
    public sealed class Section
    {
        public string Name = "";
        public readonly Dictionary<string, string> Values = new(StringComparer.OrdinalIgnoreCase);

        public string Get(string key, string def = "") => Values.TryGetValue(key, out var v) ? v : def;

        public int GetInt(string key, int def = 0)
        {
            var v = Get(key);
            if (v.Equals("true", StringComparison.OrdinalIgnoreCase)) return 1;
            if (v.Equals("false", StringComparison.OrdinalIgnoreCase)) return 0;
            return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : def;
        }

        public float GetFloat(string key, float def = 0) =>
            float.TryParse(Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : def;
    }

    public readonly List<Section> Sections = new();
    readonly Dictionary<string, Section> _byName = new(StringComparer.OrdinalIgnoreCase);

    public Section? this[string name] => _byName.TryGetValue(name, out var s) ? s : null;

    public static IniFile Load(string path) => Parse(File.ReadAllLines(path));

    public static IniFile Parse(IEnumerable<string> lines)
    {
        var ini = new IniFile();
        Section? cur = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == ';') continue;
            if (line[0] == '[' && line.EndsWith(']'))
            {
                var name = line[1..^1].Trim();
                if (!ini._byName.TryGetValue(name, out cur))
                {
                    cur = new Section { Name = name };
                    ini.Sections.Add(cur);
                    ini._byName[name] = cur;
                }
                continue;
            }
            int eq = line.IndexOf('=');
            if (cur == null || eq <= 0) continue;
            var key = line[..eq].Trim();
            // The first value wins, like GetINIString's linear scan.
            cur.Values.TryAdd(key, line[(eq + 1)..].Trim());
        }
        return ini;
    }
}
