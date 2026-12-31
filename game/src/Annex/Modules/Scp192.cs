using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-192 "Flawless X-Ray Machine" (AL3_Alice). User-approved card 2026-12-22: an X-ray machine whose pictures aren't of what's there, but of what's about to be. Half of them are of
/// somebody perfectly well, and three seconds later that's so; the others are a break, an illness, or a scalpel that nobody has lost. Anyone who's been in it before comes out as a blur.
/// Lie down on the table and it takes one by itself; from behind the lead glass you can take one of whoever is standing in the yellow lines, which something chasing you may well be.
/// </summary>
public sealed class Scp192 : AnnexModule
{
    public override string Number => "192";
    public override string Title => "Flawless X-Ray Machine";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.0f;
    public override float Depth => 11.6f;
    public override int EntranceKey => 3;

    const float H = 3.1f, Z1 = 4.4f; static readonly Vector3 T = new(-0.7f, 0, 8.4f), Desk = new(-1.3f, 0, Z1 - 0.42f), LastAt = new(-1.3f, 2.52f, Z1 - WallT / 2 - 0.02f); static readonly string[] Parts = { "Head", "Chest", "Arms", "Legs" }; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (T + new Vector3(1.9f, 0.25f, -2.3f), T + new Vector3(-0.1f, 1.02f, 0.1f)); public override float? PhotoFov => 50;

    // ---------------------------------------------------------------- what it did to you

    enum Out { Clean, Ill, Blade, Arm, Leg, Blur }
    float _arm, _leg, _ill, _blade, _seen, _pain; bool _shaky; public override string[] Afflictions => new[] { "_arm", "_leg", "_ill", "_blade", "_seen" }; public override string[] PerPlayer => new[] { "_arm", "_leg", "_ill", "_blade", "_seen", "_pain", "_shaky" };
    const float Knits = 420;
    void Healed() { bool any = _arm > 0 || _leg > 0 || _ill > 0 || _blade > 0; _arm = _leg = _ill = _blade = 0; if (_shaky) { _shaky = false; Player.Steady = 1; } if (any) Say("You feel things go back to where they were. One of them clicks.", 5); }
    void Bandaged() { if (_blade > 0) { _blade = 0; Say("You find the end of it, just under the skin, and pull. It's a scalpel. It's stamped with the name of a hospital that you've never been to.", 8); } if (_arm > 60) { _arm = 60; Say("You strap it up against your chest. It'll hold.", 5); } if (_leg > 60) { _leg = 60; Say("You splint it with the lid of the kit. It'll hold.", 5); } }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0) return;
        if (_arm > 0) { _arm -= dt; _shaky = true; Player.Steady = 4.5f; if (_arm <= 0) { Player.Steady = 1; _shaky = false; Say("You can close your hand again.", 4); } } if (_leg > 0) { _leg -= dt; AnnexEffects.SpeedThisTick(0.62f); if (_leg <= 0) Say("You put your weight on it. It takes it.", 4); }
        if (_ill > 0) { _ill -= dt; Player.Injuries += dt * 0.0075f; Player.Stamina = Mathf.Max(0, Player.Stamina - dt * 1.5f); if ((_pain -= dt) <= 0) { _pain = Rnd(40, 70); Say(Of("You're cold, and there's sweat running into your eyes.", "Something in you is using you up.", "You taste metal."), 5); } if (_ill <= 0) Say("The shaking has stopped. You could eat something.", 5); }
        if (_blade > 0 && (_pain -= dt) <= 0) { _pain = Rnd(11, 20); if (Player.CurrSpeed > 0.004f) { Player.Injuries += 0.16f; Player.CameraShake = Mathf.Max(Player.CameraShake, 3); Say(Of("There's something in there. It turns when you do.", "It moves, and you stop moving.", "You feel the point of it."), 4); } }
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];
    static Out Roll(int part, bool seen) => seen ? Out.Blur : Rnd(0, 1) < 0.5f ? Out.Clean : part switch { 0 => Out.Ill, 1 => Rand(0, 1) == 0 ? Out.Blade : Out.Ill, 2 => Out.Arm, _ => Out.Leg };
    void ToPlayer(Out o)
    {
        if (Player.KillTimer < 0) return; if (Log) GD.Print($"[192] player {Player.Slot}: {o}"); switch (o)
        {
            case Out.Clean: AnnexEffects.CureAll(Player); Say("It goes through you like warm water. Nothing hurts. You hadn't noticed how much of you did.", 7); break;
            case Out.Ill: _ill = 240; _pain = 25; Say("You feel perfectly all right, for about as long as it takes to think so.", 6); break;
            case Out.Blade: _blade = 1; _pain = 8; Player.Injuries += 0.7f; Say("You didn't have that inside you a moment ago. You can feel all of the edges.", 7); break;
            case Out.Arm: _arm = Knits; Player.Injuries += 0.6f; Player.CameraShake = 12; Snap(Player.GlobalPosition); Say("Your arm breaks. Nothing touched it. It just agrees with the picture.", 7); break;
            case Out.Leg: _leg = Knits; Player.Injuries += 0.6f; Player.CameraShake = 12; Snap(Player.GlobalPosition); Say("Your leg goes, below the knee, with nothing near it.", 7); break;
            case Out.Blur: Player.KillAs(DeathKind.Default, null, "Subject D-9341 found on the table in Room 9-24. The second exposure shows a blur. The examiner has asked if they may describe the body in the same way."); break;
        }
    }
    void Snap(Vector3 at) => Fx("snap", at.X, at.Y, at.Z);

    // ---------------------------------------------------------------- and to other people

    readonly HashSet<ulong> _been = new(); sealed class Hurt { public NpcHuman H = null!; public Out O; public float T, N; } readonly List<Hurt> _hurt = new();
    void ToNpc(NpcHuman h, Out o)
    {
        if (!Live.Here(h) || h.IsDead) return; if (Log) GD.Print($"[192] {h.DisplayName}: {o}"); var p = h.GlobalPosition; string n = h.DisplayName; switch (o)
        {
            case Out.Clean: h.Health = h.MaxHealth; _hurt.RemoveAll(x => x.H == h); if (h.ArmBroken) h.ArmBroken = false; h.SpeedScale = 1; SayNear(h, Of($"{n}: \"My knee. My knee's stopped. That's been since I was twelve!\"", $"{n}: \"Is that it? I feel... I feel great, actually.\""), 6); break;
            case Out.Blur: h.Flinch(p + h.Forward3(), true); h.Die(); SayNear(p, $"{n} looks down at their hands, as if they were hard to see. Then they fall.", 6); break;
            default: h.Flinch(p + h.Forward3(), true); _hurt.Add(new Hurt { H = h, O = o, T = o == Out.Ill ? 200 : Knits, N = 6 }); if (o == Out.Arm) h.ArmBroken = true; if (o == Out.Leg) h.SpeedScale = 0.5f; if (o is Out.Arm or Out.Leg) Snap(p); if (o is Out.Arm or Out.Leg or Out.Blade) h.Hurt(18); SayNear(h, o switch { Out.Arm => $"{n}: \"AH! My arm! You've broken my arm!\"", Out.Leg => $"{n} goes down on one knee, and looks at the other one.", Out.Blade => $"{n}: \"There's something... get it out. Get it OUT.\"", _ => $"{n}: \"I'm all right. I'm... could I sit down?\"" }, 6); break;
        }
    }
    void Ailing(float dt)
    {
        for (int i = _hurt.Count - 1; i >= 0; i--) { var x = _hurt[i]; if (!Live.Here(x.H) || x.H.IsDead) { _hurt.RemoveAt(i); continue; } x.T -= dt; if (x.O is Out.Ill or Out.Blade && (x.N -= dt) <= 0) { x.N = 9; x.H.Hurt(x.O == Out.Ill ? 4 : 5, x.O == Out.Blade); } if (x.T > 0) continue; if (x.O == Out.Arm) x.H.ArmBroken = false; if (x.O == Out.Leg) x.H.SpeedScale = 1; _hurt.RemoveAt(i); }
    }
    void ToMonster(Node3D m, Out o) { if (Log) GD.Print($"[192] {m.Name}: {o}"); if (o == Out.Clean) { SayNear(m.GlobalPosition, "It stands there, looking better than it ever has.", 5); return; } if (o == Out.Blur) { AnnexVoid.Take(m, 150); SayNear(m.GlobalPosition, "It goes soft at the edges, and then there's no middle either.", 6); return; } if (o is Out.Arm or Out.Leg) Snap(m.GlobalPosition); AnnexVoid.Stun(m, 28); SayNear(m.GlobalPosition, "It folds up in the yellow lines. It didn't know that it had one of those to break.", 6); }

    // ---------------------------------------------------------------- taking one

    int _part; float _run = -1, _then = -1; Node3D? _who; Out _what; PlayerController? _on; bool _auto, _taken; Vector3 _from; float _lieT; readonly Node3D[] _keys = new Node3D[4]; Node3D _lamp = null!; MeshInstance3D _last = null!; SpotLight3D _beam = null!; OmniLight3D _red = null!; float _flash;
    static bool In(Vector3 l) => Mathf.Abs(l.X - T.X) < 1.5f && l.Z > T.Z - 1.3f && l.Z < T.Z + 1.0f;
    Node3D? Subject()
    {
        if (_on != null && GodotObject.IsInstanceValid(_on) && _on.KillTimer >= 0) return _on; var all = Players.All.Where(p => p.KillTimer >= 0).Cast<Node3D>().Concat(NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished)).Concat(AnnexVoid.Monsters(A));
        return all.Where(n => InsideLocal(L(n.GlobalPosition)) && In(L(n.GlobalPosition))).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(W(T))).FirstOrDefault();
    }
    void Pick(int k) { if (_run >= 0) return; _part = k; Fx("part", k); }
    void Go(bool auto) { if (_run >= 0 || _then >= 0) { if (!auto) Say("The dials are still coming down. Give it a moment.", 3); return; } _auto = auto; _taken = false; _run = 0; Fx("charge", _part); if (!auto) Say(Subject() is { } s ? $"You turn your head away, and push it down. {Name(s)} is in the lines." : "You push it down. There's nobody in the lines.", 4); }
    string Name(Node3D n) => n is PlayerController p ? Players.IsMe(p.Slot) ? "You" : "Somebody" : n is NpcHuman h ? h.DisplayName : "Something";
    void Expose()
    {
        _taken = true; _who = Subject(); if (_who == null) { Fx("film", _part, -1); return; } bool seen; if (_who is PlayerController p) using (Players.FocusOn(p)) { seen = _seen > 0; _seen = 1; } else seen = !_been.Add(_who.GetInstanceId()); _what = _force ?? Roll(_part, seen); _then = 3; Fx("film", _part, (int)_what); foreach (var q in Players.All) using (Players.FocusOn(q)) if (InsideLocal(L(q.GlobalPosition)) && q.KillTimer >= 0) Say(_what switch { Out.Clean => "The picture comes up on the wall. There's nothing wrong in it at all.", Out.Blur => "The picture comes up on the wall. It's of somebody, or several people, or nobody.", Out.Ill => "The picture comes up on the wall. There's a pale patch in it that shouldn't be there.", Out.Blade => "The picture comes up on the wall. There's a knife in it.", _ => "The picture comes up on the wall. It's broken right through. It isn't, though. You can see that it isn't." }, 5);
    }
    void Result()
    {
        if (_who == null || !GodotObject.IsInstanceValid(_who)) return; switch (_who) { case PlayerController p: using (Players.FocusOn(p)) ToPlayer(_what); break; case NpcHuman h: ToNpc(h, _what); break; default: ToMonster(_who, _what); break; } _who = null;
    }
    Out? _force;

    // ---------------------------------------------------------------- lying on it

    void Table()
    {
        if (_on != null || _run >= 0) return; if (Player.UnderThreat) { Say("Not now. Not lying down.", 3); return; }
        A.Ui.ShowDialog("", _seen > 0 ? "You've been on this table before. The sign over it says ONCE, in letters as long as your hand." : "It's cold, and the paper on it is fresh. There's a card on the arm: LIE STILL. IT TAKES ONE BY ITSELF. WHICH PART?", Parts.Append("Don't").ToArray(), k => { if (k is < 0 or > 3) return; Lie(k); });
    }
    void Lie(int k) { Pick(k); _on = Player; _lieT = 0; _from = Player.GlobalPosition; Player.Crouch = false; Player.Teleport(W(T + new Vector3(0.62f, 0.93f, 0)), Mathf.DegToRad(RootYawDeg - 90)); Player.Playable = false; Player.LiePitch = 1.35f; Player.LieNow(); Go(true); }
    void GetUp() { if (_on is not { } p) return; _on = null; if (!GodotObject.IsInstanceValid(p)) return; using var f = Players.FocusOn(p); if (p.KillTimer < 0) return; p.Lying = false; p.LiePitch = 1.5f; p.Playable = true; p.Teleport(W(T + new Vector3(0.1f, 0.7f, -0.95f)), Mathf.DegToRad(RootYawDeg + 180)); }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; Show(dt); if (Annex.PhotoMode) return; Ailing(dt); if (_on != null) { if (!GodotObject.IsInstanceValid(_on) || _on.KillTimer < 0) _on = null; else { _on.Playable = false; if ((_lieT += dt) > 12) GetUp(); } }
        if (_run >= 0) { _run += dt; if (!_taken && _run >= (_auto ? 4.2f : 1.7f)) Expose(); if (_run >= (_auto ? 4.2f : 1.7f) + 1.5f) _run = -1; } if (_then >= 0 && (_then -= dt) <= 0) { _then = -1; Result(); if (_on != null) _lieT = Mathf.Max(_lieT, 10.8f); }
    }
    public override void JoinerTick(float dt) => Show(dt);
    void Show(float dt) { if (_flash > 0) { _flash -= dt; _lamp.Visible = _flash > 0; _beam.LightEnergy = _flash > 0 ? 7 * Mathf.Clamp(_flash / 0.35f, 0, 1) : 0; } if (_redT > 0) { _redT -= dt; _red.LightEnergy = _redT > 0 ? 1.6f : 0; } }
    float _redT;
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "part": for (int i = 0; i < 4; i++) _keys[i].Visible = i == (int)a[0]; Sound("SFX\\Interact\\Button.ogg", Desk + new Vector3(0, 0.9f, 0), 3); break;
            case "charge": _redT = 6; Sound(AnnexMesh.AssetPath("xray192.wav"), T + new Vector3(0, 1.7f, 0), 11); break;
            case "film": { _flash = 0.45f; Sound(AnnexMesh.AssetPath("expose192.wav"), T + new Vector3(0, 1.7f, 0), 12); var m = Film((int)a[0], (int)a[1]); _last.MaterialOverride = m; _last.Visible = m != null; break; }
            case "snap": Sound(AnnexMesh.AssetPath("snap192.wav"), L(new Vector3(a[0], a[1], a[2])), 9); break;
        }
    }
    static readonly Dictionary<string, StandardMaterial3D> _films = new();
    static StandardMaterial3D? Film(int part, int o) { if (o < 0) return null; string n = (Out)o == Out.Blur ? "blur" : part switch { 0 => o == 0 ? "head_0" : "head_1", 1 => o == 0 ? "chest_0" : (Out)o == Out.Blade ? "chest_2" : "chest_1", 2 => o == 0 ? "arms_0" : "arms_1", _ => o == 0 ? "legs_0" : "legs_1" }; if (_films.TryGetValue(n, out var f)) return f; f = AnnexMesh.Tex($"xray192_{n}.jpg", 1, 0.5f); f.EmissionEnabled = true; f.EmissionTexture = f.AlbedoTexture; f.EmissionEnergyMultiplier = 0.75f; return _films[n] = f; }

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.72f, 0.79f, 0.76f)); _films.Clear(); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.68f, 0.72f, 0.7f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 2.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 2.6f, 2.6f, 1.1f, 2.1f, true)); Door(new Vector3(2.5f, 0, Z1), 0, 3).Vertical = true;
        Kit.Light(new Vector3(-1.3f, H - 0.12f, 2.4f), new Color(0.95f, 0.97f, 1f), 3.0f, 6.5f); Kit.Light(new Vector3(2.2f, H - 0.12f, 1.9f), new Color(0.95f, 0.97f, 1f), 2.6f, 6f); Kit.Light(new Vector3(1.9f, H - 0.12f, 6.4f), new Color(0.92f, 0.97f, 1f), 3.0f, 7f); Kit.Light(new Vector3(-1.5f, H - 0.12f, 7.0f), new Color(0.92f, 0.97f, 1f), 3.2f, 7f); Kit.Light(new Vector3(1.2f, H - 0.12f, 10.2f), new Color(0.92f, 0.97f, 1f), 2.4f, 6f);
        // the machine
        var x = Model("xray192", T, 0); _lamp = (Node3D)x.FindChild("Lamp", true, false); _lamp.Visible = false; Kit.Collider(T + new Vector3(0, 0.42f, 0), new Vector3(2.06f, 0.84f, 0.66f)); Kit.Collider(T + new Vector3(-0.3f, 1.1f, 0.62f), new Vector3(0.36f, 2.2f, 0.3f)); ClickBox(T + new Vector3(0, 0.9f, 0), new Vector3(1.0f, 0.14f, 0.36f), 2.4f, Table, () => _on == null);
        _beam = new SpotLight3D { LightColor = new Color(1f, 0.95f, 0.8f), LightEnergy = 0, SpotRange = 3, SpotAngle = 32, ShadowEnabled = false, Position = T + new Vector3(-0.3f, 1.6f, 0), RotationDegrees = new Vector3(-90, 0, 0) }; Root.AddChild(_beam); _red = new OmniLight3D { LightColor = new Color(1f, 0.15f, 0.08f), LightEnergy = 0, OmniRange = 3.5f, Position = new Vector3(2.5f, 2.6f, Z1 - 0.5f) }; Root.AddChild(_red);
        WallMount(Kit.Plate("ONCE", new Vector3(T.X, 2.45f, Depth - 0.014f), 180, 1.3f, AnnexPlates.Style.Danger), "192 once"); WallMount(Kit.Plate("ROOM 9-24\nTHE PICTURE COMES FIRST.", new Vector3(2.3f, 1.8f, Depth - 0.014f), 180, 0.95f, AnnexPlates.Style.Caution), "192 first");
        // four counters, which have never counted anything
        foreach (var (p, y) in new[] { (new Vector3(hw - 0.004f, 1.5f, 6.4f), 90f), (new Vector3(hw - 0.004f, 1.5f, 9.8f), 90f), (new Vector3(-hw + 0.004f, 1.5f, 6.2f), -90f), (new Vector3(-hw + 0.004f, 1.5f, 10.2f), -90f) }) { WallMount(Model("geiger192", p, y), "192 counter"); ClickBox(p, new Vector3(0.1f, 0.18f, 0.14f), 2.2f, () => Say(Of("It reads nothing. It read nothing while the machine was running, too.", "Checked fortnightly. There are nine years of ticks on the tag, and every one says NIL.", "Zero. There are four of these, because nobody believed the first three."), 5)); }
        // the booth
        var c = Model("console192", Desk, 0); Kit.Collider(Desk + new Vector3(0, 0.44f, 0.02f), new Vector3(0.92f, 0.88f, 0.46f)); for (int i = 0; i < 4; i++) { int k = i; _keys[i] = (Node3D)c.FindChild("K" + i, true, false); _keys[i].Visible = i == 0; ClickBox(Desk + new Vector3(0.33f - i * 0.13f, 0.89f, -0.06f), new Vector3(0.055f, 0.05f, 0.06f), 2f, () => { Pick(k); Say(Parts[k] + ".", 2); }); } ClickBox(Desk + new Vector3(-0.3f, 0.9f, -0.06f), new Vector3(0.06f, 0.06f, 0.06f), 2f, () => Go(false));
        WallMount(Kit.Plate("HEAD   CHEST   ARMS   LEGS          EXPOSE", Desk + new Vector3(0, 0.63f, -0.202f - 0.004f), 180, 0.84f, AnnexPlates.Style.White), "192 keys"); WallMount(Model("lightbox192", new Vector3(-hw + 0.004f, 1.6f, 2.3f), -90), "192 lightbox"); ClickBox(new Vector3(-hw + 0.08f, 1.6f, 2.3f), new Vector3(0.08f, 0.34f, 0.56f), 2.6f, () => { bool h = _look++ % 2 == 0; A.Ui.ShowPicture(AnnexMesh.Tex(h ? "xray192_head_1.jpg" : "xray192_chest_2.jpg").AlbedoTexture, h ? "D-8812, head. Well when they lay down." : "D-9107, chest. The scalpel was new. It has never been reported missing."); });
        Kit.Box(LastAt, new Vector3(0.4f, 0.5f, 0.03f), AnnexMesh.Solid(new Color(0.12f, 0.13f, 0.14f), 0.7f), 1, false); _last = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.36f, 0.455f) }, Position = LastAt + new Vector3(0, 0, -0.0175f), RotationDegrees = new Vector3(0, 180, 0), Visible = false }; Root.AddChild(_last); ClickBox(LastAt, new Vector3(0.2f, 0.25f, 0.05f), 3f, () => { if (_last.MaterialOverride is StandardMaterial3D m) A.Ui.ShowPicture(m.AlbedoTexture, "The last one it took."); else Say("Nothing on it yet.", 3); });
        WallMount(Model("apron192", new Vector3(3.4f, 1.55f, WallT + 0.004f), 180), "192 aprons"); Model("desk", new Vector3(hw - 0.55f, 0, 2.9f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 2.9f), -90, 1f, true); Turn(Doc("Document SCP-192", DocText, new Vector3(hw - 0.62f, 0.79f, 3.2f)), -84); Turn(Doc("Room 9-24 Register", Notes, new Vector3(hw - 0.6f, 0.79f, 2.6f)), -98);
        WallMount(Kit.Plate("BEHIND THE GLASS BEFORE THE BUTTON.\nNEVER ANYBODY TWICE.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.Caution), "192 twice"); Model("chair177", new Vector3(hw - 0.5f, 0, 8.1f), -90, true); Model("locker", new Vector3(-hw + 0.35f, 0, 0.75f), -90, true); Model("stool121", Desk + new Vector3(0.85f, 0, -0.35f), 0, true);
        var r = Human(NpcHuman.Kind.Clerk, new Vector3(0.6f, 0, 3.2f), 150, "Dr. Marchetti"); r.PostIn(this, 150); r.CustomTalk = () => A.Ui.ShowDialog("Dr. Marchetti", "\"It isn't an X-ray machine. There aren't any X-rays. It has an opinion, and then you have to live with it.\"", new[] { "What are the chances?", "Why only once?", "Does it work on... other things?", "Thanks." }, k => { if (k is >= 0 and < 3) Say(new[] { "\"Half of them get up and run about like children. I had a man in here on two sticks, and he left them behind. It's the other half that's in the register.\"", "\"Because the second one's a blur. And then so are they.\"", "\"If it's standing in the yellow lines, the machine doesn't ask what it is. I'd want to be on this side of the glass.\"" }[k], 8); });
        var d = Human(NpcHuman.Kind.ClassD, new Vector3(1.75f, 0, 7.0f), 200, "D-9240"); d.State = 99; d.SetFrame(210); if (Annex.PhotoMode) { d.Visible = false; } d.CustomTalk = () => { bool stand = In(L(d.GlobalPosition)); A.Ui.ShowDialog("D-9240", _been.Contains(d.GetInstanceId()) ? "\"I've been. I've got the slip. They can't make me go twice, it's on the slip.\"" : stand ? "\"Here? In the lines? Which bit of me is it doing?\"" : "\"They say it's evens. I've had worse than evens.\"", new[] { stand ? "You can come away now." : "Stand in the yellow lines.", "Good luck." }, k => { if (k == 0) d.Compel(W(stand ? new Vector3(1.75f, 0, 7.0f) : T + new Vector3(0, 0, -0.8f)), W(new Vector3(stand ? 1.75f : T.X, 0, Z1))); }); };
        AnnexEffects.CuredAll += Healed; AnnexEffects.Bandaged += Bandaged; AnnexEffects.Debuffs.Add(() => _arm > 0 ? ("arm", "Broken arm", true, _arm / Knits) : null); AnnexEffects.Debuffs.Add(() => _leg > 0 ? ("limp", "Broken leg", true, _leg / Knits) : null); AnnexEffects.Debuffs.Add(() => _ill > 0 ? ("nauseous", "Wasting", true, _ill / 240) : null); AnnexEffects.Debuffs.Add(() => _blade > 0 ? ("lump", "Scalpel inside", true, -1) : null); PlayerController.SprintBlocks.Add(() => _leg > 0);
    }
    int _look;

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("192")] = Live.Of(_part);
    public override void LoadLive(Dictionary<string, string> from) { GetUp(); _run = _then = -1; _who = null; if (!Live.In(from, "192", 1, out var s)) return; _part = s.I(0); for (int i = 0; i < 4; i++) _keys[i].Visible = i == _part; }
    public override string Describe() => $"part {Parts[_part]} run {_run:0.0} then {_then:0.0} on {_on != null} subject {(_who ?? Subject())?.Name} what {_what} | arm {_arm:0} leg {_leg:0} ill {_ill:0} blade {_blade:0} seen {_seen:0} hurt {Player.Injuries:0.00} steady {Player.Steady:0.0} dead {Player.KillTimer < 0} | npcs {string.Join(",", _hurt.Where(x => Live.Here(x.H)).Select(x => $"{x.H.DisplayName} {x.O} {x.H.Health:0} arm {x.H.ArmBroken}"))} film {_last.Visible} D-9240 {string.Join("", NpcHuman.All.Where(h => Live.Here(h) && h.DisplayName == "D-9240").Select(h => $"{L(h.GlobalPosition):0.0} dead {h.IsDead}"))}";
    int _tst; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 192 {arg}: {s}"); _tst++; void At(Vector3 l, float y = 180) => Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + y)); NpcHuman D() => NpcHuman.All.First(h => GodotObject.IsInstanceValid(h) && h.DisplayName == "D-9240");
        switch (arg)
        {
            case "clean": _force = Out.Clean; if (_tst == 1) { Player.Injuries = 2; Player.Infect = 20; At(T + new Vector3(1.6f, 0, -1.6f)); } if (_tst == 2) Lie(1); break;
            case "arm": _force = Out.Arm; if (_tst == 2) Lie(2); if (_tst == 24) AnnexEffects.Bandage(); if (_tst == 28) AnnexEffects.CureAll(Player); break;
            case "leg": _force = Out.Leg; if (_tst == 2) Lie(3); break;
            case "blade": _force = Out.Blade; if (_tst == 2) Lie(1); if (_tst == 26) AnnexEffects.Bandage(); break;
            case "ill": _force = Out.Ill; if (_tst == 2) Lie(0); break;
            case "twice": if (_tst == 1) _force = Out.Clean; if (_tst == 2) Lie(1); if (_tst == 28) { _force = null; Lie(1); } break;
            case "npc": if (_tst == 1) { At(Desk + new Vector3(0, 0, -0.8f)); D().Compel(W(T + new Vector3(0, 0, -0.8f)), W(new Vector3(T.X, 0, Z1))); } if (_tst == 14) { _force = Out.Arm; Pick(2); Go(false); } if (_tst == 32) { _force = null; Go(false); } break;
            case "monster": if (_tst == 1) { At(Desk + new Vector3(0, 0, -0.8f)); AnnexVoid.TestMonster(A, Player, W(T + new Vector3(0, 0.7f, -0.8f))); } if (_tst == 2) { _force = Out.Leg; Pick(3); Go(false); } if (_tst == 24) { _force = null; Go(false); } break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-192\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-192 is kept in Room 9-24, which is built for radiation, although there isn't any. Four Geiger counters are fixed to the walls and read once a fortnight. Testing needs written approval from Level 3 personnel. Nobody is to be exposed more than once.\n\nDescription: SCP-192 is a hospital X-ray machine and table. The maker's plate gives a firm that never made one.\n\nIt takes sharp, well-exposed pictures. They aren't pictures of the patient as they are. About three seconds after a picture has been taken, the patient becomes what's in it. The change can't be stopped, and it doesn't matter where the patient has got to by then.\n\nIn a little under half of all tests the picture was of somebody in perfect health. Old breaks, infections and tumours were gone.\n\nIn the rest there was something wrong that hadn't been there: broken bones, disease, and on two occasions surgical instruments.\n\nAnyone exposed for a second time appears as a blur. They don't survive it.\n\nMoved here from Site-125A (North Wing), 05/2014.";
    const string Notes = "ROOM 9-24 REGISTER\n\nD-8790  legs   CLEAN. Left without his sticks.\nD-8791  arms   Both, below the elbow.\nD-8803  chest  CLEAN. Has given up smoking. Says he can't see the point of having done it.\nD-8812  head   A shadow, 3 cm. Eleven days.\nD-8840  legs   CLEAN.\nD-9107  chest  One scalpel, no. 10 blade. Removed. Recovering.\nD-9107  chest  He asked to go again. He said that it owed him one.\n               (Blur.)\n\nCounters 1-4: nil, nil, nil, nil.\n\nTo whoever keeps moving the yellow lines out to make more room: the lines aren't for us. They're where it starts being able to see you.";
}
