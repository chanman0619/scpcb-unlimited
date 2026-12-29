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
/// SCP-140 "An Incomplete Chronicle" (AssertiveRoland). User-approved card 2026-12-22. HCZ Level 4. A history that gets longer whenever
/// ink or blood comes within 15 metres of it. A counter shows the last year in the book. Bleeding people, bodies and carried documents push
/// it on (the documents come out blank). First relics turn up in the cabinet, as if they'd always been there; then carvings; then masked
/// warriors walk out into the halls; then their priest. Against it: bandage up, keep fights away, shut the case, and once only, burn a safe
/// copy beside it. The empire is invented, and stays so.
/// </summary>
public sealed partial class Scp140 : AnnexModule
{
    public override string Number => "140";
    public override string Title => "An Incomplete Chronicle";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 11f;
    public override float Depth => 16.8f;
    public override int EntranceKey => 4;   // written approval from the head researcher: Level 4

    const float H = 3.5f, Z1 = 8.2f, Reach = 15f, Relics = 60, Carved = 150, Risen = 270, Priest = 520; const int Year0 = 1237; const string Copy = "copy140";
    static readonly Vector3 Book = new(0, 0, 15.2f), Tray = new(1.75f, 0, 14.6f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _years, _t, _sec, _seal, _spawn, _burn = -1, _shut = -1, _told; int _stage; bool _burnt, _priestDone; PlayerController? _burner, _shutter; ItemNode? _fuel; string _why = "";
    Label3D _count = null!, _state = null!; Node3D? _cables; Node3D _relics = null!, _lid = null!, _fire = null!, _bookN = null!; readonly Node3D[] _carv = new Node3D[2]; readonly List<Warrior> _men = new(); DoorNode _vault = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.65f, -0.2f, Book.Z - 1.15f), Book + new Vector3(0, 0.84f, 0));
    public override float? PhotoFov => 40;
    public override IEnumerable<Vector3>? LooseBodies => _men.Where(m => m.Out).Select(m => m.N.GlobalPosition);
    public static void RegisterItems() { ItemTemplates.Register("Safe Copy (Chronicle)", Copy, "annexgen:copy140", "annexgen:icon:copy140", "", 1f / Units.BlitzToMeters).Snd(0); ItemTemplates.Register("Blank Paper", "blank140", "annexgen:page140", "annexgen:icon:page140", "", 1f / Units.BlitzToMeters).Snd(0); }

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("tilefloor.jpg"), con, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, AnnexKit.Mat("metalpanels.jpg"), new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 4.2f, 2.4f, 1.0f, 2.2f, true)); _vault = Door(new Vector3(0, 0, Z1), 0, 4);
        foreach (int s in new[] { -1, 1 }) { Kit.Light(new Vector3(s * 2.7f, H - 0.15f, 3.2f), new Color(1f, 0.94f, 0.84f), 2.18f, 9.2f); Kit.Light(new Vector3(s * 3.1f, H - 0.15f, 11f), new Color(0.88f, 0.94f, 1f), 1.42f, 8.0f); } Kit.Light(Book + new Vector3(0, H - 0.25f, -0.4f), new Color(1f, 0.86f, 0.66f), 2.28f, 6.3f);
        // the vault: one desk, one book, the lid that shuts over it, a tray to burn things in
        Model("desk", Book, 0, true); _bookN = Model("book140", Book + new Vector3(0, 0.777f, -0.02f), 0); _lid = Model("lid140", Book + new Vector3(0, 1.52f, 0), 0); Model("burntray140", Tray, 0, true); _fire = new Node3D { Position = Tray + new Vector3(0, 0.95f, 0), Visible = false }; Root.AddChild(_fire); _fire.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.2f), LightEnergy = 2.2f, OmniRange = 4 });
        ClickBox(Book + new Vector3(0, 0.95f, 0), new Vector3(0.45f, 0.22f, 0.35f), 2.2f, Desk); ClickBox(Tray + new Vector3(0, 0.85f, 0), new Vector3(0.35f, 0.25f, 0.35f), 2.2f, () => Burn(null)).Takes(i => { if (i.Data.TempName != Copy) return false; Burn(i); return true; });
        _relics = Model("relics140", new Vector3(-hw + 0.32f, 0, 11.6f), -90, true); for (int i = 0; i < 6; i++) Relic(i, false);
        _carv[0] = Model("carving140", new Vector3(hw - 0.005f, 1.65f, 12f), 90); _carv[1] = Model("carving140", new Vector3(-2.9f, 1.65f, Depth - 0.005f), 0); foreach (var c in _carv) c.Visible = false;
        // the line fifteen metres off, and the counter
        var red = AnnexMesh.Solid(new Color(0.6f, 0.08f, 0.06f), 0.9f); Kit.Box(new Vector3(0, 0.004f, 0.42f), new Vector3(Width - 0.1f, 0.006f, 0.08f), red, 1f, false); WallMount(Kit.Plate("15 METRES.\nNO INK. NO OPEN WOUNDS.\nNO PAPERS. NO BODIES.", new Vector3(-1.85f, 1.75f, WallT + 0.004f), 0, 0.85f, AnnexPlates.Style.Danger), "140 line");
        _count = Kit.Readout(new Vector3(-2.6f, 2.72f, Z1 - WallT / 2 - 0.055f), 180, 1.7f, 0.42f, new Color(1f, 0.32f, 0.2f), 150); _state = Kit.Readout(new Vector3(2.6f, 2.62f, Z1 - WallT / 2 - 0.055f), 180, 1.7f, 0.3f, new Color(1f, 0.75f, 0.35f), 64);
        WallMount(Kit.Plate("LAST YEAR IN THE BOOK", new Vector3(-2.6f, 2.32f, Z1 - WallT / 2 - 0.004f), 180, 1.0f, AnnexPlates.Style.Black), "140 counter");
        // the reading room
        Model("desk", new Vector3(3.2f, 0, 3.4f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.2f, 0, 4.35f), 0, 1f, true); Turn(Item("Safe Copy (Chronicle)", Copy, new Vector3(2.86f, 0.83f, 3.5f)), 188); Turn(Doc("Document SCP-140", DocText, new Vector3(3.42f, 0.79f, 3.53f)), -4); ClickBox(new Vector3(2.55f, 0.85f, 3.45f), new Vector3(0.15f, 0.1f, 0.2f), 2f, () => A.Ui.ShowDocument("Desk notes", Notes)); Kit.Box(new Vector3(2.55f, 0.782f, 3.45f), new Vector3(0.21f, 0.004f, 0.29f), AnnexMesh.Solid(new Color(0.85f, 0.82f, 0.7f), 1f), 1f, false);
        for (int i = 0; i < 3; i++) Model("shelves141", new Vector3(-hw + 0.24f, 0, 2.7f + i * 1.5f), -90, true); CamFeed(new Vector3(hw - 0.4f, H + CamFlush, Z1 + 0.45f), 215, 24, 0, new Vector3(3.6f, 0.78f, 3.24f), 0);
        if (!Annex.PhotoMode) for (int i = 0; i < 5; i++) _men.Add(new Warrior(this, i, i == 4));
    }
    void Relic(int i, bool on) { if (_relics.FindChild("Relic" + i, true, false) is Node3D n) n.Visible = on; }

    bool Sealed => _seal > 0;
    int YearNow => Year0 + (int)(_years * 1.25f);
    void Desk()
    {
        if (Sealed) { Say($"The lid is down and locked. It's warm. Something behind the latch is being patient: perhaps {_seal / 60:0} minutes more.", 5); return; }
        A.Ui.ShowDialog("A CHRONICLE OF THE DAEVAS", $"Black cloth, no jacket, signed inside by somebody whose name won't stay read. The last chapter ends in the year {YearNow}.", new[] { "Read a page", "Shut the case over it", "Leave it" }, i => { if (i == 0) ReadPage(); else if (i == 1) { _shut = 0; _shutter = Player; } });
    }
    void ReadPage() => A.Ui.ShowDocument("A CHRONICLE OF THE DAEVAS", Pages[Mathf.Clamp(_stage, 0, 4)].Replace("{Y}", YearNow.ToString()));
    void Burn(ItemNode? it)
    {
        if (_burnt) { Say("Ash, and a corner of blue cloth. There was only the one copy it cared about.", 5); return; } it ??= Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Copy); if (it == null) { Say("A steel tray with a gas ring under it. Somebody has scratched THE COPY, NOT THE BOOK on the rim.", 5); return; } if (_burn >= 0) return; _burn = 0; _burner = Player; _fuel = it;
    }

    // ---------------------------------------------------------------- the years

    void Feed(float y, string why) { if (y <= 0) return; _years = Mathf.Min(_years + y, 900); _why = why; }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if ((_cables ??= _lid.FindChild("Cables", true, false) as Node3D) is { } cb) cb.Scale = new Vector3(1, H - 0.01f - _lid.Position.Y - 0.34f, 1); if (Annex.PhotoMode) return; var book = W(Book + Vector3.Up);
        if (_shut >= 0 && _shutter is { } p) { using var __f = Players.FocusOn(p); _shut += dt; A.Ui.Progress("SHUTTING THE CASE", Mathf.Clamp(_shut / 2.5f, 0, 1)); if (p.KillTimer < 0 || L(p.GlobalPosition).DistanceTo(Book) > 2.8f) _shut = -1; else if (_shut >= 2.5f) { _shut = -1; _seal = _stage >= 3 ? 150 : 300; Sound("SFX\\Door\\DoorClose1.ogg", Book + Vector3.Up, 10); Say("The lid goes down. Something underneath turns a page.", 5); if (Log) GD.Print("[140] sealed"); } }
        if (_burn >= 0 && _burner is { } b)
        {
            using var __f = Players.FocusOn(b); _burn += dt; _fire.Visible = _burn > 0.8f; A.Ui.Progress("BURNING THE COPY", Mathf.Clamp(_burn / 4, 0, 1)); if (b.KillTimer < 0 || L(b.GlobalPosition).DistanceTo(Tray) > 2.8f || !GodotObject.IsInstanceValid(_fuel)) { _burn = -1; _fire.Visible = false; }
            else if (_burn >= 4) { _burn = -1; _burnt = true; _fire.Visible = false; AnnexVoid.RemoveItem(A, _fuel!); _years = Mathf.Max(0, _years - 330); _stage = StageOf(); foreach (var m in _men) if (m.Out) m.Fall("dust"); Sound(AnnexMesh.AssetPath("roar137.wav"), Book, 25, 0.5f); Say("The copy burns from the last page backwards. On the desk, very quietly, a great many pages close up. Defeats become defeats again.", 9); if (Log) GD.Print($"[140] burnt: {_years:0}"); }
        }
        if (_seal > 0 && (_seal -= dt) <= 0) { _seal = 0; SayNear(book, "The latch gives. The lid lifts by itself, as you'd lift it for a guest.", 5); }
        if (Array.IndexOf(CmdArgs.All, "--annexshow") >= 0) { _stage = 4; _years = 700; Show(); for (int i = 0; i < 5; i++) { if (!_men[i].Out) _men[i].Rise(W(new Vector3(-2.6f + i * 1.3f, 0, 11.4f + (i == 4 ? -0.8f : 0)))); _men[i].Stand(ft); } return; }   // (screenshots)
        _lid.Position = _lid.Position with { Y = Mathf.MoveToward(_lid.Position.Y, Sealed ? 0.777f : 1.52f, dt * 0.7f) };
        if ((_sec += dt) >= 1) { _sec = 0; Count(book); }
        int st = StageOf(); if (st > _stage) { _stage = st; Up(); } _stage = Mathf.Max(_stage, st); Show();
        if (_stage >= 3 && !Sealed && (_spawn -= dt) <= 0) { _spawn = 45; if (_men.Take(4).FirstOrDefault(m => !m.Out) is { } m0 && _men.Count(m => m.Out) < (_stage >= 4 ? 4 : 3)) m0.Rise(W(new Vector3(m0.I % 2 == 0 ? 2.6f : -2.2f, 0, 13.2f - m0.I * 0.6f))); }
        if (_stage >= 4 && !_priestDone && !_men[4].Out) _men[4].Rise(W(new Vector3(0, 0, 12.6f))); foreach (var m in _men) m.Tick(dt, ft);
    }
    int StageOf() => _years >= Priest ? 4 : _years >= Risen ? 3 : _years >= Carved ? 2 : _years >= Relics ? 1 : 0;
    void Count(Vector3 book)
    {
        if (Sealed) return; float was = _years; bool Near(Vector3 at) => at.DistanceTo(book) < Reach && InsideLocal(L(at), 0.5f);
        foreach (var p in Players.All) if (Players.Usable(p, false) && p.KillTimer >= 0 && Near(p.GlobalPosition))
            {
                using var __f = Players.FocusOn(p); if (p.Injuries > 0.35f) { Feed(Mathf.Clamp(p.Injuries * 1.6f, 1, 5), "BLOOD"); if (_t - _told > 14) { _told = _t; Say("You're bleeding. A long way off, in the vault, somebody seems to be writing.", 5); } }
                foreach (var it in Inv.Slots.ToList()) if (it != null && it.Data.TempName == "paper" && it.Data.Name.StartsWith("Document SCP")) { AnnexVoid.RemoveItem(A, it); Inv.PickItem(Item("Blank Paper", "blank140", L(p.GlobalPosition) + Vector3.Up * 0.3f)); Feed(22, "INK"); Say("Something you're carrying weighs a little less. It was a document. It's a sheet of paper now.", 6); break; }
            }
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.IsInsideTree() && !h.Vanished && Near(h.GlobalPosition)) { if (h.IsDead) Feed(1.1f, "A BODY"); else if (h.Health < 70 && ScpAttack.NumberOf(h) == null) Feed(1.6f, "BLOOD"); }
        if (_years == was) _why = "";
    }
    void Up()
    {
        if (Log) GD.Print($"[140] stage {_stage} at year {YearNow}"); var at = W(Book + Vector3.Up); if (_stage < 3) Sound("SFX\\Ambient\\General\\Ambient3.ogg", Book, 14, 0.5f); else Sound(AnnexMesh.AssetPath("horn140.wav"), Book, 60);
        foreach (var p in Players.All) { using var __f = Players.FocusOn(p); if (!InsideLocal(PlayerLocal, 3)) { if (_stage >= 3 && p.GlobalPosition.DistanceTo(at) < 70 && !p.CantHear) Say("A horn, deep in the building. Nobody has blown that note for eight hundred years. Nobody had, this morning.", 6); continue; } Say(_stage switch { 1 => "There are old things in the cabinet. The labels are yellow. You could swear the cabinet was empty.", 2 => "There's a relief carved in the wall. It has clearly always been there. The plaster was put on round it.", 3 => "A line of masked men is standing in the vault. According to the book they were never beaten.", _ => "The rest of them kneel. The one who comes in after them doesn't look at anybody." }, 7); }
    }
    void Show()
    {
        for (int i = 0; i < 6; i++) Relic(i, _years >= Relics + i * 14 && _stage >= 1); _carv[0].Visible = _stage >= 2; _carv[1].Visible = _stage >= 2 && _years >= Carved + 45; if ((int)(_t * 4) % 2 != 0) return;
        _count.Text = YearNow.ToString(); _state.Text = Sealed ? $"CASE SHUT  {(int)(_seal / 60)}:{(int)_seal % 60:00}" : _why != "" ? $"RISING: {_why}" : _stage >= 3 ? "BREACH" : "STEADY";
    }

    // ---------------------------------------------------------------- the men in it

    sealed class Warrior
    {
        public readonly Node3D N; public readonly int I; readonly Scp140 M; readonly bool _boss; readonly AnnexFigure _fig; readonly ScpBody _body; readonly AnnexWorld.Walker _walk = new() { Sidestep = true }; readonly Node3D _gear, _mask, _beam;
        public bool Out; float _hp, _fr = 210, _swing = -1, _cd, _lost, _think, _fall = -1, _yaw, _call; Vector3 _goal;
        public Warrior(Scp140 m, int i, bool boss)
        {
            M = m; I = i; _boss = boss; N = new Node3D { Name = "Daevite" + i, Visible = false }; m.A.AddChild(N); N.GlobalPosition = m.W(new Vector3(0, -8, 8)); AnnexRoomSync.Spawned.Add(N);
            _fig = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, boss ? new Color(0.8f, 0.62f, 0.6f) : new Color(0.92f, 0.9f, 0.88f), AnnexMesh.AssetPath("npc/w140.jpg")); N.AddChild(_fig); if (boss) _fig.Scale = Vector3.One * 1.12f;
            N.AddChild(AnnexModels.Make("robe140")!); _mask = AnnexModels.Make(boss ? "mask140b" : "mask140")!; N.AddChild(_mask); _mask.Position = new Vector3(0, boss ? 1.83f : 1.64f, -0.05f); _gear = AnnexModels.Make(boss ? "staff140" : "spear140")!; N.AddChild(_gear); _gear.Position = new Vector3(0.36f, 0.02f, -0.22f);
            _beam = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.035f, Height = 1, RadialSegments = 10 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.02f, 0.02f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, EmissionEnabled = true, Emission = new Color(0.6f, 0.02f, 0.02f) }, Visible = false }; N.AddChild(_beam);
            _body = ScpBody.Make(N, "140", boss ? 1.95f : 1.75f, 0.32f); _body.IsAlive = () => Out && _fall < 0; _body.OnShot = Hit; _body.OnPunched = (_, _) => Hit(boss ? 5 : 12); _walk.Door = d => d.Open || Can(d); var th = NpcHuman.AddThreat(N, true, _body, () => Out && _fall < 0); th.Label = "140"; th.Nav = true;
        }
        static bool Can(DoorNode d) => !d.Locked && d.Data.Code == "" && d.IsElevatorDoor == 0 && d.Data.KeyCard <= 4;
        public void Rise(Vector3 at) { Out = true; _fall = -1; _hp = _boss ? 620 : 150; _cd = 2.5f; N.GlobalPosition = _goal = at; N.Visible = true; N.Rotation = Vector3.Zero; _yaw = Mathf.DegToRad(M.RootYawDeg); if (Log) GD.Print($"[140] {(_boss ? "priest" : "warrior " + I)} rises"); }
        public bool Down => _fall >= 0;
        public string Save() => Live.Of(I, N.GlobalPosition, _hp, _yaw);
        public void Back(Live.Got g) { Out = true; _fall = -1; _cd = 2.5f; N.GlobalPosition = _goal = g.V(1); _hp = g.F(2); _yaw = g.F(3); N.Visible = true; N.Rotation = new Vector3(0, _yaw, 0); }
        void Hit(float d) { if (!Out || _fall >= 0) return; _hp -= d; Sfx.Play3D(N, "SFX\\General\\BulletHit.ogg", 8); if (_hp <= 0) Fall("shot"); }
        public void Fall(string why)
        {
            if (!Out || _fall >= 0) return; _fall = 0; _beam.Visible = false; Sfx.Play3D(N, "SFX\\General\\BodyFall.ogg", 12); if (Log) GD.Print($"[140] {(_boss ? "priest" : "warrior " + I)} falls ({why})"); if (!_boss) { M._spawn = Mathf.Max(M._spawn, 60); return; } if (why == "dust") return;
            // without him the chapter ends
            M._priestDone = true; M._years = Mathf.Min(M._years, Carved + 10); M._stage = M.StageOf(); foreach (var m in M._men) if (m != this && m.Out) m.Fall("dust"); M.SayNear(N, "He looks at you for the first time, and says one word, and is an old robe on a floor. Every other mask in the building hits the ground.", 8);
        }
        public void Tick(float dt, float ft)
        {
            if (!Out) return; if (_fall >= 0) { _fall += dt; N.Rotation = new Vector3(Mathf.DegToRad(-86 * Mathf.SmoothStep(0, 0.7f, _fall)), _yaw, 0); if (_fall > 7) { Out = false; N.Visible = false; N.Rotation = Vector3.Zero; N.GlobalPosition = M.W(new Vector3(0, -8, 8)); } return; }
            var at = N.GlobalPosition; _cd -= dt; var p = AnnexWorld.Nearest(M.A, at, _boss ? 20 : 16, q => q.Npc == null || ScpAttack.NumberOf(q.Npc) == null); float d = p is { } z ? new Vector2(z.At.X - at.X, z.At.Z - at.Z).Length() : 99; bool sees = p is { } y && AnnexWorld.Clear(M.A, at + Vector3.Up * 1.4f, y.At + Vector3.Up * 0.2f); float moved = 0; _beam.Visible = false; _lost = sees ? 0 : _lost + dt;
            if (p is { } v && _lost < 9)
            {
                Face(v.At - at, dt); if (_boss && sees && d < 11) Blood(v, dt, at); else if (!_boss && d < 1.9f && sees) { if (_cd <= 0 && _swing < 0) _swing = 0; } else if (_swing < 0) moved = Go(v.At with { Y = AnnexWorld.FeetY(v) }, _boss ? 1.2f : 2.45f, dt, ft); if (!_boss && sees && (_call -= dt) < 0) { _call = M.Rnd140(9, 16); Sfx.Play3D(N, AnnexMesh.AssetPath("shout140.wav"), 22); NpcHuman.Noise(at, 12); }
            }
            else
            {
                // nobody: they take the halls, as they took everything else
                if ((_think -= dt) < 0 || at.DistanceTo(_goal) < 0.8f) { _think = M.Rnd140(18, 40); var r = M.A.InGrid ? AnnexWorld.NearestRoom(M.A, at + new Vector3(M.Rnd140(-32, 32), 0, M.Rnd140(-32, 32)), 26) : null; _goal = r != null ? AnnexWorld140.Middle(r, at.Y) : at + new Vector3(M.Rnd140(-6, 6), 0, M.Rnd140(-6, 6)); }
                moved = Go(_goal, 1.25f, dt, ft); if (moved < 0.0004f) _think -= dt * 6;
            }
            if (_swing >= 0) { float s0 = _swing; _swing += dt; if (s0 < 0.42f && _swing >= 0.42f && p is { } w && d < 2.35f) Stab(w, at); if (_swing > 0.8f) { _swing = -1; _cd = 0.9f; } }
            float th = _swing < 0 ? 0 : _swing < 0.35f ? -_swing / 0.35f * 0.25f : Mathf.Clamp(1 - Mathf.Abs(_swing - 0.45f) / 0.35f, 0, 1); _gear.Rotation = new Vector3(_swing >= 0 ? -1.45f : moved > dt * 2 ? -0.5f : 0, 0, 0); _gear.Position = _swing >= 0 ? new Vector3(0.3f, 1.12f, 0.85f - th * 0.95f) : new Vector3(0.36f, 0.02f + (_boss ? 0.03f * Mathf.Sin(_cd * 3) : 0), moved > dt * 2 ? 0.2f : -0.22f);
            float sp = moved / Mathf.Max(dt, 1e-4f); var (a, b, k) = sp > 1.7f ? (301f, 319f, 0.32f) : sp > 0.15f ? (236f, 260f, 0.62f) : (210f, 235f, 0.12f); if (_fr < a || _fr > b) _fr = a; _fr += k * ft; if (_fr > b) _fr = a; _fig.SetFrame(_fr); var hb = _fig.BoneWorld("head"); if (hb != Vector3.Zero) _mask.GlobalPosition = hb + N.GlobalBasis * new Vector3(0, 0.09f, -0.075f);
        }
        public void Stand(float ft) { _fr = 210; _fig.SetFrame(_fr); N.GlobalRotation = new Vector3(0, Mathf.DegToRad(M.RootYawDeg), 0); var hb = _fig.BoneWorld("head"); if (hb != Vector3.Zero) _mask.GlobalPosition = hb + N.GlobalBasis * new Vector3(0, 0.09f, -0.075f); }
        void Blood(AnnexWorld.Prey v, float dt, Vector3 at)
        {
            var tip = N.ToGlobal(_gear.Position + new Vector3(0, 1.92f, 0)); var to = v.At + Vector3.Down * 0.1f; var mid = (tip + to) / 2; var dir = to - tip; float len = dir.Length(); if (len < 0.3f) return; _beam.Visible = true; var up = dir / len; var side = up.Cross(Vector3.Right).LengthSquared() > 0.01f ? up.Cross(Vector3.Right).Normalized() : Vector3.Forward; _beam.GlobalTransform = new Transform3D(new Basis(side, up * len, side.Cross(up)), mid);
            _hp = Mathf.Min(620, _hp + 14 * dt); M.Feed(0.5f * dt, "BLOOD"); if (v.Npc is { } n) { n.Hurt(16 * dt, false); n.Fear = 100; return; } var P = AnnexModule140.P(M); P.Injuries += 0.17f * dt; P.Bloodloss += 5.5f * dt; P.HurtBy(DeathKind.Default, at); M.A.Ui.Vignette(new Color(0.4f, 0, 0), 0.6f); AnnexEffects.SpeedThisTick(0.7f); if (P.Bloodloss > 96 || P.Injuries > 4) P.KillAs(DeathKind.Default, at, "\"Subject D-9341 was found without any blood. There was no wound to speak of. SCP-140 now has a chapter about him, and he does not come out of it well.\"");
            if (_call < 0) { _call = 7; Sfx.Play3D(N, AnnexMesh.AssetPath("chant140.wav"), 24); Say("A red thread runs from your chest to the tip of his staff, and it isn't slack. Get something solid between you.", 5); } else _call -= dt;
        }
        void Stab(AnnexWorld.Prey v, Vector3 at)
        {
            Sfx.Play3D(N, "SFX\\General\\Slash1.ogg", 12); if (v.Npc is { } n) { n.Hurt(42); n.Fear = 100; return; } var P = AnnexModule140.P(M); P.Injuries += 1.05f * P.Through(0.57f); P.CameraShake = Mathf.Max(P.CameraShake, 4); P.HurtBy(DeathKind.Default, at); if (Log) GD.Print($"[140] spear: injuries {P.Injuries:0.0}"); if (P.Injuries > 4) P.KillAs(DeathKind.Default, at, "\"Subject D-9341 was killed with a bronze spear, of a pattern not made since the thirteenth century, by a people who, until last Tuesday, were not in any book but one.\"");
        }
        float Go(Vector3 to, float v, float dt, float ft) { var at = N.GlobalPosition; var nx = _walk.Advance(M.A, at, AnnexWorld.Via(M, at, to, new Vector2(0, Z1)), v * dt, ft); foreach (var d in AnnexAble.NearDoors(M.A, nx, 1.5f)) if (!d.Open && GodotObject.IsInstanceValid(d) && Can(d) && d.GlobalPosition.DistanceTo(nx) < 1.5f) { d.Open = true; Sfx.Play3D(d, "SFX\\Door\\DoorOpen1.ogg", 14); } if (nx.DistanceTo(at) > 0.001f) Face(nx - at, dt); N.GlobalPosition = nx; return nx.DistanceTo(at); }
        void Face(Vector3 dir, float dt) { if (new Vector2(dir.X, dir.Z).LengthSquared() < 1e-7f) return; _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-dir.X, -dir.Z), Mathf.Min(1, dt * 7)); N.GlobalRotation = new Vector3(0, _yaw, 0); }
        public string S => $"{(_boss ? "P" : "w")}{I}:{(Out ? $"{_hp:0}hp {M.L(N.GlobalPosition):0.0}" : "-")}"; public void Test(float hp) => Hit(hp);
    }
    float Rnd140(float a, float b) => Rnd(a, b);
    static class AnnexModule140 { public static PlayerController P(Scp140 m) => m.A.Player; }
    static class AnnexWorld140 { public static Vector3 Middle(ScpcbD.Sim.Map.RoomInstance r, float y) => new(r.X * Units.BlitzToMeters, y, -r.Z * Units.BlitzToMeters); }

    public override bool CanBreach => _stage < 3;
    public override bool ForceBreach() { if (_stage >= 3) return false; _seal = 0; _years = Risen + 5; _spawn = 0; _vault.Open = true; return true; }
    public override void SaveLive(Dictionary<string, string> into) { SaveMen(into); into["Annex140.s"] = FormattableString.Invariant($"{_years:0.0};{_seal:0};{(_burnt ? 1 : 0)};{(_priestDone ? 1 : 0)};{_men.Count(m => m.Out && m.I < 4)}"); }
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex140.s", out var s) || s.Split(';') is not { Length: 5 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); _years = N(0); _seal = N(1); _burnt = N(2) > 0; _priestDone = N(3) > 0; _stage = StageOf(); _spawn = 8; LoadMen(from); }
    public override string Describe() => $"year {YearNow} ({_years:0}) stage {_stage} seal {_seal:0} burnt {_burnt} why {_why} men {string.Join(" ", _men.Select(m => m.S))} injuries {Player.Injuries:0.0} blood {Player.Bloodloss:0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 34;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 140 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) => Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw));
        switch (arg)
        {
            case "blood": if (_tst == 1) { Go(new Vector3(1, 0, 4)); Player.Injuries = 1.2f; } if (_tst % 8 == 0) P(Describe()); break;
            case "ink": if (_tst == 1) { Go(new Vector3(1, 0, 4)); Inv.PickItem(Item("Document SCP-173", "paper", PlayerLocal + Vector3.Up)); } if (_tst == 6) P(Describe() + $" inv {string.Join(",", Inv.Slots.Where(i => i != null).Select(i => i!.Data.Name))}"); break;
            case "body": if (_tst == 1) { Go(new Vector3(1, 0, 4)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1, 0, 10), 0, "D-1400"); _tn.Hurt(500); } if (_tst % 8 == 0) P(Describe()); break;
            case "rise": if (_tst == 1) { PlayerController.GodMode = true; Go(new Vector3(1.5f, 0, 9.4f)); _years = Risen + 1; _spawn = 0; } if (_tst % 6 == 0) P(Describe()); if (_tst == 20) _men[0].Test(500); break;
            case "stab": if (_tst == 1) { Go(new Vector3(1.5f, 0, 9.4f)); _years = Risen + 1; _spawn = 0; } if (_tst % 4 == 0) P(Describe() + $" kill {Player.KillTimer:0}"); break;
            case "page": if (_tst is 1 or 4) { if (_tst == 4) _years += 400; ReadPage(); } break;
            case "priest": if (_tst == 1) { Go(new Vector3(-3, 0, 9.4f)); _years = Priest + 1; _spawn = 90; } if (_tst % 3 == 0) P(Describe() + $" kill {Player.KillTimer:0}"); if (_tst == 14) { PlayerController.GodMode = true; _men[4].Test(900); } break;
            case "burn": if (_tst == 1) { _years = Risen + 40; Go(Tray + new Vector3(0, 0, -1.2f)); Inv.PickItem(Facility.Items.First(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Copy)); } if (_tst == 3) P(A.PressAt(W(Tray + new Vector3(0, 0.85f, 0)))); if (_tst is 2 or 12) P(Describe()); break;
            case "seal": if (_tst == 1) { Go(Book + new Vector3(0, 0, -1.3f)); Player.Injuries = 1; } if (_tst == 3) { P(A.PressAt(W(Book + new Vector3(0, 0.95f, 0)))); A.Ui.CloseDialog(); _shut = 0; _shutter = Player; } if (_tst is 2 or 9 or 16) P(Describe()); break;
        }
    }

    static readonly string[] Pages = {
        "...and in the year {Y} the last of their cities was taken, and the river was turned through its gates. Those who were counted were counted. The daeva were not among them.\n\nHere the account ends.\n\n(There are a good many pages after this one. They're blank. You hadn't noticed how white.)",
        "...it was believed, wrongly, that the river had been turned. In {Y} a potter in the lower town was still marking his bowls with the toothed sun.\n\nThe bowl is described with some care. You have the feeling of having seen it, on the way in.",
        "...and in {Y} they cut the procession into the north wall, that those who came after should know in which direction to kneel.\n\nThere's an engraving. In the engraving, behind the masks, there's a door with a keypad.",
        "...{Y}. They came out at evening by the narrow door. The guards of that place carried fire in short black tubes, and it is a fact that some of the masks were broken.\n\nIt is also a fact that they had more masks.",
        "...{Y}. He came last, as is proper.\n\nThe writer regrets that he can't describe the face, having been asked not to. The reader will be able to do so himself, presently." };

    const string DocText = @"Item #: SCP-140

Object Class: Keter

Special Containment Procedures: SCP-140 must never come closer than 15 metres to ink, to human blood, or to anything else one could write with. Contamination is to be reported at once.

It is kept in a sealed vault with one desk. Staff read from prepared copies, which are not signed by the author and do nothing. An armed guard stands outside.

Description: SCP-140 is a modern hardback in black cloth. The jacket is missing. The title is 'A Chronicle of the Daevas'. It's signed inside, illegibly. There are more pages than there is room for.

It is the history of an empire in what is now southern Siberia: soldiers, slaves, ancestor worship, and rites that seem to have worked. No other source mentioned them.

When the book touches ink or blood, the history grows. Lost battles become setbacks. The empire falls later. Blood goes further than ink. And then archaeologists find the new parts in the ground.

At present the account ends in 1237. It used to end well before that.

Should the account ever reach the present day, there would be no need for an account.";

    const string Notes = @"(on a yellow pad)

- Do NOT bring a pen. Pencil's fine. We think pencil's fine.

- The counter over the glass is the last year in the book. If it's moving, somebody is bleeding, or somebody has died in here, or some idiot has walked in with a folder.

- Folder comes out blank. Ink goes to the book.

- The lid over the desk holds for about five minutes. After that it doesn't hold.

- The copy on this desk is a good one: word for word, up to 1237. Prof. K. thinks that if you burned it NEXT TO the original, the original would have to agree with the copy. Once. He's drawn a tray.

- If you hear a horn: they have spears, and bronze, and they can open doors. They can be shot. The one with the sun on his mask, don't let him see you. Keep a wall between.";
}
