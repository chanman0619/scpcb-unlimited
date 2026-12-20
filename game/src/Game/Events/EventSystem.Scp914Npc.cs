using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// NPCs at SCP-914 (user 2026-12-20). A planner offers the machine to an NPC nearby with something to refine:
///   scientists know the settings that help them get out: keycards on "fine" (a level up), the S-NAV on "very fine"
///     (the Ultimate), a gas mask on "fine";
///   guards take their keycard up on "fine" to reach the higher levels where the SCPs are;
///   Class-D fumble it: any item, any setting - and a group of them may talk one of their own into the intake booth.
/// The NPC puts the item in the intake, turns the knob and winds the key at the panel, waits, and takes what comes
/// out of the output booth. Anyone standing in the intake when it runs is refined like the player is (rough kills,
/// coarse cuts them up, fine and very fine leave them faster). The machine now finishes a run with the player
/// anywhere (it used to stop whenever the player left the room).
/// </summary>
public partial class EventSystem
{
    NpcHuman? _914User;
    ulong _914NextNpc;
    static readonly bool Log914 = System.Array.IndexOf(CmdArgs.All, "--914npclog") >= 0;

    void Register914Npc() => NpcHuman.StationPlanners["914"] = Plan914;

    static float KnobFor(string setting) => setting switch { "rough" => 90, "coarse" => 40, "fine" => -40, "very fine" => -90, _ => 0 };

    Vector3 G(Vector3 b, float dy = 0) => Units.FromBlitz(b.X, b.Y + dy, b.Z);

    /// <summary>Where an NPC stands to work the knob and the key: in front of the panel, toward the room's middle.</summary>
    Vector3? PanelSpot(EventInstance e, float floorY)
    {
        if (_914Key == null) return null;
        var key = _914Key.Holder.GlobalPosition;
        var mid = Units.FromBlitz(e.Room.X, 0, e.Room.Z);
        var to = new Vector3(mid.X - key.X, 0, mid.Z - key.Z);
        if (to.LengthSquared() < 0.01f) return null;
        var at = key + to.Normalized() * 0.9f;
        return new Vector3(at.X, floorY, at.Z);
    }

    NpcHuman.StationJob? Plan914(NpcHuman h)
    {
        if (Find("914") is not { } e || e.State != 0 || Engine.GetPhysicsFrames() < _914NextNpc) return null;
        if (_914User != null && IsInstanceValid(_914User) && _914User.OnStationJob) return null;
        var o2 = Obj(e, 2); var o3 = Obj(e, 3);
        var intake = G(o2); var output = G(o3);
        var me = h.GlobalPosition;
        if (new Vector2(me.X - intake.X, me.Z - intake.Z).Length() > 22 || Mathf.Abs(me.Y - intake.Y) > 3) return null;
        float floorY = me.Y;
        if (PanelSpot(e, floorY) is not { } panel) return null;
        intake.Y = output.Y = floorY;

        // what it wants to do
        ItemNode? item = null; string setting = "1:1"; NpcHuman? volunteer = null;
        ItemNode? BestCard(int below) => h.Pack.Where(i => IsInstanceValid(i) && NpcHuman.CardLevelOf(i.Data.TempName) is > 0 and var l && l < below)
            .OrderByDescending(i => NpcHuman.CardLevelOf(i.Data.TempName)).FirstOrDefault();
        switch (h.Role)
        {
            case HumanRole.Scientist:
                if (BestCard(5) is { } sc) { item = sc; setting = "fine"; }
                else if (h.Pack.FirstOrDefault(i => IsInstanceValid(i) && i.Data.TempName == "nav" && i.Data.Template.Name != "S-NAV Navigator Ultimate") is { } nav) { item = nav; setting = "very fine"; }
                else if (h.Pack.FirstOrDefault(i => IsInstanceValid(i) && i.Data.TempName == "gasmask") is { } gm) { item = gm; setting = "fine"; }
                break;
            case HumanRole.Guard:
                if (BestCard(5) is { } gc) { item = gc; setting = "fine"; }
                break;
            case HumanRole.ClassD:
                setting = Rand(1, 100) switch { <= 25 => "rough", <= 50 => "coarse", <= 70 => "1:1", <= 90 => "fine", _ => "very fine" };
                var mates = h.Group?.Members.Where(m => m != h && m.Role == HumanRole.ClassD && !m.IsDead && m.KnockedOut <= 0 && !m.OnStationJob && m.GlobalPosition.DistanceTo(me) < 12).ToArray();
                if (mates is { Length: > 0 } && Rand(1, 100) <= 40) volunteer = mates[Rand(0, mates.Length - 1)];
                else
                {
                    var any = h.Pack.Where(i => IsInstanceValid(i) && !ScpcbD.World.Guns.IsGun(i.Data.TempName)).ToList();
                    if (any.Count > 0) item = any[Rand(0, any.Count - 1)];
                }
                break;
        }
        if (item == null && volunteer == null) return null;

        var job = new NpcHuman.StationJob { Name = "914" };
        if (item != null)
            job.Step(intake, 35, n =>
            {
                if (!n.Pack.Contains(item)) return true;
                n.SetDown(item, intake);
                if (Log914) GD.Print($"[914npc] {n.Name} puts {item.Data.Name} in the intake");
                return true;
            });
        else
        {
            // a Class-D's mate talked into the booth: it walks in and stands there; the leader waits for it
            var vj = new NpcHuman.StationJob { Name = "914 booth" };
            vj.Step(intake, 0, n => e.State != 0, null, 70 * 40);
            vj.Step(null, 0, n => e.State == 0, null, 70 * 20);
            vj.End = (n, done) => n.StationRest(70 * 600);
            volunteer!.StartStationJob(vj);
            if (Log914) GD.Print($"[914npc] {h.Name} talks {volunteer.Name} into the intake booth");
            job.Step(panel, 20, n => !IsInstanceValid(volunteer) || volunteer.IsDead || !volunteer.OnStationJob
                || new Vector2(volunteer.GlobalPosition.X - intake.X, volunteer.GlobalPosition.Z - intake.Z).Length() < 0.7f, null, 70 * 40);
        }
        job.Step(panel, 50, n => Start914Npc(e, n, setting), _914Key!.Holder.GlobalPosition);
        job.Step(null, 0, n => e.State == 0, _914Key!.Holder.GlobalPosition, 70 * 20);
        if (item != null)
            job.Step(output, 30, n =>
            {
                foreach (var it in Facility.Items.ToList())
                {
                    if (!IsInstanceValid(it) || it.Data.Picked) continue;
                    var ib = B(it.GlobalPosition);
                    if (new Vector2(ib.X - o3.X, ib.Z - o3.Z).Length() >= 180 * RS) continue;
                    n.TakeIntoPack(it);
                    if (Log914) GD.Print($"[914npc] {n.Name} takes {it.Data.Name} ({it.Data.TempName}) from the output");
                }
                return true;
            });
        job.End = (n, done) => { if (_914User == n) _914User = null; _914NextNpc = Engine.GetPhysicsFrames() + 70 * 60; n.StationRest(70 * 300); };
        _914User = h;
        if (Log914) GD.Print($"[914npc] {h.Name} ({h.Role}) plans {(item != null ? item.Data.Name : "a person")} on {setting}");
        return job;
    }

    /// <summary>The NPC at the panel: knob to the setting, key wound - if the intake still has something in it.</summary>
    bool Start914Npc(EventInstance e, NpcHuman n, string setting)
    {
        if (e.State != 0) return true;
        var o2 = Obj(e, 2);
        bool loaded = Facility.Items.Any(it => IsInstanceValid(it) && !it.Data.Picked && new Vector2(B(it.GlobalPosition).X - o2.X, B(it.GlobalPosition).Z - o2.Z).Length() < 180 * RS)
            || NpcHuman.All.Any(h => IsInstanceValid(h) && !h.IsDead && new Vector2(B(h.GlobalPosition).X - o2.X, B(h.GlobalPosition).Z - o2.Z).Length() < 160 * RS);
        if (!loaded) return true;   // someone took it out: nothing to do
        _914KnobRoll = KnobFor(setting);
        e.State = 1;
        if (_914Knob != null) _914Machine = Sfx.Play3D(_914Knob.Holder, "SFX\\SCP\\914\\Refining.ogg", 10);
        if (Facility.DoorFor(e.Room.RoomDoors[1]) is { } d1) Sfx.Play3D(d1, "SFX\\SCP\\914\\DoorClose.ogg");
        if (Player.GlobalPosition.DistanceTo(n.GlobalPosition) < 5)
            Messages.Show(n.Role == HumanRole.ClassD ? $"{n.DisplayName} twists the knob without looking and cranks the key." : $"{n.DisplayName} sets the knob to \"{setting.ToUpperInvariant()}\" and winds the key.", 70 * 4);
        if (Log914) GD.Print($"[914npc] {n.Name} starts SCP-914 on {setting}");
        return true;
    }

    /// <summary>Someone was in the intake booth: refined, and out of the output booth.</summary>
    void Refine914Npc(NpcHuman h, string setting, Vector3 o3)
    {
        var feet = G(o3, 0.4f);
        h.WarpTo(feet);
        bool near = Player.GlobalPosition.DistanceTo(feet) < 5;
        switch (setting)
        {
            case "rough":
                for (int i = 0; i < 4; i++) Decals.SpawnOnFloor(h, Rand(15, 16), feet + new Vector3(Rnd(-0.4f, 0.4f), 0, Rnd(-0.4f, 0.4f)), Rnd(0.2f, 0.45f));
                h.Health = 0; h.Die();
                if (near) Messages.Show("The output booth opens on something that was a person a few seconds ago.", 70 * 6);
                break;
            case "coarse":
                h.Health = Mathf.Min(h.Health, 18); h.Fear = 100;
                Decals.SpawnOnFloor(h, 16, feet, 0.3f);
                if (near) Messages.Show($"{h.DisplayName} stumbles out of the output booth, cut all over, bleeding from a hundred small incisions.", 70 * 6);
                break;
            case "1:1":
                h.Fear = Mathf.Max(h.Fear, 60);
                if (near) Messages.Show($"{h.DisplayName} steps out of the output booth, looking at their hands as if they were on the wrong arms.", 70 * 5);
                break;
            default:   // fine, very fine: something better than a person
                h.SpeedScale = setting == "fine" ? 1.35f : 1.6f;
                h.Health = h.MaxHealth;
                if (near) Messages.Show($"{h.DisplayName} comes out of the output booth breathing hard, eyes too bright, and can't keep still.", 70 * 5);
                break;
        }
        if (Log914) GD.Print($"[914npc] {h.Name} refined on {setting}: {(h.IsDead ? "dead" : $"health {h.Health:0} speed x{h.SpeedScale:0.00}")}");
    }

    // ---------------------------------------------------------------- test hook

    /// <summary>--914npc=scientist|guard|classd|group[,far]: the nearest NPC of that kind (and a mate, for group) is put
    /// by SCP-914 with something to refine and starts a job; ",far" sends the player away once it has, to show the
    /// machine runs without them. Logs "914npc test:" lines each second.</summary>
    public void Test914Npc(string spec, int frame)
    {
        var parts = spec.Split(',');
        string kind = parts[0]; bool far = parts.Length > 1 && parts[1] == "far";
        if (Find("914") is not { } e) { if (frame == 60) GD.Print("914npc test: no 914"); return; }
        var o2 = Obj(e, 2); var o3 = Obj(e, 3);
        var mid = Units.FromBlitz(e.Room.X, 0, e.Room.Z);
        if (frame == 60)
        {
            var role = kind switch { "scientist" => HumanRole.Scientist, "guard" => HumanRole.Guard, _ => HumanRole.ClassD };
            var pick = NpcHuman.All.Where(h => IsInstanceValid(h) && !h.IsDead && h.Autonomous && h.Role == role).OrderBy(h => h.GlobalPosition.DistanceTo(Player.GlobalPosition)).Take(2).ToList();
            if (pick.Count == 0) { GD.Print($"914npc test: no {kind}"); return; }
            var h = pick[0];
            if (role == HumanRole.Guard) NpcHuman.PlayerDisguise = HumanRole.Guard;   // or it shoots the player on sight instead
            float y = Player.GlobalPosition.Y - 0.6f;
            h.WarpTo(new Vector3(mid.X + 1.0f, y, mid.Z));
            if (kind == "group" && pick.Count > 1)
            {
                var m = pick[1];
                m.WarpTo(new Vector3(mid.X - 1.0f, y, mid.Z));
                foreach (var it in h.Pack.ToList()) h.Pack.Remove(it);   // nothing to refine: it has to be a person
                NpcHuman.TestGroup(h, m);
            }
            else
            {
                var (name, temp) = kind switch { "scientist" => ("Level 2 Key Card", "key2"), "guard" => ("Level 3 Key Card", "key3"), _ => ("First Aid Kit", "firstaid") };
                h.TakeIntoPack(Facility.SpawnItem(name, temp, 0, 0, 0));
                if (kind == "classd") foreach (var it in h.Pack.Where(i => i.Data.TempName != temp).ToList()) h.Pack.Remove(it);
            }
            _914NextNpc = 0; _914User = null;
            var job = Plan914(h);
            if (job == null && kind == "group") for (int i = 0; i < 20 && job == null; i++) job = Plan914(h);   // 40% a try
            if (job != null) h.StartStationJob(job);
            GD.Print($"914npc test: {h.Name} ({h.Role}) {(job != null ? "starts" : "has NO job")}, pack {string.Join(",", h.Pack.Select(i => i.Data.TempName))}; panel {PanelSpot(e, y)?.ToString("0.0")} intake {G(o2):0.0}");
            _914TestNpc = h;
        }
        if (far && frame == 400)
        {
            // another room on this floor, 40-70 m off: the player stands in its middle
            var b = PB;
            var dest = Facility.Layout.Rooms.Where(r => r != e.Room && Mathf.Abs(r.Y - e.Room.Y) < 1 && new Vector2(r.X - b.X, r.Z - b.Z).Length() * Units.BlitzToMeters is > 40 and < 70)
                .OrderBy(r => r.Template.Name.Length).FirstOrDefault();
            if (dest != null) { var g = Units.FromBlitz(dest.X, b.Y, dest.Z); Player.Teleport(g, Player.Rotation.Y); }
            GD.Print($"914npc test: player sent to {dest?.Template.Name ?? "NOWHERE"}");
        }
        if (frame > 60 && frame % 70 == 0 && _914TestNpc is { } t)
        {
            var outB = Facility.Items.Where(it => IsInstanceValid(it) && !it.Data.Picked && new Vector2(B(it.GlobalPosition).X - o3.X, B(it.GlobalPosition).Z - o3.Z).Length() < 180 * RS).Select(i => i.Data.TempName);
            GD.Print($"914npc test: t {frame / 70}s {t.Name} {(t.IsDead ? "DEAD" : t.StationState)} goal {t.GoalName} pack {string.Join(",", t.Pack.Where(IsInstanceValid).Select(i => i.Data.TempName))} key {t.KeyLevel} | 914 state {e.State:0} player room {PlayerRoom?.Template.Name} | output: {string.Join(",", outB)}");
        }
    }
    NpcHuman? _914TestNpc;
}
