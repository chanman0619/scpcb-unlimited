using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-096 "The Shy Guy" - its lore cell (approved adjustment 4, user 2026-12-17). The CB port's SCP-096 is kept; this module is
/// only where it now starts: a 5 x 5 x 5 m airtight steel cube in Heavy Containment, no cameras anywhere (the procedures forbid
/// any video or optical surveillance), a pressure and laser sensor panel outside, and a jagged breach torn in the cube's front by
/// the containment breach. With this room in the map, SCP-096 spawns sitting inside it instead of in CB's random rooms
/// (lockroom096, 096spawn and room2servers stand down: <see cref="Npc096.Celled"/>).
/// </summary>
public sealed class Scp096 : AnnexModule
{
    public override string Number => "096";
    public override string Title => "\"The Shy Guy\"";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 3;

    const float H = 6.5f, Cube = 5f;
    static readonly Vector3 CubeC = new(0, 0, 8.5f);
    bool _spawned;
    float _panelT;
    Label3D? _readout;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.35f, 0, CubeC.Z - Cube / 2 - 1.4f), CubeC + new Vector3(0.6f, 1.0f, 1.2f));
    public override float? PhotoFov => 42f;

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("metal3.jpg"), H);
        _spawned = false;
        if (A.InGrid && !Annex.PhotoMode) Npc096.Celled = true;
        Kit.Light(new Vector3(-3.5f, H - 0.2f, 2.5f), new Color(1f, 0.95f, 0.85f), 0.7f, 8);
        Kit.Light(new Vector3(3.5f, H - 0.2f, 12), new Color(0.9f, 0.95f, 1f), 0.4f, 8);

        // ---- the cube: plate steel on a plinth, rivet strips, the breach torn in its front
        var steel = AnnexKit.Mat("dirtymetal.jpg");
        float x0 = CubeC.X - Cube / 2, x1 = CubeC.X + Cube / 2, z0 = CubeC.Z - Cube / 2, z1 = CubeC.Z + Cube / 2;
        Kit.Box(new Vector3(CubeC.X, 0.1f, CubeC.Z), new Vector3(Cube + 0.6f, 0.2f, Cube + 0.6f), AnnexKit.Mat("concretefloor.jpg"), 2, true);
        Kit.Room(x0, z0, x1, z1, 0.2f, Cube, steel, steel, steel, new AnnexKit.Openings().Door(0, 0.35f, 1.15f, 2.3f), wallTile: 2.5f, floorTile: 2.5f);
        var dark = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.6f);
        for (int k = 0; k <= 4; k++)
        {
            float t = k / 4f;
            Kit.Box(new Vector3(Mathf.Lerp(x0, x1, t), 2.7f, z0 - 0.12f), new Vector3(0.08f, Cube, 0.04f), dark, 1, false);
            Kit.Box(new Vector3(x0 - 0.12f, 2.7f, Mathf.Lerp(z0, z1, t)), new Vector3(0.04f, Cube, 0.08f), dark, 1, false);
            Kit.Box(new Vector3(x1 + 0.12f, 2.7f, Mathf.Lerp(z0, z1, t)), new Vector3(0.04f, Cube, 0.08f), dark, 1, false);
        }
        // the torn edges of the breach: plate curled outward
        Model("shard096", new Vector3(0.35f - 0.62f, 0.2f, z0 - 0.12f), 0);
        Model("shard096", new Vector3(0.35f + 0.62f, 0.2f, z0 - 0.12f), 180);
        Model("debris096", new Vector3(0.6f, 0, z0 - 1.0f), 20);
        WallMount(Kit.Plate("SCP-096\nCELL INTEGRITY CHECK: WEEKLY\nNO CAMERAS - NO PHOTOGRAPHS", new Vector3(-1.8f, 2.4f, z0 - 0.13f), 180, 0.8f, AnnexPlates.Style.Danger), "096 sign");

        // ---- the sensor panel (pressure and laser grid) on the side wall
        Model("panel096", new Vector3(-hw + 0.004f, 1.3f, 3.2f), 90);
        WallMount(Kit.Plate("CELL 096 - PRESSURE / LASER SENSORS", new Vector3(-hw + 0.004f, 2.05f, 3.2f), 90, 0.5f, AnnexPlates.Style.White), "096 panel");
        _readout = new Label3D { Text = "", FontSize = 22, PixelSize = 0.0018f, Modulate = new Color(0.4f, 1f, 0.45f), OutlineSize = 0, Shaded = false, NoDepthTest = false };
        Root.AddChild(_readout);
        _readout.Position = new Vector3(-hw + 0.06f, 1.35f, 3.2f);
        _readout.RotationDegrees = new Vector3(0, 90, 0);
        ClickBox(new Vector3(-hw + 0.08f, 1.3f, 3.2f), new Vector3(0.1f, 0.4f, 0.6f), 1.4f, () => Say(Panel(), 5));
        WallMount(Kit.Plate("WARNING\nDO NOT VIEW THE SUBJECT'S FACE\nIN PERSON, ON SCREEN OR IN PHOTOGRAPHS", new Vector3(hw - 0.004f, 2.3f, 2.5f), 270, 0.8f, AnnexPlates.Style.Danger), "096 warn");
        Doc("Document SCP-096", DocText, new Vector3(-hw + 0.9f, 0.05f, 1.2f));
        Model("desk", new Vector3(-hw + 1.0f, 0, 1.2f), 90, true);
    }

    Npc096? Subject => ScpcbD.Game.Events.EventSystem.Current?.Scp096;

    bool SubjectInside => Subject is { } s && GodotObject.IsInstanceValid(s) && InsideCube(L(s.GlobalPosition));
    static bool InsideCube(Vector3 l) => Mathf.Abs(l.X - CubeC.X) < Cube / 2 && Mathf.Abs(l.Z - CubeC.Z) < Cube / 2;

    string Panel()
    {
        bool inside = SubjectInside;
        return inside
            ? "PRESSURE PLATE: 1 OCCUPANT, SEATED. LASER GRID: BROKEN AT FRONT WALL. HULL INTEGRITY: FAILED (BREACH 1.1 x 2.3 m). It's in there - and the wall isn't."
            : "PRESSURE PLATE: EMPTY. LASER GRID: BROKEN AT FRONT WALL. HULL INTEGRITY: FAILED. The cell is empty. Somewhere in the facility, it isn't sitting still.";
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode)
        {
            // the label photo: SCP-096 sitting in its cell, back to the breach, under a work lamp
            if (_spawned || ScpcbD.Game.Events.EventSystem.Current is not { } pev) return;
            _spawned = true;
            var pg = W(CubeC + new Vector3(0.6f, 0.4f, 1.2f));
            var pn = pev.Spawn096(new Vector3(pg.X / Units.BlitzToMeters, pg.Y / Units.BlitzToMeters, -pg.Z / Units.BlitzToMeters));
            pn.State = 0; pn.Yaw = Mathf.RadToDeg(Root.GlobalRotation.Y) + 180;
            Kit.Light(CubeC + new Vector3(-1.2f, 3.6f, -0.8f), new Color(1f, 0.95f, 0.85f), 1.4f, 7, false, false);
            return;
        }
        if (!_spawned && ScpcbD.Game.Events.EventSystem.Current is { } ev)
        {
            _spawned = true;
            if (ev.Scp096 == null)
            {
                const float K = Units.BlitzToMeters;
                var g = W(CubeC + new Vector3(0.6f, 0.4f, 1.2f));
                var n = ev.Spawn096(new Vector3(g.X / K, g.Y / K, -g.Z / K));
                n.State = 0;
                n.Yaw = Mathf.RadToDeg(Root.GlobalRotation.Y) + 180;   // facing the back wall, away from the breach
                GD.Print("[096] sitting in its cell");
            }
        }
        if ((_panelT -= ft) <= 0 && _readout != null)
        {
            _panelT = 35;
            bool inside = SubjectInside;
            _readout.Text = $"PRESSURE  {(inside ? "1 OCC" : "EMPTY")}\nLASER     FAULT\nHULL      BREACH";
            _readout.Modulate = inside ? new Color(1f, 0.55f, 0.2f) : new Color(1f, 0.25f, 0.2f);
        }
    }

    public override string Describe() => $"096 {(Subject == null ? "none" : $"state {Subject.State}")} inside {SubjectInside} celled {Npc096.Celled}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "cell": Player.Teleport(W(new Vector3(0, 0, 3)), Root.GlobalRotation.Y); break;
            case "screen":   // a camera feed of its face on a monitor; the player stands beside the cube, the steel between them and it
                if (Subject is { } s)
                {
                    // the camera high in the cube's front corner looking at it; it turned to face the camera
                    var camAt = CubeC + new Vector3(-1.6f, 3.6f, -1.8f);
                    var head = CubeC + new Vector3(0.6f, 2.0f, 1.2f);
                    var dl = head - camAt;
                    float cy = Mathf.RadToDeg(Mathf.Atan2(-dl.X, -dl.Z)), cp = Mathf.RadToDeg(Mathf.Atan2(-dl.Y, new Vector2(dl.X, dl.Z).Length()));
                    CamFeed(camAt, cy, cp, 0, new Vector3(-Width / 2 + 0.5f, 1.6f, CubeC.Z), 90);
                    var fd = W(camAt) - s.GlobalPosition; fd.Y = 0;
                    s.Yaw = Mathf.RadToDeg(Mathf.Atan2(-fd.Z, fd.X)) - 90;
                    var at = W(new Vector3(-Width / 2 + 1.6f, 0, CubeC.Z));
                    var d = W(new Vector3(-Width / 2 + 0.5f, 0, CubeC.Z)) - at;
                    Player.Teleport(at, Mathf.Atan2(-d.X, -d.Z));
                }
                break;
        }
        GD.Print($"[096] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-096

Object Class: Euclid

Special Containment Procedures: SCP-096 is to be contained in its cell, a 5 m x 5 m x 5 m airtight steel cube, at all times. Weekly checks for any cracks or holes in the cell are mandatory. There are to be absolutely no video or optical surveillance devices of any kind in or around the cell. Pressure sensors and laser detectors are used to confirm SCP-096's presence inside.

No photos, videos or drawings of SCP-096 are allowed, except the single photograph held in the Level 4 archive.

Description: SCP-096 is a humanoid creature about 2.38 m tall. It has very little body mass, and its arms are about 1.5 m long each. Its skin is pale and shows no pigmentation.

SCP-096 is usually very docile. Pressure sensors show it walking the cell's perimeter for most of the day.

However, when someone views SCP-096's face, whether directly, on video or in a photograph, it enters a state of considerable emotional distress. It covers its face with its hands and screams and cries for one to two minutes. It then runs to the person who viewed its face, wherever they are. Its top speed has not been measured. Nothing tested so far has slowed or stopped it, including every type of door in this facility. After killing the person, it sits down for several minutes, then becomes docile again.

Artistic depictions of its face, such as sketches, do not cause this reaction.";
}
