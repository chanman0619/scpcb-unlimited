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
/// SCP-137 "The Real Toy" (DrEverettMann and Arlecchino). User-approved card 2026-12-22. LCZ Level 3. Something that lives in a toy, and is
/// then what a child would take the toy for. It starts as Princess Blossom, who is harmless. Startled, or left alone too long, it jumps to a
/// toy near by: a teddy is a bear, a tin soldier shoots, a train charges down the hall, a duck is a duck. Toys can be carried off and
/// planted; a body destroyed sends it to the next toy; with none left there's peace. It can have SCP-115 for a real lorry. Off limits: the
/// toys in SCP-053's and SCP-134's rooms.
/// </summary>
public sealed class Scp137 : AnnexModule
{
    public override string Number => "137";
    public override string Title => "The Real Toy";
    public override string ObjectClass => "Euclid";
    public override float Width => 11f;
    public override float Depth => 13f;
    public override int EntranceKey => 3;   // no clearance given: Euclid default, Level 3

    const float H = 3.2f, Z1 = 4.4f, Range = 40f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    // form, toy, name, health, height, radius, walking speed
    sealed record Form(string Model, string Toy, string Name, float Hp, float High, float Rad, float Speed);
    static readonly Form[] Forms = { new("princess137", "toyprincess137", "Princess Doll", 60, 1.75f, 0.35f, 0.7f), new("bear137", "toybear137", "Teddy Bear (SCP-137)", 260, 1.6f, 0.6f, 2.75f), new("soldier137", "toysoldier137", "Plastic Soldier", 150, 1.78f, 0.32f, 1.7f), new("train137", "toytrain137", "Toy Train", 420, 1.9f, 0.62f, 6.8f), new("duck137", "toyduck137", "Rubber Duck", 40, 1.45f, 0.5f, 0.55f), new("truck137", "-", "Toy Truck", 900, 1.5f, 0.66f, 7.4f) };
    const int Truck = 5;   // SCP-115: not an item, and not to be broken
    static readonly string[] Names = { "Princess Doll", "Stuffed Bear", "Plastic Soldier", "Toy Train", "Rubber Duck", "Remote-controlled truck" };

    Node3D _body = null!; readonly Node3D[] _look = new Node3D[6]; ScpBody _hit = null!; readonly AnnexWorld.Walker _walk = new() { Sidestep = true }; ItemNode? _toy;
    int _f = -1; float _hp, _t, _alone, _cd, _think, _yaw, _said, _step, _quiet = -1, _aim = -1, _lost; Vector3 _goal, _dir; bool _charge; DoorNode _inner = null!; readonly List<Vector2> _was = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.1f, -0.2f, 6.5f), new Vector3(0.1f, 1.05f, 9.3f));
    public override float? PhotoFov => 46;
    public override IEnumerable<Vector3>? LooseBodies => new[] { _body.GlobalPosition };
    public override Node3D? Prowler => _body;

    public static void RegisterItems() { for (int i = 0; i < Truck; i++) ItemTemplates.Register(Names[i], Forms[i].Toy, "annexgen:" + Forms[i].Toy, "annexgen:icon:" + Forms[i].Toy, "", 1f / Units.BlitzToMeters).Snd(i is 1 or 0 ? 0 : 2); }
    static int FormOf(string temp) => Array.FindIndex(Forms, f => f.Toy == temp);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg"); var pink = AnnexKit.Mat("whitewall.jpg", new Color(0.93f, 0.8f, 0.82f));
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 4.1f, 2.4f, 1.0f, 2.1f, true)); _inner = Door(new Vector3(0, 0, Z1), 0, 3);
        foreach (int s in new[] { -1, 1 }) { Kit.Light(new Vector3(s * 2.8f, H - 0.15f, 2.1f), new Color(0.95f, 0.98f, 1f), 1.76f, 7.7f); Kit.Light(new Vector3(s * 2.6f, H - 0.15f, 8.6f), new Color(1f, 0.93f, 0.86f), 2.08f, 8.8f); }
        // her room: a rug, a meadow on every wall, the tea things
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.006f), 1.55f, (Z1 + Depth) / 2 + 0.07f), new Vector3(0.012f, 3.09f, Depth - Z1 - 0.15f), pink, 1f, true); Kit.Box(new Vector3(0, 1.55f, Depth - 0.006f), new Vector3(Width - 0.03f, 3.09f, 0.012f), pink, 1f, true);
        AnnexMesh.Cyl(Root, new Vector3(0, 0.006f, 8.9f), 1.75f, 0.012f, AnnexMesh.Solid(new Color(0.75f, 0.52f, 0.58f), 1f), null, 48); AnnexMesh.Cyl(Root, new Vector3(0, 0.0135f, 8.9f), 1.45f, 0.004f, AnnexMesh.Solid(new Color(0.86f, 0.76f, 0.74f), 1f), null, 48);
        WallMount(Model("meadow137_0", new Vector3(-2.4f, 1.65f, Depth - 0.012f), 0), "137 meadow"); WallMount(Model("meadow137_1", new Vector3(2.2f, 1.65f, Depth - 0.012f), 0), "137 ponies"); WallMount(Model("meadow137_0", new Vector3(-hw + 0.012f, 1.65f, 9.6f), -90), "137 meadow left"); WallMount(Model("meadow137_1", new Vector3(hw - 0.012f, 1.65f, 7.2f), 90), "137 ponies right");
        Model("teaparty137", new Vector3(2.9f, 0, 10.6f), 20, true); Model("bed", new Vector3(-hw + 0.75f, 0, 11.4f), 0, true); Model("nightstand122", new Vector3(-hw + 2.0f, 0, Depth - 0.3f), 0, true); Model("brush137", new Vector3(-hw + 2.0f, 0.565f, Depth - 0.32f), 40);
        // outside: the bin
        Model("bin137", new Vector3(3.7f, 0, 3.3f), 0, true); WallMount(Kit.Plate("NO TOYS PAST THIS POINT.\nEMPTY YOUR POCKETS.\nEMPTY YOUR CHILDREN'S POCKETS.", new Vector3(1.95f, 1.75f, Z1 - WallT / 2 - 0.004f), 180, 0.72f, AnnexPlates.Style.Danger), "137 no toys");
        WallMount(Kit.Plate("CONFISCATED", new Vector3(3.7f, 1.25f, Z1 - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.White), "137 bin");
        for (int i = 1; i < 5; i++) Item(Names[i], Forms[i].Toy, new Vector3(3.44f + (i - 1) * 0.17f, 0.5f, 3.24f + i % 2 * 0.14f));
        Model("desk", new Vector3(-hw + 0.55f, 0, 1.9f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 1.9f), 90, 1f, true); Turn(Doc("Document SCP-137", DocText, new Vector3(-hw + 0.6f, 0.79f, 1.4f)), 94); Turn(Doc("Experiment Log 137", Experiments, new Vector3(-hw + 0.67f, 0.79f, 2.08f)), 86);
        CamFeed(new Vector3(hw - 0.35f, H + CamFlush, Depth - 0.35f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 2.3f), 90);

        _body = new Node3D { Name = "SCP137" }; Root.AddChild(_body); for (int i = 0; i < 6; i++) { _look[i] = AnnexModels.Make(Forms[i].Model)!; _look[i].Name = "Form" + i; _body.AddChild(_look[i]); }
        _hit = ScpBody.Make(_body, "137", 1.7f, 0.42f); _hit.IsAlive = () => _f >= 0; _hit.OnShot = d => Hurt(d); _hit.OnPunched = (_, _) => Hurt(9);
        _body.Position = new Vector3(0.1f, 0, 9.3f); _body.RotationDegrees = new Vector3(0, 0, 0); _yaw = Mathf.DegToRad(RootYawDeg); Become(0, null); if (Annex.PhotoMode) return;
        if (Array.IndexOf(CmdArgs.All, "--annexshow") >= 0) { for (int i = 1; i < 5; i++) Model(Forms[i].Model, new Vector3(new[] { 0, -3.4f, -1.4f, 2.4f, 0.6f }[i], 0, new[] { 0, 7.6f, 6.4f, 7.4f, 7.2f }[i]), new[] { 0, 30, 10, 50, -20 }[i]); }   // (screenshots)
        _body.Reparent(A, true); _goal = _body.GlobalPosition; AnnexRoomSync.Spawned.Add(_body); _walk.Door = d => d.Open || CanOpen(d);
        A.AddClickable(this, _body, 2.6f, Talk, () => _f is 0 or 4 || _f > 0 && Inv.Slots.Any(s => s != null && FormOf(s.Data.TempName) >= 0)).Takes(Offer).Roams = true; var th = NpcHuman.AddThreat(_body, true, _hit, () => _f is 1 or 2 or 3 or Truck); th.Label = "137"; th.Nav = true;
    }

    // ---------------------------------------------------------------- which toy it is

    void Become(int f, ItemNode? toy)
    {
        _f = f; for (int i = 0; i < 6; i++) _look[i].Visible = i == f; _alone = 0; _cd = _settle = 1.5f; _aim = -1; _charge = false; _was.Clear(); if (f < 0) return;
        _hp = Forms[f].Hp; _toy = toy; if (toy != null) { toy.Data.Picked = true; toy.Visible = false; } if (Log) GD.Print($"[137] is a {Forms[f].Model}");
    }

    /// <summary>The toys it can reach from here: lying about, or in somebody's pocket.</summary>
    List<(ItemNode it, Vector3 at, PlayerController? by)> Toys(Vector3 from)
    {
        var l = new List<(ItemNode, Vector3, PlayerController?)>(); bool Off(Vector3 w) => A.Modules.Any(m => m.Number is "053" or "134" && m.InsideLocal(m.L(w)));
        foreach (var it in Facility.Items) if (GodotObject.IsInstanceValid(it) && !it.IsQueuedForDeletion() && !it.Data.Picked && it != _toy && FormOf(it.Data.TempName) >= 0 && it.GlobalPosition.DistanceTo(from) < Range && !Off(it.GlobalPosition)) l.Add((it, it.GlobalPosition, null));
        foreach (var p in Players.All) if (Players.Usable(p, false) && p.KillTimer >= 0 && p.Inv is { } inv && p.GlobalPosition.DistanceTo(from) < Range && !Off(p.GlobalPosition)) foreach (var s in inv.Slots) if (s != null && FormOf(s.Data.TempName) >= 0) l.Add((s, p.GlobalPosition, p));
        return l;
    }

    /// <summary>Out of this toy and into another. The old one drops where it stood, small again; a broken one is just broken.</summary>
    bool Jump(bool broken, ItemNode? want = null)
    {
        if (want == null && EvJump != null && EvJump()) return true; var at = _body.GlobalPosition; var c = Toys(at); if (want != null) c.RemoveAll(x => x.it != want); if (want != null && c.Count == 0) return false;
        // the truck counts as a toy too: the real thing weighs ninety tonnes already, so it only has to grow
        if (want == null && _f != Truck && Scp115.FreeAt is { } ta && ta.DistanceTo(at) < Range && (c.Count == 0 || ta.DistanceTo(at) + Rnd(0, 12) < c.Min(x => x.at.DistanceTo(at)) + 6)) { Puff(at); Drop(at, broken); Scp115.Possess(); _body.GlobalPosition = ta with { Y = AnnexWorld.Floor(A, ta + Vector3.Up * 0.3f) }; Become(Truck, null); _goal = _body.GlobalPosition; Puff(ta); SayNear(_body, "The little yellow truck starts itself. Then it isn't little.", 5); return true; }
        if (c.Count == 0) { if (!broken) { _alone = 0; return false; } Puff(at); Drop(at, true); Become(-1, null); _quiet = 0; if (Log) GD.Print("[137] no toys left: quiet"); SayNear(at, "What's left of it is about a hand high, and made of plastic. Nothing else moves.", 6); return true; }
        var (it, to, by) = c.OrderBy(x => x.at.DistanceTo(at) + Rnd(0, 12)).First(); int f = FormOf(it.Data.TempName); Puff(at); Drop(at, broken);
        if (by != null) { using var __f = Players.FocusOn(by); by.Inv!.DropItem(it); Say($"Something in your pocket kicks. The {it.Data.Name.ToLowerInvariant()} is out of your hands, and getting bigger.", 5); to = by.GlobalPosition + (by.GlobalBasis * Vector3.Forward) with { Y = 0 } * 1.7f; if (!AnnexWorld.Clear(A, by.GlobalPosition, to)) to = by.GlobalPosition; }
        if (L(to) is var tl && new Vector2(tl.X - 3.7f, tl.Z - 3.3f).Length() < 0.8f) to = W(new Vector3(2.9f, 0.05f, 2.2f));   // not on top of the bin
        _body.GlobalPosition = to with { Y = AnnexWorld.Floor(A, to + Vector3.Up * 0.3f) }; Become(f, it); _goal = _body.GlobalPosition; Puff(to); return true;
    }
    // user 2026-12-25: "scp-137 does not do anything with the toys when they are used or dropped near them"
    readonly HashSet<ItemNode> _carried = new(); ItemNode? _tempt; float _temptT, _scan, _settle; const float Lure = 7f;

    /// <summary>A toy held out to it (used on it, or used within reach of it): it goes into that one.</summary>
    bool Offer(ItemNode i)
    {
        int f = FormOf(i.Data.TempName); if (f < 0) return false; if (Inv.SelectedItem == i) Inv.SelectedItem = null;
        if (_f >= 0 && _settle > 0) { Say("It's still settling into the last one.", 3); return true; }
        if (!Jump(false, i)) { Say("Nothing happens. It's a toy.", 3); return true; }
        if (Log) GD.Print($"[137] was given the {i.Data.TempName}"); return true;
    }
    public override bool UseItem(ItemNode i) => FormOf(i.Data.TempName) >= 0 && _body.GlobalPosition.DistanceTo(Player.GlobalPosition) < 5 && AnnexWorld.Clear(A, Player.GlobalPosition + Vector3.Up * 0.5f, _body.GlobalPosition + Vector3.Up) && Offer(i);

    /// <summary>A toy somebody has just put down in its sight (not the ones in the bin, nor the one it has just left).</summary>
    void Lured(float dt)
    {
        _settle -= dt; if ((_scan -= dt) < 0)
        {
            _scan = 0.2f; _carried.RemoveWhere(i => !GodotObject.IsInstanceValid(i));
            foreach (var i in Facility.Items)
            {
                if (!GodotObject.IsInstanceValid(i) || i == _toy || FormOf(i.Data.TempName) < 0) continue; if (i.Data.Picked) { _carried.Add(i); continue; }
                if (_carried.Remove(i) && i.GlobalPosition.DistanceTo(_body.GlobalPosition) < Lure) { _tempt = i; _temptT = 0; }
            }
        }
        if (_tempt is not { } t) return; if (!GodotObject.IsInstanceValid(t) || t.Data.Picked || (_temptT += dt) > 6) { _tempt = null; return; }
        if (_temptT < 0.9f || _f >= 0 && _settle > 0 || !AnnexWorld.Clear(A, _body.GlobalPosition + Vector3.Up, t.GlobalPosition + Vector3.Up * 0.25f)) return;
        _tempt = null; string n = t.Data.Name.ToLowerInvariant(); if (Jump(false, t)) { SayNear(t, $"It looks at the {n} on the floor. Then it's the {n} that's looking.", 5); if (Log) GD.Print($"[137] went to the {t.Data.TempName} put down near it"); }
    }

    // ---- its event room (EventRooms/Ev137.cs): the toys on the shelves there are what it goes through, one after another
    /// <summary>Asked when it's about to leave the toy it's in; true = the room has given it another.</summary>
    public Func<bool>? EvJump;
    public bool EvOut => _f >= 0 && _f != Truck && _calm <= 0 && !_charge && _aim < 0 && (_f is 1 or 2 or 3 || !InsideLocal(L(_body.GlobalPosition), 0.4f));
    public Vector3 EvBody => _body.GlobalPosition;
    public bool EvCharging => _charge;
    public int EvForm => _f;
    float _evG = -1, _evLen = 1; Vector3 _evA, _evB; bool _evDown;
    /// <summary>The test wing: out, and something with teeth.</summary>
    public void EvLetOut() { if (_f is 1 or 2 || _f == Truck) return; if (_f >= 0) Become(1, null); }
    public bool EvGrowing => _evG >= 0;
    float _evS = -1; public void EvShrink() { if (_evG >= 0) EvStop(); _evS = 0; }
    void EvStop() { if (_f >= 0) _look[_f].Scale = Vector3.One; if (_evS >= 0 && _f >= 0) _look[_f].Visible = true; _evS = -1; if (_evG < 0) return; _evG = -1; _body.GlobalPosition = _goal = _evB; }
    /// <summary>From the toy at 'from' to the thing itself at 'at', over so many seconds.</summary>
    public void EvBecome(int f, Vector3 from, Vector3 at, float yaw, float secs, bool first)
    {
        EvStop(); var was = _body.GlobalPosition; if (first) { Puff(was); Drop(was, false); } _toy = null; _evA = from; _evB = at with { Y = AnnexWorld.Floor(A, at + Vector3.Up * 0.3f) }; _evG = 0; _evLen = secs; _evDown = false;
        _body.GlobalPosition = from; Become(f, null); _look[f].Scale = Vector3.One * 0.15f; _goal = _evB; _walk.Path.Clear(); _yaw = yaw; _body.GlobalRotation = new Vector3(0, yaw, 0);
    }
    public void EvEnd() { EvJump = null; EvStop(); }

    void Drop(Vector3 at, bool broken) { if (_f < 0) return; if (_toy != null) _carried.Remove(_toy); if (_f == Truck) { Scp115.GiveBack(at); return; } if (_toy is { } t && GodotObject.IsInstanceValid(t)) { if (broken) AnnexVoid.RemoveItem(A, t); else { t.Data.Picked = false; t.Visible = true; t.GlobalPosition = at + Vector3.Up * 0.15f; } } else if (!broken) Sent(Item(Names[_f], Forms[_f].Toy, L(at) + Vector3.Up * 0.15f)); _toy = null; }
    void Puff(Vector3 at) { Sfx.Play3D(_body, AnnexMesh.AssetPath("pop137.wav"), 16); Fx("puff", at.X, at.Y, at.Z); }
    public override void PlayFx(string fx, float[] a) { if (fx != "puff" || a.Length < 3) return; var p = AnnexFx.Steam(A, Vector3.Zero, Vector3.One * 0.35f, 30, 0.4f); p.GlobalPosition = new Vector3(a[0], a[1] + 0.7f, a[2]); p.OneShot = true; p.Explosiveness = 0.9f; p.Preprocess = 0; p.Lifetime = 0.9f; p.Color = new Color(0.95f, 0.85f, 0.9f); p.Restart(); Root.GetTree().CreateTimer(2).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.QueueFree(); }; }

    void Hurt(float d) { if (_f < 0) return; _hp -= d; if (Log) GD.Print($"[137] hurt {d:0} -> {_hp:0}"); if (_hp <= 0) { SayNear(_body, $"The {Names[_f].ToLowerInvariant()} comes apart: stuffing, plastic, tin. Real ones don't.", 5); Jump(true); } else if (_f is 0 or 4 && _cd <= 0) Startle(); }
    void Startle() { if (Log) GD.Print("[137] startled"); if (_f == 0) SayNear(_body, "Princess Blossom: \"You're not my prince!\"", 4); Jump(false); }

    static readonly string[] Lines = { "Hello! I'm Princess Blossom. Are you my prince?", "I am the prettiest princess in the whole world!", "I live in a castle. Are you my prince?", "Would you like some tea? It's pretend.", "My ponies are in the meadow. Can you see them?", "Will you brush my hair?" };
    void Talk()
    {
        if (_f is not (0 or 4)) { Say("There's no talking to it like this. But you're carrying something else it could be.", 4); return; }
        if (_f == 4) { Sfx.Play3D(_body, AnnexMesh.AssetPath("squeak137.wav"), 12); Say("It squeaks. It's the size of an armchair, and it squeaks.", 4); return; }
        _alone = 0; A.Ui.ShowDialog("Princess Blossom", Lines[Rng.Next(Lines.Length)], new[] { "Yes. I'm your prince.", "What are you, really?", "No." }, i =>
        { switch (i) { case 0: _calm = 180; Say("Princess Blossom: \"I knew you would come!\" She'll be happy with that for a while.", 5); break; case 1: Say("Princess Blossom: \"I'm a princess!\" There's nothing else behind the eyes. You did look.", 5); break; default: _calm = 0; _alone += 45; Say("Princess Blossom: \"Oh.\" She looks round the room, as if for something else to be.", 5); break; } });
    }
    float _calm;

    // ---------------------------------------------------------------- what the toy does

    bool CanOpen(DoorNode d) => _f is 1 or 2 && !d.Locked && d.Data.Code == "" && d.Data.KeyCard == 0 && d.IsElevatorDoor == 0;
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; _calm = Mathf.Max(0, _calm - dt); Lured(dt);
        if (_f < 0) { if ((_quiet += dt) > 20 && (_think -= dt) < 0) { _think = 3; var c = Toys(_body.GlobalPosition); if (c.Count > 0) { Become(0, null); _look[0].Visible = false; _f = 0; Jump(true); } } return; }
        if (_evS >= 0)
        {
            // and going back: it wavers, and folds in on itself down to what it was made of
            _evS = Mathf.Min(1, _evS + dt / 0.8f); float k = Mathf.Lerp(1, 0.13f, _evS * _evS), sq = Mathf.Sin(_evS * 30) * 0.16f * (1 - _evS); _look[_f].Scale = new Vector3(k * (1 + sq), k * (1 - sq), k * (1 + sq)); if (_evS >= 1) _look[_f].Visible = false; return;
        }
        if (_evG >= 0)
        {
            // filling out: off the shelf in one go, bigger all the way, past its size and back, and down with its whole weight
            _evG += dt / _evLen; float u = Mathf.Min(1, _evG), k = Mathf.Lerp(0.15f, 1, EventRoom.Back(Mathf.Clamp(u * 1.12f, 0, 1), 2.4f)), sq = Mathf.Sin(u * 24) * 0.13f * (1 - u); float hop = Mathf.Min(1, u / 0.72f);
            _body.GlobalPosition = _evA.Lerp(_evB, hop) with { Y = Mathf.Lerp(_evA.Y, _evB.Y, hop * hop) + (_evA.Y > _evB.Y + 0.3f ? 0.45f * Mathf.Sin(hop * Mathf.Pi) : 0) }; if (_f == 1) _ph += dt * 3;
            Pose(dt, _f == 3 ? 1.2f * u : 0); _look[_f].Scale = new Vector3(k * (1 - sq), k * (1 + sq), k * (1 - sq)); if (hop >= 1 && !_evDown) { _evDown = true; Player.CameraShake = Mathf.Max(Player.CameraShake, _f == 4 ? 0 : 2.2f); }
            if (u >= 1) { _evG = -1; _look[_f].Scale = Vector3.One; _body.GlobalPosition = _goal = _evB; _cd = 0.5f; } return;
        }
        var at = _body.GlobalPosition; _cd -= dt; var f = Forms[_f];
        // a shot or a crash close by startles the quiet ones
        if (_f is 0 or 4 && _cd <= 0 && NpcHuman.RecentNoises().Any(n => Time.GetTicksMsec() - n.ms < 250 && n.loud > 9 && n.at.DistanceTo(at) < 9)) { Startle(); return; }
        var near = AnnexWorld.Nearest(A, at, 14); _alone = near == null ? _alone + dt : Mathf.Max(0, _alone - dt * 2); if (_calm <= 0 && _alone > (_f == 0 ? 170 : 75)) { _alone = 0; if (Jump(false)) return; }
        switch (_f) { case 0: Wander(dt, ft, f, 2.6f); if (near is { Npc: null } n0 && n0.At.DistanceTo(at) < 4 && (_said -= dt) < 0) { _said = Rnd(14, 26); SayNear(_body, $"Princess Blossom: \"{Lines[Rng.Next(Lines.Length)]}\"", 4); } break; case 4: Wander(dt, ft, f, 5); if ((_said -= dt) < 0) { _said = Rnd(6, 14); Sfx.Play3D(_body, AnnexMesh.AssetPath("squeak137.wav"), 10, 0.7f); } break; case 1: Bear(dt, ft, f); break; case 2: Soldier(dt, ft, f); break; case 3 or Truck: Train(dt, ft); break; }
        foreach (var d in AnnexAble.NearDoors(A, _body.GlobalPosition, 1.6f)) if (!d.Open && CanOpen(d) && d.GlobalPosition.DistanceTo(_body.GlobalPosition) < 1.6f) { d.Open = true; Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg", 14, 1); }
        Pose(dt, _body.GlobalPosition.DistanceTo(at) / Mathf.Max(dt, 0.001f));
    }

    float Go(Vector3 to, float speed, float dt, float ft) { var at = _body.GlobalPosition; var nx = _walk.Advance(A, at, AnnexWorld.Via(this, at, to, new Vector2(0, Z1)), speed * dt, ft); float d = nx.DistanceTo(at); if (d > 0.001f) Face(nx - at, dt); _body.GlobalPosition = nx; return d; }
    void Face(Vector3 dir, float dt) { if (dir.LengthSquared() < 1e-7f) return; float w = Mathf.Atan2(-dir.X, -dir.Z); _yaw = Mathf.LerpAngle(_yaw, w, Mathf.Min(1, dt * 6)); _body.GlobalRotation = new Vector3(0, _yaw, 0); }
    void Wander(float dt, float ft, Form f, float r)
    {
        if ((_think -= dt) < 0 || new Vector2(_goal.X - _body.GlobalPosition.X, _goal.Z - _body.GlobalPosition.Z).Length() < 0.4f) { if (_think < 0) { _think = Rnd(5, 12); var l = L(_body.GlobalPosition); _goal = InsideLocal(l) && l.Z > Z1 ? W(new Vector3(Rnd(-2.2f, 1.6f), 0, Rnd(6.2f, 10.2f))) : _body.GlobalPosition + new Vector3(Rnd(-r, r), 0, Rnd(-r, r)); } else { if (AnnexWorld.Nearest(A, _body.GlobalPosition, 5) is { } p) Face(p.At - _body.GlobalPosition, dt); return; } }
        if (Go(_goal, f.Speed, dt, ft) < 0.0005f && _think > 1.5f) _think = 1.5f;
    }

    AnnexWorld.Prey? Hunt(float far) => AnnexWorld.Nearest(A, _body.GlobalPosition, far, p => p.Npc == null || ScpAttack.NumberOf(p.Npc) == null);
    void Bite(AnnexWorld.Prey p, float inj, string how, DeathKind k = DeathKind.Pounce)
    {
        var at = _body.GlobalPosition; if (p.Npc is { } n) { n.Hurt(inj * 45); n.Fear = 100; if (n.IsDead && Log) GD.Print($"[137] killed {n.DisplayName}"); return; }
        Player.Injuries += inj * Player.Through(0.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, 5); Player.HurtBy(k, at); Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 0.8f); if (Log) GD.Print($"[137] hurt player {Player.Slot} injuries {Player.Injuries:0.0}"); if (Player.Injuries > 4) Player.KillAs(k, at, how);
    }

    void Bear(float dt, float ft, Form f)
    {
        var at = _body.GlobalPosition; var p = Hunt(17); if (p == null) { Wander(dt, ft, f with { Speed = 1.1f }, 9); return; }
        if (_said <= 0) { _said = Rnd(6, 11); Sfx.Play3D(_body, AnnexMesh.AssetPath("roar137.wav"), 26); NpcHuman.Noise(at, 14); } _said -= dt; float d = new Vector2(p.Value.At.X - at.X, p.Value.At.Z - at.Z).Length();
        if (d > 1.55f) { if (_aim < 0) Go(p.Value.At with { Y = AnnexWorld.FeetY(p.Value) }, f.Speed, dt, ft); } else { Face(p.Value.At - at, dt); if (_cd <= 0 && _aim < 0 && AnnexWorld.Clear(A, at + Vector3.Up, p.Value.At + Vector3.Up * 0.3f)) _aim = 0; }
        if (_aim >= 0 && (_aim += dt) > 0.45f) { _aim = -1; _cd = 1.25f; if (d < 1.95f) { Sfx.Play3D(_body, AnnexMesh.AssetPath("bite101.wav"), 12); Bite(p.Value, 1.25f, "\"Subject D-9341 was mauled by a bear. There are no bears at this site. There was a teddy bear nearby, and there was stuffing in the wounds. See SCP-137.\""); } }
    }

    void Soldier(float dt, float ft, Form f)
    {
        var at = _body.GlobalPosition; var eye = at + Vector3.Up * 1.3f; var p = Hunt(20); bool sees = p is { } q && AnnexWorld.Clear(A, eye, q.At + Vector3.Up * 0.3f);
        if (p == null || !sees) { _aim = -1; if (p != null && (_lost += dt) < 25) Go(p.Value.At with { Y = AnnexWorld.FeetY(p.Value) }, f.Speed, dt, ft); else { if (p == null) _lost = 0; Wander(dt, ft, f, 9); } return; }
        _lost = 0; Face(p.Value.At - at, dt); float d = p.Value.At.DistanceTo(at); if (d > 11) Go(p.Value.At with { Y = AnnexWorld.FeetY(p.Value) }, f.Speed, dt, ft); if (_cd > 0) return;
        if (_aim < 0) { _aim = 0; SayNear(_body, "The soldier's arms come up. They don't bend anywhere else.", 3, 12); } if ((_aim += dt) < 0.75f) return; _step += dt; if (_step < 0.13f) return; _step = 0; _shots++;
        Sfx.Play3D(_body, "SFX\\General\\Gunshot.ogg", 30, 0.8f); NpcHuman.Noise(at, 22); float hit = Mathf.Clamp(0.62f - d * 0.03f, 0.15f, 0.6f); if (p.Value.Npc == null && Player.CurrSpeed > 0.02f) hit *= 0.6f; if (Rng.NextDouble() < hit) Bite(p.Value, 0.42f, "\"Subject D-9341 died of gunshot wounds. The rounds recovered were green, and hollow, and had a seam down the middle. See SCP-137.\"", DeathKind.Default);
        if (_shots >= 5) { _shots = 0; _cd = Rnd(1.6f, 2.6f); _aim = -1; }
    }
    int _shots;

    /// <summary>It lines up on somebody it can see, whistles, and goes: straight, until something solid stops it.</summary>
    void Train(float dt, float ft)
    {
        var at = _body.GlobalPosition; if (!_charge)
        {
            var p = Hunt(26); if (p == null || !AnnexWorld.Clear(A, at + Vector3.Up * 0.8f, p.Value.At + Vector3.Up * 0.3f)) { _aim = -1; Wander(dt, ft, Forms[_f] with { Speed = 0.9f }, 7); return; }
            Face(p.Value.At - at, dt); if (_cd > 0) return; if (_aim < 0) { _aim = 0; Sfx.Play3D(_body, AnnexMesh.AssetPath(_f == Truck ? "horn137.wav" : "train137.wav"), 34); NpcHuman.Noise(at, 24); } if ((_aim += dt) < 1.7f) return;
            _charge = true; _aim = 0; _dir = (p.Value.At - at) with { Y = 0 }; _dir = _dir.Normalized(); if (Log) GD.Print("[137] train off"); return;
        }
        _aim += dt; float v = Mathf.Min(Forms[_f].Speed, 1.5f + _aim * 5); var nx = AnnexWorld.Step(A, at, at + _dir * 3, v * dt, 0.5f, 0.45f); Face(_dir, dt * 3); float got = new Vector2(nx.X - at.X, nx.Z - at.Z).Length(); _body.GlobalPosition = nx;
        foreach (var p in AnnexWorld.Living(A).ToList()) { if (p.Npc is { } n && ScpAttack.NumberOf(n) != null) continue; var o = p.At - nx; if (Mathf.Abs(o.Y) < 1.6f && new Vector2(o.X, o.Z).Length() < 1.05f) { Bite(p, 2.2f, $"\"Subject D-9341 was run over by a {(_f == Truck ? "dump truck" : "train")}. The corridor where he was found is 2.4 metres wide. See SCP-137.\"", DeathKind.Default); _charge = false; _cd = 3; Sfx.Play3D(_body, "SFX\\General\\BodyFall.ogg", 18); return; } }
        if (got < v * dt * 0.35f || _aim > 6) { _charge = false; _cd = Rnd(2, 3.4f); _aim = -1; Sfx.Play3D(_body, AnnexMesh.AssetPath("smash115.wav"), 24, 0.8f); NpcHuman.Noise(nx, 18); }
    }

    void Pose(float dt, float v)
    {
        var n = _look[_f]; float w = _t * Mathf.Clamp(v * 3.2f, 0, 9); Node3D? P(string s) => n.FindChild(s, true, false) as Node3D; _ph += dt * Mathf.Clamp(v * 3.4f, 0, 10);
        switch (_f)
        {
            case 0: n.Position = new Vector3(0, 0, 0); n.Rotation = new Vector3(0, 0, Mathf.Sin(_ph) * 0.02f); if (P("Head") is { } h) h.Rotation = new Vector3(0, Mathf.Sin(_t * 0.6f) * 0.25f, Mathf.Sin(_t * 0.9f) * 0.05f); foreach (int s in new[] { -1, 1 }) if (P(s < 0 ? "ArmL" : "ArmR") is { } a) a.Rotation = new Vector3(Mathf.Sin(_ph + s) * 0.25f, 0, s * 0.12f); break;
            case 1: foreach (var (nm, k) in new[] { ("LegFL", 0f), ("LegBR", 0.5f), ("LegFR", Mathf.Pi), ("LegBL", Mathf.Pi + 0.5f) }) if (P(nm) is { } l) l.Rotation = new Vector3(Mathf.Sin(_ph + k) * Mathf.Clamp(v * 0.25f, 0, 0.55f), 0, 0); if (P("Jaw") is { } j) j.Rotation = new Vector3(_aim >= 0 ? 0.6f : 0.12f + 0.08f * Mathf.Sin(_t * 2), 0, 0); if (P("Body") is { } b) b.Rotation = new Vector3(_aim >= 0 ? 0.22f * Mathf.Sin(_aim / 0.45f * Mathf.Pi) : 0, 0, Mathf.Sin(_ph) * 0.02f); break;
            case 2: foreach (int s in new[] { -1, 1 }) if (P(s < 0 ? "LegL" : "LegR") is { } l) l.Rotation = new Vector3(Mathf.Sin(_ph) * s * Mathf.Clamp(v * 0.35f, 0, 0.6f), 0, 0); n.Position = new Vector3(0, 0, _aim > 0.75f ? (float)Rng.NextDouble() * 0.03f : 0); break;
            case 3: for (int i = 0; i < 6; i++) if (P("Wheel" + i) is { } wh) wh.RotateX(-v * dt / 0.33f); n.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_ph * 3)) * 0.012f * Mathf.Min(1, v), 0); break;
            case Truck: foreach (var wh in n.FindChildren("Wheel*", "Node3D", true, false)) ((Node3D)wh).RotateX(-v * dt / 0.24f); n.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_ph * 4)) * 0.009f * Mathf.Min(1, v), 0); break;
            case 4: n.Rotation = new Vector3(0, 0, Mathf.Sin(_ph * 2) * 0.09f); break;
        }
    }
    float _ph;

    public override bool CanBreach => _f is 0 or 4;
    public override bool ForceBreach() { if (!CanBreach) return false; _inner.Open = true; return Jump(false); }
    public override void SaveLive(Dictionary<string, string> into) { var p = _body.GlobalPosition; into["Annex137.s"] = FormattableString.Invariant($"{_f};{_hp:0};{p.X:0.00};{p.Y:0.00};{p.Z:0.00};{(_toy != null ? _toy.Data.Id : -1)};{_calm:0}"); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex137.s", out var s) || s.Split(';') is not { Length: 7 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); int id = (int)N(5);
        if ((int)N(0) == Truck) Scp115.Possess(); Become((int)N(0), id < 0 ? null : Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.Id == id)); _hp = N(1); _body.GlobalPosition = _goal = new Vector3(N(2), N(3), N(4)); _calm = N(6);
    }
    public override string Describe() => $"form {(_f < 0 ? "none" : Forms[_f].Model)} hp {_hp:0} at {L(_body.GlobalPosition):0.0} alone {_alone:0} aim {_aim:0.0} charge {_charge} toys {Toys(_body.GlobalPosition).Count} injuries {Player.Injuries:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 137 {arg}: {s}"); _tst++; int k = arg switch { "bear" => 1, "soldier" => 2, "train" => 3, "duck" => 4, "truck" => Truck, _ => -1 };
        if (k > 0) { if (_tst == 1) { Player.Teleport(W(new Vector3(-2.5f, 0.7f, 6f)), Mathf.DegToRad(RootYawDeg + 180)); Drop(_body.GlobalPosition, false); if (k == Truck) { Scp115.Possess(); P($"truck free {Scp115.FreeAt != null}"); } Become(k, null); _body.GlobalPosition = W(new Vector3(1.5f, 0, 10.5f)); } if (_tst % 3 == 0) P(Describe() + $" kill {Player.KillTimer:0}"); return; }
        switch (arg)
        {
            case "give": case "drop":
                if (_tst == 1) { PlayerController.GodMode = true; Player.Teleport(W(L(_body.GlobalPosition) + new Vector3(0, 0.7f, -1.7f)), Mathf.DegToRad(RootYawDeg + 180)); foreach (var tn in new[] { "toybear137", "toyduck137" }) Inv.PickItem(Facility.Items.First(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == tn)); }
                if (_tst is 4 or 12) { var it = Inv.Slots.First(s => s != null && FormOf(s.Data.TempName) >= 0)!; if (arg == "drop") { if (_body.GlobalPosition.DistanceTo(Player.GlobalPosition) > 4) Player.Teleport(_body.GlobalPosition + Vector3.Up * 0.7f + (_body.GlobalBasis * Vector3.Forward) * 2, 0); Inv.DropItem(it); P($"dropped {it.Data.TempName}"); } else P($"{A.UseAt(it, _body.GlobalPosition)} (with {it.Data.TempName})"); }
                if (_tst is 3 or 5 or 7 or 11 or 13 or 15 or 25) P(Describe() + $" toys held {Inv.Slots.Count(s => s != null && FormOf(s.Data.TempName) >= 0)}"); break;
            case "talk": if (_tst == 1) Player.Teleport(W(L(_body.GlobalPosition) + new Vector3(0, 0.7f, -1.7f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) P(A.PressAt(_body.GlobalPosition)); if (_tst == 5) P(Describe()); break;
            case "alone": if (_tst == 1) { PlayerController.GodMode = true; Player.Teleport(W(new Vector3(0, 0.7f, -16f)), 0); _alone = 165; } if (_tst % 5 == 0) P(Describe()); break;
            case "kill": if (_tst == 1) PlayerController.GodMode = true; if (_tst % 4 == 0) { P(Describe()); _hit.Shot(500); P("shot: " + Describe()); } break;
            case "carry": if (_tst == 1) { PlayerController.GodMode = true; foreach (var it in Facility.Items.ToList()) if (GodotObject.IsInstanceValid(it) && FormOf(it.Data.TempName) >= 0 && it.Data.TempName != "toybear137") AnnexVoid.RemoveItem(A, it); Inv.PickItem(Facility.Items.First(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "toybear137")); Player.Teleport(W(new Vector3(0, 0.7f, -3f)), 0); } if (_tst == 3) { P($"has {Inv.Slots.Any(s => s?.Data.TempName == "toybear137")}"); Startle(); } if (_tst is 5 or 12) P(Describe() + $" has {Inv.Slots.Any(s => s?.Data.TempName == "toybear137")}"); break;
            case "npc": if (_tst == 1) { PlayerController.GodMode = true; Player.Teleport(W(new Vector3(0, 0.7f, 1.2f)), 0); _tn = Human(NpcHuman.Kind.Clerk, new Vector3(-1, 0, 7), 0, "Dr. Test"); _tn.State = 99; Become(1, null); } if (_tst % 4 == 0) P(Describe() + $" dead {_tn!.IsDead}"); break;
        }
    }

    const string DocText = @"Item #: SCP-137

Object Class: Euclid

Special Containment Procedures: SCP-137 is kept in a locked room with a hairbrush, and with pictures of a country meadow, which keep it calm. It has three meals a day.

Under no circumstances may any toy come within 500 metres of SCP-137.

Description: SCP-137 is something that can get into a toy. The toy then becomes the thing it stands for: its size, its shape, its strength. A teddy bear becomes a bear, and behaves like one. It can't do this with other objects. It has been seen to reach a toy 250 metres away.

It is always what a CHILD would take the toy for. A toy soldier is a violent man with a gun that never runs dry.

It doesn't learn, and it doesn't remember. It does not seem to know what it is.

It was found after a number of deaths near children, which had nothing in common but the nursery. It was at the time a gorilla.

At present it lives in a princess doll.

INTERVIEW 137-1
Dr. Mann: Good day.
SCP-137: Hello! I'm Princess Blossom. Are you my prince?
Dr. Mann: No. Now, can you tell me what you are?
SCP-137: I'm a princess! I'm the prettiest princess in the whole world!
Dr. Mann: Where did you come from?
SCP-137: I live in a castle. Are you my prince?";

    const string Experiments = @"EXPERIMENT LOG 137 (summary)

TEDDY BEAR: bear. Mauled two. When shot it was a teddy bear with holes in it, and SCP-137 was somewhere else.

PLASTIC SOLDIER, green: one soldier, green. Shoots at anything. Joined at the feet? No, thank God.

TOY TRAIN: goes in a straight line. Get out of the straight line.

RUBBER DUCK: a very large rubber duck. Best afternoon I've had here.

IF IT GETS OUT OF THE DOLL: it goes to the nearest toy, more or less. Break that one and it goes to the next. When there are no more toys, there is no more SCP-137, until somebody brings one.

    So WHO keeps the confiscation bin right outside its door?

    (It was convenient. - R.)

ALSO: do not shout near it, do not fire guns near it, do not leave it by itself for longer than about three minutes. It gets bored of being a princess. I would too.";
}
