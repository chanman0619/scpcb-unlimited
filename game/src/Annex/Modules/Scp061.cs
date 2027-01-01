using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-061 "Auditory Mind Control" (FritzWillie). LCZ: a CD-ROM records bay (four steel lockers, one copy out at a time),
/// an air-gapped lab of three linked PCs ("NO WIRELESS DEVICES"), and the observation chamber behind glass, lined with
/// vacuum insulation, with the speakers, a treadmill and a cot.
/// Breach (user-approved card 2026-12-14): an experiment was left running; a Class-D jogs on the treadmill with a blank
/// stare. Walking into the chamber while it plays puts the player under control too (the camera locks, the body does the
/// current command) until they cover their ears (hold H: no hands), the program is stopped, or they are deaf (SCP-066).
/// The lab console commands whoever is in the chamber (Sleep, Stand, Jog, Stop, Come here, Drop weapon, Follow) only while
/// they hear it; "Stop" on the moving belt throws them off it (the treadmill log). One unlabelled code is the hearing
/// shutdown: run with the chamber door open, it deafens the player for good. The LAN can be smashed (the breach procedure),
/// which ends the program for good; a stopped program needs the CD-ROM loaded again.
/// </summary>
public sealed class Scp061 : AnnexModule
{
    public override string Number => "061";
    public override string Title => "Auditory Mind Control";
    public override string ObjectClass => "Safe";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 2;   // the article names no clearance: Safe class default, Level 2

    const float H = 3.0f, LabZ = 4.6f, ChamberZ = 9.4f;
    static readonly Vector3 ComeAt = new(-1.6f, 0, 10.0f);
    static readonly Vector3 MillAt = new(1.6f, 0, 11.8f), CotAt = new(-3.6f, 0, 12.6f), ConsoleAt = new(-1.6f, 0, 8.4f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum Cmd { Jog, Stand, Sleep, Stop, Come, Follow }
    bool _playing = true, _smashed, _cdOut, _warned;
    Cmd _cmd = Cmd.Jog;
    DoorNode _chamberDoor = null!;
    NpcHuman? _subject;
    readonly HashSet<NpcHuman> _held = new();
    bool _playerHeld, _covering;
    float _beltT, _humT, _thrown;
    Node3D _belt = null!;
    AudioStreamPlayer3D? _hum;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.6f, 0, ChamberZ - 1.4f), MillAt + new Vector3(0, 1.1f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the records bay: four lockers of CD-ROMs
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.96f, 0.9f), 0.8f, 7);
        for (int i = 0; i < 4; i++) BuildLocker(i, new Vector3(-hw + 0.3f, 0, 0.9f + i * 1.0f));
        Kit.Light(new Vector3(-hw + 1.2f, H - 0.15f, 2.4f), new Color(1f, 0.97f, 0.9f), 0.6f, 4);
        WallMount(Kit.Plate("SCP-061 MEDIA STORAGE\nONE COPY OUT AT A TIME", new Vector3(-hw + 0.004f, 2.5f, 2.4f), 90, 1.5f, AnnexPlates.Style.Steel), "061 lockers");
        Doc("Document SCP-061", DocText, new Vector3(hw - 0.9f, 0.79f, 1.4f));
        DeskAt(new Vector3(hw - 0.9f, 0, 1.5f), 90);
        // ---- the lab
        Partition(new Vector3(-hw, 0, LabZ), new Vector3(hw, 0, LabZ), H, white, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, LabZ), 0, 2);
        WallMount(Kit.Plate("NO WIRELESS DEVICES\nBEYOND THIS POINT", new Vector3(1.4f, 1.7f, LabZ - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "061 wireless");
        Kit.Light(new Vector3(0, H - 0.15f, 6.9f), new Color(0.95f, 0.97f, 1f), 0.8f, 7);
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(-3.6f + i * 2.0f, 0, 8.4f);
            DeskAt(at, 0);   // drawers and the user's side toward the lab, like the screens
            Pc(at + new Vector3(0, 0.765f, 0.05f), i == 1);
        }
        // the LAN cable run between the three PCs, along the wall
        Kit.Box(new Vector3(-1.6f, 0.06f, 9.05f), new Vector3(4.6f, 0.03f, 0.03f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.6f), 1f, false);
        Click(ConsoleAt + new Vector3(0, 1.1f, 0), 1.6f, OpenConsole);
        Click(new Vector3(-3.1f, 1.0f, 8.5f), 1.5f, Smash, () => !_smashed);
        // ---- the observation chamber: glass in the partition, a door, insulation panels
        Partition(new Vector3(-hw, 0, ChamberZ), new Vector3(hw, 0, ChamberZ), H, white,
            new AnnexKit.Hole(hw - 2.0f, 3.0f, 0.95f, 2.1f, true), new AnnexKit.Hole(hw + 3.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _chamberDoor = Door(new Vector3(3.6f, 0, ChamberZ), 0, 0);
        var pad = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.95f);
        var seam = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.95f);
        // quilted insulation over the back and side walls (panels stand 4 cm off the wall)
        for (float z = ChamberZ + 0.7f; z < Depth - 0.4f; z += 1.1f)
            foreach (int s in new[] { -1, 1 })
                Kit.Box(new Vector3(s * (hw - 0.05f), 1.5f, z), new Vector3(0.06f, 2.7f, 1.02f), pad, 1f, false);
        for (float x = -hw + 0.7f; x < hw - 0.4f; x += 1.1f)
            Kit.Box(new Vector3(x, 1.5f, Depth - 0.05f), new Vector3(1.02f, 2.7f, 0.06f), pad, 1f, false);
        Kit.Box(new Vector3(0, H - 0.04f, (ChamberZ + Depth) / 2), new Vector3(Width - 0.3f, 0.05f, Depth - ChamberZ - 0.4f), seam, 1f, false);
        Kit.Light(new Vector3(0, H - 0.2f, 11.6f), new Color(0.95f, 0.95f, 1f), 0.6f, 6);
        foreach (int s in new[] { -1, 1 })   // the speakers, high in the back corners
        {
            var sp = new Vector3(s * (hw - 0.5f), 2.4f, Depth - 0.4f);
            Kit.Box(sp, new Vector3(0.45f, 0.6f, 0.35f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.7f), 1f, false);
            Kit.Cylinder(sp + new Vector3(0, -0.08f, -0.18f), 0.15f, 0.02f, AnnexMesh.Solid(new Color(0.18f, 0.18f, 0.2f), 0.9f), false).RotationDegrees = new Vector3(90, 0, 0);
        }
        // the treadmill: deck, belt, rails and its control post
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.45f, 0.6f);
        var black = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.85f);
        Kit.Box(MillAt + new Vector3(0, 0.1f, 0), new Vector3(0.9f, 0.2f, 2.0f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.6f), 1f, true);
        _belt = Kit.Box(MillAt + new Vector3(0, 0.215f, 0), new Vector3(0.62f, 0.03f, 1.86f), AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 0.95f), 1f, false);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(MillAt + new Vector3(s * 0.42f, 0.62f, -0.55f), new Vector3(0.04f, 0.84f, 0.04f), steel, 1f, false);
            Kit.Box(MillAt + new Vector3(s * 0.42f, 1.04f, -0.2f), new Vector3(0.04f, 0.04f, 0.74f), steel, 1f, false);
        }
        Kit.Box(MillAt + new Vector3(0, 1.22f, -0.6f), new Vector3(0.7f, 0.3f, 0.12f), black, 1f, false);
        Kit.Readout(MillAt + new Vector3(0, 1.24f, -0.665f), 180, 0.4f, 0.12f, new Color(1f, 0.35f, 0.2f), 40).Text = "6.0 KM/H";
        Model("bed", CotAt, 90, true);
        _hum = Loop("SFX\\Ambient\\Room ambience\\lowdrone.ogg", new Vector3(0, 2.2f, Depth - 1), 6, -6);
        // the subject: a Class-D jogging, blank
        _subject = Human(NpcHuman.Kind.ClassD, MillAt + new Vector3(0, 0.23f, 0.1f), 0, "D-4427");
        _subject.Yaw = BeltYaw;   // facing the treadmill's control post
        _subject.Role = HumanRole.None;
        _held.Add(_subject);
        Doc("Addendum 061-01: Test Log", TestLog, new Vector3(-2.2f, 1.02f, 8.3f));
    }

    void DeskAt(Vector3 at, float yaw) => Model("desk", at, yaw, true);

    /// <summary>A beige 90s PC on a desk top (y = desk surface), screen toward -z: CRT monitor, keyboard, tower.</summary>
    void Pc(Vector3 top, bool console)
    {
        var beige = AnnexMesh.Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f);
        Kit.Box(top + new Vector3(0, 0.2f, 0.12f), new Vector3(0.42f, 0.36f, 0.36f), beige, 1f, false);
        Kit.Box(top + new Vector3(0, 0.2f, -0.065f), new Vector3(0.34f, 0.27f, 0.01f), AnnexKit.Flat(console ? new Color(0.25f, 0.7f, 0.35f) : new Color(0.15f, 0.3f, 0.22f), true), 1f, false);
        Kit.Box(top + new Vector3(0, 0.015f, -0.3f), new Vector3(0.44f, 0.03f, 0.15f), beige, 1f, false);
        Kit.Box(top + new Vector3(0.42f, 0.2f, 0.1f), new Vector3(0.18f, 0.4f, 0.4f), beige, 1f, false);
        Kit.Box(top + new Vector3(0.42f, 0.3f, -0.101f), new Vector3(0.12f, 0.03f, 0.004f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.15f), 0.6f), 1f, false);
    }

    bool InChamber(Vector3 local) => local.Z > ChamberZ + 0.15f && local.Z < Depth && Mathf.Abs(local.X) < Width / 2;
    bool Audible => _playing && !_smashed;

    /// <summary>One maximum-security media locker (front to +x, on the -x wall): a steel cabinet with two hinged doors,
    /// a combination dial, two shelves, and one copy of the SCP-061 CD-ROM in its case on the middle shelf.</summary>
    void BuildLocker(int idx, Vector3 at)
    {
        var steel = AnnexMesh.Solid(new Color(0.56f, 0.59f, 0.63f), 0.45f, 0.6f);
        var inside = AnnexMesh.Solid(new Color(0.32f, 0.34f, 0.37f), 0.6f, 0.4f);
        var dark = AnnexMesh.Solid(new Color(0.09f, 0.09f, 0.1f), 0.5f, 0.3f);
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, -90, 0) };   // local -z (the doors) faces +x
        Root.AddChild(n);
        AnnexMesh.Box(n, new Vector3(0, 0.985f, 0.26f), new Vector3(0.84f, 1.97f, 0.03f), steel);            // back, between the sides and under the top (sharing their faces z-fought)
        foreach (int sx in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(sx * 0.435f, 1.0f, 0), new Vector3(0.03f, 2.0f, 0.55f), steel);
        AnnexMesh.Box(n, new Vector3(0, 1.985f, 0), new Vector3(0.84f, 0.03f, 0.55f), steel);
        AnnexMesh.Box(n, new Vector3(0, 0.08f, 0), new Vector3(0.84f, 0.04f, 0.5f), inside);
        AnnexMesh.Box(n, new Vector3(0, 0.03f, 0), new Vector3(0.92f, 0.06f, 0.57f), dark);
        AnnexMesh.Box(n, new Vector3(0, 1.0f, 0.2425f), new Vector3(0.84f, 1.84f, 0.005f), inside);          // the inner back
        foreach (float y in new[] { 0.6f, 1.05f, 1.5f }) AnnexMesh.Box(n, new Vector3(0, y, 0.02f), new Vector3(0.84f, 0.02f, 0.44f), inside);
        // the CD: copy idx+1 of 4, in its jewel case on the middle shelf
        var cd = new Node3D { Position = new Vector3(0.05f * (idx % 2 == 0 ? 1 : -1), 1.062f, 0.02f), RotationDegrees = new Vector3(0, 90 + idx * 7, 0) };
        n.AddChild(cd);
        AnnexModels9.Make("cd061", cd);
        // two doors on hinges at the outer edges, vented, with a combination dial and a handle on the right one
        var hinges = new Node3D[2];
        for (int k = 0; k < 2; k++)
        {
            float sx = k == 0 ? -1 : 1;
            var h = new Node3D { Position = new Vector3(sx * 0.45f, 0, -0.28f) };
            n.AddChild(h);
            AnnexMesh.Box(h, new Vector3(-sx * 0.222f, 1.04f, -0.008f), new Vector3(0.442f, 1.9f, 0.016f), steel);
            for (int v = 0; v < 5; v++) AnnexMesh.Box(h, new Vector3(-sx * 0.222f, 1.75f - v * 0.04f, -0.018f), new Vector3(0.26f, 0.012f, 0.004f), dark);
            foreach (float y in new[] { 0.35f, 1.04f, 1.7f }) AnnexMesh.Cyl(h, new Vector3(0, y, -0.008f), 0.012f, 0.1f, dark);
            if (k == 1)
            {
                AnnexMesh.Box(h, new Vector3(-0.4f, 1.05f, -0.03f), new Vector3(0.025f, 0.18f, 0.03f), AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.3f, 0.9f));
                AnnexMesh.Cyl(h, new Vector3(-0.3f, 1.25f, -0.022f), 0.04f, 0.014f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.4f, 0.7f), new Vector3(90, 0, 0), 20);
            }
            hinges[k] = h;
        }
        Kit.Collider(at + new Vector3(0, 1.0f, 0), new Vector3(0.55f, 2.0f, 0.9f));
        var lk = new Locker { Hinges = hinges, Cd = cd };
        _lockers.Add(lk);
        Click(at + new Vector3(0.32f, 1.1f, 0), 1.6f, () => ClickLocker(lk), () => !lk.Open);
        // any time a copy is on the shelf and none is out (user 2026-12-19: the running program kept them locked in)
        bool CanTake() => lk.Cd.Visible && !_cdOut;
        // the disc is inside the locker's collider, so a point on it never showed the hand (the view ray stopped on the
        // collider's front, "behind the wall it's on" - user 2026-12-19: "the scp-061 roms cannot be picked up"): a box
        // over the open front at the middle shelf instead
        ClickBox(at + new Vector3(0.33f, 1.07f, 0), new Vector3(0.05f, 0.42f, 0.38f), 1.8f, () => TakeCd(lk), () => lk.Open && CanTake());
        Click(at + new Vector3(0.75f, 1.1f, 0.0f), 1.6f, () => { lk.Open = false; Sound("SFX\\Door\\Door2Close1.ogg", at + Vector3.Up, 5, 0.5f); }, () => lk.Open && !CanTake());
    }

    sealed class Locker { public Node3D[] Hinges = null!; public Node3D Cd = null!; public bool Open; public float T; }
    readonly List<Locker> _lockers = new();
    Locker? _cdFrom;

    void ClickLocker(Locker lk)
    {
        lk.Open = true;
        Sound("SFX\\Door\\Door2Open1.ogg", L(lk.Cd.GlobalPosition), 5, 0.5f);
        if (!lk.Cd.Visible) Say("The shelf is empty. This copy is out.", 3);
    }

    void TickLockers(float ft)
    {
        foreach (var lk in _lockers)
        {
            lk.T = Mathf.MoveToward(lk.T, lk.Open ? 1 : 0, ft / 35f);
            float a = Mathf.SmoothStep(0, 1, lk.T) * 105;
            lk.Hinges[0].RotationDegrees = new Vector3(0, a, 0);   // outward
            lk.Hinges[1].RotationDegrees = new Vector3(0, -a, 0);
        }
    }

    void TakeCd(Locker lk)
    {
        if (_cdOut) { Say("ONE COPY OUT AT A TIME. You already have one.", 3); return; }
        _cdOut = true; _cdFrom = lk; lk.Cd.Visible = false;
        Inv.PickItem(Item("SCP-061 CD-ROM", "cd061", PlayerLocal + Vector3.Up));
        Say($"A read-only archival CD-ROM in a jewel case: SCP-061, copy {_lockers.IndexOf(lk) + 1} of 4."
            + (_smashed ? " Nothing left to load it on." : _playing ? " The program is already running." : ""), 5);
    }

    void Smash()
    {
        _smashed = true; _playing = false;
        Sound("SFX\\General\\GlassBreak.ogg", ConsoleAt + Vector3.Up, 8);
        Say("You pull the plugs and stamp the drives apart. Breach procedure: every device on the LAN destroyed. The chamber falls silent.", 6);
        ReleaseAll();
    }

    void OpenConsole()
    {
        if (_smashed) { Say("The PCs are wrecked. Nothing left to run.", 4); return; }
        if (!_playing) { Say("The program isn't loaded. It needs the SCP-061 CD-ROM from storage." + (_cdOut ? " (You have it: use it here.)" : ""), 5); return; }
        string occ = _held.Count == 0 ? "No one in the chamber." : $"In the chamber: {string.Join(", ", _held.Select(h => h.Name))}{(_playerHeld ? ", you" : "")}.";
        var opts = new[] { "[Jog] Turn treadmill on to jogging speed; Jog on treadmill", "[Stop]", "[Sleep]", "[Stand]", "[Come here]", "[Drop weapon]", "[Follow]", "0x4E-41-0F", "Stop the program" };
        A.Ui.ShowDialog("", $"SCP-061 TEST CONSOLE - LAN 3/3 ONLINE\n{occ}\nCurrent command: {_cmd}", opts, Pick);
    }

    void Pick(int i)
    {
        if (i < 0) return;
        switch (i)
        {
            case 0: Command(Cmd.Jog); break;
            case 1: Command(Cmd.Stop); break;
            case 2: Command(Cmd.Sleep); break;
            case 3: Command(Cmd.Stand); break;
            case 4: Command(Cmd.Come); break;
            case 5:
                foreach (var h in _held.ToList()) if (GodotObject.IsInstanceValid(h) && h.HasGun) { h.DropWeapon(); SayNear(h, $"{h.DisplayName} lets the weapon fall from slack fingers.", 4); }
                break;
            case 6: Command(Cmd.Follow); break;
            case 7: Shutdown(); break;
            case 8:
                _playing = false; ReleaseAll();
                Say("You stop the program. The chamber goes quiet; the CD-ROM is needed to start it again.", 5);
                break;
        }
    }

    void Command(Cmd c)
    {
        // "Stop" on a running belt: thrown off it (the treadmill log: get them to a safe, neutral position first)
        if (c == Cmd.Stop && _cmd == Cmd.Jog)
        {
            foreach (var h in _held.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead) { h.Hurt(18); h.GlobalPosition = W(MillAt + new Vector3(0.3f, 0.7f, 1.5f)); SayNear(h, $"{h.DisplayName} stops dead on the moving belt and is flung off the back of it.", 4); }
            if (_playerHeld) { _thrown = 35; Player.Injuries += 0.4f; }
        }
        _cmd = c == Cmd.Stop ? Cmd.Stand : c;
        // each command starts from a standing subject: off the cot, out of the treadmill pose
        foreach (var h in _held) if (GodotObject.IsInstanceValid(h) && !h.IsDead) { h.Release(); h.Gravity = true; if (h.State == 99) { h.State = 0; h.SetFrame(210); } }
        if (Log) GD.Print($"[061] command {c}");
    }

    /// <summary>The unlabelled code: the hearing centre shuts down for good in anyone who hears it.</summary>
    void Shutdown()
    {
        foreach (var h in _held.ToList()) if (GodotObject.IsInstanceValid(h)) SayNear(h, $"{h.DisplayName} flinches once, then turns their head, puzzled, as if the room had gone silent.", 5);
        bool reaches = _playerHeld || _chamberDoor.Open;
        if (reaches && !Player.Deaf)
        {
            Player.Deaf = true;
            Say("A short burst of tones from the chamber. Then nothing at all. Your ears still work, you can feel it, but nothing reaches you any more.", 7);
        }
        else Say("A short burst of tones plays in the sealed chamber. Whatever it did, the glass kept it in.", 5);
    }

    void ReleaseAll()
    {
        foreach (var h in _held) if (GodotObject.IsInstanceValid(h) && !h.IsDead) Free(h);
        _held.Clear();
        if (_playerHeld) FreePlayer();
    }

    void FreePlayer() { _playerHeld = false; Player.Playable = true; Player.ForceMove = 0; }

    public override void Tick(float ft)
    {
        // the belt runs while someone is told to jog
        TickLockers(ft);
        if (Annex.PhotoMode) { HoldSubjects(ft); return; }
        // the lab's no-wireless rule (inside the module only: unbounded in x and y it fired in a strip running through
        // the map beside the room; user 2026-12-16)
        var pl = PlayerLocal;
        if (!_warned && InsideLocal(pl) && pl.Z > LabZ + 0.3f && pl.Z < ChamberZ && Inv.Slots.Any(i => i != null && i.Data.TempName is "radio" or "fineradio" or "18vradio" or "veryfineradio" or "nav" or "nav300" or "nav310" or "navulti"))
        { _warned = true; Say("A placard by the PCs: NO WIRELESS DEVICES. You're carrying one.", 4); }
        // whoever walks into the chamber while it plays is taken (NPCs too)
        if (Audible)
            foreach (var h in NpcHuman.All)
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Autonomous && !_held.Contains(h) && InChamber(L(h.GlobalPosition)))
                { h.Role = HumanRole.None; _held.Add(h); h.LeaveParty(); }
        HoldSubjects(ft);
        TickPlayer(pl, ft);
    }

    /// <summary>The way a jogger faces on the belt (toward the control post at the treadmill's -z end).</summary>
    float BeltYaw => YawToward(W(MillAt), W(MillAt + new Vector3(0, 0, -1)));

    /// <summary>A subject driven by the program: the NPC's own update stops (State 99) and the module sets its
    /// pose; walking commands use Compel, which runs before that.</summary>
    static void Drive(NpcHuman h, float start, float end, float speed)
    {
        h.Release();
        h.State = 99; h.CurrSpeed = 0;
        h.Animate(start, end, speed);
    }

    static void Free(NpcHuman h)
    {
        h.Release();
        h.Gravity = true;
        if (h.State == 99) { h.State = 0; h.SetFrame(210); }
        h.Role = HumanRole.ClassD;
    }

    const float SleepY = 1.1f, SleepX = -0.84f, SleepDir = -1f;   // lying pose: the body falls back from where it faces

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    void HoldSubjects(float ft)
    {
        foreach (var h in _held.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) { _held.Remove(h); continue; }
            var hl = L(h.GlobalPosition);
            // out of earshot: free again
            if (!InChamber(hl) && _cmd is not (Cmd.Come or Cmd.Follow) || Telekill.On && h.LootPack.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName is "scp148" or "scp148ingot")) { Free(h); _held.Remove(h); continue; }
            if (_cmd != Cmd.Sleep && !h.Gravity) h.Gravity = true;   // up off the cot
            switch (_cmd)
            {
                case Cmd.Jog:
                    var belt = MillAt + new Vector3(0, 0.23f, 0.1f);
                    if (Flat(hl, belt) > 0.35f && h.State != 99) { if (h.CompelAt == null) h.Compel(W(belt)); }
                    else { Drive(h, 301, 319, 0.35f); h.Yaw = BeltYaw; }
                    break;
                case Cmd.Stand:
                    Drive(h, 210, 235, 0.08f);
                    break;
                case Cmd.Sleep:
                    var cot = CotAt + new Vector3(0.2f, 0, -0.85f);   // beside the cot's long side
                    if (Flat(hl, cot) > 0.5f && h.State != 99) { if (h.CompelAt == null) h.Compel(W(cot)); break; }
                    // laid out on the cot, on his back
                    h.Release(); h.State = 99; h.CurrSpeed = 0; h.Gravity = false;
                    if (h.Frame != 19) h.SetFrame(19);
                    h.GlobalPosition = W(CotAt + new Vector3(SleepX, SleepY, 0));   // on the mattress
                    h.Velocity = Vector3.Zero;
                    h.Yaw = YawToward(W(CotAt), W(CotAt + new Vector3(SleepDir, 0, 0)));
                    break;
                case Cmd.Come:
                    if (h.State == 99) { h.State = 0; }
                    if (h.CompelAt == null || h.CompelAt.Value.DistanceTo(W(ComeAt)) > 0.1f) h.Compel(W(ComeAt), W(ConsoleAt));
                    break;
                case Cmd.Follow:
                    if (h.State == 99) { h.State = 0; }
                    // keeps a step behind the player, wherever they go
                    var pp = Player.GlobalPosition;
                    if (h.GlobalPosition.DistanceTo(pp) > 1.6f) h.Compel(pp + (h.GlobalPosition - pp).Normalized() * 1.2f, pp);
                    else if (h.CompelAt != null && h.CompelHeld > 0) h.CompelLook = pp;
                    break;
            }
        }
    }

    void TickPlayer(Vector3 pl, float ft)
    {
        bool hear = Audible && !Player.Deaf && InChamber(pl) && Player.KillTimer >= 0;
        _covering = hear && Player.EarsCovered;
        if (_covering) { Inv.SelectedItem = null; if (!_coverSaid) { _coverSaid = true; Say("You press your hands hard over your ears. The rhythm fades to a dull thud. You can't use your hands like this.", 4); } }
        else _coverSaid = false;
        if (hear && !_covering)
        {
            if (!_playerHeld)
            {
                _playerHeld = true; Player.Playable = false;
                Say("A rhythm under the hum. Your thoughts go quiet, then go away. Your body knows what to do. (Hold " + ScpcbD.Core.KeyBinds.Name(ScpcbD.Core.KeyBinds.Get("cover_ears")) + " to cover your ears.)", 7);
            }
            // the body does the command
            Player.CameraShake = Mathf.Max(Player.CameraShake, 0.3f);
            if (_thrown > 0) { _thrown -= ft; return; }
            var goal = _cmd switch { Cmd.Jog => MillAt + new Vector3(_held.Count > 0 ? -1.2f : 0, 0, 0.1f), Cmd.Sleep => CotAt, Cmd.Come => new Vector3(-1.6f, 0, ChamberZ + 0.6f), _ => pl };
            var d = goal - pl; d.Y = 0;
            if (d.Length() > 0.35f)
            {
                Player.YawDeg = RootYawDeg + Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z));
                Player.ForceMove = 0.6f;
            }
            else
            {
                Player.ForceMove = 0;
                if (_cmd == Cmd.Jog) { Player.YawDeg = RootYawDeg + 180; Player.Stamina = Mathf.Max(0, Player.Stamina - 0.05f * ft); }
            }
        }
        else if (_playerHeld)
        {
            FreePlayer();
            Say(Player.Deaf || !Audible ? "Your thoughts come back all at once. You don't remember walking in here." : "With your ears covered your mind slowly surfaces. Get out of the chamber.", 5);
        }
    }
    bool _coverSaid;

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "cd061") return false;
        if (DistTo(ConsoleAt) > 2.2f) { Say("A read-only CD-ROM. It belongs in the SCP-061 lab's console, and nowhere near a network.", 4); return true; }
        if (_smashed) { Say("The LAN is wrecked. There's nothing to load it on.", 4); return true; }
        if (_playing) { Say("The program is already running.", 3); return true; }
        _playing = true; _cmd = Cmd.Stand; _cdOut = false;
        Inv.RemoveItem(item);
        if (_cdFrom != null) { _cdFrom.Cd.Visible = true; _cdFrom = null; }   // the disc back on its shelf
        Say("You load the source, compile it and return the disc to storage at once, as the procedure says. The chamber speakers start their rhythm.", 6);
        return true;
    }

    public override string Describe() => $"playing {Audible} cmd {_cmd} held {_held.Count} player {_playerHeld} covering {_covering} smashed {_smashed}" + (_subject != null && GodotObject.IsInstanceValid(_subject) ? $" D@{L(_subject.GlobalPosition):0.0} neck {(_subject.NeckGlobal is { } nk ? L(nk.Origin) : Vector3.Zero):0.00} st {_subject.State} fr {_subject.Frame:0}" : "");

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "enter": Player.Teleport(W(new Vector3(3.6f, 1.4f, ChamberZ + 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "console": Player.Teleport(W(ConsoleAt + new Vector3(0, 1.4f, -0.9f)), Mathf.DegToRad(RootYawDeg + 180)); OpenConsole(); break;
            case "lockers": foreach (var l in _lockers.Take(2)) l.Open = true; break;
            case "atlocker":   // locker 1 open, standing at it looking at the disc's shelf (with --annex-pickdebug)
                _lockers[0].Open = true;
                Player.Teleport(W(new Vector3(-Width / 2 + 1.25f, 0.1f, 0.9f)), Mathf.DegToRad(RootYawDeg + 90));
                Player.SetPitch(-0.55f);
                break;
            case "stop": Command(Cmd.Stop); break;
            case "jog": case "stand": case "sleep": case "come": case "follow":
                Player.Teleport(W(new Vector3(0.4f, 1.4f, ChamberZ - 1.0f)), Mathf.DegToRad(RootYawDeg + 180));
                Command(arg switch { "jog" => Cmd.Jog, "stand" => Cmd.Stand, "sleep" => Cmd.Sleep, "come" => Cmd.Come, _ => Cmd.Follow });
                break;
            case "deaf": _chamberDoor.SnapOpen(); Shutdown(); break;
            case "smash": Smash(); break;
        }
        GD.Print($"[061] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-061

Object Class: Safe

Special Containment Procedures: SCP-061's source code is to be stored on a read-only archival CD-ROM, with four (4) copies kept in separate maximum-security inanimate-object lockers. SCP-061 is not to be loaded, compiled or run outside approved experimentation. Only one copy may be in use at a time, and it is to be returned to storage immediately after the source has been loaded.

SCP-061 is never to be loaded, compiled or run on a device connected to the Internet, directly or through another device, or on any device physically capable of wireless connectivity. For approved experiments it may run on a LAN of no more than three (3) devices plus peripherals. No device may be disconnected during an experiment, and every device is to be reformatted afterwards. Audio peripherals are to be kept inside an observation chamber lined with noise-cancelling vacuum insulation.

In the event of a hostile breach of the perimeter during an experiment, all devices on the LAN are to be destroyed immediately.

Description: SCP-061 is an acoustic computer program, developed by Foundation researchers as a countermeasure to similar programs. A baseline rhythm puts the conscious mind of anyone who hears it ""asleep""; acoustic codes are then read by the motor centres as direct instructions. Subjects show a blank expression and obey every command without question, for as long as they can hear the program. Most remember nothing.

Only two countermeasures have worked: impairing the subject's hearing (covering the ears, deafness), and a coded instruction that permanently shuts down the hearing centre. No code to reverse it has been found.";

    const string TestLog = @"Addendum 061-01: Test Log (excerpt)

Subject 4402F - [Sleep]: curled into a fetal position; sleep-type alpha waves. Eyes remained open.

Subject 4427M - [Run on treadmill]: mounted the treadmill and ran without turning it on, striking the control platform repeatedly until [Stop].

Subject 4427M - [Turn treadmill on; Run on treadmill]: set the belt to maximum speed and was thrown off.
Note: task-oriented commands require more detail.

Subject 4427M - [Turn on treadmill to jogging speed; Jog on treadmill]: jogged successfully until [Stop] was issued, which threw him off the belt.
Note: subjects should be in a safe, neutral position before [Stop] is given.

[A handwritten line at the bottom:] 0x4E-41-0F - DO NOT RUN. HEARING CENTRE.";
}
