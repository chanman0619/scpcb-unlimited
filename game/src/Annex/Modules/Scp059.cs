using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-059 "Radioactive Mineral" (HK-016, rewritten by eric_h). HCZ: an airlock (hazmat locker, the "5 MINUTES MAX"
/// sign, the fungicide dispenser, the medicine cabinet with griseofulvin) and a sealed lead-lined room where the mineral
/// sits in its graded-Z box.
/// Breach: the shielding fails and the box glows blue. Within ~6 m an exposure meter fills (a hazmat suit slows it, a gas
/// mask alone doesn't); at 5 minutes' total (user 2026-12-13: 5, not the article's 15) the fungus starts on you - blue at
/// the edges of sight, contented whispers - and grows until "the blue light of heaven". Blue fungus creeps over the
/// floors into the rooms nearby; people caught in it turn friendly, wander, and spread it.
/// Counters: the fungicide sprayer clears patches (and holds your own growth back); fire burns patches away (SCP-031's
/// flame projector, any fire); griseofulvin cures you - with a 90% chance it kills you first.
/// </summary>
public sealed partial class Scp059 : AnnexModule
{
    public override string Number => "059";
    public override string Title => "Radioactive Mineral";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 10f;
    public override float Depth => 12f;
    public override int EntranceKey => 4;   // the article names no clearance: Keter class default, Level 4

    const float H = 3.0f, LockZ = 4.2f, Range = 6f, ExposureMax = 70 * 300;   // 5 minutes (user 2026-12-13)
    static readonly Vector3 BoxAt = new(0, 0, 8.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _glow = null!;
    OmniLight3D _light = null!;
    float _breachT = 70 * Rnd(180, 360), _exposure, _growth, _spreadT, _whisperT, _t;
    bool _breached, _infected, _dead;
    readonly List<(Vector3 at, Node3D node)> _patches = new();
    readonly HashSet<NpcHuman> _hosts = new();
    StandardMaterial3D _fungus = null!;

    /// <summary>For the HUD's radiation debuff (GameHud): null when clean; else how far it has built (exposure toward
    /// the 5-minute dose, then the fungus once it has you) and whether it has. Cleared each game (Annex.ResetHooks).</summary>
    public static (float build, bool infected)? Radiation;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.6f, 0, LockZ + 1.0f), BoxAt + new Vector3(0, 1.1f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("metalpanels.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, LockZ), new Vector3(hw, 0, LockZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, LockZ), 0, 4, big: 2);
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(1f, 0.96f, 0.88f), 0.8f, 6);
        // the airlock: hazmat locker, sign, fungicide dispenser, medicine cabinet
        Model("locker", new Vector3(-hw + 0.35f, 0, 1.2f), -90, true);
        Model("locker", new Vector3(-hw + 0.35f, 0, 2.25f), -90, true);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.05f, 1.6f));
        WallMount(Kit.Plate("SCP-059\n5 MINUTES MAXIMUM EXPOSURE\nHAZMAT AT ALL TIMES", new Vector3(-2.0f, 1.7f, LockZ - WallT / 2 - 0.004f), 180, 0.65f, AnnexPlates.Style.Black), "059 sign");
        var disp = new Vector3(hw - 0.15f, 1.2f, 2.8f);
        Kit.Box(disp, new Vector3(0.3f, 0.8f, 0.6f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.6f), 1f, true);
        Kit.Box(disp + new Vector3(-0.16f, 0.15f, 0), new Vector3(0.02f, 0.3f, 0.4f), AnnexMesh.Solid(new Color(0.2f, 0.55f, 0.25f), 0.6f), 1f, false);
        Kit.Plate("FUNGICIDE", disp + new Vector3(-0.16f, 0.5f, 0), -90, 0.3f, AnnexPlates.Style.Steel);
        Item("Fungicide Sprayer", "spray059", new Vector3(hw - 0.5f, 0.05f, 2.2f));
        Item("Fungicide Sprayer", "spray059", new Vector3(hw - 0.5f, 0.05f, 3.3f));
        var cab = new Vector3(hw - 0.12f, 1.5f, 1.2f);
        Kit.Box(cab, new Vector3(0.2f, 0.5f, 0.5f), AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.5f), 1f, true);
        Kit.Box(cab + new Vector3(-0.105f, 0, 0), new Vector3(0.01f, 0.12f, 0.03f), AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.1f), 0.5f), 1f, false);
        Kit.Box(cab + new Vector3(-0.105f, 0, 0), new Vector3(0.01f, 0.03f, 0.12f), AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.1f), 0.5f), 1f, false);
        Item("Griseofulvin", "griseo059", new Vector3(hw - 0.5f, 0.9f, 1.2f));
        Kit.Box(new Vector3(hw - 0.5f, 0.84f, 1.2f), new Vector3(0.5f, 0.03f, 0.4f), AnnexKit.Mat("wood.jpg"), 1f, true);
        Doc("Document SCP-059", DocText, new Vector3(hw - 0.55f, 0.87f, 1.05f));
        Doc("SCP-059 Incident Report", Incident, new Vector3(hw - 0.45f, 0.87f, 1.35f));
        // the lead room: dull grey panels, the box on its stand
        Kit.Light(new Vector3(0, H - 0.15f, 9f), new Color(0.95f, 0.95f, 1f), 0.5f, 6);
        var box = Model("box059", BoxAt, 0);
        Kit.Collider(BoxAt + new Vector3(0, 0.65f, 0), new Vector3(0.66f, 1.3f, 0.66f));
        _glow = (Node3D)box.FindChild("Glow", true, false)!;
        _glow.Scale = Vector3.One * 0.6f;
        _light = new OmniLight3D { Position = BoxAt + new Vector3(0, 1.5f, 0), LightColor = new Color(0.35f, 0.55f, 1f), LightEnergy = 0.15f, OmniRange = 3 };
        Root.AddChild(_light);
        foreach (int s in new[] { -1, 1 })
            Kit.Box(new Vector3(s * (hw - 0.03f), 1.49f, 8.2f), new Vector3(0.04f, 2.96f, 7.5f), AnnexMesh.Solid(new Color(0.38f, 0.39f, 0.42f), 0.6f, 0.4f), 1f, false);
        _fungus = AnnexMesh.Solid(new Color(0.2f, 0.45f, 0.95f), 0.9f, 0, 1.4f);
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { _light.LightEnergy = 2.2f; _light.OmniRange = 7; return; }
        _t += ft;
        if (!_breached && (_breachT -= ft) <= 0) Breach();
        if (_breached)
        {
            _light.LightEnergy = 2.0f + Mathf.Sin(_t * 0.05f) * 0.3f;
            Spread(ft);
            Burn();
        }
    }

    public override string[] PerPlayer => new[] { "_exposure", "_growth", "_infected", "_dead", "_whisperT" };
    /// <summary>Exposure and the growth, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        Expose(ft);
        Grow(ft);
    }

    void Breach(bool quiet = false)
    {
        _breached = true;
        _glow.Scale = Vector3.One * 1.4f;
        _light.OmniRange = 9;
        if (quiet) return;
        SayNear(W(BoxAt), "A crack of metal from the lead room. Blue light spills under the door.", 4, 25);
        AddPatch(W(BoxAt + new Vector3(1.2f, 0, 1.0f)));
        AddPatch(W(BoxAt + new Vector3(-1.4f, 0, -0.6f)));
        if (Log) GD.Print("[059] shielding failed");
    }

    /// <summary>Exposure: in the lead room at any time (the box only cuts it down - hence the sign's limit); once the
    /// shielding fails, within 6 m of the box through walls, and faster; or standing in the fungus. A dosimeter meter
    /// shows whenever you're taking it (or have any), and it ebbs away slowly once you're clear.</summary>
    void Expose(float ft)
    {
        if (Player.KillTimer < 0 || _infected) return;
        float rate = 0;
        var pl = PlayerLocal;
        bool inLeadRoom = InsideLocal(pl) && pl.Z > LockZ;
        float d = Player.GlobalPosition.DistanceTo(W(BoxAt + Vector3.Up));
        if (_breached && d < Range) rate += 1.5f * (1.2f - d / Range);
        else if (inLeadRoom) rate += 1f;
        if (OnPatch(Player.GlobalPosition)) rate += 0.5f;
        if (Player.WearingHazmat > 0) rate *= 0.25f;
        if (rate > 0)
        {
            float was = _exposure / ExposureMax;
            _exposure += rate * ft;
            float now = _exposure / ExposureMax;
            if (was < 0.5f && now >= 0.5f) Say("Your skin prickles, all over, the way it does before a storm.", 4);
            else if (was < 0.8f && now >= 0.8f) Say("There's a faint blue sheen on the backs of your hands. It wipes off. It comes back.", 4);
        }
        else _exposure = Mathf.Max(0, _exposure - ft * 0.1f);
        Radiation = _exposure > 1 || rate > 0 ? (Mathf.Clamp(_exposure / ExposureMax, 0, 1), false) : null;   // the debuff icon replaces the old meter (user 2026-12-14)
        if (_exposure >= ExposureMax) { _infected = true; Say("Your skin itches. Under the itch, a pleasant warmth. Everything is going to be fine.", 6); if (Log) GD.Print("[059] infected"); }
    }

    /// <summary>The fungus on you: blue creeping in at the edges, whispers; at the end, the blue light of heaven.</summary>
    void Grow(float ft)
    {
        if (!_infected || _dead || Player.KillTimer < 0) return;
        float was = _growth;
        _growth = Mathf.Min(1, _growth + ft / 70 / 180);   // three minutes from infection to the end (was six)
        foreach (var (at, msg) in GrowthSteps) if (was < at && _growth >= at) Say(msg, 5);
        A.Ui.Vignette(new Color(0.15f, 0.35f, 0.95f), 0.2f + _growth * 0.8f);
        Radiation = (_growth, true);
        if ((_whisperT -= ft) <= 0)
        {
            _whisperT = 70 * Rnd(20, 40);
            A.Ui.Caption(Whispers[Rng.Next(Whispers.Length)], 4);
        }
        if (_growth > 0.3f && Rng.Next(_growth > 0.6f ? 140 : 280) == 0) AddPatch(Player.GlobalPosition with { Y = AnnexWorld.Floor(A, Player.GlobalPosition) });
        if (_growth >= 1)
        {
            _dead = true;
            Player.KillAs(DeathKind.Vanish, null, "The blue was everywhere, and it was the most peaceful thing you had ever felt. You lay down in it.\n\nThe blue light of heaven.\n\nCause of death: SCP-059 fungal colonisation.");
        }
    }

    static readonly (float at, string msg)[] GrowthSteps =
    {
        (0.15f, "Blue fuzz in the creases of your knuckles. It doesn't hurt. It's rather pretty."),
        (0.4f, "It's on your wrists now, soft as moss, and the edges of everything have gone blue."),
        (0.65f, "You're leaving blue where you step. You find you don't mind."),
        (0.85f, "The blue is singing. You'd like very much to lie down in it."),
    };

    // ---------------------------------------------------------------- the fungus

    bool OnPatch(Vector3 p) => _patches.Any(q => new Vector2(q.at.X - p.X, q.at.Z - p.Z).Length() < 1.0f && Mathf.Abs(q.at.Y - p.Y) < 1.5f);

    void AddPatch(Vector3 at)
    {
        if (_patches.Count >= 60 || _patches.Any(p => p.at.DistanceTo(at) < 0.9f)) return;
        var n = new Node3D { Position = at + new Vector3(0, 0.008f + _patches.Count * 0.0003f, 0), Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        A.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(Rnd(0.5f, 0.9f), 590 + _patches.Count, 24, 0.02f), MaterialOverride = _fungus });
        for (int k = 0; k < 5; k++)
            AnnexMesh.Ball(n, new Vector3(Rnd(-0.4f, 0.4f), 0.015f, Rnd(-0.4f, 0.4f)), Rnd(0.03f, 0.07f), _fungus, new Vector3(1, 0.5f, 1));
        _patches.Add((at, n)); AnnexRoomSync.Spawned.Add(n);
    }

    void RemovePatch(int i) { if (GodotObject.IsInstanceValid(_patches[i].node)) _patches[i].node.QueueFree(); _patches.RemoveAt(i); }

    /// <summary>A new patch beside an old one every half-minute or so; people standing in it catch it, and then carry it.</summary>
    void Spread(float ft)
    {
        if ((_spreadT -= ft) > 0) return;
        _spreadT = 70 * Rnd(20, 35);
        if (_patches.Count > 0)
        {
            var from = _patches[Rng.Next(_patches.Count)].at;
            var dir = new Vector3(Rnd(-1, 1), 0, Rnd(-1, 1)).Normalized() * Rnd(1.2f, 2.2f);
            var to = AnnexWorld.Step(A, from, from + dir, dir.Length());
            AddPatch(to with { Y = AnnexWorld.Floor(A, to) });
        }
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            if (!_hosts.Contains(h) && OnPatch(h.GlobalPosition)) Infect(h);
            else if (_hosts.Contains(h) && Rng.Next(2) == 0) AddPatch(h.GlobalPosition with { Y = AnnexWorld.Floor(A, h.GlobalPosition) - 0.0f });
        }
    }

    void Infect(NpcHuman h, bool quiet = false)
    {
        _hosts.Add(h);
        h.NoGroup = true;
        h.AddChild(new OmniLight3D { Position = new Vector3(0, 1.2f, 0), LightColor = new Color(0.35f, 0.55f, 1f), LightEnergy = 0.6f, OmniRange = 2.5f });
        if (!quiet) SayNear(h, $"{h.DisplayName} stops, smiles, and wanders off humming. There's blue on their hands.", 4);
        if (Log) GD.Print($"[059] {h.Name} infected");
    }

    /// <summary>Fire takes it: any patch with a fire on it is gone.</summary>
    void Burn()
    {
        for (int i = _patches.Count - 1; i >= 0; i--)
            if (AnnexFires.Near(_patches[i].at, 0.6f) != null) RemovePatch(i);
    }

    // ---------------------------------------------------------------- items

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "spray059":
            {
                var p = Player.GlobalPosition;
                int n = 0;
                for (int i = _patches.Count - 1; i >= 0; i--) if (_patches[i].at.DistanceTo(p) < 4) { RemovePatch(i); n++; }
                if (_infected) _growth = Mathf.Max(0, _growth - 0.15f);
                item.Data.State += 1;
                Sound("SFX\\General\\Hiss.ogg", L(p) + Vector3.Up, 6);
                Say(n > 0 ? $"You hose the fungicide over the blue. {n} patch{(n == 1 ? "" : "es")} shrivel{(n == 1 ? "s" : "")} and go grey." : _infected ? "You spray yourself down. The itch fades a little." : "A cloud of fungicide. Nothing here to kill.", 4);
                if (item.Data.State >= 5) { Inv.RemoveItem(item); Say("The sprayer coughs and runs dry.", 3); }
                return true;
            }
            case "griseo059":
            {
                Inv.RemoveItem(item);
                if (!_infected) { Say("You swallow the griseofulvin. A bitter taste, and nothing else.", 4); return true; }
                if (Rng.Next(10) == 0)
                {
                    _infected = false; _growth = 0; _exposure = 0;
                    Say("The griseofulvin goes down like fire. You're sick for a long, bad minute - and then the blue at the edges is gone.", 6);
                }
                else Player.KillAs(DeathKind.Choke, null, "The griseofulvin and the thing growing in you fought it out. You lost.\n\nCause of death: acute toxicity during antifungal treatment (90% fatality, as the document warned).");
                return true;
            }
        }
        return false;
    }

    public override string[] Afflictions => new[] { "_exposure", "_growth", "_infected" };   // kept by a save

    public override string Describe() => $"breached {_breached} exposure {_exposure / 70:0}/{ExposureMax / 70:0}s infected {_infected} growth {_growth:0.00} patches {_patches.Count} hosts {_hosts.Count}";

    public override bool CanBreach => !_breached;
    public override bool ForceBreach() { if (!CanBreach) return false; _breachT = 1; return true; }

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "breach": _breachT = 1; break;
            case "infect": _breachT = 1; _exposure = ExposureMax - 70; break;
            case "room": Player.Teleport(W(BoxAt + new Vector3(1.6f, 0, -1.5f)), Mathf.DegToRad(RootYawDeg)); break;   // in the lead room, before the breach
            case "late": _breachT = 1; _infected = true; _growth = 0.9f; break;
            case "half": _exposure = ExposureMax * 0.6f; break;   // the debuff icon part-way round
            case "spread": _breachT = 1; Tick(1); for (int i = 0; i < 20; i++) { _spreadT = 0; Spread(1); } break;
        }
    }

    static readonly string[] Whispers =
    {
        "(whispering) ...it's all right now...", "(whispering) ...lie down, just for a while...", "(whispering) ...isn't it lovely...",
        "(whispering) ...we're all here, all of us, all together...", "(whispering) ...the blue is warm...",
    };

    const string DocText = @"Item #: SCP-059

Object Class: Keter

Special Containment Procedures: SCP-059 is kept in a graded-Z shielded box (lead outer, tin and copper liners) inside a lead-lined room. Personnel entering must wear full hazmat suits and may not remain inside for more than five (5) minutes. Any blue fungal growth found in or near the containment area is to be destroyed at once with fungicide or by fire. Personnel exposed are to be quarantined.

Description: SCP-059 is a mineral of unknown composition emitting a high level of radiation. Organisms exposed for long periods develop a blue fungal growth which spreads over the body and, in time, kills. Subjects describe feelings of contentment and peace as the growth advances, and are uncooperative with treatment.

Treatment: griseofulvin has cured one (1) subject. Nine others died during treatment.";

    const string Incident = @"INCIDENT REPORT 059-4

Shielding failure in the graded-Z box (crack in the tin liner). Exposure radius estimated at 6 m. Two researchers in the corridor outside showed growth within the week. Both refused treatment. Both said they had 'never been happier'.

Growth was found in the corridor, a storeroom and the staff toilets (carried on shoes). Destroyed with fungicide and flame.

Recommendation: keep the sprayers charged. Keep the door SHUT.";
}
