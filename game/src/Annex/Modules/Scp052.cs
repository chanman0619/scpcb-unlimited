using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-052 "Time-Traveling Train" (eric_h). Off-site in the article (59th St station); brought on site as a ghost platform
/// on the facility's old freight line (user 2026-11-28). A small station office with the held passenger SCP-052-6 in a
/// cell, then stairs up onto a tiled platform beside a dead track running into a tunnel mouth. The platform clock keeps
/// facility time (it runs 6x); at 23:57 every night the 1932 R4 car rolls out of the dark and stands with its doors open
/// five (clock) minutes. Step aboard and the doors close: a special ending with one of the outcomes the article records.
/// SCP-052-6 gives the clues (the time, the outcomes) if you talk to him through his cell window.
/// </summary>
public sealed class Scp052 : AnnexModule
{
    public override string Number => "052";
    public override string Title => "Time-Traveling Train";
    public override string Zone => "HCZ";
    public override float Width => 10f;
    public override float Depth => 24f;
    public override int EntranceKey => 3;   // the article names no clearance: Euclid class default, Level 3

    const float H = 5.2f, PlatY = 1.05f, OfficeZ = 5.5f, TrackX = -2.75f, TrainZ = 13.5f, StairZ0 = OfficeZ + 0.14f;
    const float ClockRate = 6f;    // clock minutes per real minute (five clock minutes = 50 s)
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _train = null!;
    readonly List<(Node3D l, Node3D r)> _doors = new();
    StaticBody3D _trainCol = null!;
    Label3D _clock = null!, _board = null!;
    OmniLight3D _trainLight = null!;
    float _minutes = 23 * 60 + Rnd(0, 20), _openAt;   // facility clock, minutes past midnight
    enum Phase { Gone, Arriving, Open, Closing, Leaving }
    Phase _phase = Phase.Gone;
    float _t, _doorOpen;
    bool _boarded;
    NpcHuman? _passenger;
    int _talks;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.8f, PlatY, OfficeZ + 1.6f), new Vector3(TrackX, 2.2f, TrainZ + 2));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        var tile = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // the office: a partition across the module with a doorway up to the stairs, the cell on the left
        Partition(new Vector3(-hw, 0, OfficeZ), new Vector3(hw, 0, OfficeZ), H, wall, new AnnexKit.Hole(hw + 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(2.6f, 0, OfficeZ), 0);
        Kit.Light(new Vector3(1.5f, 2.6f, 2.8f), new Color(1f, 0.95f, 0.85f), 0.8f, 6);
        BuildCell(hw, wall);
        Model("desk", new Vector3(2.8f, 0, 3.6f), 180, true);
        Doc("Document SCP-052", DocText, new Vector3(2.6f, 0.79f, 3.4f));
        Doc("SCP-052 Recovery Log", RecoveryLog, new Vector3(3.0f, 0.79f, 3.5f));
        // the platform: a raised slab from the stairs to the tunnel, a yellow edge, tiled walls, a bench, the clock
        var plat = AnnexKit.Mat("tilefloor.jpg");
        float px0 = TrackX + 1.55f;
        // (it starts where the stairs end and runs into the side and back walls, so no face lies flush with them)
        float pz0 = StairZ0 + 5 * 0.28f, pz1 = Depth + 0.05f;
        Kit.Box(new Vector3((px0 + hw + 0.05f) / 2, PlatY / 2, (pz0 + pz1) / 2), new Vector3(hw + 0.05f - px0, PlatY, pz1 - pz0), plat, 2f, true);
        Kit.Box(new Vector3(px0 + 0.2f, PlatY + 0.003f, (pz0 + Depth) / 2), new Vector3(0.36f, 0.006f, Depth - pz0 - 0.02f), AnnexMesh.Solid(new Color(0.85f, 0.72f, 0.1f), 0.7f), 1f, false);
        // the stairs up from the office doorway (it sits at z OfficeZ, x 2.6): five even steps, the platform is the sixth
        for (int i = 0; i < 5; i++)
            Kit.Box(new Vector3(2.6f, (i + 1) * PlatY / 6 / 2, StairZ0 + 0.14f + i * 0.28f), new Vector3(1.6f, (i + 1) * PlatY / 6, 0.28f), plat, 1f, true);
        // the track bed: ballast, sleepers, two rails, running into the tunnel mouth in the back wall
        var ballast = AnnexKit.Mat("gravel.jpg");
        Kit.Box(new Vector3(TrackX, 0.05f, (OfficeZ + Depth) / 2 + 0.05f), new Vector3(2.9f, 0.1f, Depth - OfficeZ + 0.1f), ballast, 1.5f, true);
        var wood = AnnexKit.Mat("wood.jpg");
        for (float z = OfficeZ + 0.5f; z < Depth - 0.3f; z += 0.65f) Kit.Box(new Vector3(TrackX, 0.13f, z), new Vector3(2.5f, 0.07f, 0.22f), wood, 1f, false);
        var rail = AnnexMesh.Solid(new Color(0.4f, 0.36f, 0.32f), 0.4f, 0.8f);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(TrackX + s * 0.72f, 0.22f, (OfficeZ + Depth) / 2 + 0.05f), new Vector3(0.07f, 0.12f, Depth - OfficeZ + 0.1f), rail, 1f, false);
        // steps out of the pit at the office end
        for (int i = 0; i < 3; i++) Kit.Box(new Vector3(px0 - 0.25f, 0.18f + i * 0.33f, OfficeZ + 0.5f + i * 0.0f), new Vector3(0.5f, 0.06f, 0.6f), AnnexMesh.Solid(new Color(0.4f, 0.4f, 0.42f), 0.6f, 0.5f), 1f, true);
        // the tunnel mouth: a dark recess round the track in the back wall
        var black = AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.01f), 1f);
        Kit.Box(new Vector3(TrackX, 2.0f, Depth - 0.05f), new Vector3(3.4f, 3.9f, 0.04f), black, 1f, false);
        Kit.Box(new Vector3(TrackX, 4.05f, Depth - 0.3f), new Vector3(3.8f, 0.3f, 0.5f), wall, 1f, false);
        // tiled wall over the platform: cream tile, a dark wainscot cap and a blue-green frieze along the top
        Kit.Box(new Vector3(hw - 0.03f, PlatY + 1.4f, (pz0 + Depth) / 2 - 0.05f), new Vector3(0.04f, 2.8f, Depth - pz0 - 0.3f), tile, 1f, false);
        var teal = AnnexMesh.Solid(new Color(0.12f, 0.32f, 0.3f), 0.7f);
        var cream = AnnexMesh.Solid(new Color(0.86f, 0.8f, 0.62f), 0.8f);
        var umber = AnnexMesh.Solid(new Color(0.42f, 0.27f, 0.15f), 0.75f);
        float wz = (pz0 + Depth) / 2 - 0.05f, wl = Depth - pz0 - 0.3f;
        Kit.Box(new Vector3(hw - 0.055f, PlatY + 0.9f, wz), new Vector3(0.02f, 0.08f, wl), umber, 1f, false);
        Kit.Box(new Vector3(hw - 0.055f, PlatY + 2.55f, wz), new Vector3(0.02f, 0.22f, wl), teal, 1f, false);
        Kit.Box(new Vector3(hw - 0.06f, PlatY + 2.55f, wz), new Vector3(0.02f, 0.1f, wl - 0.04f), umber, 1f, false);
        for (float z = pz0 + 0.6f; z < Depth - 0.6f; z += 1.2f)   // the frieze's diamonds
            Kit.Box(new Vector3(hw - 0.068f, PlatY + 2.55f, z), new Vector3(0.012f, 0.12f, 0.12f), cream, 1f, false, null, 0).RotationDegrees = new Vector3(45, 0, 0);
        // the station name in mosaic: a teal border, a cream field, the name in CB's lettering
        foreach (float z in new[] { 9.5f, 17.5f })
        {
            Kit.Box(new Vector3(hw - 0.055f, PlatY + 1.85f, z), new Vector3(0.02f, 0.72f, 1.9f), teal, 1f, false);
            Kit.Box(new Vector3(hw - 0.07f, PlatY + 1.85f, z), new Vector3(0.012f, 0.52f, 1.7f), cream, 1f, false);
            WallMount(Kit.Sign("59 ST", new Vector3(hw - 0.0775f, PlatY + 1.85f, z), -90, 0.0055f, new Color(0.1f, 0.22f, 0.4f), 96, true), "052 mosaic");
            Kit.Sign("COLUMBUS CIRCLE", new Vector3(hw - 0.0775f, PlatY + 1.65f, z), -90, 0.0022f, new Color(0.1f, 0.22f, 0.4f), 64, true);
        }
        // the platform's edge: a concrete coping overhanging the pit, a white edge line and the yellow warning strip
        var coping = AnnexKit.Mat("concretefloor.jpg");
        Kit.Box(new Vector3(px0 + 0.12f, PlatY - 0.06f, (pz0 + Depth) / 2), new Vector3(0.36f, 0.12f, Depth - pz0 - 0.02f), coping, 1f, true);
        Kit.Box(new Vector3(px0 + 0.04f, PlatY + 0.002f, (pz0 + Depth) / 2), new Vector3(0.06f, 0.008f, Depth - pz0 - 0.03f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.8f), 0.8f), 1f, false);
        Kit.Box(new Vector3(px0 + 0.2f, PlatY + 0.003f, (pz0 + Depth) / 2), new Vector3(0.36f, 0.006f, Depth - pz0 - 0.02f), AnnexMesh.Solid(new Color(0.85f, 0.72f, 0.1f), 0.7f), 1f, false);
        // steel H-columns along the edge, painted green, with base plates; girders along the ceiling between them
        var green = AnnexMesh.Solid(new Color(0.16f, 0.26f, 0.18f), 0.6f, 0.3f);
        var iron = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.6f, 0.5f);
        float cx = px0 + 0.9f, ch = H - PlatY - 0.32f;
        foreach (float z in new[] { 8f, 12.5f, 17f, 21.5f })
        {
            foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(cx, PlatY + ch / 2, z + s * 0.11f), new Vector3(0.24f, ch, 0.025f), green, 1f, false);
            Kit.Box(new Vector3(cx, PlatY + ch / 2, z), new Vector3(0.02f, ch, 0.2f), green, 1f, false);
            Kit.Box(new Vector3(cx, PlatY + 0.012f, z), new Vector3(0.34f, 0.024f, 0.34f), iron, 1f, false);
            Kit.Box(new Vector3(cx, PlatY + ch - 0.1f, z), new Vector3(0.32f, 0.04f, 0.3f), green, 1f, false);   // the cap
            Kit.Collider(new Vector3(cx, PlatY + ch / 2, z), new Vector3(0.24f, ch, 0.245f));
            // a stand-back plate on the platform face of each column
            Kit.Box(new Vector3(cx + 0.135f, PlatY + 1.55f, z), new Vector3(0.008f, 0.22f, 0.2f), cream, 1f, false);
            Kit.Sign("STAND\nBACK\nFROM\nEDGE", new Vector3(cx + 0.14f, PlatY + 1.55f, z), 90, 0.0011f, new Color(0.12f, 0.1f, 0.08f), 48, true);
        }
        foreach (float x in new[] { cx, 2.6f })
        {
            Kit.Box(new Vector3(x, H - 0.17f, (pz0 + Depth) / 2), new Vector3(0.22f, 0.025f, Depth - pz0 - 0.1f), green, 1f, false);
            Kit.Box(new Vector3(x, H - 0.09f, (pz0 + Depth) / 2), new Vector3(0.02f, 0.14f, Depth - pz0 - 0.1f), green, 1f, false);
        }
        for (float z = 8f; z < Depth; z += 4.5f) Kit.Box(new Vector3((cx + hw) / 2, H - 0.12f, z), new Vector3(hw - cx - 0.04f, 0.2f, 0.12f), green, 1f, false);   // cross beams
        // a slatted wooden bench against the wall, cast-iron ends
        var bz = 14.5f;
        for (int k = 0; k < 4; k++) Kit.Box(new Vector3(hw - 0.62f + k * 0.11f, PlatY + 0.45f, bz), new Vector3(0.09f, 0.035f, 2.1f), wood, 1f, false);
        for (int k = 0; k < 3; k++) Kit.Box(new Vector3(hw - 0.13f, PlatY + 0.62f + k * 0.12f, bz), new Vector3(0.03f, 0.09f, 2.1f), wood, 1f, false, null, 0).RotationDegrees = new Vector3(0, 0, 8);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(hw - 0.45f, PlatY + 0.215f, bz + s * 0.95f), new Vector3(0.42f, 0.43f, 0.05f), iron, 1f, false);
            Kit.Box(new Vector3(hw - 0.15f, PlatY + 0.68f, bz + s * 0.95f), new Vector3(0.06f, 0.5f, 0.05f), iron, 1f, false);
        }
        Kit.Collider(new Vector3(hw - 0.4f, PlatY + 0.24f, bz), new Vector3(0.48f, 0.48f, 2.1f));
        // handrails up the stairs, both sides
        foreach (float x in new[] { 1.85f, 3.35f })
        {
            AnnexMesh.Tube(Root, new[] { new Vector3(x, 0.95f, StairZ0 - 0.05f), new Vector3(x, 0.95f + PlatY, pz0 + 0.05f), new Vector3(x, 0.95f + PlatY, pz0 + 0.6f) }, _ => 0.022f, iron, 20, 8);
            foreach (float t in new[] { 0.1f, 0.5f, 0.9f })
            {
                float z = StairZ0 + t * (pz0 - StairZ0), y = t * PlatY;
                Kit.Box(new Vector3(x, (y + 0.95f + y) / 2 + 0.0f, z), new Vector3(0.025f, 0.95f, 0.025f), iron, 1f, false);
            }
        }
        // the third rail along the far side of the track, under its wooden cover board on brackets
        Kit.Box(new Vector3(TrackX - 1.25f, 0.27f, (OfficeZ + Depth) / 2 + 0.05f), new Vector3(0.07f, 0.1f, Depth - OfficeZ + 0.1f), AnnexMesh.Solid(new Color(0.38f, 0.34f, 0.3f), 0.5f, 0.7f), 1f, false);
        Kit.Box(new Vector3(TrackX - 1.25f, 0.42f, (OfficeZ + Depth) / 2 + 0.05f), new Vector3(0.24f, 0.025f, Depth - OfficeZ + 0.1f), wood, 1f, false);
        for (float z = OfficeZ + 0.9f; z < Depth - 0.3f; z += 1.95f) Kit.Box(new Vector3(TrackX - 1.25f, 0.27f, z), new Vector3(0.03f, 0.3f, 0.05f), iron, 1f, false);
        // the tunnel signal by the mouth: a red aspect
        var sig = new Vector3(TrackX + 1.6f, PlatY + 1.9f, Depth - 0.35f);
        Kit.Box(sig, new Vector3(0.22f, 0.5f, 0.2f), AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.6f), 1f, false);
        Kit.Cylinder(sig + new Vector3(0, 0.1f, -0.105f), 0.055f, 0.015f, AnnexMesh.Solid(new Color(1f, 0.1f, 0.05f), 0.4f, 0, 2.5f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Cylinder(sig + new Vector3(0, -0.1f, -0.105f), 0.055f, 0.015f, AnnexMesh.Solid(new Color(0.05f, 0.18f, 0.08f), 0.3f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Box(sig + new Vector3(0, -(PlatY + 1.9f) / 2 - 0.25f + 0.0f, 0.0f), new Vector3(0.05f, PlatY + 1.4f, 0.05f), iron, 1f, false);
        // the clock hanging from the girder on two rods, the train board framed on the wall
        var clockAt = new Vector3(cx, PlatY + 2.75f, 12.24f);
        Kit.Box(clockAt, new Vector3(0.9f, 0.32f, 0.06f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.5f), 1f, false);
        foreach (int s in new[] { -1, 1 }) Kit.Box(clockAt + new Vector3(s * 0.35f, (H - 0.18f - clockAt.Y) / 2 + 0.08f, 0), new Vector3(0.015f, H - 0.18f - clockAt.Y - 0.16f, 0.015f), iron, 1f, false);
        _clock = Kit.Readout(clockAt + new Vector3(0, 0, -0.035f), 180, 0.8f, 0.26f, new Color(1f, 0.55f, 0.15f), 96);
        Kit.Box(new Vector3(hw - 0.05f, PlatY + 1.2f, 12.5f), new Vector3(0.02f, 0.62f, 1.1f), AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.07f), 0.6f), 1f, false);
        Kit.Box(new Vector3(hw - 0.054f, PlatY + 1.2f, 12.5f), new Vector3(0.016f, 0.56f, 1.04f), AnnexMesh.Solid(new Color(0.12f, 0.13f, 0.12f), 0.85f), 1f, false);
        _board = Kit.Sign("", new Vector3(hw - 0.0635f, PlatY + 1.2f, 12.5f), -90, 0.0025f, new Color(0.95f, 0.9f, 0.7f), 48, true);
        _board.Shaded = false;   // it's lit from behind
        // hanging direction signs at the head of the stairs and midway
        foreach (var (z, text) in new[] { (pz0 + 0.8f, "UPTOWN & THE BRONX\n\"A\" TRAIN"), (15.5f, "<- TRAINS     EXIT ->") })
        {
            var at = new Vector3(2.6f, H - 0.75f, z);
            Kit.Box(at, new Vector3(2.2f, 0.42f, 0.04f), AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.6f), 1f, false);
            foreach (int s in new[] { -1, 1 }) Kit.Box(at + new Vector3(s * 0.9f, 0.4f, 0), new Vector3(0.015f, 0.38f, 0.015f), iron, 1f, false);
            foreach (int face in new[] { -1, 1 })
                Kit.Sign(text, at + new Vector3(0, 0, face * 0.0215f), face < 0 ? 180 : 0, 0.0028f, new Color(0.95f, 0.95f, 0.9f), 48, true);
        }
        Kit.Sign("NO SMOKING\nNO SPITTING", new Vector3(hw - 0.0575f, PlatY + 1.5f, 20.5f), -90, 0.0022f, new Color(0.15f, 0.12f, 0.1f), 48, true);
        Kit.Box(new Vector3(hw - 0.05f, PlatY + 1.5f, 20.5f), new Vector3(0.012f, 0.3f, 0.7f), cream, 1f, false);
        Kit.Light(new Vector3(2.5f, H - 0.3f, 9f), new Color(0.95f, 0.92f, 0.8f), 1.0f, 9);
        Kit.Light(new Vector3(2.5f, H - 0.3f, 16f), new Color(0.95f, 0.92f, 0.8f), 0.9f, 9);
        Kit.Light(new Vector3(2.5f, H - 0.3f, 22f), new Color(0.95f, 0.92f, 0.8f), 0.6f, 7);
        // the train, hidden until it comes
        _train = Model("train052", new Vector3(TrackX, 0.18f, TrainZ + 2.5f), -90);
        for (int k = 0; k < 4; k++)
        {
            var d = (Node3D)_train.FindChild($"Door{k}", true, false)!;
            _doors.Add(((Node3D)d.FindChild("L", false, false)!, (Node3D)d.FindChild("R", false, false)!));
        }
        _train.Visible = false;
        _trainLight = new OmniLight3D { Position = new Vector3(TrackX, 2.8f, TrainZ), LightColor = new Color(1f, 0.85f, 0.55f), LightEnergy = 0, OmniRange = 9 };
        Root.AddChild(_trainLight);
        // the train's solid parts while it stands: its floor (level with the platform) and its far side
        _trainCol = new StaticBody3D { CollisionLayer = 0, CollisionMask = 0 };
        Root.AddChild(_trainCol);
        void Col(Vector3 c, Vector3 s) => _trainCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = s }, Position = c });
        Col(new Vector3(TrackX, 1.0f, TrainZ), new Vector3(3.0f, 0.12f, 15.2f));
        Col(new Vector3(TrackX - 1.5f, 2.3f, TrainZ), new Vector3(0.1f, 2.5f, 15.2f));
        Col(new Vector3(TrackX, 2.3f, TrainZ - 7.6f), new Vector3(3.0f, 2.5f, 0.1f));
        Col(new Vector3(TrackX, 2.3f, TrainZ + 7.6f), new Vector3(3.0f, 2.5f, 0.1f));
        UpdateClock();
    }

    /// <summary>SCP-052-6's cell: a glazed partition on the left of the office, a bed, the passenger himself.</summary>
    void BuildCell(float hw, Material wall)
    {
        Partition(new Vector3(-1.2f, 0, WallT), new Vector3(-1.2f, 0, OfficeZ), 3.0f, wall, new AnnexKit.Hole(1.6f, 1.6f, 1.0f, 1.9f, true));
        Kit.Box(new Vector3(-1.2f, 3.0f + (H - 3.0f) / 2, (WallT + OfficeZ) / 2), new Vector3(WallT, H - 3.0f, OfficeZ - WallT), wall, 2f, true);
        Kit.Light(new Vector3(-3.1f, 2.6f, 2.8f), new Color(1f, 0.92f, 0.8f), 0.5f, 4);
        Model("bed", new Vector3(-3.6f, 0, 3.6f), 90, true);
        _passenger = Human(NpcHuman.Kind.ClassD, new Vector3(-2.4f, 0, 2.4f), -90, "SCP-052-6");
        _passenger.Reskin("civ007.jpg");   // his own clothes: a pale shirt, dark trousers
        _passenger.Gravity = true;
        _passenger.NoGroup = true;
        Click(new Vector3(-1.2f, 1.5f, 2.4f), 1.8f, Talk);
        WallMount(Kit.Plate("SCP-052-6\nRECOVERED PASSENGER", new Vector3(-1.2f + WallT / 2 + 0.004f, 2.2f, 2.4f), 90, 0.45f, AnnexPlates.Style.Steel), "052-6 plate");
    }

    void Talk()
    {
        string[] lines =
        {
            "\"You're one of theirs, aren't you? Foundation. We have a Foundation too, where I'm from. We call it the Federation. I was a Level 4 Supervisor.\"",
            "\"It comes at eleven fifty-seven. Every night down here - you only get it Saturdays up top. Watch the clock on the platform.\"",
            "\"Five minutes, doors open. Don't count on more. When the bell goes, it goes.\"",
            "\"Where does it take you? Wherever it likes. I got off in your year. A fellow I rode with got off in 1980 and didn't get up again.\"",
            "\"They sent a man back once. Without his hands. Pinned to his coat: SEND NO MORE. I'd take that as advice.\"",
            "\"Dr. Gears asked me if I'd ride it again. I told him I'd rather stay here. Look where that got me.\"",
        };
        var l = lines[_talks % lines.Length];
        _talks++;
        A.Ui.ShowDialog("SCP-052-6", l, new[] { "Ask something else", "Leave" }, k => { if (k == 0) Talk(); else A.Ui.CloseDialog(); });
    }

    string ClockText(float m) { int t = (int)m % (24 * 60); return $"{t / 60:00}:{t % 60:00}"; }

    void UpdateClock()
    {
        _clock.Text = ClockText(_minutes);
        _board.Text = _phase switch
        {
            Phase.Open => "STAND CLEAR\nOF THE CLOSING DOORS",
            Phase.Arriving => "TRAIN APPROACHING",
            _ => "NO SERVICE\nLINE CLOSED 1975",
        };
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { _train.Visible = true; _train.Position = new Vector3(TrackX, 0.18f, TrainZ); SetDoors(1); _trainLight.LightEnergy = 1.5f; return; }
        if (_testBoard && _phase == Phase.Open && _doorOpen >= 1) { _testBoard = false; Player.Teleport(W(new Vector3(TrackX, 1.2f, TrainZ - 1.7f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); }
        _minutes = (_minutes + ft / 70f * ClockRate / 60f) % (24 * 60);
        _openAt += ft / 70f * ClockRate / 60f;
        _t += ft;
        int t = (int)_minutes;
        switch (_phase)
        {
            case Phase.Gone:
                if (t == 23 * 60 + 56 && _minutes - t > 0.5f) Arrive();
                break;
            case Phase.Arriving:
            {
                float k = Mathf.Min(1, _t / (70 * 5));
                float e = 1 - (1 - k) * (1 - k);
                _train.Position = new Vector3(TrackX, 0.18f, TrainZ + 2.5f * (1 - e));
                _trainLight.LightEnergy = (k < 0.4f ? (Rng.Next(3) == 0 ? 0 : 1.3f) : 1.5f);
                if (k >= 1) { _phase = Phase.Open; _t = 0; _openAt = 0; Sound("SFX\\Door\\Door2Open1.ogg", new Vector3(TrackX + 1.5f, 2, TrainZ), 12); }
                break;
            }
            case Phase.Open:
                _doorOpen = Mathf.Min(1, _doorOpen + 0.02f * ft);
                SetDoors(_doorOpen);
                _trainCol.CollisionLayer = 1;
                if (OnBoard()) Board();
                if (_openAt >= 5) Close();   // five clock minutes
                break;
            case Phase.Closing:
                _doorOpen = Mathf.Max(0, _doorOpen - 0.03f * ft);
                SetDoors(_doorOpen);
                if (_doorOpen <= 0) { _phase = Phase.Leaving; _t = 0; _trainCol.CollisionLayer = 0; if (_boarded) Depart(); }
                break;
            case Phase.Leaving:
            {
                float k = Mathf.Min(1, _t / (70 * 3));
                _train.Position = new Vector3(TrackX, 0.18f, TrainZ + 2.5f * k * k);
                _trainLight.LightEnergy = 1.5f * (1 - k);
                if (k >= 1) { _train.Visible = false; _phase = Phase.Gone; if (Log) GD.Print("[052] gone"); }
                break;
            }
        }
        UpdateClock();
    }

    void Arrive()
    {
        _phase = Phase.Arriving; _t = 0;
        _train.Visible = true;
        Sound("SFX\\Door\\Airlock.ogg", new Vector3(TrackX, 2, Depth - 2), 25, 0.9f);
        SayNear(W(new Vector3(TrackX, 2, TrainZ)), "A rumble in the dead tunnel. Lights - old yellow lights - and a train that isn't there pulls in.", 6, 30);
        if (Log) GD.Print($"[052] arriving at {ClockText(_minutes)}");
    }

    void Close()
    {
        _phase = Phase.Closing; _t = 0;
        Sound("SFX\\Door\\Door2Close1.ogg", new Vector3(TrackX + 1.5f, 2, TrainZ), 12);
        SayNear(W(new Vector3(TrackX, 2, TrainZ)), "A bell. The doors start to slide shut.", 3, 20);
    }

    void SetDoors(float k)
    {
        foreach (var (l, r) in _doors) { l.Position = new Vector3(-0.325f - k * 0.6f, 0, 0); r.Position = new Vector3(0.325f + k * 0.6f, 0, 0); }
    }

    bool OnBoard()
    {
        var p = PlayerLocal;
        return p.X < TrackX + 1.3f && p.X > TrackX - 1.4f && Mathf.Abs(p.Z - TrainZ) < 7.4f && p.Y > 0.8f;
    }

    void Board()
    {
        if (_boarded) return;
        _boarded = true;
        Achievements.Give(Achievements.Train052);
        Say("You step aboard. The car smells of old varnish and cold iron. Nobody else is in it. The doors close behind you.", 6);
        if (Log) GD.Print("[052] boarded");
        Close();
    }

    void Depart()
    {
        int roll = Rng.Next(3);
        GD.Print($"[052] departs with the player: outcome {roll}");
        switch (roll)
        {
            case 0:
                Player.KillAs(DeathKind.Vanish, null, "SCP-052 pulled out into the dark. When the doors opened again it was cold, and the platform signs said it was 1980.\n\nA transit policeman found you two days later. You had no papers, no name anyone knew, and a wound nobody could explain.");
                break;
            case 1:
                WorldState.EndingNotes.Add("SCP-052: you stepped off the train into a station you didn't know, in a year nobody would tell you. Men in grey uniforms were waiting on the platform. Their armbands read SCP FEDERATION. They were polite. They had been expecting you.");
                WorldState.SelectedEnding = "SCP-052";
                Player.Kill("");
                break;
            default:
                WorldState.EndingNotes.Add("SCP-052: the train came back to the platform a minute after it left. You were on it. Your hands were not. A note was pinned to your coat, in your own writing: SEND NO MORE.");
                WorldState.SelectedEnding = "SCP-052";
                Player.Kill("");
                break;
        }
    }

    public override string Describe() => $"{ClockText(_minutes)} {_phase} doors {_doorOpen:0.0} boarded {_boarded}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "arrive": _minutes = 23 * 60 + 56.6f; break;
            case "board": _minutes = 23 * 60 + 56.6f; _testBoard = true; break;
        }
    }
    bool _testBoard;

    const string DocText = @"Item #: SCP-052

Object Class: Euclid

Special Containment Procedures: SCP-052 cannot be removed from its line. The platform where it appears is closed from 23:00 to 01:00 under a 'track maintenance' pretext. Persons leaving the train are to be detained and debriefed. Witnesses may be released after a Class-B amnestic.

Description: SCP-052 is a type R4 subway car built in 1932 and scrapped in 1975. It appears at 23:57 at the platform for approximately five minutes, then departs into the tunnel. Passengers have been recovered from both past and future timelines.

Agents placed aboard in Tests 052-1 and 052-2 were not recovered.

FACILITY NOTE: the old freight-line platform under this wing is a known stop. The clock on the platform keeps the line's time, not ours.";

    const string RecoveryLog = @"SCP-052 RECOVERY LOG (extract)

052-4: recovered on the platform. Both hands removed, cleanly, healed. A note pinned to his coat in the handwriting of Agent ████, placed aboard in Test 052-1: 'SEND NO MORE.'

052-5: thrown from the car as it departed. Deceased. Clothing and papers dated 1980.

052-6: stepped off of his own accord. Claims to be a 'Level 4 Supervisor' of an 'SCP Federation'. Cooperative. Mentions Dr. Gears by name. Held on site (see cell, platform office).

Recommendation: no further personnel to be placed aboard.";
}
