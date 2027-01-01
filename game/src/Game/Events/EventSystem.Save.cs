using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Game.Events;

public partial class EventSystem
{
    /// <summary>Set after a load: an event that throws (its scene wasn't rebuilt) restarts from 0
    /// instead of stopping the game.</summary>
    public bool Loaded;

    /// <summary>GiveAchievement inside a condition (true, so the condition reads like CB's nesting).</summary>
    static bool Award(int id) { ScpcbD.Core.Achievements.Give(id); return true; }

    public List<SaveData.EventSave> ExportEvents() =>
        _events.Select(e => new SaveData.EventSave { Name = e.Name, Room = e.Room.Index, State = e.State, State2 = e.State2, State3 = e.State3, Str = e.Str }).ToList();

    /// <summary>LoadGame's event block: events missing from the save had finished and are removed;
    /// the rest take their saved states, then CB's per-event resets.</summary>
    public void ImportEvents(List<SaveData.EventSave> saved)
    {
        Loaded = true;
        foreach (var e in _events.ToList())
        {
            var s = saved.FirstOrDefault(x => x.Name == e.Name && x.Room == e.Room.Index);
            if (s == null) { RemoveEvent(e); continue; }
            e.State = s.State; e.State2 = s.State2; e.State3 = s.State3; e.Str = s.Str;
            switch (e.Name)
            {
                case "room2sl": e.State = 0; e.Str = ""; break;
                case "dimension1499": if (e.State > 0) { e.State = 0; e.Str = ""; } break;
                case "room860": case "room205": e.Str = ""; break;
            }
        }
    }

    /// <summary>CanSave: false while SCP-1123's vision plays (room1123 states 1-6).</summary>
    public bool CanSave => _taking == null && !_events.Any(e => e.Name == "room1123" && PlayerRoom == e.Room && e.State > 0 && e.State < 7);
}
