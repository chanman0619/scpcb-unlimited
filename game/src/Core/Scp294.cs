using ScpcbD.Formats;

namespace ScpcbD.Core;

/// <summary>
/// Data\SCP-294.ini and GetINISectionLocation's matching: a drink is found when the typed text
/// occurs in a section header right after "[" or "|" (so it matches a prefix of any alias), using
/// only the first occurrence in each header, as CB does.
/// </summary>
public static class Scp294
{
    static IniFile? _ini;
    static IniFile Ini => _ini ??= IniFile.Load(GamePaths.Resolve("Data\\SCP-294.ini"));

    public static IniFile.Section? Find(string query)
    {
        query = query.ToLowerInvariant();
        if (query == "") return null;
        foreach (var s in Ini.Sections)
        {
            string header = "[" + s.Name.ToLowerInvariant() + "]";
            int i = header.IndexOf(query, System.StringComparison.Ordinal);
            if (i > 0 && (header[i - 1] == '[' || header[i - 1] == '|')) return s;
        }
        return null;
    }

    /// <summary>"Cup of X" / "a cup of X" prefixes stripped, lower-cased and trimmed.</summary>
    public static string Strip(string name)
    {
        name = name.Trim().ToLowerInvariant();
        if (name.StartsWith("a cup of ")) name = name[9..];
        else if (name.StartsWith("cup of ")) name = name[7..];
        return name;
    }
}
