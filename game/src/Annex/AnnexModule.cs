using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// One SCP's containment module in the annex (docs/scp-registry.md has the approved design).
/// Local frame: the entrance door sits at the origin in the front wall (z = 0), the module's
/// interior lies toward +z, x runs from -Width/2 to +Width/2, floor at y = 0. Units are metres.
/// </summary>
public abstract class AnnexModule
{
    public abstract string Number { get; }
    public abstract string Title { get; }
    /// <summary>"LCZ", "HCZ" or "EZ": decides the corridor dressing and, later, where it spawns in the map.</summary>
    public virtual string Zone => "LCZ";
    public virtual float Width => 16f;
    public virtual float Depth => 18f;
    /// <summary>Keycard level for the entrance door (0 = none), or a keypad code.</summary>
    public virtual int EntranceKey => 0;
    public virtual string EntranceCode => "";

    public Annex A = null!;
    public Node3D Root = null!;
    public AnnexKit Kit = null!;
    public DoorNode? Entrance;

    protected PlayerController Player => A.Player;
    protected Inventory Inv => A.Inventory;
    protected Facility Facility => A.Facility;
    protected const float K = Units.BlitzToMeters;
    protected static readonly Random Rng = new();
    protected static int Rand(int a, int b) => Rng.Next(Math.Min(a, b), Math.Max(a, b) + 1);
    protected static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    /// <summary>Builds the geometry, props, items and NPCs (the front wall and entrance door are already there).</summary>
    public abstract void Build();
    /// <summary>Runs every physics tick; ft is CB's FPSfactor (70 ticks per second).</summary>
    public virtual void Tick(float ft) { }
    /// <summary>A double-clicked item: return true when this module handled it.</summary>
    public virtual bool UseItem(ItemNode item) => false;
    /// <summary>A left click with an item in hand (not on a clickable spot): return true when handled.</summary>
    public virtual bool HeldClick(ItemNode held) => false;
    /// <summary>Where the label photo is taken from and what it looks at (local), for --annex-photo=NNN.</summary>
    public virtual (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 0, 3), new Vector3(0, 1.4f, Depth - 2));
    /// <summary>Scripted test hook (--annex-test=NNN:arg), run once a second into the game.</summary>
    public virtual void Test(string arg) { }
    /// <summary>Extra state for the debug HUD line.</summary>
    public virtual string Describe() => "";

    // ---------------------------------------------------------------- frame helpers

    public Vector3 W(Vector3 local) => Root.ToGlobal(local);
    public Vector3 L(Vector3 world) => Root.ToLocal(world);
    public Vector3 PlayerLocal => L(Player.GlobalPosition);
    public Vector3 CamLocal => L(Player.Camera.GlobalPosition);
    public bool PlayerInside => InsideLocal(PlayerLocal);
    public bool InsideLocal(Vector3 p, float margin = 0) =>
        p.X > -Width / 2 - margin && p.X < Width / 2 + margin && p.Z > 0.1f - margin && p.Z < Depth + margin && p.Y > -3 && p.Y < 12;
    public float DistTo(Vector3 local) => PlayerLocal.DistanceTo(local);
    public float DistTo2D(Vector3 local) { var p = PlayerLocal; return new Vector2(p.X - local.X, p.Z - local.Z).Length(); }
    public static Vector3 ToBlitz(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
    public float RootYawDeg => Mathf.RadToDeg(Root.GlobalRotation.Y);

    /// <summary>Is the point in front of the camera and not hidden behind map geometry?</summary>
    public bool Sees(Vector3 local, float maxDist = 30f)
    {
        var w = W(local);
        var cam = Player.Camera;
        if (!cam.IsPositionInFrustum(w) || cam.GlobalPosition.DistanceTo(w) > maxDist) return false;
        var q = PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, w, 1);
        var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(w) < 0.4f;
    }

    /// <summary>How directly the camera looks at a point: 1 = dead centre, 0 = 90 degrees or more off.</summary>
    public float LookAt(Vector3 local)
    {
        var cam = Player.Camera;
        var to = (W(local) - cam.GlobalPosition).Normalized();
        return Mathf.Max(0, to.Dot(-cam.GlobalBasis.Z));
    }

    // ---------------------------------------------------------------- content helpers

    /// <summary>
    /// The module's outer shell: floor, ceiling and walls over the whole footprint (x ±Width/2,
    /// z 0..Depth). The z = 0 wall is the corridor's; only the part above the corridor's height is
    /// built here. Openings on sides 1-3 work as in <see cref="AnnexKit.Room"/>.
    /// </summary>
    protected void Shell(Material floor, Material wall, Material ceil, float h, AnnexKit.Openings? open = null, bool ceiling = true)
    {
        float hw = Width / 2;
        WallMat = wall;
        Kit.Room(-hw, 0, hw, Depth, 0, h, floor, wall, ceil, open, ceiling, skipSides: 1);
        if (h > Annex.CorrH + 0.01f) Kit.Wall(new Vector3(-hw, Annex.CorrH, 0), new Vector3(hw, Annex.CorrH, 0), h - Annex.CorrH, wall);
        // The front wall belongs to the corridor (its white tile); give it this module's own face on
        // the inside, with the entrance doorway, so the room's walls match all the way round.
        Kit.Wall(new Vector3(-hw, 0, 0.21f), new Vector3(hw, 0, 0.21f), Mathf.Min(h, Annex.CorrH), wall,
            new[] { new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, 0.21f);
        Dress(h);
    }

    /// <summary>
    /// Room furniture every CB room has: dark steel skirting along the walls, a vent high on a side
    /// wall, and in HCZ a run of pipes under the ceiling along the back wall.
    /// </summary>
    protected void Dress(float h)
    {
        float hw = Width / 2;
        var skirt = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.4f);
        void Strip(Vector3 c, Vector3 s) => Kit.Box(c, s, skirt, 2f, false);
        Strip(new Vector3(-hw + 0.02f, 0.06f, Depth / 2), new Vector3(0.04f, 0.12f, Depth));
        Strip(new Vector3(hw - 0.02f, 0.06f, Depth / 2), new Vector3(0.04f, 0.12f, Depth));
        Strip(new Vector3(0, 0.06f, Depth - 0.02f), new Vector3(Width - 0.08f, 0.12f, 0.04f));
        Strip(new Vector3((-hw - 2.3f) / 2, 0.06f, 0.24f), new Vector3(hw - 2.3f, 0.12f, 0.04f));
        Strip(new Vector3((hw + 2.3f) / 2, 0.06f, 0.24f), new Vector3(hw - 2.3f, 0.12f, 0.04f));
        var vent = AnnexEquip.Make("vent");
        vent.Position = new Vector3(-hw + 0.02f, h - 0.5f, Depth * 0.7f);
        vent.RotationDegrees = new Vector3(0, -90, 0);
        Root.AddChild(vent);
        if (Zone == "HCZ")
        {
            var pipes = AnnexEquip.Pipes(Width - 0.3f, 3, 0.24f);
            pipes.Position = new Vector3(0, h - 0.3f, Depth - 0.75f);
            Root.AddChild(pipes);
        }
    }

    /// <summary>An inner partition wall between two local points (floor level), with holes measured from 'from'.</summary>
    protected void Partition(Vector3 from, Vector3 to, float h, Material mat, params AnnexKit.Hole[] holes) => Kit.Wall(from, to, h, mat, holes, 0.2f);

    /// <summary>A CB door at a local position; yaw is local (0 = frame along x, passage along z).</summary>
    /// <summary>The module's main wall material (set by <see cref="Shell"/>); door surrounds use it.</summary>
    public Material? WallMat;
    /// <summary>Depth of a door's thick wall section on each side of the door line.</summary>
    public const float PocketT = 0.225f;

    /// <summary>
    /// A CB door at a local position; yaw is local (0 = frame along x, passage along z). CB's door
    /// leaves slide about 1.4 m each way, so the door is set into a 0.4 m thick wall section reaching
    /// 'pocket' metres to each side that hides them (0 = none). front/back pick that section's
    /// material on the door's -z / +z side (default: the module's wall).
    /// </summary>
    public DoorNode Door(Vector3 local, float yawDeg = 0, int keycard = 0, string code = "", int big = 0, bool open = false, bool locked = false,
        float pocket = 2.3f, Material? front = null, Material? back = null, float pocketL = -1, float pocketR = -1)
    {
        if (pocket > 0 && big == 0)
        {
            var basis = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg));
            float half = Annex.DoorHoleW / 2, hgt = Annex.DoorHoleH + 0.13f;
            foreach (int s in new[] { -1, 1 })
            {
                float reach = s < 0 ? (pocketL >= 0 ? pocketL : pocket) : (pocketR >= 0 ? pocketR : pocket);
                if (reach <= half) continue;
                // the section stands PocketT proud of both wall faces (walls are 0.2-0.21 m), and
                // its inner ends sit 5 mm inside the doorway's reveals, so no face is coplanar
                float inner = half - 0.005f, len = reach - inner;
                foreach (int side in new[] { -1, 1 })
                {
                    var mat = (side < 0 ? front : back) ?? WallMat ?? AnnexKit.Mat("whitewall.jpg");
                    var c = local + basis * new Vector3(s * (inner + len / 2), hgt / 2, side * PocketT / 2);
                    Kit.Box(c, new Vector3(len, hgt, PocketT), mat, 2f, true, null, yawDeg);
                }
            }
            // lintel strip over the opening, so the frame sits in the thick section
            foreach (int side in new[] { -1, 1 })
            {
                var mat = (side < 0 ? front : back) ?? WallMat ?? AnnexKit.Mat("whitewall.jpg");
                Kit.Box(local + basis * new Vector3(0, hgt - 0.0675f, side * PocketT / 2), new Vector3(Annex.DoorHoleW, 0.135f, PocketT), mat, 2f, true, null, yawDeg); // underside 5 mm below the hole's soffit
            }
        }
        var b = ToBlitz(W(local));
        float angle = RootYawDeg + yawDeg;
        var d = new DoorInstance { Level = 0, X = b.X, Y = b.Y, Z = b.Z, Angle = angle, Open = open, Kind = big, Model = big, KeyCard = keycard, Code = code, Locked = locked };
        var at = new System.Numerics.Vector3(b.X, b.Y, b.Z);
        if (big == 1)
        {
            const float RS = ScpcbD.Formats.RMesh.RoomScale;
            d.ButtonPos[0] = at + MapGenerator.RotY(new System.Numerics.Vector3(-432f * RS, 0.7f, 192f * RS), angle);
            d.ButtonPos[1] = at + MapGenerator.RotY(new System.Numerics.Vector3(432f * RS, 0.7f, -192f * RS), angle);
            d.ButtonYaw[0] = 90 + angle; d.ButtonYaw[1] = 270 + angle;
        }
        else
        {
            d.ButtonPos[0] = at + MapGenerator.RotY(new System.Numerics.Vector3(0.6f, 0.7f, -0.1f), angle);
            d.ButtonPos[1] = at + MapGenerator.RotY(new System.Numerics.Vector3(-0.6f, 0.7f, 0.1f), angle);
            d.ButtonYaw[0] = angle; d.ButtonYaw[1] = 180 + angle;
        }
        var dn = Facility.AddRuntimeDoor(d);
        dn.Locked = locked;
        return dn;
    }

    public ItemNode Item(string name, string tempName, Vector3 local)
    {
        var b = ToBlitz(W(local));
        return Facility.SpawnItem(name, tempName, b.X, b.Y, b.Z);
    }

    /// <summary>A clickable spot: the hand icon shows within range (metres) while in view; click runs act.</summary>
    public Annex.Clickable Click(Vector3 local, float range, Action act, Func<bool>? enabled = null)
    {
        var n = new Node3D { Position = local };
        Root.AddChild(n);
        return A.AddClickable(this, n, range, act, enabled);
    }

    public Annex.Clickable Click(Node3D node, float range, Action act, Func<bool>? enabled = null) => A.AddClickable(this, node, range, act, enabled);

    /// <summary>A readable document item lying at a local position (registered with its text).</summary>
    public ItemNode Doc(string name, string text, Vector3 local)
    {
        AnnexItems.Doc(name, text);
        return Item(name, "adoc", local);
    }

    /// <summary>An annex model (AnnexModels) at a local position and yaw, optionally solid.</summary>
    protected Node3D Model(string name, Vector3 at, float yawDeg = 0, bool collide = false, float scale = 1f)
    {
        var m = AnnexModels.Make(name)!;
        m.Position = at; m.RotationDegrees = new Vector3(0, yawDeg, 0); m.Scale = Vector3.One * scale;
        Root.AddChild(m);
        if (collide) AnnexMesh.Collide(m);
        return m;
    }

    /// <summary>A human NPC standing at a local position, facing a local yaw (0 = toward local -z).</summary>
    public ScpcbD.World.Npcs.NpcHuman Human(ScpcbD.World.Npcs.NpcHuman.Kind kind, Vector3 local, float yawDeg = 0, string? name = null)
    {
        var n = new ScpcbD.World.Npcs.NpcHuman { Type = kind, Name = name ?? kind.ToString(), Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
        A.AddChild(n);
        n.PlaceAt(ToBlitz(W(local + Vector3.Up * 0.7f)));
        n.Yaw = RootYawDeg + yawDeg;
        A.Humans.Add(n);
        return n;
    }

    /// <summary>A dead human lying at a local position.</summary>
    public ScpcbD.World.Npcs.NpcHuman Corpse(ScpcbD.World.Npcs.NpcHuman.Kind kind, Vector3 local, float yawDeg = 0, string? name = null)
    {
        var n = Human(kind, local, yawDeg, name);
        n.SetFrame(19); n.State = 8; n.CurrSpeed = 0; n.IsDead = true;
        return n;
    }

    /// <summary>NPC yaw (Blitz degrees, Godot-forward convention) that faces from one world point toward another.</summary>
    public static float YawToward(Vector3 fromWorld, Vector3 toWorld) { var d = toWorld - fromWorld; return Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); }

    public static void Say(string text, float seconds = 6f) => Messages.Show(text, 70 * seconds);

    public Sfx3D Sound(string cbPath, Vector3 local, float range = 10f, float volume = 1f)
    {
        var n = new Node3D { Position = local };
        Root.AddChild(n);
        var p = Sfx.Play3D(n, cbPath, range, volume);
        return new Sfx3D(n, p);
    }

    public readonly record struct Sfx3D(Node3D Node, AudioStreamPlayer3D? Player);

    /// <summary>A looping 3D sound at a local spot (returns the player so modules can fade it).</summary>
    public AudioStreamPlayer3D? Loop(string cbPath, Vector3 local, float rangeBlitz = 10f, float volumeDb = 0)
    {
        var stream = Sfx.Get(cbPath);
        if (stream == null) return null;
        stream = (AudioStream)stream.Duplicate();
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        else if (stream is AudioStreamWav wav) { wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward; wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate); }
        var p = new AudioStreamPlayer3D { Stream = stream, Position = local, MaxDistance = rangeBlitz * K, UnitSize = 2f, VolumeDb = volumeDb, Autoplay = true };
        Root.AddChild(p);
        return p;
    }
}
