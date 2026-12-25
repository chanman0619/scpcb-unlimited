using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-081 "Spontaneous Combustion Virus" (Gilded Orchid). Euclid; the article's research needs Level 4 clearance:
/// Heavy Containment, Level 4. A suit-up airlock (hazmat locker, a UV decontamination shower), then a BSL-4 lab under
/// UV lamp banks with the rat colony the virus is kept in, and two glass quarantine cells at the back - one holding a
/// bloated D-class in the third stage, the other only a scorch mark and a heap of ash.
/// Infection (user-approved card 2026-12-17): ash piles, rats (the lab's escapees, and after the breach rats roaming
/// Heavy Containment), and infected bodies; a hazmat suit blocks every route. Four stages over ~16-19 minutes:
/// (1) nothing, (2) hot flashes - heat at the edges of sight, stamina drains faster, (3) hunger - food must be eaten
/// or health ticks down, and every meal adds weight (slower walk, shorter sprint), (4) within a few minutes, sudden
/// combustion: a white-out, death, and an infectious heap of ash where you stood. NPCs catch it the same way; an
/// infected one eats everything in sight, then burns up near others, and the ash spreads it on.
/// Cure: 20 s under the airlock's UV shower in stages 1-2; later only SCP-500. The Insulin Ampoule makes you immune
/// (the diabetic-immunity nod).
/// </summary>
public sealed class Scp081 : AnnexModule
{
    public override string Number => "081";
    public override Node3D? Prowler => _bloated;
    public override string Title => "Spontaneous Combustion Virus";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 14f;
    public override float Depth => 16f;
    public override int EntranceKey => 4;   // the article's research files are Level 4

    const float H = 3.2f, AirlockZ = 4f, CellZ = 12f, CellDiv = -2.5f, CellEnd = 2f;
    static readonly Vector3 ShowerAt = new(4.6f, 0, 2.2f);
    static readonly Color Colour081 = Color.Color8(255, 75, 25);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    // ---- the player's infection (kept by a save): seconds infected (-1 = clean), when stage 4 burns, hunger, weight
    float _t = -1, _combustAt, _hunger, _weight;
    bool _immune;
    int _stageSaid;
    float _flashT, _flashLeft, _starveMsgT, _showerT, _showerSfxT, _ashT, _smokeT;

    // ---- NPCs: seconds infected and when each one burns
    readonly Dictionary<NpcHuman, (float t, float burnAt)> _npcs = new();
    readonly HashSet<NpcHuman> _deadInfected = new();
    // ---- ash heaps (global), the lab's own and the ones combustion leaves
    readonly List<(Node3D node, Vector3 at)> _ash = new();
    // ---- rats loose (global positions; parented to the annex root node so they can run the facility)
    sealed class Rat { public Node3D N = null!; public float Life, BiteT, SqueakT, Speed, FleeT; public Vector3 Goal; public bool Lab; }
    readonly List<Rat> _rats = new();
    float _ratSpawnT = 70 * Rnd(90, 180);   // not straight after a new game or a load
    NpcHuman? _bloated;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(3.6f, -0.2f, 7.2f), new Vector3(Width / 2 - 0.35f, 0.95f, 7.2f));   // the rat colony

    public override void Build()
    {
        AnnexEffects.Contagions.Add(new("081", Colour081, () => _t < 0 ? 0 : Stage >= 3 ? 1 : 0.3f, () => _t < 0 ? 0 : Mathf.Clamp(_t / 1000f, 0, 1)));
        AnnexEffects.Debuffs.Add(() => _t >= 0 && Stage >= 3 ? ("weak", _hunger > 100 ? "Starving" : "Ravenous", _hunger > 70, Mathf.Clamp(_hunger / 100f, 0, 1)) : null);
        AnnexEffects.CuredAll += () => Cure(null);
        _rats.Clear(); _ash.Clear(); _npcs.Clear(); _deadInfected.Clear();
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), white, AnnexKit.Mat("ceiling.jpg"), H);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.5f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.17f, 0.17f, 0.18f), 0.55f, 0.4f);

        // ---------------------------------------------------------------- the suit-up airlock
        Partition(new Vector3(-hw, 0, AirlockZ), new Vector3(hw, 0, AirlockZ), H, white, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, AirlockZ), 0).Vertical = true;   // the inner doors are up/down shutters (user 2026-12-17)
        Kit.Light(new Vector3(0, H - 0.15f, 2f), new Color(1f, 0.96f, 0.92f), 0.8f, 7);
        Model("locker", new Vector3(-hw + 0.3f, 0, 1.4f), -90, true);
        Model("locker", new Vector3(-hw + 0.3f, 0, 2.4f), -90, true);
        if (!Annex.PhotoMode)
        {
            Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.02f, 1.9f));
            Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.02f, 2.9f));
        }
        Kit.Plate("BSL-4 LABORATORY 081\nFULL HAZMAT BEYOND THIS POINT", new Vector3(-2.2f, 1.8f, AirlockZ - WallT / 2 - 0.008f), 180, 0.75f, AnnexPlates.Style.Danger);
        Model("shower081", ShowerAt, 0);
        Kit.Collider(ShowerAt + new Vector3(0, 1.2f, 0.56f), new Vector3(1.1f, 2.4f, 0.04f));
        Kit.Collider(ShowerAt + new Vector3(0.56f, 1.2f, 0), new Vector3(0.04f, 2.4f, 1.1f));
        Kit.Light(ShowerAt + new Vector3(0, 2.0f, 0), new Color(0.6f, 0.35f, 1f), 0.6f, 3, false, false);
        Kit.Plate("DECONTAMINATION\nSTAND UNDER THE SPRAY 20 S\nUV + HYPOCHLORITE", new Vector3(ShowerAt.X - 1.0f, 1.7f, AirlockZ - WallT / 2 - 0.008f), 180, 0.55f, AnnexPlates.Style.Caution);

        // ---------------------------------------------------------------- the lab
        foreach (var (x, z) in new[] { (-3.5f, 6.8f), (2.0f, 6.8f), (-3.5f, 10.2f), (2.0f, 10.2f) })
        {
            Model("uvbank081", new Vector3(x, H, z), 0);
            Kit.Light(new Vector3(x, H - 0.4f, z), new Color(0.62f, 0.45f, 1f), 0.55f, 6, false, false);
        }
        Kit.Light(new Vector3(-1f, H - 0.15f, 8.5f), new Color(0.95f, 0.97f, 1f), 0.7f, 10);
        // the bench and its kit
        Kit.Box(new Vector3(-1.0f, 0.45f, 8.4f), new Vector3(3.6f, 0.9f, 0.85f), steel, 1f, true);
        Kit.Box(new Vector3(-1.0f, 0.915f, 8.4f), new Vector3(3.7f, 0.03f, 0.95f), AnnexMesh.Solid(new Color(0.14f, 0.15f, 0.16f), 0.45f), 1f, true);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-2.2f, 0.93f, 8.5f), 180, 1f, false);
        var white2 = AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.86f), 0.55f);
        Kit.Box(new Vector3(0.1f, 0.93f + 0.25f, 8.55f), new Vector3(1.2f, 0.5f, 0.5f), white2, 1f, false);   // biosafety cabinet
        Kit.Box(new Vector3(0.1f, 0.93f + 0.3f, 8.29f), new Vector3(1.0f, 0.04f, 0.01f), AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.4f, 0, 1.5f), 1f, false);
        Doc("Document SCP-081", DocText, new Vector3(-1.2f, 0.94f, 8.2f));
        Doc("SCP-081 Stage Chart", StageChart, new Vector3(-0.6f, 0.94f, 8.25f));
        // the rat colony: steel shelving down the east wall, cages on two decks, two of them hanging open
        float rx = hw - 0.35f;
        for (int k = 0; k < 2; k++)
        {
            float z0 = 5.3f + k * 2.6f;
            foreach (float y in new[] { 0.6f, 1.3f }) Kit.Box(new Vector3(rx, y, z0 + 1.0f), new Vector3(0.55f, 0.03f, 2.3f), steel, 1f, true);
            foreach (float dz in new[] { 0f, 2.0f }) foreach (int s in new[] { -1, 1 })
                Kit.Box(new Vector3(rx + s * 0.25f, 0.95f, z0 + dz), new Vector3(0.035f, 1.9f, 0.035f), steel, 1f, false);
            for (int c = 0; c < 4; c++)
            {
                float y = c < 2 ? 0.615f : 1.315f, z = z0 + 0.45f + (c % 2) * 1.1f;
                bool open = (k == 1 && c == 1) || (k == 0 && c == 2);
                Model(open ? "cage081open" : "cage081", new Vector3(rx, y, z), 90);
                if (!open) Model("rat081", new Vector3(rx + Rnd(-0.05f, 0.05f), y + 0.06f, z + Rnd(-0.1f, 0.1f)), Rnd(0, 360));
            }
        }
        Kit.Light(new Vector3(hw - 1.2f, H - 0.15f, 7.6f), new Color(0.95f, 0.97f, 1f), 0.6f, 6);
        WallMount(Kit.Plate("COLONY 081-R\nALL SUBJECTS INFECTED\nCOUNT DAILY", new Vector3(hw - 0.004f, 2.15f, 7.8f), 270, 0.6f, AnnexPlates.Style.Caution), "081 colony");
        WallMount(Kit.Plate("COUNT: 22  (2 MISSING)", new Vector3(hw - 0.004f, 1.85f, 7.8f), 270, 0.42f, AnnexPlates.Style.White), "081 count");

        // ---------------------------------------------------------------- the quarantine cells
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(CellEnd, 0, CellZ), H, white,
            new AnnexKit.Hole(0.3f, 1.35f, 0.9f, 2.3f, true),                                      // cell A window, x -6.7..-5.35 (clear of the door readers)
            new AnnexKit.Hole(-3.75f + hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),   // cell A door, x -3.75
            new AnnexKit.Hole(4.8f, 1.6f, 0.9f, 2.3f, true),                                       // cell B window, x -2.2..-0.6
            new AnnexKit.Hole(0.7f + hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));   // cell B door, x 0.7
        Partition(new Vector3(CellDiv, 0, CellZ), new Vector3(CellDiv, 0, Depth), H, white);
        Partition(new Vector3(CellEnd, 0, CellZ), new Vector3(CellEnd, 0, Depth), H, white);
        Door(new Vector3(-3.75f, 0, CellZ), 0, locked: true).Vertical = true;
        Door(new Vector3(0.7f, 0, CellZ), 0).Vertical = true;
        // cell 081-A: D-11424, third stage, a stack of empty trays
        Kit.Light(new Vector3(-4.8f, H - 0.15f, 14f), new Color(1f, 0.95f, 0.88f), 0.6f, 5);
        Model("bed", new Vector3(-6.3f, 0, 14.6f), 0, true);
        for (int k = 0; k < 3; k++) Model("tray070", new Vector3(-3.4f, 0.02f + k * 0.035f, 15.5f), k * 9);
        Model("tray070", new Vector3(-4.2f, 0.02f, 15.6f), 40);
        Kit.Plate("QUARANTINE 081-A\nD-11424  STAGE 3\nFEED ON DEMAND", new Vector3(-5.6f, 2.55f, CellZ - WallT / 2 - 0.008f), 180, 0.6f, AnnexPlates.Style.Steel);
        if (!Annex.PhotoMode)
        {
            _bloated = Human(NpcHuman.Kind.ClassD, new Vector3(-4.6f, 0, 14.4f), 180, "D-11424");
            _npcs[_bloated] = (600, 99999);   // third stage; inside the sealed cell he never burns in the test wing
            // eating, sat on the floor with a tray in front of him (user 2026-12-17): the pose is made in code (CB's
            // Class-D has no sitting or eating animation) - cross-legged, one hand going from the tray to his mouth
            _bloated.State = 99; _bloated.SetFrame(215);
            _bloated.ModelTilt = new Vector3(0, Mathf.Pi, 0);
            _bloated.PoseHook = EatPose;
            var fwdL = (Root.GlobalBasis.Inverse() * _bloated.Forward3()).Normalized();
            Model("tray070", new Vector3(-4.6f, 0.02f, 14.4f) + fwdL * 0.62f, 0);
        }
        // cell 081-B: vacant - what's left of its last occupant
        Kit.Light(new Vector3(-0.3f, H - 0.15f, 14f), new Color(1f, 0.95f, 0.88f), 0.5f, 5);
        Model("bed", new Vector3(1.2f, 0, 14.8f), 0, true);
        AddAsh(W(new Vector3(-0.8f, 0, 14.3f)), Root, new Vector3(-0.8f, 0, 14.3f));
        Kit.Plate("QUARANTINE 081-B\nVACANT\nDO NOT ENTER WITHOUT SUIT", new Vector3(-1.4f, 2.55f, CellZ - WallT / 2 - 0.008f), 180, 0.6f, AnnexPlates.Style.Danger);

        // ---------------------------------------------------------------- the medical corner, back right
        Kit.Light(new Vector3(4.5f, H - 0.15f, 14f), new Color(1f, 0.97f, 0.92f), 0.7f, 6);
        Model("desk", new Vector3(4.6f, 0, 15.3f), 180, true);
        Model("chair048", new Vector3(4.6f, 0, 14.5f), 0);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(hw - 0.4f, 0, 13.0f), 90, 1f, true);
        WallMount(Kit.Plate("MEDICAL", new Vector3(hw - 0.004f, 2.25f, 13.0f), 270, 0.35f, AnnexPlates.Style.Steel), "081 medical");
        if (!Annex.PhotoMode)
        {
            Item("Insulin Ampoule", "insulin081", new Vector3(4.2f, 0.79f, 15.2f));
            Item("Ration Bar", "ration081", new Vector3(5.0f, 0.79f, 15.1f));
            Item("Ration Bar", "ration081", new Vector3(5.2f, 0.79f, 15.35f));
            Item("SCP-500-01", "scp500", new Vector3(3.9f, 0.79f, 15.4f));   // Keter/Euclid biohazard labs keep a pill (user 2026-12-14)
        }
        Doc("Note: re D-11424", InsulinNote, new Vector3(4.7f, 0.79f, 15.0f));

        // two of the colony out on the lab floor (the count is short)
        if (!Annex.PhotoMode)
            foreach (var at in new[] { new Vector3(3.6f, 0, 6.2f), new Vector3(-4.8f, 0, 9.6f) }) SpawnRat(W(at), true);
    }

    int Stage => _t < 0 ? 0 : _t < 240 ? 1 : _t < 540 ? 2 : _t < 900 ? 3 : 4;
    bool Suited => Player.WearingHazmat > 0;

    // ------------------------------------------------------------------ infection and cure

    void Infect(string how)
    {
        if (_t >= 0 || Suited || _immune || Player.KillTimer < 0) return;
        _t = 0; _hunger = 0; _stageSaid = 1; _combustAt = 0;
        if (how.Length > 0) Say(how, 5);
        GD.Print("[081] player infected");
    }

    void Cure(string? msg)
    {
        if (_t < 0) return;
        _t = -1; _hunger = 0; _weight = 0; _stageSaid = 0; _combustAt = 0;
        if (msg != null) Say(msg, 6);
        GD.Print("[081] cured");
    }

    void InfectNpc(NpcHuman h)
    {
        if (!GodotObject.IsInstanceValid(h) || h.IsDead || _npcs.ContainsKey(h) || _npcs.Count >= 10) return;
        _npcs[h] = (0, Rnd(900, 1080));
        if (Log) GD.Print($"[081] {h.Name} infected");
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "scp500":
                if (_t >= 0) Cure("The heat drains out of you like water from a bath. Whatever was burning inside you has gone out.");
                return false;   // the default use still takes the pill
            case "insulin081":
                if (_immune) { Say("You've already had it.", 3); return true; }
                if (_t >= 0) { Say("It won't undo what's already in your blood. You keep it.", 4); return true; }
                _immune = true;
                Inv.RemoveItem(item);
                Say("You snap the ampoule and inject it. Whatever SCP-081 needs from your blood sugar, it won't find it now.", 6);
                return true;
            case "ration081":
                Inv.RemoveItem(item);
                Eat("You tear the foil and eat the ration bar. Dry, dense, faintly of oats.");
                return true;
            case "tray070":
                if (_t < 0 || Stage < 3) return false;
                Inv.RemoveItem(item);
                Eat("You eat everything on the tray, the apple core included, and lick the plate.");
                return true;
            case "cup":
                if (_t >= 0 && Stage >= 3) { _hunger = Mathf.Max(0, _hunger - 30); _weight = Mathf.Min(6, _weight + 0.5f); }
                return false;   // still drunk as usual
        }
        return false;
    }

    void Eat(string msg)
    {
        if (_t >= 0 && Stage >= 3)
        {
            _hunger = Mathf.Max(0, _hunger - 60); _weight = Mathf.Min(6, _weight + 1);
            Say(msg + (_weight >= 4 ? " Your belt won't close any more." : " The hunger backs off, for now."), 5);
        }
        else { Player.Stamina = Mathf.Min(Player.MaxStamina, Player.Stamina + 25); Say(msg, 4); }
    }

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(_rats, r => GodotObject.IsInstanceValid(r.N)), r => r.N.GlobalPosition);   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        AshContact(ft);
        Npcs(dt);
        Rats(ft, dt);
    }

    public override string[] PerPlayer => new[] { "_t", "_combustAt", "_hunger", "_weight", "_immune", "_stageSaid", "_flashT", "_flashLeft", "_starveMsgT", "_showerT", "_showerSfxT" };
    /// <summary>The infection in each player and the shower stall (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        PlayerInfection(ft, ft / 70f);
        Shower(ft);
    }

    void PlayerInfection(float ft, float dt)
    {
        if (_t < 0 || Player.KillTimer < 0) return;
        _t += dt;
        int st = Stage;
        if (st > _stageSaid)
        {
            _stageSaid = st;
            Say(st switch
            {
                2 => "A wave of heat rolls up through your chest and face, then passes. You're sweating.",
                3 => "You're hungry. Not peckish - starving, as if you hadn't eaten in days.",
                _ => "Your skin feels tight and hot to the touch. There's a smell like singed hair, and it's you.",
            }, 6);
            if (st == 4) _combustAt = _t + Rnd(60, 240);
        }
        if (st >= 2)
        {
            // hot flashes: a few seconds of heat every 20-40 s (constant in stage 4)
            if (_flashLeft > 0) _flashLeft -= ft;
            else if ((_flashT -= ft) <= 0) { _flashT = 70 * Rnd(20, 40); _flashLeft = 70 * Rnd(4, 7); }
            float heat = st >= 4 ? 0.7f + 0.3f * Mathf.Sin(_t * 3) : _flashLeft > 0 ? 0.5f + 0.3f * Mathf.Sin(_t * 6) : 0;
            if (heat > 0)
            {
                A.Ui.Vignette(new Color(1f, 0.45f, 0.08f), 0.18f + 0.12f * heat);
                A.Ui.Tint(new Color(1f, 0.55f, 0.15f, 0.05f * heat));
                Player.StaminaEffect = Mathf.Max(Player.StaminaEffect, 1.6f); Player.StaminaEffectTimer = Mathf.Max(Player.StaminaEffectTimer, 2);
            }
        }
        if (st >= 3)
        {
            _hunger = Mathf.Min(140, _hunger + dt * 100f / 90f);   // empty again within a minute and a half
            if (_hunger > 100)
            {
                Player.Injuries += 0.0009f * ft;
                if ((_starveMsgT -= ft) <= 0) { _starveMsgT = 70 * 20; Say("The hunger is eating you from the inside. You need food - anything.", 4); }
            }
        }
        if (_weight > 0)
        {
            AnnexEffects.SpeedThisTick(1f - 0.04f * _weight);
            Player.StaminaEffect = Mathf.Max(Player.StaminaEffect, 1f + 0.15f * _weight); Player.StaminaEffectTimer = Mathf.Max(Player.StaminaEffectTimer, 2);
        }
        if (st >= 4)
        {
            if ((_smokeT -= ft) <= 0) { _smokeT = 70 * Rnd(5, 10); Sfx.Play2D(Player, "SFX\\General\\Hiss.ogg", 0.25f); }
            if (_t >= _combustAt) CombustPlayer();
        }
    }

    /// <summary>A naked flame on someone far enough gone (SCP-111): it doesn't wait any longer.</summary>
    public bool Ignite() { if (_t < 0 || _stageSaid < 3 || Player.KillTimer < 0) return false; CombustPlayer(); return true; }

    void CombustPlayer()
    {
        var feet = Player.GlobalPosition + Vector3.Down * (0.3f * K + 0.05f);
        Sfx.Play3D(Player, AnnexMesh.AssetPath("combust081.wav"), 20, 1f);
        AddAsh(feet, A, null);
        SpreadFrom(feet);
        _t = -1;
        Player.Kill("Subject D-9341 underwent spontaneous combustion in the corridors of Heavy Containment, consistent with the fourth stage of SCP-081. " +
            "The remains (approx. 2 kg of ash) were treated as infectious and incinerated.", DeathKind.Burn);
    }

    /// <summary>A combustion infects whoever stands near it (2.5 m).</summary>
    void SpreadFrom(Vector3 at)
    {
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(at) < 2.5f && Rand(0, 1) == 0) InfectNpc(h);
        if (Player.KillTimer >= 0 && Player.GlobalPosition.DistanceTo(at) < 2.5f) Infect("Hot ash settles on you, in your hair, on your lips.");
    }

    void AddAsh(Vector3 global, Node3D parent, Vector3? local)
    {
        var n = AnnexModels.Make("ash081")!;
        parent.AddChild(n);
        n.GlobalPosition = new Vector3(global.X, AnnexWorld.Floor(A, global + Vector3.Up * 0.3f), global.Z);
        n.RotationDegrees = new Vector3(0, Rnd(0, 360), 0);
        if (parent == A) AnnexRoomSync.Spawned.Add(n);
        _ash.Add((n, n.GlobalPosition));
        _ = local;
    }

    void Shower(float ft)
    {
        var p = PlayerLocal;
        bool inStall = PlayerInside && Mathf.Abs(p.X - ShowerAt.X) < 0.5f && Mathf.Abs(p.Z - ShowerAt.Z) < 0.5f;
        if (!inStall) { _showerT = 0; return; }
        _showerT += ft;
        A.Ui.Tint(new Color(0.65f, 0.4f, 1f, 0.08f));
        if ((_showerSfxT -= ft) <= 0) { _showerSfxT = 70 * 2.9f; Sound(AnnexMesh.AssetPath("shower081.wav"), ShowerAt + new Vector3(0, 2.2f, 0), 6, 0.8f); }
        if (_showerT >= 70 * 20 && _showerT - ft < 70 * 20)
        {
            if (_t < 0) Say("The cycle ends. You're soaked, and you smell of bleach.", 4);
            else if (Stage <= 2) Cure("The cycle ends. The heat under your skin is gone - the UV and the spray got it before it took hold.");
            else Say("The cycle ends. You're soaked and bleached, and still burning inside. It's too far along for this.", 6);
        }
    }

    void AshContact(float ft)
    {
        if ((_ashT -= ft) > 0) return;
        _ashT = 70;
        _ash.RemoveAll(a => !GodotObject.IsInstanceValid(a.node));
        foreach (var who in Players.All)   // each player stepping in it (co-op: their own infection, in focus)
        {
            if (!Players.Usable(who, false)) continue;
            using var __f = Players.FocusOn(who);
            var pp = Player.GlobalPosition;
            foreach (var (_, at) in _ash)
                if (new Vector2(pp.X - at.X, pp.Z - at.Z).Length() < 0.9f && Mathf.Abs(pp.Y - at.Y) < 1.5f && Player.KillTimer >= 0 && !Suited)
                    if (_t < 0 && !_immune && Rand(0, 99) < 35) Infect("You stepped in the ash. A grey puff of it rises round your legs, and you taste it.");
            // the infected dead: their blood carries it
            foreach (var h in _deadInfected)
                if (GodotObject.IsInstanceValid(h) && !h.Vanished && Player.KillTimer >= 0 && !Suited && _t < 0 && h.GlobalPosition.DistanceTo(pp) < 1.2f && Rand(0, 99) < 8) Infect("You brushed against the body. Its blood is hot - far too hot.");
        }
        foreach (var (_, at) in _ash)
        {
            foreach (var h in NpcHuman.All)
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && !_npcs.ContainsKey(h) && new Vector2(h.GlobalPosition.X - at.X, h.GlobalPosition.Z - at.Z).Length() < 0.9f && Rand(0, 9) == 0) InfectNpc(h);
        }
        _deadInfected.RemoveWhere(h => !GodotObject.IsInstanceValid(h) || h.Vanished);
    }

    void Npcs(float dt)
    {
        foreach (var (h, s) in _npcs.ToList())
        {
            if (!GodotObject.IsInstanceValid(h)) { _npcs.Remove(h); continue; }
            if (h.IsDead) { _npcs.Remove(h); if (!h.Vanished) _deadInfected.Add(h); continue; }
            float t = s.t + dt;
            _npcs[h] = (t, s.burnAt);
            if (t > 540 && Rand(0, 1400) == 0)
                SayNear(h, $"{char.ToUpper(h.Described[0]) + h.Described[1..]} is cramming food into their mouth with both hands, eyes glassy.", 4);
            if (t > 240) h.Sick = true;
            if (t >= s.burnAt) CombustNpc(h);
        }
    }

    /// <summary>D-11424 at his tray: sat cross-legged on the floor, leaning in, his right hand going down to the tray
    /// and up to his mouth every 3 s, the left on his knee.</summary>
    void EatPose(NpcHuman n)
    {
        // the whole body lowered until the pelvis sits just off the floor
        if (n.BonePos("Bip01_Pelvis") is { } pel) n.ModelShift += Vector3.Up * (W(Vector3.Zero).Y + 0.17f - pel.Y) * 0.5f;
        var f = n.Forward3(); var r = f.Cross(Vector3.Up).Normalized(); var dn = Vector3.Down;
        // cross-legged: each thigh out forward to its side, the calf folded back across
        n.AimBone("Bip01_L_Thigh", "Bip01_L_Calf", (f - r * 0.7f + dn * 0.1f).Normalized(), 1);
        n.AimBone("Bip01_R_Thigh", "Bip01_R_Calf", (f + r * 0.7f + dn * 0.1f).Normalized(), 1);
        n.AimBone("Bip01_L_Calf", "Bip01_L_Foot", (r * 0.9f + f * 0.15f + dn * 0.1f).Normalized(), 1);
        n.AimBone("Bip01_R_Calf", "Bip01_R_Foot", (-r * 0.9f + f * 0.15f + dn * 0.1f).Normalized(), 1);
        // the eating cycle: reach (0-.3), take (.3-.45), up to the mouth (.45-.75), chew (.75-1)
        float c = (Time.GetTicksMsec() % 3200) / 3200f;
        float k = c < 0.45f ? 0 : c < 0.75f ? Mathf.SmoothStep(0, 1, (c - 0.45f) / 0.3f) : 1 - Mathf.SmoothStep(0, 1, Mathf.Max(0, c - 0.9f) / 0.1f);
        float chew = c > 0.75f && c < 0.9f ? Mathf.Sin(c * 80) * 0.04f : 0;
        n.AimBone("Bip01_Spine2", "Bip01_Neck", (Vector3.Up + f * (0.55f - 0.15f * k)).Normalized(), 1);
        n.AimBone("Bip01_Neck", "Bip01_Head", (Vector3.Up + f * (0.5f - 0.3f * k) + Vector3.Up * chew).Normalized(), 1);
        var upReach = (f * 0.7f + dn * 0.8f + r * 0.15f).Normalized(); var upMouth = (f * 0.45f + dn * 0.75f + r * 0.35f).Normalized();
        var foReach = (f * 0.6f + dn * 0.8f).Normalized(); var foMouth = (Vector3.Up * 0.85f - r * 0.45f + f * 0.2f).Normalized();
        n.AimBone("Bip01_R_UpperArm", "Bip01_R_Forearm", upReach.Slerp(upMouth, k), 1);
        n.AimBone("Bip01_R_Forearm", "Bip01_R_Hand", foReach.Slerp(foMouth, k), 1);
        n.AimBone("Bip01_L_UpperArm", "Bip01_L_Forearm", (dn * 0.9f + f * 0.35f - r * 0.1f).Normalized(), 1);
        n.AimBone("Bip01_L_Forearm", "Bip01_L_Hand", (f * 0.9f + dn * 0.3f + r * 0.2f).Normalized(), 1);
    }

    void CombustNpc(NpcHuman h)
    {
        if (h.PoseHook == EatPose) { h.PoseHook = null; h.ModelTilt = null; h.ModelShift = Vector3.Zero; }
        var at = h.GlobalPosition + Vector3.Down * 0.64f;
        Sfx.Play3D(h, AnnexMesh.AssetPath("combust081.wav"), 20, 1f);
        SayNear(at, $"{char.ToUpper(h.Described[0]) + h.Described[1..]} goes up in a white flash - there's nothing left but a heap of ash.", 5, 8);
        _npcs.Remove(h);
        h.Vanish();
        AddAsh(at, A, null);
        SpreadFrom(at);
        GD.Print($"[081] {h.Name} combusted");
    }

    // ------------------------------------------------------------------ rats

    HashSet<ScpcbD.Sim.Map.RoomInstance>? _ratRooms;
    /// <summary>Where escaped rats may be: inside the module, the room its door opens onto, and that room's neighbours.</summary>
    bool RatArea(Vector3 global)
    {
        if (InsideLocal(L(global), 0.5f)) return true;
        if (_ratRooms == null)
        {
            _ratRooms = new();
            if (Facility.RoomAt(W(new Vector3(0, 0, -2))) is { } outside)
            {
                _ratRooms.Add(outside);
                foreach (var adj in outside.Adjacent) if (adj != null) _ratRooms.Add(adj);
            }
        }
        return Facility.RoomAt(global) is { } room && _ratRooms.Contains(room);
    }

    void SpawnRat(Vector3 global, bool lab)
    {
        if (_rats.Count >= 8) return;
        var n = AnnexModels.Make("rat081")!;
        A.AddChild(n);
        n.GlobalPosition = global;
        _rats.Add(new Rat { N = n, Life = lab ? float.MaxValue : 70 * 45, Speed = Rnd(1.6f, 2.3f), Goal = global, Lab = lab, SqueakT = 70 * Rnd(2, 8) });
        AnnexRoomSync.Spawned.Add(n);   // (joined players: theirs sat still where they were made, and later ones weren't there at all; 2026-12-24)
    }

    /// <summary>After the breach, Heavy Containment has the colony's escapees in its corridors: now and then a few
    /// turn up a little way from the player.</summary>
    void RatSpawns(float ft)
    {
        if ((_ratSpawnT -= ft) > 0) return;
        _ratSpawnT = 70 * Rnd(70, 150);
        if (!RatArea(Player.GlobalPosition) || PlayerInside || Player.KillTimer < 0 || Rand(0, 99) >= 45) return;
        var feet = Player.GlobalPosition + Vector3.Down * (0.3f * K + 0.05f);
        int want = Rand(2, 3);
        for (int tries = 0; tries < 12 && want > 0; tries++)
        {
            float a = Rnd(0, Mathf.Tau), d = Rnd(6, 9);
            var at = feet + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
            float fy = AnnexWorld.Floor(A, at + Vector3.Up * 0.5f);
            if (Mathf.Abs(fy - feet.Y) > 0.4f || !AnnexWorld.Clear(A, feet, at with { Y = fy })) continue;
            // never pop into being in plain view (user 2026-12-17: "rats are randomly spawning in"): only round a corner or behind
            var cam = Player.Camera;
            if (cam.IsPositionInFrustum(at with { Y = fy + 0.1f }) && AnnexWorld.Clear(A, cam.GlobalPosition, at with { Y = fy + 0.1f })) continue;
            SpawnRat(at with { Y = fy }, false);
            want--;
        }
        if (want < 3) GD.Print("[081] rats turned up near the player");
    }

    void Rats(float ft, float dt)
    {
        RatSpawns(ft);
        for (int i = _rats.Count - 1; i >= 0; i--)
        {
            var r = _rats[i];
            if (!GodotObject.IsInstanceValid(r.N)) { _rats.RemoveAt(i); continue; }
            r.Life -= ft;
            var at = r.N.GlobalPosition;
            if (r.Life <= 0 || (!r.Lab && at.DistanceTo(Player.GlobalPosition) > 30)) { r.N.QueueFree(); _rats.RemoveAt(i); continue; }
            // go for whoever is nearest (within 6 m), else scurry about
            // after a bite it darts off for a few seconds before coming back
            var prey = (r.FleeT -= ft) > 0 ? null : AnnexWorld.Nearest(A, at, 6f);
            Vector3 goal;
            if (prey is { } pr) goal = pr.At;
            else if (r.FleeT > 0) goal = r.Goal;
            else
            {
                if (at.DistanceTo(r.Goal) < 0.3f || Rand(0, 200) == 0)
                {
                    float a = Rnd(0, Mathf.Tau);
                    r.Goal = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Rnd(1, 3);
                }
                goal = r.Goal;
            }
            var next = AnnexWorld.Step(A, at, goal with { Y = at.Y }, r.Speed * dt * (prey == null && r.FleeT <= 0 ? 0.5f : 1f), 0.06f, 0.1f);
            if (r.Lab && !InsideLocal(L(next), -0.2f)) next = at;
            // escaped ones keep to the chamber and the rooms right round it (user 2026-12-17: "only path in their chamber
            // or one room ahead of them in every direction"); the edge turns them back
            if (!r.Lab && !RatArea(next)) { next = at; r.Goal = at + (W(new Vector3(0, 0, -2)) - at).Normalized() * 2; }
            var mv = next - at;
            r.N.GlobalPosition = next;
            if (mv.LengthSquared() > 1e-6f) r.N.GlobalRotation = new Vector3(0, Mathf.Atan2(mv.X, mv.Z) + Mathf.Pi, 0);
            if ((r.SqueakT -= ft) <= 0) { r.SqueakT = 70 * Rnd(3, 9); Sfx.Play3D(r.N, AnnexMesh.AssetPath($"squeak081_{Rand(0, 2)}.wav"), 6, 0.6f); }
            // bite
            if (prey is { } p2 && (r.BiteT -= ft) <= 0 && new Vector2(p2.At.X - next.X, p2.At.Z - next.Z).Length() < 0.55f)
            {
                r.BiteT = 70 * 1.4f;
                r.FleeT = 70 * Rnd(5, 10);
                var away = new Vector3(next.X - p2.At.X, 0, next.Z - p2.At.Z);
                r.Goal = next + (away.LengthSquared() > 1e-4f ? away.Normalized() : Vector3.Forward) * Rnd(2, 4);
                if (p2.Npc == null)
                {
                    if (Suited) { if (Rand(0, 3) == 0) Say("A rat gnaws at your suit's boot. The rubber holds.", 3); continue; }
                    Player.Injuries += 0.04f;
                    Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f);
                    Sfx.Play3D(r.N, AnnexMesh.AssetPath($"squeak081_{Rand(0, 2)}.wav"), 6, 1f);
                    if (_t < 0 && !_immune && Rand(0, 99) < 25) Infect("A rat bites your ankle and hangs on. Its mouth is hot - feverishly hot.");
                    else Say("A rat bites your ankle and scurries off.", 2);
                }
                else
                {
                    p2.Npc.Hurt(4);
                    if (Rand(0, 99) < 25) InfectNpc(p2.Npc);
                }
            }
        }
    }

    // ------------------------------------------------------------------ save, debug, tests

    public override string[] Afflictions => new[] { "_t", "_combustAt", "_hunger", "_weight", "_immune", "_stageSaid" };

    public override string Describe() => $"t {(_t < 0 ? "clean" : $"{_t:0}s stage {Stage}")} hunger {_hunger:0} weight {_weight:0.#} immune {_immune} npcs {_npcs.Count} rats {_rats.Count} ash {_ash.Count} shower {_showerT / 70:0.0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "infect": Infect("Test."); break;
            case "stage2": Infect("Test."); _t = 240; break;
            case "stage3": Infect("Test."); _t = 540; break;
            case "stage4": Infect("Test."); _t = 900; break;
            case "burn": Infect("Test."); _t = 900; _stageSaid = 4; _combustAt = _t + 3; break;
            case "shower": Infect("Test."); _t = 300; Player.Teleport(W(ShowerAt + new Vector3(0, 1.4f, 0)), Mathf.DegToRad(RootYawDeg + 180)); _showerT = 70 * 19; break;
            case "opendoors": foreach (var dn in Facility.Doors) if (GodotObject.IsInstanceValid(dn) && InsideLocal(L(dn.GlobalPosition), 0.5f)) dn.Open = true; break;   // (screenshots: the shutters)
            case "rats": for (int k = 0; k < 3; k++) SpawnRat(Player.GlobalPosition + new Vector3(Rnd(-3, 3), -(0.3f * K + 0.05f), Rnd(2, 4)), false); break;
            case "npc": foreach (var h in NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h != _bloated).Take(2)) { InfectNpc(h); _npcs[h] = (_npcs[h].t, 5); } break;
            case "bloatburn": if (_bloated != null && _npcs.ContainsKey(_bloated)) _npcs[_bloated] = (_npcs[_bloated].t, _npcs[_bloated].t + 2); break;
            case "cells": Player.Teleport(W(new Vector3(-1.0f, 1.4f, 10.4f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[081] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-081

Object Class: Euclid

Special Containment Procedures: SCP-081 is kept in a colony of infected rats inside BSL-4 Laboratory 081. Personnel entering the laboratory wear full hazmat protection and pass through UV and chemical decontamination on leaving. Infected human subjects are held in the quarantine cells at the rear of the laboratory and fed on demand. Remains of combusted subjects are incinerated. Research on SCP-081 requires Level 4 clearance.

Description: SCP-081 is a virus transmitted through contact with infected blood, saliva or the ash of combusted hosts. Infection progresses in four stages over [DATA EXPUNGED] (laboratory observation: under twenty minutes in the present strain):

Stage 1: no symptoms.
Stage 2: hot flashes; elevated body temperature; fatigue.
Stage 3: extreme hunger. Subjects eat continuously and gain weight rapidly. Subjects denied food deteriorate.
Stage 4: spontaneous combustion of the host, typically within minutes of onset. The resulting ash is infectious.

UV irradiation combined with chemical decontamination has eliminated SCP-081 from subjects in stages 1 and 2. No treatment short of SCP-500 has been effective beyond stage 2.

Note: no subject with type 1 diabetes has progressed past stage 1. See note re D-11424.";

    const string StageChart = @"SCP-081 STAGE CHART (posted)

STAGE 1  ~0-4 min    no symptoms                   -> DECON SHOWER, 20 s
STAGE 2  ~4-9 min    hot flashes, fatigue          -> DECON SHOWER, 20 s
STAGE 3  ~9-15 min   hunger, weight gain           -> SCP-500 ONLY. FEED.
STAGE 4  ~15 min +   COMBUSTION WITHIN MINUTES     -> SCP-500 ONLY. CLEAR THE AREA.

ASH IS INFECTIOUS. RATS ARE INFECTIOUS. BODIES ARE INFECTIOUS.
SUITS ON. SUITS ON. SUITS ON.";

    const string InsulinNote = @"re D-11424

D-11424 was bitten by R-14 during cage cleaning on the 9th. He's at stage 3 now, eating anything we pass through the hatch.

D-11380 was in the same cage-cleaning detail, same bite, and never got past stage 1. D-11380 is a type 1 diabetic. I've drawn up the paperwork to test an insulin course on the next infected subject before stage 2 - an ampoule is on my desk. If the theory holds, it doesn't cure SCP-081, but whatever it needs to get started, it can't get from a body that's on insulin.

Two rats missing from the colony since the alarm. If you're reading this after the breach: suits on.

- Dr. Ferro";
}
