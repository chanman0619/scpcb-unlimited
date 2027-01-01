namespace ScpcbD.World.Npcs;

// Names to show for people who were given none, or whose own got lost in their node's (user 2027-01-01: "npcs that say they are
// blinking have weird garbled names or underscore names"): Godot writes "Dr_ Chen" for "Dr. Chen", and "@CharacterBody3D@197969"
// for the second one of a name. Saves from before then hold those as the name to show.
public partial class NpcHuman
{
    string? _shown, _shownOf; HumanRole _shownRole;
    /// <summary>A node name Godot made up (or the bare kind), which says nothing about who it is.</summary>
    public static bool MadeUp(string name) => name == "" || name.Contains('@') || name.Contains("CharacterBody3D") || name.StartsWith("NpcHuman_") || name is "ClassD" or "Clerk" or "NpcHuman";
    /// <summary>The name without what Godot did to it; null if there's nothing of one left.</summary>
    static string? RealName(string? name) => name == null || MadeUp(name) ? null : name.Contains("_ ") ? name.Replace("_ ", ". ") : name;

    /// <summary>The same string every time (ScpNumber tells by it whether the name changed).</summary>
    string ShownName()
    {
        var node = NodeName; if (_shown != null && ReferenceEquals(node, _shownOf) && _shownRole == Role) return _shown;
        _shownOf = node; _shownRole = Role;
        return _shown = RealName(node) ?? Role switch
        {
            HumanRole.Guard => "Guard",
            HumanRole.Scientist => "Dr. " + Population.SurnameFor(node),
            HumanRole.ClassD => "D-" + DNumber,
            _ => Type switch { Kind.Guard => "Guard", Kind.Clerk => "Researcher", _ => Skin.StartsWith("m_s") ? "Researcher" : "Class-D" },
        };
    }
}
