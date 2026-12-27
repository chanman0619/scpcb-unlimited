using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-155 "Infinite Speed Computer" (Aelanna). User-approved card 2026-12-22. HCZ Level 3, a shielded chamber with a control room. Hand it a
/// job and wait while the clock runs: the door codes of this zone, everything loose on every navigator, or SCP-079 beaten and a gate opened.
/// Around it things slow, age and burn. When it's done it gives back its heat all at once. About one job in seven hangs: abort it before
/// eight minutes, or that part of the zone is gone.
/// </summary>
public sealed class Scp155 : AnnexModule
{
    public override string Number => "155";
    public override string Title => "Infinite Speed Computer";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9.4f;
    public override float Depth => 12.4f;
    public override int EntranceKey => 3;   // "Level 3 clearance and a reason"

    const float H = 3.6f, Z1 = 4.3f, Late = 480, Bubble = 5, Blast = 34; static readonly Vector3 Cray = new(0, 0, 9.8f), Term = new(1.5f, 0, Z1 - 0.62f), Abort = new(3.75f, 1.35f, Z1 - 0.075f), Prn = new(2.75f, 0, Z1 - 0.46f), Dock = Term + new Vector3(0.42f, 0.816f, -0.29f); const float PrintSecs = 5.6f; static readonly float[] Secs = { 0, 60, 180, 360 }, Wave = { 0, 5.5f, 9, 14 };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp155? _me; float _t, _run, _all, _out, _beep; int _job; bool _hang, _dead; float _boom; Label3D _clock = null!; Node3D _handle = null!; MeshInstance3D _core = null!; OmniLight3D _glow = null!, _red = null!; Heard _hum = null!, _alarm = null!, _strain = null!, _tapes = null!; Heard[] _loops = null!; readonly List<Node3D> _reels = new(); Node3D _paper = null!, _head = null!, _busy = null!; float _print = -1, _plug; Node3D _link = null!, _unit = null!; DoorNode _inner = null!; string _codes = ""; int _suits = 2;
    /// <summary>Its second job: every navigator shows everything that's loose, for a while.</summary>
    public static bool AllOnNav => _me is { _all: > 0 };
    public static void RegisterItems() => AnnexItems.Doc("SCP-155 Output", "The tape came out blank.");
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.6f, 0f, 6.4f), new Vector3(0.05f, 1.02f, 9.8f));
    public override float? PhotoFov => 40;

    public override void Build()
    {
        _me = this; float hw = Width / 2; var wall = AnnexKit.Mat("concretewall.jpg", new Color(0.86f, 0.88f, 0.92f)); var lead = AnnexKit.Mat("metalpanels.jpg", new Color(0.62f, 0.64f, 0.68f)); Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concrete.jpg"), H); Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, lead, new AnnexKit.Hole(hw - 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 0.4f, 3.4f, 1.15f, 2.4f, true)); _inner = Door(new Vector3(-2.6f, 0, Z1), 0, 3);
        foreach (float x in new[] { -2.2f, 2.2f }) Kit.Light(new Vector3(x, H - 0.12f, 2.0f), new Color(0.85f, 0.92f, 1f), 3.0f, 8f); foreach (float x in new[] { -3f, 3f }) Kit.Light(new Vector3(x, H - 0.12f, 7.4f), new Color(0.8f, 0.88f, 1f), 3.0f, 8.5f); Kit.Light(new Vector3(0, H - 0.12f, 11.2f), new Color(0.8f, 0.88f, 1f), 2.4f, 7.5f); _red = Kit.Light(new Vector3(0, H - 0.3f, 2.6f), new Color(1f, 0.1f, 0.06f), 0, 7, false, false);
        // the chamber: lead panels to head height, a ring on the floor where time starts to go wrong
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Kit.Box(new Vector3(s * (hw - 0.03f), 1.37f, Z1 + 1.1f + i * 1.95f), new Vector3(0.06f, 2.46f, 1.88f), lead, 1.2f, false); for (int i = 0; i < 4; i++) Kit.Box(new Vector3(-3.45f + i * 2.3f, 1.37f, Depth - 0.03f), new Vector3(2.22f, 2.46f, 0.06f), lead, 1.2f, false); { var ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = Bubble - 0.06f, OuterRadius = Bubble, Rings = 90, RingSegments = 4 }, Scale = new Vector3(0.84f, 0.05f, 0.84f), Position = Cray + new Vector3(0, 0.004f, 0), MaterialOverride = AnnexMesh.Solid(new Color(0.8f, 0.62f, 0.1f), 0.9f) }; var half = new Node3D(); Root.AddChild(half); half.AddChild(ring); ring.Visible = false; } for (int i = 0; i < 25; i++) { float a = Mathf.DegToRad(200 + i * 140 / 24f); var p = Cray + new Vector3(Mathf.Cos(a) * 4.1f, 0.004f, Mathf.Sin(a) * 4.1f); if (Mathf.Abs(p.X) < hw - 0.3f && p.Z > Z1 + 0.3f) Kit.Box(p, new Vector3(0.3f, 0.008f, 0.09f), AnnexMesh.Solid(new Color(0.75f, 0.58f, 0.1f), 0.9f), 1f, false).RotationDegrees = new Vector3(0, -Mathf.RadToDeg(a) + 90, 0); }
        var cr = Model("cray155", Cray, 0, true); _core = (MeshInstance3D)cr.FindChild("Core", true, false)!; _glow = Kit.Light(Cray + new Vector3(0, 1.15f, -0.7f), new Color(0.5f, 0.75f, 1f), 0.6f, 4, false, false); Model("rtg155", new Vector3(-3.3f, 0, 10.6f), 0, true); AnnexMesh.Cyl(Root, new Vector3(-1.95f, 0.03f, 10.5f), 0.022f, 2.1f, AnnexModels12.Dark, new Vector3(0, 0, 90), 12);
        foreach (float z in new[] { 5.75f, 6.6f, 7.45f }) { var tp = Model("tape155", new Vector3(hw - 0.42f, 0, z), 90, true); foreach (var nm in new[] { "ReelL", "ReelR" }) _reels.Add((Node3D)tp.FindChild(nm, true, false)!); }   // its drives, outside the ring
        // the control room
        { var pr = Model("printer155", Prn, 0, true); _paper = (Node3D)pr.FindChild("Paper", true, false)!; _head = (Node3D)pr.FindChild("Head", true, false)!; _busy = (Node3D)pr.FindChild("Busy", true, false)!; _paper.Visible = false; }
        { var dk = Model("dock155", Dock, 0); _link = (Node3D)dk.FindChild("Link", true, false)!; _unit = (Node3D)dk.FindChild("Unit", true, false)!; ClickBox(Dock + new Vector3(0, 0.07f, 0), new Vector3(0.18f, 0.12f, 0.2f), 2f, Plug); WallMount(Kit.Plate("S-NAV LINK\n310 AND ULTIMATE", Term + new Vector3(0.42f, 0.5f, -0.2445f), 180, 0.36f, AnnexPlates.Style.Steel), "155 link"); }
        Model("job155", Term, 0, true); ClickBox(Term + new Vector3(-0.1f, 0.98f, -0.15f), new Vector3(0.6f, 0.3f, 0.3f), 2f, Jobs); _handle = (Node3D)WallMount(Model("abort155", Abort, 0), "155 abort").FindChild("Handle", true, false)!; ClickBox(Abort + new Vector3(0, 0, -0.15f), new Vector3(0.2f, 0.3f, 0.12f), 2f, Stop); WallMount(Kit.Plate("ABORT\nBEFORE 8:00", new Vector3(Abort.X, 1.86f, Z1 - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Danger), "155 abort plate");
        Model("suits155", new Vector3(-hw + 0.004f, 0, 1.45f), -90); Kit.Collider(new Vector3(-hw + 0.22f, 1, 1.45f), new Vector3(0.42f, 2, 1.36f)); ClickBox(new Vector3(-hw + 0.3f, 1.2f, 1.45f), new Vector3(0.24f, 0.6f, 0.6f), 2f, () => { if (_suits <= 0) { Say("Two hangers. Somebody has had both.", 3); return; } if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } _suits--; Inv.PickItem(Item("Hazmat Suit", "hazmatsuit", PlayerLocal + Vector3.Up * 0.4f)); Say("You take a suit off the rail. It's heavier than it looks, and warm.", 4); });
        { var cb = new Node3D { Position = new Vector3(0.4f, 2.78f, Z1 - WallT / 2 - 0.004f), RotationDegrees = new Vector3(0, 180, 0) }; Root.AddChild(cb); AnnexMesh.Box(cb, new Vector3(0, 0, -0.0f), new Vector3(1.5f, 0.36f, 0.05f), AnnexModels12.Dark); _clock = new Label3D { Text = "IDLE", FontSize = 64, PixelSize = 0.0034f, Modulate = new Color(1f, 0.35f, 0.15f), Position = new Vector3(0, 0, 0.0295f), OutlineSize = 0, Shaded = false }; cb.AddChild(_clock); }
        Model("desk", new Vector3(hw - 0.55f, 0, 1.55f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.55f), -92, 1f, true); Turn(Doc("Document SCP-155", DocText, new Vector3(hw - 0.62f, 0.79f, 2.08f)), -86); Turn(Doc("Incident 155-08", Incident, new Vector3(hw - 0.75f, 0.79f, 1.72f)), -95); CamFeed(new Vector3(-hw + 0.4f, H + CamFlush, Depth - 0.6f), 325, 26, 0, new Vector3(hw - 0.4f, 0.78f, 1.16f), -90); WallMount(Kit.Plate("ONE JOB AT A TIME.\nSMALL JOBS.", new Vector3(-0.6f + 2.6f, 1.75f, WallT + 0.004f), 0, 0.8f, AnnexPlates.Style.Caution), "155 jobs");
        Heard L1(string wav, Vector3 at, float range, float db, bool on) { var s = Loop(AnnexMesh.AssetPath(wav), at, range, db); if (s != null && !on) { s.Autoplay = false; s.Stop(); } return new Heard(s, db); }
        _hum = L1("hum155.wav", Cray + Vector3.Up, 11, -16, true); _alarm = L1("alarm155.wav", new Vector3(0, 2.8f, 2.5f), 20, -4, false); _strain = L1("strain155.wav", Cray + Vector3.Up, 11, -14, false); _tapes = L1("tape155.wav", new Vector3(hw - 0.7f, 1.4f, 6.6f), 7, -9, false); _loops = new[] { _hum, _alarm, _strain, _tapes, L1("fans155.wav", new Vector3(0, 2.6f, 9.2f), 8, -17, true), L1("geiger155.wav", new Vector3(-3.3f, 1.0f, 10.6f), 3.5f, -15, true) };
    }

    // ---------------------------------------------------------------- jobs, the printer and the noise of it all

    void Jobs()
    {
        if (_dead) { Say("There's nothing on the other side of the glass to give a job to.", 4); return; } if (_job > 0) { Say($"JOB RUNNING. The answer already exists. You're waiting for it to be allowed out.", 5); return; }
        Sound(AnnexMesh.AssetPath("keys155.wav"), Term + Vector3.Up, 5, 0.6f);
        A.Ui.ShowDialog("SCP-155  -  JOB CONTROL", "READY. The longer the job the more heat it owes when it's done. SCP-155 will not be asked about lottery numbers.", new[] { "Work out this zone's door codes   (1 min)", "Find everything that is loose   (3 min)", "Beat SCP-079, and open a gate   (6 min)", "Leave it" }, i => { if (i < 3) Run(i + 1); });
    }
    void Run(int job) { if (_job > 0 || _dead) return; _job = job; _run = 0; _hang = Rng.Next(7) == 0; Sound("SFX\\Interact\\Button.ogg", Term + Vector3.Up, 6); Sound(AnnexMesh.AssetPath("spinup155.wav"), Cray + Vector3.Up, 10); Say("You press RUN. Behind the glass the light bends a little. Don't go in there until the clock stops.", 6); if (Log) GD.Print($"[155] job {job}{(_hang ? " (will hang)" : "")}"); }
    void Stop()
    {
        if (_job == 0) { Say("Both blades are home. Nothing to abort.", 3); return; } if (Log) GD.Print($"[155] aborted at {_run:0}"); Sound("SFX\\Interact\\LeverFlip.ogg", Abort, 12); _handle.RotationDegrees = new Vector3(-75, 0, 0); GetTreeTimer(2.5f, () => _handle.RotationDegrees = Vector3.Zero); bool late = _run > Secs[_job] + 20; Heat(Wave[_job] * 0.5f * Mathf.Clamp(_run / Secs[_job], 0.2f, 1)); _job = 0; Sound(AnnexMesh.AssetPath("spindown155.wav"), Cray + Vector3.Up, 10); _red.LightEnergy = 0; Say(late ? "The blades come out with a crack. The clock stops. Whatever it had been thinking about, it will never tell you." : "You pull the blades. The job is lost, and so are the seconds.", 6);
    }
    void GetTreeTimer(float s, Action a) => A.GetTree().CreateTimer(s).Timeout += () => { if (GodotObject.IsInstanceValid(_handle)) a(); };
    void Done()
    {
        int j = _job; _job = 0; if (Log) GD.Print($"[155] job {j} done"); Sound(AnnexMesh.AssetPath("done155.wav"), Term + Vector3.Up, 8); Sound(AnnexMesh.AssetPath("spindown155.wav"), Cray + Vector3.Up, 10); Heat(Wave[j]);
        if (j == 1) { _codes = Codes(); AnnexItems.DocText["SCP-155 Output"] = _codes; _print = 0; Sound(AnnexMesh.AssetPath("print155.wav"), Prn + Vector3.Up, 9); SayNear(W(Prn), "The printer beside the terminal wakes up, and starts on the door codes.", 5, 9); }
        else if (j == 2) { _all = 420; SayNear(W(Term), "FOUND. Every navigator on the site draws a breath. For seven minutes they'll all know where everything is.", 7, 9); }
        else { bool was = Electronics.Crashed079 || AnnexScp079.Dead; Electronics.Crashed079 = true; ScpcbD.Game.Events.EventSystem.Current?.UnlockExits(); SayNear(W(Term), was ? "There was nobody at the other end to beat. Far away a very large door unlocks." : "It took SCP-079 a third of a second to notice, and the third of a second was the whole of the war. Far away a very large door unlocks.", 9, 12); if (Log) GD.Print($"[155] 079 crashed {Electronics.Crashed079}"); }
    }
    void Paper() { _print = -1; var it = Item("SCP-155 Output", "adoc", Prn + new Vector3(0, 0.892f, -0.19f)); Turn(it, 0); Sent(it); }
    /// <summary>The printer at work: the sheet climbs line by line, the head runs to and fro; then it's torn off into the tray.</summary>
    void Printing(float dt)
    {
        _busy.Visible = _print >= 0 && (int)(_t * 6) % 2 == 0; if (_print < 0) { _paper.Visible = false; return; } _print += dt; float line = Mathf.Clamp((_print - 0.35f) / 0.235f, 0, 20), k = (Mathf.Floor(line) + Mathf.Clamp((line % 1 - 0.75f) * 4, 0, 1)) / 20;
        _paper.Visible = true; _paper.Position = new Vector3(0, 0.6f + 0.285f * k, 0.014f); _head.Position = new Vector3(line is > 0 and < 20 ? 0.19f * ((int)line % 2 == 0 ? 1 : -1) * Mathf.Min(1, line % 1 * 1.7f) * 2 - 0.19f * ((int)line % 2 == 0 ? 1 : -1) : -0.19f, 0.9f, 0); if (_print < PrintSecs) return;
        Sound(AnnexMesh.AssetPath("tear155.wav"), Prn + Vector3.Up, 7); Paper(); SayNear(W(Prn), "It tears the sheet off for you: every code, and the room it's for. On the desk the lamp on the S-NAV cradle has come on.", 7, 9); if (Log) GD.Print("[155] printed");
    }
    /// <summary>The loops, on every machine from what it can see: a joined player's reads the clock on the wall.</summary>
    void Sounds(float dt)
    {
        bool on = _job > 0; float run = _run, due = Secs[_job]; if (ScpcbD.Game.GameRoot.NetPuppet) { var c = _clock.Text.Split(new[] { ':', '/', ' ' }, StringSplitOptions.RemoveEmptyEntries); on = c.Length == 4 && int.TryParse(c[0], out _); if (on) { run = int.Parse(c[0]) * 60 + int.Parse(c[1]); due = int.Parse(c[2]) * 60 + int.Parse(c[3]); } }
        bool dead = _dead || _clock.Text == "--:--"; float k = on ? Mathf.Clamp(run / Mathf.Max(1, due), 0, 1.6f) : 0; _hum.Play(!dead); _hum.Db = Mathf.MoveToward(_hum.Db, on ? -3 : -16, dt * 8); _strain.Play(on && !dead); _strain.Db = Mathf.MoveToward(_strain.Db, on ? -13 + 7 * k : -30, dt * 6); _tapes.Play(on && run < due + 12 && !dead); _alarm.Play(on && run >= due + 12 && !dead); _loops[4].Play(!dead); _loops[4].Db = Mathf.MoveToward(_loops[4].Db, on ? -10 : -17, dt * 3);
        if (_hum.S != null) _hum.S.PitchScale = Mathf.MoveToward(_hum.S.PitchScale, on ? 1.35f : 1, dt * 0.2f); if (_strain.S != null) _strain.S.PitchScale = 0.85f + 0.35f * k; foreach (var h in _loops) h.Hear(this, dt); if (on && run < due + 12) for (int i = 0; i < _reels.Count; i++) _reels[i].RotateObjectLocal(Vector3.Back, dt * (3 + i % 3 * 1.7f) * (Mathf.Sin(run * (0.9f + i / 2 * 0.23f) + i / 2) > -0.35f ? 1 : 0));
    }
    public override void JoinerTick(float dt) => Sounds(dt);
    /// <summary>A coded door as the sheet has it: the room it's in or belongs to, that room's zone, and the same in the few letters a navigator has room for.</summary>
    (string room, string zone, string tag) Names(DoorNode d)
    {
        foreach (var m in A.Modules) { if (m.Root == null) continue; bool ent = m.Entrance == d; if (!ent && !m.InsideLocal(m.L(d.GlobalPosition))) continue; return ($"SCP-{m.Number}{(ent ? ", chamber entrance" : ", inside the chamber")}", Zoned(m.Zone switch { "LCZ" => 1, "HCZ" => 2, _ => 3 }), $"SCP-{m.Number}"); }
        var r = d.Data.Room ?? Facility.RoomAt(d.GlobalPosition); if (r == null) return ("Unlisted room", "", "DOOR"); string t = r.Template.Name, zone = Zoned(r.Zone); if (t == "room2tunnel") return ("Maintenance tunnel", zone, "TUNNEL");
        if (t == "room2poffices") return d.Data.Code == "7816" ? ("Dr. Harp's office", zone, "DR HARP") : ("Dr. Maynard's office", zone, "MAYNARD"); if (t == "room2poffices2") return ("Dr. L's office", zone, "DR L");
        string p = Scp028.Place(r); int cut = p.LastIndexOf(" in "); if (cut > 0) p = p[..cut]; if (p.StartsWith("the ")) p = p[4..]; if (p.StartsWith("a ")) p = p[2..]; p = char.ToUpper(p[0]) + p[1..]; return (p, zone, p.StartsWith("SCP-") ? p[..7] : p.ToUpperInvariant());
    }
    static string Zoned(int z) => z switch { 1 => "Light Containment", 2 => "Heavy Containment", 3 => "Entrance Zone", _ => "" };   // (a room's own numbers)
    List<DoorNode> Coded() { var home = Root.GlobalPosition; return Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && d.Data.Code.Length >= 3 && d.Data.Code.All(char.IsDigit)).OrderBy(d => d.GlobalPosition.DistanceTo(home)).Take(14).ToList(); }
    string Codes()
    {
        var home = Root.GlobalPosition; string s = "SCP-155  JOB COMPLETE\n\nDOOR CODES, NEAREST FIRST\n\n"; var all = Coded(); foreach (var d in all) { var to = d.GlobalPosition - home; string dir = (Mathf.Abs(to.Z) > Mathf.Abs(to.X) * 0.4f ? to.Z < 0 ? "north" : "south" : "") + (Mathf.Abs(to.X) > Mathf.Abs(to.Z) * 0.4f ? to.X > 0 ? "east" : "west" : ""); var (room, zone, _) = Names(d); s += $"{d.Data.Code}   {room}\n       {(zone == "" ? "" : zone + ", ")}{to.Length():0} m {dir}\n"; } if (all.Count == 0) s += "NONE. THERE ARE NO CODED DOORS HERE.\nTHIS WAS ALSO COMPUTED INFINITELY FAST.\n"; if (Log) GD.Print($"[155] codes {all.Count}"); return s + "\nTIME USED: 0\nTIME OWED: 60 S";
    }
    /// <summary>The cradle on the desk: a 310 or an Ultimate set in it is given a waypoint for every door on the sheet, named with its code.</summary>
    void Plug()
    {
        bool Good(ItemNode? i) => i != null && ScpcbD.Game.NavWaypoints.HasWaypoints(i.Data.Name); var nav = Good(Inv.SelectedItem) ? Inv.SelectedItem : Inv.Slots.FirstOrDefault(i => Good(i) && i!.Data.State > 0) ?? Inv.Slots.FirstOrDefault(Good);
        if (nav == null) { Say(Inv.Slots.Any(i => i?.Data.TempName == "nav") ? "Your navigator goes into the cradle, and nothing happens. It has nowhere to keep a waypoint: it would have to be a 310 or an Ultimate." : "A cradle for a navigator, on a lead. You haven't one to put in it.", 5); return; }
        if (nav.Data.State <= 0 && nav.Data.Name != "S-NAV Navigator Ultimate") { Say("The navigator's battery is flat. The cradle doesn't charge it.", 4); return; } if (_plug > 0) return;
        if (_codes == "") { Sound("SFX\\Interact\\Button.ogg", Dock, 4); Say("The cradle's lamp stays dark. SCP-155 has nothing to give it yet: it hasn't been asked for the door codes.", 5); return; }
        var wp = Coded().Select(d => new ScpcbD.Game.NavWaypoints.Waypoint { X = d.GlobalPosition.X / K, Z = -d.GlobalPosition.Z / K, Y = d.GlobalPosition.Y / K, Colour = 4, Icon = 2, Name = ScpcbD.Game.NavWaypoints.Clean($"{d.Data.Code} {Names(d).tag}") }).ToList(); if (wp.Count == 0) { Say("The cradle's lamp blinks once. There are no coded doors to tell it about.", 4); return; }
        _plug = 2.6f; Sound(AnnexMesh.AssetPath("tick155.wav"), Dock, 5); GetTreeTimer(0.5f, () => Sound(AnnexMesh.AssetPath("done155.wav"), Dock, 6, 0.7f)); A.Ui.NavGive(ScpcbD.Game.NavWaypoints.PackList(wp)); Say($"The navigator sits in the cradle for a moment and chirps. {wp.Count} waypoint{(wp.Count == 1 ? "" : "s")}, each with its code.", 6); if (Log) GD.Print($"[155] plugged in {nav.Data.Name}: {string.Join(", ", wp.Select(w => w.Name))}");
    }
    /// <summary>All the heat of the work at once: burns whoever is close and not behind the lead.</summary>
    void Heat(float r)
    {
        var c = W(Cray + Vector3.Up); Fx("heat", r); foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(c) < r && Open(h.GlobalPosition)) h.Hurt(130 * (1 - h.GlobalPosition.DistanceTo(c) / (r * 1.2f)), false);
        foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(c) is var d && d < r && Open(p.GlobalPosition)) { using var f = Players.FocusOn(p); float k = (1 - d / (r * 1.15f)) * (p.WearingHazmat > 0 ? 0.35f : 1); p.Injuries += 4.6f * k; p.CameraShake = 8; A.Ui.Vignette(new Color(1, 0.5f, 0.1f), 1); Say("The heat comes through the glass like a shout.", 4); if (p.Injuries >= 4.2f) p.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found in the control room of SCP-155, or his outline was. The job he'd submitted had completed successfully.\""); }
    }
    bool Open(Vector3 p) { var l = L(p); if (l.Z > Z1 && InsideLocal(l)) return true; return _inner.Open && AnnexWorld.Clear(A, W(Cray + new Vector3(0, 1.2f, -0.8f)), p); }
    void Explode()
    {
        _job = 0; _dead = true; _all = 0; _print = -1; _red.LightEnergy = 0; var c = W(Cray + Vector3.Up); Fx("boom"); if (Log) GD.Print("[155] it goes"); foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(c) < Blast) h.Vanish(); foreach (var d in Facility.Doors) if (GodotObject.IsInstanceValid(d) && d.GlobalPosition.DistanceTo(c) < Blast && d.Data.Kind != 3) { d.Locked = false; d.Open = true; } for (int i = 0; i < 14; i++) AnnexWorld.BreakLight(A, c + new Vector3(Rnd(-Blast, Blast), 1.5f, Rnd(-Blast, Blast)), 7);
        foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(c) is var q && q < Blast * 1.7f) { using var f = Players.FocusOn(p); p.CameraShake = 25; if (q < Blast) p.KillAs(DeathKind.Default, null, "\"At eight minutes and several seconds the clock in the control room of SCP-155 stopped, as did the control room. Subject D-9341 is presumed to have been in it. The hole is quite smooth.\""); else p.Injuries += 1; } NpcHuman.Noise(c, 90); AnnexNoise.Draw(A, c, 90); _core.Visible = false; ((Node3D)Root.FindChild("cray155", true, false) ?? _core).Visible = false;
    }
    public override void PlayFx(string fx, float[] a)
    {
        bool b = fx == "boom"; var n = new Node3D { Position = Cray + new Vector3(0, 1.2f, -0.4f) }; Root.AddChild(n); var l = new OmniLight3D { LightColor = b ? new Color(1, 0.95f, 0.85f) : new Color(1f, 0.5f, 0.15f), LightEnergy = b ? 16 : 7, OmniRange = b ? 40 : a[0] + 3 }; n.AddChild(l); Sfx.Play3D(n, b ? "SFX\\Ending\\GateB\\Nuke2.ogg" : AnnexMesh.AssetPath("heat155.wav"), b ? 120 : 24); var tw = n.CreateTween(); tw.TweenProperty(l, "light_energy", 0.0f, b ? 3.5f : 1.8f); tw.TweenInterval(6); tw.TweenCallback(Callable.From(n.QueueFree));
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; Sounds(dt); Printing(dt); _plug = Mathf.Max(0, _plug - dt); _unit.Visible = _plug > 0; _link.Visible = _codes != "" && !_dead && (_plug <= 0 || (int)(_plug * 8) % 2 == 0); if (_all > 0 && (_all -= dt) <= 0 && Log) GD.Print("[155] navigators back to normal"); if (_dead) { _clock.Text = "--:--"; return; }
        bool on = _job > 0; _glow.LightEnergy = on ? 1.6f + 0.6f * Mathf.Sin(_t * 23) * Mathf.Sin(_t * 7) : 0.6f + 0.05f * Mathf.Sin(_t * 2); _core.Scale = Vector3.One * (on ? 1.05f + 0.12f * Mathf.Sin(_t * 19) : 1); if (!on) { _clock.Text = "IDLE"; _clock.Modulate = new Color(1f, 0.35f, 0.15f); return; }
        float was = _run; _run += dt; float due = Secs[_job]; if ((int)was != (int)_run) Sound(AnnexMesh.AssetPath(!_hang && _run > due - 5.5f && _run < due ? "beep155.wav" : "tick155.wav"), new Vector3(0.4f, 2.78f, Z1 - 0.3f), 4, 0.5f); _clock.Text = $"{(int)_run / 60}:{(int)_run % 60:00} / {(int)due / 60}:{(int)due % 60:00}"; if (was < due && _run >= due && !_hang) { Done(); return; }
        if (was < due + 12 && _run >= due + 12) { SayNear(W(Term), "The clock has gone past the end of the job and is still counting. There's no answer. There's a red lamp.", 8, 14); } if (_run > due + 12) { _red.LightEnergy = (int)(_run * 2) % 2 == 0 ? 2.6f : 0.2f; _clock.Modulate = (int)(_run * 2) % 2 == 0 ? new Color(1, 0.1f, 0.05f) : new Color(0.4f, 0.05f, 0.02f); } if (was < Late - 60 && _run >= Late - 60) SayNear(W(Term), "A recorded voice: \"SCP-155 has not finished. In sixty seconds it's no longer advisable to be near SCP-155.\"", 8, 40);
        if (_boom == 0 && _run > Late) _boom = Late + 3 + Rnd(0, 11); if (_boom > 0 && _run > _boom) { _boom = 0; Explode(); return; }
        // five metres round it: slower, older, hotter. What's left there goes first.
        if ((_beep -= dt) > 0) return; _beep = 0.5f; var c = W(Cray); foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(c) < Bubble && L(h.GlobalPosition).Z > Z1) { h.Hurt(4, false); h.Fear = 100; } foreach (var it in Facility.Items.ToList()) if (GodotObject.IsInstanceValid(it) && !it.Data.Picked && it.GlobalPosition.DistanceTo(c) < Bubble - 1 && L(it.GlobalPosition).Z > Z1 && Rng.Next(12) == 0) { SayNear(it, $"The {it.Data.Name} goes brown, curls up and is dust.", 4, 7); AnnexVoid.RemoveItem(A, it); }
    }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || _job == 0 || Player.KillTimer < 0) return; float d = Player.GlobalPosition.DistanceTo(W(Cray)); if (d > Bubble || PlayerLocal.Z < Z1 || !PlayerInside) return; float k = 1 - d / Bubble; AnnexEffects.SpeedThisTick(Mathf.Lerp(0.7f, 0.2f, k)); Player.Injuries += dt * (0.06f + 0.3f * k) * (Player.WearingHazmat > 0 ? 0.3f : 1); Player.Stamina = Mathf.Max(0, Player.Stamina - dt * 14); A.Ui.Tint(new Color(0.5f, 0.35f, 0.15f, 0.2f + 0.3f * k)); if ((_out -= dt) < 0) { _out = 6; Say("Your nails are longer than they were. The clock on the wall behind you is hurrying.", 4); }
        if (Player.Injuries >= 4.4f) Player.KillAs(DeathKind.Default, null, "\"The remains found beside SCP-155 were those of a man of about a hundred and ten, in a nearly new orange jumpsuit. Dental records give the name of Subject D-9341, who is twenty-nine.\"");
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex155.s"] = FormattableString.Invariant($"{_job};{_run:0};{(_hang ? 1 : 0)};{(_dead ? 1 : 0)};{_all:0};{_suits};{(_print >= 0 ? 1 : 0)}\n{_codes}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex155.s", out var s)) return; int nl = s.IndexOf('\n'); var f = s[..nl].Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); _job = (int)f[0]; _run = f[1]; _hang = f[2] > 0; _dead = f[3] > 0; _all = f[4]; _suits = (int)f[5]; _codes = s[(nl + 1)..]; if (_codes != "") AnnexItems.DocText["SCP-155 Output"] = _codes; _print = f.Length > 6 && f[6] > 0 ? PrintSecs - 0.1f : -1; if (_dead) { ((Node3D)Root.FindChild("cray155", true, false) ?? _core).Visible = false; } }
    public override string Describe() => $"job {_job} run {_run:0} hang {_hang} dead {_dead} nav {_all:0} suits {_suits} print {_print:0.0} sheets {Facility.Items.Count(i => GodotObject.IsInstanceValid(i) && i.Data.Name == "SCP-155 Output")} loops {string.Join("/", _loops.Select(h => h.S is { Playing: true } ? $"{h.S.VolumeDb:0}" : "-"))} clock {_clock.Text} injuries {Player.Injuries:0.0} speed {Player.SpeedMult:0.00} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 155 {arg}: {s}"); _tst++; if (_tst == 1) { Player.Teleport(W(new Vector3(Term.X, 0.7f, Term.Z - 1.0f)), Mathf.DegToRad(RootYawDeg + 180)); }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "codes": if (_tst == 3) P(A.PressAt(W(Term + new Vector3(-0.1f, 0.98f, -0.15f)))); if (_tst == 4) { A.Ui.CloseDialog(); Run(1); _hang = false; _run = 56; } if (_tst % 6 == 0 || _tst is 10 or 11) P(Describe()); if (_tst == 18) P(_codes.Replace("\n", " / ")); break;
            case "plug": { void Try(string what) { P($"{what}: {A.PressAt(W(Dock + new Vector3(0, 0.07f, 0)))}"); } if (_tst == 2) { foreach (var i in Inv.Slots.Where(i => i?.Data.TempName == "nav").ToList()) Inv.DropItem(i!); } if (_tst == 3) Try("no navigator"); if (_tst == 5) { P(Messages.Text); Inv.PickItem(Item("S-NAV 300 Navigator", "nav", PlayerLocal + Vector3.Up)); Try("a 300"); } if (_tst == 7) { P(Messages.Text); Inv.PickItem(Item("S-NAV 310 Navigator", "nav", PlayerLocal + Vector3.Up)); Inv.Slots.First(i => i?.Data.Name == "S-NAV 310 Navigator")!.Data.State = 80; Try("a 310, no codes yet"); } if (_tst == 9) { P(Messages.Text); _codes = Codes(); Try("a 310"); } if (_tst == 11) P(Messages.Text + $" | unit {_unit.Visible} waypoints " + string.Join(", ", ScpcbD.Game.NavWaypoints.All.Select(w => $"{w.Name} ({w.X:0},{w.Z:0})"))); if (_tst == 16) Try("again"); if (_tst == 18) P($"{ScpcbD.Game.NavWaypoints.All.Count} waypoints, doors at " + string.Join(", ", Coded().Select(d => $"{d.Data.Code} ({d.GlobalPosition.X / K:0},{-d.GlobalPosition.Z / K:0})"))); break; }
            case "print": _print = 3; break;   // (to look at)
            case "nav": if (_tst == 3) { Run(2); _hang = false; _run = 177; } if (_tst % 6 == 0) P(Describe() + $" all {AllOnNav}"); break;
            case "079": if (_tst == 3) { Run(3); _hang = false; _run = 357; } if (_tst % 6 == 0) P(Describe() + $" 079 crashed {Electronics.Crashed079}"); break;
            case "hang": if (_tst == 3) { Run(1); _hang = true; _run = 70; } if (_tst == 8) { Player.Teleport(W(new Vector3(Abort.X - 0.3f, 0.7f, Abort.Z - 1.0f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 10) P(A.PressAt(W(Abort + new Vector3(0, 0, -0.15f)))); if (_tst % 4 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "boom": if (_tst == 2) { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1, 0, 2), 0, "D-1550"); Run(1); _hang = true; _run = 478; } if (_tst % 5 == 0) P(Describe() + $" npc vanished {_tn?.Vanished}"); break;
            case "bubble": if (_tst == 2) { Run(1); _hang = false; Player.Teleport(W(Cray + new Vector3(1, 0.7f, -2.2f)), 0); } if (_tst % 4 == 0) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-155

Object Class: Safe

Special Containment Procedures: SCP-155 is kept in a shielded chamber, with its own power supply. A job may be submitted by anybody with Level 3 clearance and a reason. The reason is to be a good one.

Nobody is to stand within five metres of SCP-155 while a job is running.

Description: SCP-155 was a large commercial server. Somebody at Prometheus Labs did something to it, and didn't write it down, and has since left, together with the building.

It works infinitely fast. Every calculation it is given is finished at the moment it's begun. We've checked. The answer simply isn't let out until the time it ought to have taken has been taken by something else: by the air around it, by the floor, by anyone who's standing there. They slow down. Then they get old. Then they catch fire.

What's owed is paid back when the job ends, as heat.

A small job is therefore quite safe. A job with no end is not. It has run for longer than eight minutes on one occasion. See Incident 155-08.

MTF Mu-4 ('Debuggers') look after it. They have asked for shorter jobs, and for a longer corridor.";

    const string Incident = @"INCIDENT 155-08 (extracts from the log)

00:00  Job submitted. Purpose: 'to see what it does'.
01:00  Expected end of job.
01:12  Not the end of job.
02:30  Researcher finds the mistake: a loop with no way out of it. Researcher is quite proud of having found it.
04:00  Mu-4 informed. Mu-4 asks whether anybody has pulled the lever.
04:10  Nobody has pulled the lever. There was some feeling that it might damage the data.
07:00  Mu-4 asks again.
08:03  -
08:14  -

The next entry is in another hand, three weeks later, and gives the diameter of the hole.

STANDING ORDER 155-EXEC-1: PULL THE LEVER. There is no data.";
}
