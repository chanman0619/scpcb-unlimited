using System.Collections.Generic;

namespace ScpcbD.Formats;

public enum RoomShape { None = 0, Room1 = 1, Room2 = 2, Room2C = 3, Room3 = 4, Room4 = 5 }

/// <summary>A room template from Data\rooms.ini (LoadRoomTemplates in MapSystem.bb).</summary>
public sealed class RoomTemplate
{
    public int Id;
    public string Name = "";
    public string Description = "";
    public string MeshPath = "";
    public RoomShape Shape;
    public int[] Zones = new int[5];
    public int Commonness;
    public bool Large, DisableDecals, UseLightCones, DisableOverlapCheck;

    public static List<RoomTemplate> LoadAll(IniFile ini, out List<string> ambience)
    {
        var list = new List<RoomTemplate>();
        ambience = new List<string>();
        foreach (var s in ini.Sections)
        {
            if (s.Name.Equals("room ambience", System.StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 1; s.Get("ambience" + i) is { Length: > 0 } a; i++) ambience.Add(a);
                continue;
            }
            var rt = new RoomTemplate
            {
                Id = list.Count,
                Name = s.Name.ToLowerInvariant(),
                Description = s.Get("descr"),
                MeshPath = s.Get("mesh path"),
                Shape = s.Get("shape").ToLowerInvariant() switch
                {
                    "room1" or "1" => RoomShape.Room1,
                    "room2" or "2" => RoomShape.Room2,
                    "room2c" or "2c" => RoomShape.Room2C,
                    "room3" or "3" => RoomShape.Room3,
                    "room4" or "4" => RoomShape.Room4,
                    _ => RoomShape.None,
                },
                Commonness = System.Math.Clamp(s.GetInt("commonness"), 0, 100),
                Large = s.GetInt("large") != 0,
                DisableDecals = s.GetInt("disabledecals") != 0,
                UseLightCones = s.GetInt("usevolumelighting") != 0,
                DisableOverlapCheck = s.GetInt("disableoverlapcheck") != 0,
            };
            for (int i = 0; i < 5; i++) rt.Zones[i] = s.GetInt("zone" + (i + 1));
            list.Add(rt);
        }
        return list;
    }
}
