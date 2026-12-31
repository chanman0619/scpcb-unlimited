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
/// SCP-124 "Fertile Soil" (Unknown Author). User-approved card 2026-12-22. LCZ Level 3: a stone pit of soil under a tarp, the one
/// metre line, seed packets, two hedges that grew themselves into shapes. Pull the tarp off and plant what you carry: seeds give
/// healing food, other things come up as the best they can be, a sweet comes up as a small friendly figure, SCP items come up
/// wrong, and a body climbs out. Left open, flies get in. The article's human test is not used.
/// </summary>
public sealed class Scp124 : AnnexModule
{
    public override string Number => "124";
    public override string Title => "Fertile Soil";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;

    const float H = 3.2f, Rim = 0.52f, Soil = 0.44f, PL = 4.2f, PW = 2.1f, FlyAt = 200;
    static readonly Vector3 Pit = new(0, 0, 7f);
    protected override bool GuardKeepsOff(Vector3 l) => Mathf.Abs(l.X - Pit.X) < 2.9f && Mathf.Abs(l.Z - Pit.Z) < 1.9f;   // no biological matter within a metre of the soil
    static readonly Vector3[] Spots = { new(-1.5f, Soil, -0.5f), new(-0.5f, Soil, -0.5f), new(0.5f, Soil, -0.5f), new(1.5f, Soil, -0.5f), new(-1.5f, Soil, 0.5f), new(-0.5f, Soil, 0.5f), new(0.5f, Soil, 0.5f), new(1.5f, Soil, 0.5f) };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Plant { public int Spot; public string Name = "", Temp = ""; public float T, Dur; public Node3D? N; public bool Ripe; public int Left; }
    readonly List<Plant> _plants = new();
    bool _tarp = true, _candy, _flySaid; float _openT, _candyBob; int _candyOwner = -1;
    Node3D _tarpOn = null!, _tarpOff = null!, _flies = null!; Node3D? _pal; Vector3 _palAt;
    // what hunts: the giant fly, the giant snail
    sealed class Beast { public string Kind = ""; public Node3D N = null!; public Vector3 P, Goal; public float Hp, Bite, Wait, Beat; public readonly AnnexWorld.Walker Walk = new() { Door = d => d.Open }; public ScpBody Body = null!; public AudioStreamPlayer3D? Buzz; }
    readonly List<Beast> _beasts = new();
    NpcHuman? _buried; float _buriedT;

    public override (Vector3 eye, Vector3 at) Photo => (Pit + new Vector3(-1.5f, 0.5f, -3.0f), Pit + new Vector3(0.1f, 0.4f, 0));
    public override float? PhotoFov => 46;

    public static void RegisterItems()
    {
        float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("Tomato Seeds", "seeds124", "annexgen:seeds124", "annexgen:icon:seeds124", "", S).Snd(0);
        ItemTemplates.Register("Watermelon Seeds", "seeds124", "annexgen:seedsb124", "annexgen:icon:seedsb124", "", S).Snd(0);
        ItemTemplates.Register("Perfect Tomato", "fruit124", "annexgen:tomato124", "annexgen:icon:tomato124", "", S).Snd(0);
        ItemTemplates.Register("Watermelon Slice", "fruit124", "annexgen:melonslice124", "annexgen:icon:melonslice124", "", S).Snd(0);
        ItemTemplates.Register("Hard Candy", "candy124", "annexgen:candy124", "annexgen:icon:candy124", "", S).Snd(1);
        ItemTemplates.Register("Bag of SCP-124 Soil", "soil124", "annexgen:soilbag124", "annexgen:icon:soilbag124", "", S).Snd(0);
    }

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.96f, 0.9f), 1.2f, 9);
        Kit.Light(new Vector3(-1.8f, H - 0.15f, 7f), new Color(1f, 0.93f, 0.8f), 1.3f, 9);
        Kit.Light(new Vector3(1.8f, H - 0.15f, 7f), new Color(1f, 0.93f, 0.8f), 1.3f, 9);
        // the pit: a stone surround standing out of the floor, soil to just under its lip
        Model("pit124", Pit, 0);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Collider(Pit + new Vector3(0, Rim / 2, s * (PW / 2 + 0.12f)), new Vector3(PL + 0.48f, Rim, 0.24f));
            Kit.Collider(Pit + new Vector3(s * (PL / 2 + 0.12f), Rim / 2, 0), new Vector3(0.24f, Rim, PW));
        }
        Kit.Collider(Pit + new Vector3(0, Soil / 2 - 0.02f, 0), new Vector3(PL, Soil, PW));
        _tarpOn = Model("tarp124", Pit, 0); _tarpOff = Model("tarpfold124", Pit + new Vector3(2.75f, 0, 1.6f), 14);
        // the one metre line
        var yel = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.9f);
        foreach (int s in new[] { -1, 1 }) { Kit.Box(Pit + new Vector3(0, 0.006f, s * (PW / 2 + 1.24f)), new Vector3(PL + 2.48f, 0.012f, 0.08f), yel, 1f, false); Kit.Box(Pit + new Vector3(s * (PL / 2 + 1.24f), 0.006f, 0), new Vector3(0.08f, 0.012f, PW + 2.4f), yel, 1f, false); }
        ClickBox(Pit + new Vector3(0, 0.5f, 0), new Vector3(PL / 2 + 0.2f, 0.14f, PW / 2 + 0.2f), 2.3f, UsePit).Takes(i => { if (_tarp || !Grows(i)) return false; Sow(i, LookSpot()); return true; });
        Click(Pit + new Vector3(0, 0.6f, -PW / 2 - 0.1f), 3f, Bury, () => Body() != null && !_tarp);

        WallMount(Kit.Plate("NO BIOLOGICAL MATTER\nWITHIN 1 METRE", new Vector3(0, 2.2f, Depth - 0.004f), 180, 1.1f, AnnexPlates.Style.Danger), "124 line sign");
        WallMount(Kit.Plate("KEEP COVERED", new Vector3(2.4f, 1.9f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "124 cover sign");
        Model("hedgedolphin124", new Vector3(-hw + 0.75f, 0, 9.9f), -30, true); Model("hedgeskull124", new Vector3(hw - 0.75f, 0, 9.9f), 30, true);
        Model("pottingbench124", new Vector3(-hw + 0.38f, 0, 3.6f), -90, true);
        float bx = -hw + 0.4f;
        Item("Tomato Seeds", "seeds124", new Vector3(bx, 0.9f, 3.0f)); Item("Tomato Seeds", "seeds124", new Vector3(bx + 0.02f, 0.9f, 3.18f)); Item("Watermelon Seeds", "seeds124", new Vector3(bx - 0.03f, 0.9f, 3.38f));
        Item("Hard Candy", "candy124", new Vector3(bx, 0.9f, 3.85f));
        Item("9V Battery", "bat", new Vector3(bx + 0.02f, 0.92f, 4.1f));
        Model("desk", new Vector3(3.1f, 0, 1.0f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.1f, 0, 1.85f), 0, 1f, true);
        Doc("Document SCP-124", DocText, new Vector3(2.8f, 0.79f, 1.1f));
        Doc("Document 124-1: Items Grown", GrownLog, new Vector3(3.35f, 0.79f, 1.12f));
        Model("shelf109", new Vector3(hw - 0.24f, 0, 4.2f), 90, true);
        Human(NpcHuman.Kind.Guard, new Vector3(-2.6f, 0, 1.4f), 90, "Agent Moreau").PostIn(this);

        _flies = new Node3D { Name = "Flies124", Position = Pit + new Vector3(0, 0.9f, 0), Visible = false }; Root.AddChild(_flies);
        for (int i = 0; i < 9; i++) AnnexMesh.Ball(_flies, new Vector3(Rnd(-1.5f, 1.5f), Rnd(-0.2f, 0.4f), Rnd(-0.7f, 0.7f)), 0.006f, AnnexModels12.Dark);
        Show();
    }

    void Show() { _tarpOn.Visible = _tarp; _tarpOff.Visible = !_tarp; }

    // ---------------------------------------------------------------- the pit

    void UsePit()
    {
        var held = Inv.SelectedItem;
        if (_tarp)
        {
            _tarp = false; _openT = 0; _flySaid = false; Show();
            Sound(AnnexMesh.AssetPath("tarp124.wav"), Pit + Vector3.Up * 0.5f, 7, 0.8f);
            Say("You tear the tarp off its eyelets. It won't go back on. The soil underneath is black, warm, and smells of rain.", 5);
            return;
        }
        // something ripe where you're looking
        var look = LookSpot();
        if (_plants.Find(p => p.Ripe && p.Spot == look) is { } ripe) { Pick(ripe); return; }
        if (held != null) { Sow(held, look); return; }
        if (_plants.Count == 0)
        {
            if (Player.Crouch) { Dig(); return; }
            Say("Black soil, waiting. (Take something in your hand to plant it, or crouch to fill a sample bag.)", 4); return;
        }
        Say(Player.Crouch ? "Not while something's growing in it." : "Something is still growing.", 3);
    }

    int LookSpot()
    {
        var o = CamLocal - Pit; var d = Root.GlobalBasis.Inverse() * -Player.Camera.GlobalBasis.Z;
        if (d.Y > -0.02f) d.Y = -0.02f;
        var at = o + d * ((Soil - o.Y) / d.Y);
        return Enumerable.Range(0, Spots.Length).OrderBy(i => new Vector2(Spots[i].X - at.X, Spots[i].Z - at.Z).LengthSquared()).First();
    }

    void Dig()
    {
        int slot = Inv.FreeSlot(); if (slot < 0) { Say("You cannot carry any more items.", 3); return; }
        var b = ToBlitz(Player.GlobalPosition); Inv.PutInSlot(Facility.SpawnItem("Bag of SCP-124 Soil", "soil124", b.X, b.Y, b.Z), slot);
        Say("You fill a sample bag. No insect will come near it.", 4);
    }

    /// <summary>What a planted thing comes up as (null: nothing takes).</summary>
    static (string name, string temp)? Best(string name, string temp) => temp switch
    {
        "bat" => ("18V Battery", "18vbat"),
        "firstaid" => ("Small First Aid Kit", "finefirstaid"),
        "firstaid2" => ("Small First Aid Kit", "finefirstaid"),
        "eyedrops" => ("Eyedrops", "fineeyedrops"),
        "vest" => ("Heavy Ballistic Vest", "finevest"),
        "gasmask" => ("Gas Mask", "supergasmask"),
        "syringe" => ("Syringe", "finesyringe"),
        "cupcake066" or "sandwich119" or "ration081" or "cereal093" or "apple026" or "lettuce111" or "rot119" => ("Perfect Tomato", "fruit124"),
        _ => null,
    };

    static bool Grows(ItemNode i) => i.Data.TempName is "scp075" or "candy124" or "seeds124" or "egg111" || Best(i.Data.Template.Name, i.Data.TempName) is { } b && ItemTemplates.Find(b.name, b.temp) != null;

    void Sow(ItemNode it, int spot)
    {
        Inv.SelectedItem = null;
        if (_plants.Exists(p => p.Spot == spot))
        {
            var free = Enumerable.Range(0, Spots.Length).Where(i => !_plants.Exists(p => p.Spot == i)).ToList();
            if (free.Count == 0) { Say("There's no room left in the pit.", 3); return; }
            spot = free.OrderBy(i => Spots[i].DistanceTo(Spots[spot])).First();
        }
        string t = it.Data.TempName, n = it.Data.Template.Name;
        bool odd = t is "scp075" or "candy124" or "seeds124" or "egg111";
        if (t == "scp500") { Say("You can't bring yourself to bury it.", 3); return; }
        if (!odd && (Best(n, t) is not { } b || ItemTemplates.Find(b.name, b.temp) == null)) { Say("You press it into the soil and wait. Nothing. It isn't something that could ever have been better.", 5); return; }
        Inv.RemoveItem(it);
        var p2 = new Plant { Spot = spot, Name = n, Temp = t, Dur = t == "seeds124" ? 14 : t == "scp075" ? 20 : t == "candy124" ? 16 : 22 };
        _plants.Add(p2); Make(p2);
        Sound(AnnexMesh.AssetPath("dig124.wav"), Pit + Spots[spot], 5, 0.7f);
        Say($"You push the {n} into the soil. It closes over by itself.", 4);
        if (Log) GD.Print($"[124] planted {n} ({t}) at {spot}");
    }

    void Make(Plant p)
    {
        p.N?.QueueFree();
        string m = p.Temp switch { "seeds124" => p.Name.StartsWith("Tomato") ? "tomatoplant124" : "melon124", "candy124" => "candyfigure124", _ => "sprout124" };
        p.N = Model(m, Pit + Spots[p.Spot], p.Spot * 47);
        p.N.Scale = Vector3.One * 0.02f;
        AnnexRoomSync.Spawned.Add(p.N);
        if (p.Ripe) p.N.Scale = Vector3.One;
    }

    void Remove(Plant p) { _plants.Remove(p); if (p.N != null) { AnnexRoomSync.Spawned.Remove(p.N); p.N.QueueFree(); } }

    void Pick(Plant p)
    {
        var (name, temp) = p.Temp == "seeds124" ? (p.Name.StartsWith("Tomato") ? "Perfect Tomato" : "Watermelon Slice", "fruit124") : Best(p.Name, p.Temp) ?? ("Perfect Tomato", "fruit124");
        int slot = Inv.FreeSlot(); if (slot < 0) { Say("You cannot carry any more items.", 3); return; }
        var b = ToBlitz(Player.GlobalPosition); var it = Facility.SpawnItem(name, temp, b.X, b.Y, b.Z);
        Inv.PutInSlot(it, slot); Inv.PlayPickSound(it);
        if (--p.Left <= 0) Remove(p); else ShowFruit(p);
        Say(p.Temp == "seeds124" ? $"You pick a {name.ToLowerInvariant()}." : $"You pull it up by the stem. It's a {name}, and it's flawless.", 4);
        if (Log) GD.Print($"[124] picked {name}, {p.Left} left");
    }

    static void ShowFruit(Plant p) { if (p.N == null) return; for (int i = 0; i < 6; i++) if (p.N.FindChild("Fruit" + i, true, false) is Node3D f) f.Visible = p.Ripe && i < p.Left; }

    void Ripen(Plant p)
    {
        p.Ripe = true; p.Left = p.Temp == "seeds124" ? 3 : 1; ShowFruit(p);
        var at = W(Pit + Spots[p.Spot]);
        switch (p.Temp)
        {
            case "seeds124": SayNear(at, p.Name.StartsWith("Tomato") ? "In less time than it takes to read the packet there's a plant, and the tomatoes on it are ripe." : "The melon stops swelling. It's the size of a car tyre.", 5); break;
            case "candy124": Remove(p); _candy = true; _candyOwner = Players.Nearest(at)?.Slot ?? 0; _palAt = W(Pit + Spots[p.Spot]); MakePal(); SayNear(at, "A little man of boiled sweets climbs out of the soil, dusts itself off, and looks up at you.", 6); Player.Sanity = 0; break;
            case "scp075": Remove(p); Loose("snail", at); SayNear(at, "The soil heaves. A shell the size of a boulder comes up out of it, and then two stalks turn to look at you.", 6); break;
            case "egg111": Remove(p); if (A.Modules.OfType<Scp111>().FirstOrDefault() is { } m111 && Players.Nearest(at) is { } np) m111.HatchFor(np, Rand(0, 4), 0.9f); SayNear(at, "A full-grown dragon-snail shoulders its way up through the soil, looks round, and decides that you will do.", 5); break;
            default: SayNear(at, "Something is hanging from the stem, whole, new, and better than what you planted.", 5); break;
        }
        if (Log) GD.Print($"[124] {p.Name} is ready");
    }

    // ---------------------------------------------------------------- the dead

    NpcHuman? Body() => NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h.IsDead && !h.Vanished && h.Visible && (L(h.GlobalPosition) - Pit) is var d && Mathf.Abs(d.X) < PL / 2 + 2.4f && Mathf.Abs(d.Z) < PW / 2 + 2.4f && Mathf.Abs(d.Y) < 2)
        .OrderBy(h => h.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();

    void Bury()
    {
        if (Body() is not { } h || _buried != null) return;
        h.GlobalPosition = W(Pit + new Vector3(0, Soil + 0.5f, 0));
        _buried = h; _buriedT = 0;
        Sound(AnnexMesh.AssetPath("dig124.wav"), Pit + Vector3.Up * 0.5f, 6, 0.9f);
        Say("You roll the body over the edge. The soil draws it down at once, as if it had been waiting.", 5);
        if (Log) GD.Print($"[124] buried {h.Name}");
    }

    void Rise(float dt)
    {
        if (_buried == null) return;
        if (!GodotObject.IsInstanceValid(_buried)) { _buried = null; return; }
        float was = _buriedT; _buriedT += dt;
        _buried.BodyHidden = _buriedT > 1.5f; if (_buriedT > 1.5f) _buried.Visible = false;
        if (was < 7 && _buriedT >= 7) SayNear(W(Pit), "The soil is moving.", 3, 8);
        if (_buriedT < 11) return;
        var z = new NpcZombie { Name = "SCP-124-1", Player = Players.Nearest(W(Pit)) ?? Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable, Tint = new Color(0.62f, 0.55f, 0.45f), Stoop = 1f, State = 1, Body = RisenBody.LookOf(_buried, "soil") };   // the one that was put in
        _buried.Vanish(); _buried = null;
        A.Facility.AddChild(z); z.HP = 260; z.Speed = 0.013f; z.GlobalPosition = W(Pit + new Vector3(0, Soil + 0.75f, -PW / 2 - 0.7f)); z.Yaw = RootYawDeg; z.State = 1; z.State2 = 70 * 20; z.ApplyTint();
        Sound(AnnexMesh.AssetPath("dig124.wav"), Pit + Vector3.Up * 0.5f, 10, 1f);
        SayNear(W(Pit), "A hand comes over the rim, and what climbs out after it is taller than the one you put in.", 6, 8);
        if (Log) GD.Print("[124] the body climbs out");
    }

    // ---------------------------------------------------------------- the candy figure

    void MakePal()
    {
        if (_pal != null && GodotObject.IsInstanceValid(_pal)) { AnnexRoomSync.Spawned.Remove(_pal); _pal.QueueFree(); }
        _pal = new Node3D { Name = "CandyFigure124" }; A.AddChild(_pal);
        if (AnnexModels.Make("candyfigure124") is { } m) _pal.AddChild(m);
        _pal.GlobalPosition = _palAt; AnnexRoomSync.Spawned.Add(_pal);
    }
    readonly AnnexWorld.Walker _palWalk = new() { Door = d => d.Open };
    void Pal(float ft)
    {
        if (!_candy || _pal == null || !GodotObject.IsInstanceValid(_pal)) return;
        var o = Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && p.Slot == _candyOwner); if (o == null || o.KillTimer < 0) return;
        float d = new Vector2(o.GlobalPosition.X - _palAt.X, o.GlobalPosition.Z - _palAt.Z).Length();
        if (d > 25 || Mathf.Abs(o.GlobalPosition.Y - _palAt.Y) > 6) { _palAt = o.GlobalPosition + o.GlobalBasis.Z * 1.2f; _palAt.Y = AnnexWorld.Floor(A, _palAt); d = 1.2f; }   // it always turns up again
        var was = _palAt;
        if (d > 1.6f) { var n = _palWalk.Advance(A, _palAt, o.GlobalPosition, Mathf.Min(3.4f, 0.8f + d * 0.6f) * ft / 70f, ft); _palAt = new Vector3(n.X, AnnexWorld.Floor(A, n + Vector3.Up * 0.3f), n.Z); }
        var mv = _palAt - was; mv.Y = 0;
        bool moving = mv.LengthSquared() > 1e-7f; if (moving) _candyBob += ft * 0.28f;
        var face = moving ? mv : o.GlobalPosition - _palAt;
        _pal.GlobalPosition = _palAt + Vector3.Up * (moving ? Mathf.Abs(Mathf.Sin(_candyBob)) * 0.05f : 0);
        _pal.Rotation = new Vector3(0, Mathf.LerpAngle(_pal.Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 0.15f), moving ? Mathf.Sin(_candyBob) * 0.12f : 0);
        if (moving && Mathf.Sin(_candyBob) * Mathf.Sin(_candyBob - ft * 0.28f) < 0) Sfx.Play3D(_pal, $"SFX\\Interact\\PickItem1.ogg", 2.5f, 0.15f);
    }

    // ---------------------------------------------------------------- what flies and crawls

    Beast Loose(string kind, Vector3 at)
    {
        var n = new Node3D { Name = kind + "124" }; A.AddChild(n);
        if (AnnexModels.Make(kind == "fly" ? "fly124" : "snail075") is { } m) { m.Scale = Vector3.One * (kind == "fly" ? 1 : 9); n.AddChild(m); }
        n.GlobalPosition = at;
        var b = new Beast { Kind = kind, N = n, P = at, Goal = at, Hp = kind == "fly" ? 120 : 600 };
        b.Body = ScpBody.Make(n, "124", kind == "fly" ? 0.7f : 1.1f, kind == "fly" ? 0.4f : 0.6f); b.Body.IsAlive = () => b.Hp > 0;
        b.Body.OnShot = dmg => Wound(b, dmg);
        var th = NpcHuman.AddThreat(n, true, b.Body, () => b.Hp > 0); th.Label = "124"; th.Nav = true;
        if (kind == "fly")
        {
            var s = Sfx.Get(AnnexMesh.AssetPath("fly124.wav"));
            if (s is AudioStreamWav w) { w = (AudioStreamWav)w.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); b.Buzz = new AudioStreamPlayer3D { Stream = w, MaxDistance = 16, UnitSize = 3, Autoplay = true }; n.AddChild(b.Buzz); }
        }
        AnnexRoomSync.Spawned.Add(n); _beasts.Add(b);
        if (Log) GD.Print($"[124] {kind} loose");
        return b;
    }

    void Wound(Beast b, float dmg)
    {
        if (b.Hp <= 0) return;
        b.Hp -= dmg; b.Wait = Mathf.Max(b.Wait, 0.4f);
        if (b.Hp > 0) return;
        SayNear(b.P, b.Kind == "fly" ? "The fly drops out of the air, kicks twice, and stops." : "The great snail draws into its shell and dries up like a sponge.", 5);
        if (Log) GD.Print($"[124] {b.Kind} dead");
        End(b);
    }
    void End(Beast b) { _beasts.Remove(b); AnnexRoomSync.Spawned.Remove(b.N); if (GodotObject.IsInstanceValid(b.N)) b.N.QueueFree(); }

    static bool HasSoil(PlayerController p) => p.Inv?.Slots.Any(s => s?.Data.TempName == "soil124") == true;

    void Hunt(Beast b, float ft)
    {
        float dt = ft / 70f; bool fly = b.Kind == "fly";
        b.Bite -= dt; b.Beat += dt;
        if (fly) { foreach (var nm in new[] { "WingL", "WingR" }) if (b.N.FindChild(nm, true, false) is Node3D w) w.RotationDegrees = new Vector3(0, 0, (nm == "WingL" ? 1 : -1) * (15 + 40 * Mathf.Sin(b.Beat * 90))); }
        if ((b.Wait -= dt) > 0) return;
        // the soil keeps insects off whoever carries it
        var prey = AnnexWorld.Nearest(A, b.P, fly ? 30 : 16, p => !(fly && p.Npc == null && HasSoil(Player)) && (p.Npc == null || ScpAttack.NumberOf(p.Npc) == null));
        Vector3 goal = prey?.At ?? b.Goal;
        if (prey == null && b.P.DistanceTo(b.Goal) < 1.5f && Facility.Waypoints.Count > 0)
        {
            var q = Facility.Waypoints[Rng.Next(Facility.Waypoints.Count)]; var g = new Vector3(q.X * K, q.Y * K, -q.Z * K);
            if (g.DistanceTo(b.P) < 45 && Mathf.Abs(g.Y - b.P.Y) < 2) b.Goal = g;
        }
        var repel = fly ? Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && HasSoil(p) && p.GlobalPosition.DistanceTo(b.P) < 4) : null;
        if (repel != null) goal = b.P + (b.P - repel.GlobalPosition).Normalized() * 3;
        float d = prey is { } pr ? new Vector2(pr.At.X - b.P.X, pr.At.Z - b.P.Z).Length() : 99;
        var was = b.P;
        if (d > (fly ? 0.7f : 1.0f) || repel != null)
        {
            var n = b.Walk.Advance(A, b.P, goal, (fly ? 2.9f : 0.55f) * dt, ft);
            b.P = new Vector3(n.X, AnnexWorld.Floor(A, n + Vector3.Up * 0.3f), n.Z);
        }
        else if (b.Bite <= 0 && prey is { } v)
        {
            b.Bite = fly ? 1.8f : 2.5f; b.Wait = fly ? 0.5f : 0;
            Sfx.Play3D(b.N, AnnexMesh.AssetPath("bite101.wav"), 8, 0.7f);
            if (v.Npc is { } h) h.Hurt(fly ? 30 : 45);
            else
            {
                Player.Injuries += (fly ? 0.35f : 0.6f) * Player.Through(0.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
                Say(fly ? "It lands on you with all six feet. Its mouth is wet." : "The snail's foot rolls over yours like a millstone.", 3);
                if (Player.Injuries > 4) Player.KillAs(DeathKind.Pounce, b.P, fly ? "Subject D-9341: killed by a common house fly, body length 90 centimetres. Whoever left SCP-124 uncovered is to report to Dr. Church." : "Subject D-9341: crushed by a snail.");
            }
        }
        var mv = b.P - was; mv.Y = 0; var face = mv.LengthSquared() > 1e-7f ? mv : prey is { } pp ? pp.At - b.P : Vector3.Zero;
        if (face.LengthSquared() > 1e-7f) b.N.Rotation = new Vector3(0, Mathf.LerpAngle(b.N.Rotation.Y, Mathf.Atan2(-face.X, -face.Z), 0.12f * ft), 0);
        b.N.GlobalPosition = b.P + Vector3.Up * (fly ? 1.05f + 0.12f * Mathf.Sin(b.Beat * 3.1f) : 0);
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { if (_tarp) { _tarp = false; Show(); _tarpOff.Visible = false; } return; }
        float dt = ft / 70f;
        foreach (var p in _plants.ToList())
        {
            if (p.Ripe) continue;
            p.T += dt; float k = Mathf.Clamp(p.T / p.Dur, 0.02f, 1);
            if (p.N != null) p.N.Scale = Vector3.One * (0.05f + 0.95f * k * k * (3 - 2 * k));
            if (p.T >= p.Dur) Ripen(p);
        }
        // uncovered: flies
        if (!_tarp && _plants.Count == 0 && _buried == null) _openT += dt; else if (_tarp) _openT = 0;
        bool buzz = _openT > FlyAt * 0.55f;
        if (_flies.Visible != buzz) _flies.Visible = buzz;
        if (buzz)
        {
            _flies.Rotation = new Vector3(0, _openT * 0.8f, 0);
            if (!_flySaid) { _flySaid = true; SayNear(W(Pit), "There are flies over the pit. One of them settles on the soil.", 5, 9); }
            if (_openT > FlyAt)
            {
                _openT = -400; if (_beasts.All(b => b.Kind != "fly")) { Loose("fly", W(Pit + new Vector3(0, Soil, 0))); SayNear(W(Pit), "A larva the length of an arm turns over in the soil and splits. What comes out unfolds its wings.", 6, 10); }
            }
        }
        Rise(dt);
        Pal(ft);
        foreach (var b in _beasts.ToList()) Hunt(b, ft);
    }

    public override IEnumerable<Vector3>? CoastBodies => _beasts.Count > 0 || _candy ? _beasts.Select(b => b.P).Concat(_candy ? new[] { _palAt } : Array.Empty<Vector3>()) : null;

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "fruit124":
                Inv.RemoveItem(item); Player.Injuries = Mathf.Max(0, Player.Injuries - 0.8f); Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - 20); Player.Stamina = 100;
                Say("It tastes the way they do in memory. You feel stronger straight away.", 4); return true;
            case "seeds124": Inv.SelectedItem = item; Say("A paper packet of seeds. They need soil.", 3); return true;
            case "candy124": Inv.RemoveItem(item); Player.Stamina = Mathf.Min(100, Player.Stamina + 20); Say("Butterscotch.", 3); return true;
            case "soil124":
                Inv.SelectedItem = null;
                Say("A bag of black soil. Insects won't come near you while you carry it.", 4); return true;
            case "desiccant075" when _beasts.Find(b => b.Kind == "snail" && b.P.DistanceTo(Player.GlobalPosition) < 3.5f) is { } s:
                Inv.RemoveItem(item); Wound(s, 9999); return true;
        }
        return false;
    }

    static string Enc(string s) => Uri.EscapeDataString(s);
    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex124.s"] = FormattableString.Invariant($"{(_tarp ? 1 : 0)};{_openT};{(_candy ? 1 : 0)};{_candyOwner};{_palAt.X};{_palAt.Y};{_palAt.Z}");
        into["Annex124.p"] = string.Join("|", _plants.Select(p => FormattableString.Invariant($"{p.Spot};{Enc(p.Name)};{p.Temp};{p.T};{p.Dur};{(p.Ripe ? 1 : 0)};{p.Left}")));
        into["Annex124.b"] = string.Join("|", _beasts.Select(b => FormattableString.Invariant($"{b.Kind};{b.P.X};{b.P.Y};{b.P.Z};{b.Hp}")));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        static float N(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (from.TryGetValue("Annex124.s", out var a) && a.Split(';') is { Length: 7 } f)
        { _tarp = f[0] == "1"; _openT = N(f[1]); _candy = f[2] == "1"; _candyOwner = int.Parse(f[3]); _palAt = new Vector3(N(f[4]), N(f[5]), N(f[6])); Show(); if (_candy) MakePal(); }
        if (from.TryGetValue("Annex124.p", out var ps))
        {
            foreach (var p in _plants.ToList()) Remove(p);
            foreach (var one in ps.Split('|', StringSplitOptions.RemoveEmptyEntries))
            { var g = one.Split(';'); var p = new Plant { Spot = int.Parse(g[0]), Name = Uri.UnescapeDataString(g[1]), Temp = g[2], T = N(g[3]), Dur = N(g[4]), Ripe = g[5] == "1", Left = int.Parse(g[6]) }; _plants.Add(p); Make(p); if (p.Ripe) ShowFruit(p); }
        }
        if (from.TryGetValue("Annex124.b", out var bs))
        {
            foreach (var b in _beasts.ToList()) End(b);
            foreach (var one in bs.Split('|', StringSplitOptions.RemoveEmptyEntries)) { var g = one.Split(';'); Loose(g[0], new Vector3(N(g[1]), N(g[2]), N(g[3]))).Hp = N(g[4]); }
        }
    }
    public override string Describe() => $"tarp {_tarp} open {_openT:0} plants {string.Join(",", _plants.Select(p => $"{p.Temp}{(p.Ripe ? "!" : $" {p.T:0}/{p.Dur:0}")}"))} candy {_candy} beasts {string.Join(",", _beasts.Select(b => $"{b.Kind} hp{b.Hp:0} {L(b.P):0.0}"))}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 54;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 124 {arg}: {s}");
        _tst++;
        ItemNode Give(string n, string t) { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); Inv.PickItem(i); return i; }
        if (_tst == 1) { Player.Teleport(W(Pit + new Vector3(-0.4f, 0.7f, -1.75f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = 40; foreach (var g in NpcHuman.All) if (g.DisplayName == "Agent Moreau") g.State = 99; }
        switch (arg)
        {
            case "seeds" or "battery" or "medkit" or "candy" or "snail" or "nothing":
                if (_tst == 2) UsePit();
                if (_tst == 3) { Inv.SelectedItem = arg switch { "seeds" => Give("Tomato Seeds", "seeds124"), "battery" => Give("9V Battery", "bat"), "medkit" => Give("First Aid Kit", "firstaid"), "candy" => Give("Hard Candy", "candy124"), "snail" => Give("SCP-075", "scp075"), _ => Give("P90", "p90") }; UsePit(); P(Describe()); foreach (var p in _plants) p.Dur = 4; }
                if (_tst == 22) { P(Describe()); if (arg is "seeds" or "battery" or "medkit") { UsePit(); P($"slots {string.Join(",", Inv.Slots.Where(x => x != null).Select(x => x!.Data.Template.Name))}"); if (arg == "seeds") { Player.Injuries = 1.5f; UseItem(Inv.Slots.First(x => x?.Data.TempName == "fruit124")!); P($"injuries {Player.Injuries:0.0}"); } } if (arg == "candy") Player.Teleport(W(new Vector3(0, 0.7f, 2)), 0); }
                if (_tst == 40 && arg is "candy") P($"figure {_palAt.DistanceTo(Player.GlobalPosition):0.0} m from the player");
                if (_tst == 40 && arg is "snail") { P($"injuries {Player.Injuries:0.0} {Describe()}"); var d = Give("Desiccant Pack", "desiccant075"); Player.Teleport(_beasts[0].P + new Vector3(1.5f, 0.7f, 0), 0); UseItem(d); P(Describe()); }
                break;
            case "hold": if (_tst == 1) foreach (var t in new[] { "key068", "key087", "key095", "key115", "scp005", "scp004key", "seeds124", "fuel115" }) { var tp = ItemTemplates.All.FirstOrDefault(q => q.TempName == t); if (tp == null) { P(t + ": no template"); continue; } for (int k = 0; k < Inv.Slots.Length; k++) if (k > 1) Inv.Slots[k] = null; var i = Give(tp.Name, t); Inv.SelectedItem = i; Inv.OnUsed(); P($"{t}: held {Inv.SelectedItem?.Data.TempName ?? "nothing"} view {Inv.ViewForSelected()} icon {tp.InvImgPath}"); } break;
            case "play":      // a click for the tarp, a click with nothing, the packet used, a click to sow; a battery used at the pit
                { var w = W(Pit + new Vector3(0, 0.5f, 0)); if (_tst == 1) { P(A.PressAt(w) + $": tarp {_tarp}"); P(A.PressAt(w) + $": tarp {_tarp}: {Messages.Text}"); var s = Give("Tomato Seeds", "seeds124"); P(A.UseAt(s, w)); P(A.PressAt(w) + $": {Describe()}"); var bt = Give("9V Battery", "bat"); P(A.UseAt(bt, w)); P(Describe()); } if (_tst == 30) P(Describe()); } break;
            case "body":
                if (_tst == 2) { UsePit(); _tn = Corpse(NpcHuman.Kind.ClassD, Pit + new Vector3(0, 0, -1.9f), 0, "D-1240"); }
                if (_tst == 5) { P($"body near {Body()?.Name}"); Bury(); }
                if (_tst == 50) P($"zombies {string.Join(",", A.Facility.GetChildren().OfType<NpcZombie>().Select(z => $"{z.Name} hp{z.HP:0} at {L(z.GlobalPosition):0.0}"))}"); break;
            case "fly" or "soil" or "guard":
                if (_tst == 2) { UsePit(); _openT = FlyAt - 2; if (arg == "soil") Give("Bag of SCP-124 Soil", "soil124"); Player.Teleport(W(new Vector3(0, 0.7f, 2.2f)), Mathf.DegToRad(RootYawDeg + 180)); if (arg == "guard") { foreach (var g in NpcHuman.All) if (g.DisplayName == "Agent Moreau") { g.State = 0; } Player.Teleport(W(new Vector3(3.6f, 0.7f, 3f)), 0); } }
                if (_tst is 20 or 45) P($"injuries {Player.Injuries:0.00} {Describe()}"); break;
            case "look": if (_tst == 1) { UsePit(); foreach (var (n, i) in new[] { ("Tomato Seeds", 0), ("Watermelon Seeds", 2), ("Tomato Seeds", 5), ("Hard Candy", 7) }) { var p = new Plant { Spot = i, Name = n, Temp = n == "Hard Candy" ? "bat" : "seeds124", Ripe = true, Left = 3 }; _plants.Add(p); Make(p); ShowFruit(p); } } break;
            case "beast": if (_tst == 1) { var f = Loose("fly", W(new Vector3(-1.2f, 0, 3.4f))); var s = Loose("snail", W(new Vector3(1.4f, 0, 3.4f))); _candy = true; _palAt = W(new Vector3(0, 0, 2.6f)); MakePal(); foreach (var b in _beasts) { b.Wait = 999; b.N.GlobalPosition = b.P + Vector3.Up * (b.Kind == "fly" ? 1.05f : 0); b.N.Rotation = new Vector3(0, Root.Rotation.Y, 0); } } break;
        }
    }

    const string DocText = @"Item #: SCP-124

Object Class: Euclid

Special Containment Procedures: SCP-124 is kept in a 4.2 m by 2.1 m stone pit, 1.5 metres deep. A plastic tarp is placed over it whenever it is not in use. Absolutely no biological matter is allowed within one metre of SCP-124 when it is not being studied. An armed guard is stationed outside at all times.

Description: SCP-124 is about 14 cubic metres of soil, recovered from a basement in Detroit after two teenagers grew rather too much in it.

It can grow any organism to its full potential in a very short time. Nothing growing in it needs water, light or food. Whatever comes up is of the highest quality, whatever state it was in when it went in. Food grown in it is reported to be delicious.

It repels insects and other invertebrates that are not growing in it. This works at a distance of a metre or two, in a sealed sample bag as well. It does not work on an insect that has already landed.";

    const string GrownLog = @"DOCUMENT 124-1 (selected)

Tomato seed - A full-grown plant. All tomatoes ripe. ""Very tasty.""
Small watermelon, 0.8 kg - Watermelon, 11.1 kg.
Grass seed (1) - A lawn. It had dew on it.
Small overgrown hedge - Hedge, trimmed in the shape of a dolphin.
Small overgrown hedge - Hedge, trimmed in the shape of a skull.
Labrador puppy - A grown Labrador in perfect condition. Lives with Dr. Church now.
9V battery - Something with a higher voltage. We didn't think that would work.
A piece of hard candy - A small humanoid made of hard candy. The significance of this is unknown. It waved.
Fly larvae - [DATA EXPUNGED]. Level 5 lockdown.

LEAVE THE TARP ON.";
}
