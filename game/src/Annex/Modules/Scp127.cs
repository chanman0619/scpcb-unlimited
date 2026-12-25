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
/// SCP-127 "The Living Gun" (Arcibi). User-approved card 2026-12-22. LCZ Weapons Locker 7-C, Level 3: a locked cage, the calcium and
/// protein tank it hangs in, jars, a tray of teeth. An MP5K-PDW that shoots 60 teeth and takes no magazines: they grow back about one
/// every five seconds, much faster in the tank or after a feed (milk from SCP-294, food, a medkit). It makes wet noises, and groans when
/// the selector goes between semi and auto, which things hear. Fired dry it whines, and won't shoot until it has ten again.
/// The firing itself is PlayerGun's. State = teeth, State2 = bits: 1 semi-automatic, 2 worn out.
/// </summary>
public sealed class Scp127 : AnnexModule
{
    public const string Temp = "gun127"; public const int Full = 60, Rested = 10;
    public override string Number => "127";
    public override string Title => "The Living Gun";
    public override string ObjectClass => "Safe";
    public override float Width => 7.2f;
    public override float Depth => 8.2f;
    public override int EntranceKey => 3;   // only the staff assigned to it: Level 3 (approved card)

    const float H = 2.8f, CageZ = 3.7f; static readonly Vector3 TankAt = new(0, 0, 7.3f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static Scp127? _me; ItemNode? _hung; Node3D? _hungGun; float _t, _noise = 8, _grow; readonly Dictionary<ItemNode, float> _fed = new();

    public override (Vector3 eye, Vector3 at) Photo => (TankAt + new Vector3(0.05f, 0, -2.7f), TankAt + new Vector3(0, 1.0f, 0));
    public override float? PhotoFov => 22;

    public static bool Is(string? t) => t == Temp;
    public static void RegisterItems()
    {
        const float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("SCP-127", Temp, "annexgen:gunitem127", "annexgen:icon:gunitem127", "", S).Snd(2);
        ItemTemplates.Register("Jar of Calcium Powder", "calcium127", "annexgen:calcium127", "annexgen:icon:calcium127", "", S).Snd(1);
        ItemTemplates.Register("Jar of Protein Powder", "protein127", "annexgen:protein127", "annexgen:icon:protein127", "", S).Snd(1);
    }

    public override void Build()
    {
        _me = this; float hw = Width / 2; var wall = AnnexKit.Mat("metalpanels.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concrete.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.96f, 0.88f), 1.2f, 6.5f); Kit.Light(new Vector3(0, H - 0.15f, 5.8f), new Color(0.9f, 0.97f, 1f), 1.6f, 7.5f);
        // the cage across the room, its gate standing open since the breach
        var bar = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.33f), 0.6f, 0.3f);
        void Mesh(float x0, float x1)
        {
            foreach (float y in new[] { 0.03f, 1.25f, H - 0.034f }) Kit.Box(new Vector3((x0 + x1) / 2, y, CageZ), new Vector3(x1 - x0, 0.06f, 0.05f), bar, 1f, false);
            int n = Mathf.RoundToInt((x1 - x0) / 0.1f); for (int i = 0; i <= n; i++) AnnexMesh.Cyl(Root, new Vector3(Mathf.Lerp(x0 + 0.02f, x1 - 0.02f, i / (float)n), H / 2, CageZ), 0.008f, H - 0.14f, bar, null, 6);
            Kit.Volume(new Vector3((x0 + x1) / 2, H / 2, CageZ), new Vector3(x1 - x0, H, 0.1f));
        }
        Mesh(-hw, -0.65f); Mesh(0.65f, hw); Kit.Box(new Vector3(0, H - 0.3f, CageZ), new Vector3(1.24f, 0.06f, 0.05f), bar, 1f, false);
        var gate = new Node3D { Position = new Vector3(0.64f, 0, CageZ + 0.03f), RotationDegrees = new Vector3(0, 100, 0) }; Root.AddChild(gate);
        for (int i = 0; i < 12; i++) AnnexMesh.Cyl(gate, new Vector3(-0.06f - i * 0.1f, 1.22f, 0), 0.008f, 2.3f, bar, null, 6); foreach (float y in new[] { 0.09f, 1.2f, 2.38f }) AnnexMesh.Inst(new BoxMesh { Size = new Vector3(1.2f, 0.05f, 0.04f) }, bar, gate, new Vector3(-0.61f, y, 0));
        Kit.Volume(new Vector3(0.75f, 1.2f, CageZ + 0.62f), new Vector3(0.08f, 2.4f, 1.15f));
        WallMount(Kit.Plate("WEAPONS LOCKER 7-C", new Vector3(-2.1f, 1.75f, CageZ - 0.03f), 180, 0.8f, AnnexPlates.Style.Steel), "127 locker"); WallMount(Kit.Plate("DO NOT PUT IT IN A HOLSTER.\nIT DOESN'T LIKE THE DARK.", new Vector3(2.1f, 1.75f, CageZ - 0.03f), 180, 0.8f, AnnexPlates.Style.Caution), "127 note");
        Model("gunrack127", new Vector3(-hw + 0.25f, 0, 5.6f), -90, true); Model("tank127", TankAt, 0, true);
        Kit.Light(TankAt + new Vector3(0, 1.75f, 0), new Color(0.95f, 1f, 0.85f), 0.9f, 2.4f, false, false);
        // the bench: teeth, jars, the feeding sheet
        var bn = new Vector3(hw - 0.4f, 0, 5.8f); Kit.Box(bn + new Vector3(0, 0.875f, 0), new Vector3(0.7f, 0.05f, 2.2f), AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.65f, 0.3f), 1f, true); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Kit.Box(bn + new Vector3(a * 0.3f, 0.425f, b * 1.02f), new Vector3(0.05f, 0.85f, 0.05f), AnnexModels12.Dark, 1f, false);
        Model("teeth127", bn + new Vector3(-0.05f, 0.901f, -0.55f), 80);
        Item("Jar of Calcium Powder", "calcium127", bn + new Vector3(-0.1f, 0.905f, 0.05f)); Item("Jar of Protein Powder", "protein127", bn + new Vector3(-0.08f, 0.905f, 0.28f)); Item("Jar of Calcium Powder", "calcium127", bn + new Vector3(0.12f, 0.905f, 0.17f));
        Doc("SCP-127 Feeding Sheet", Feed, bn + new Vector3(-0.08f, 0.905f, 0.72f));
        Model("desk", new Vector3(-hw + 0.5f, 0, 1.9f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.35f, 0, 1.9f), 90, 1f, true);
        Doc("Document SCP-127", DocText, new Vector3(-hw + 0.5f, 0.79f, 1.65f)); Doc("SCP-127 Recovery Report", Recovery, new Vector3(-hw + 0.55f, 0.79f, 2.25f));

        WallMount(Model("pegboard127", new Vector3(hw - 0.004f, 1.62f, 5.8f), 90), "127 pegboard"); Model("microscope127", bn + new Vector3(0.02f, 0.901f, -0.92f), 70); Model("pump127", TankAt + new Vector3(0.98f, 0, 0.1f), 0, true);
        Hang(Item("SCP-127", Temp, TankAt + new Vector3(0, 1.3f, 0)), Full);
        var c = ClickBox(TankAt + new Vector3(0, 1.0f, 0), new Vector3(0.45f, 0.28f, 0.23f), 2f, TankClick); c.Takes(TankTake);
        var prev = Inventory.ExtraCombine; Inventory.ExtraCombine = (inv, sel, target) => Feeding(inv, sel, target) || prev?.Invoke(inv, sel, target) == true;
    }

    // ---------------------------------------------------------------- the tank

    void Hang(ItemNode it, int teeth)
    {
        _hung = it; if (teeth >= 0) { it.Data.State = teeth; it.Data.State2 = 0; }
        it.Data.Picked = true; it.Visible = false;
        if (_hungGun == null) { _hungGun = Model(Temp, TankAt + new Vector3(0.0f, 0.985f, 0), 90); _hungGun.RotationDegrees = new Vector3(4, 90, 0); }
        _hungGun.Visible = true;
    }
    void TankClick()
    {
        if (Inv.SelectedItem is { } s && TankTake(s)) return;
        if (_hung is not { } it) { Say("The water is cloudy, and warm. The slings are empty.", 3); return; }
        if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }
        _hung = null; _hungGun!.Visible = false; it.Data.Picked = false; it.Visible = true; it.GlobalPosition = W(TankAt + new Vector3(0, 1.3f, 0)); Inv.PickItem(it);
        Sound(AnnexMesh.AssetPath("wet127.wav"), TankAt + Vector3.Up, 8); Say("It comes out of the slings dripping. It's warm. It shifts its weight in your hands.", 5); if (Log) GD.Print("[127] taken");
    }
    bool TankTake(ItemNode it)
    {
        if (Is(it.Data.TempName))
        {
            if (_hung != null) return false;
            for (int i = 0; i < Inv.Slots.Length; i++) if (Inv.Slots[i] == it) Inv.Slots[i] = null; Inv.SelectedItem = null; Hang(it, -1);
            Sound(AnnexMesh.AssetPath("wet127.wav"), TankAt + Vector3.Up, 8); Say("You lower it into the water. The bubbles stop for a moment, and then come faster.", 5); return true;
        }
        if (_hung == null || Food(it) is not > 0 and var _) return false;
        return Give(_hung, it);
    }

    /// <summary>How many teeth something is worth to it.</summary>
    static int Food(ItemNode it) => it.Data.TempName switch
    {
        "calcium127" or "protein127" => 30, "firstaid" or "finefirstaid" or "firstaid2" or "veryfinefirstaid" => 40, "meal114" or "cupcake066" => 25, "lettuce111" => 6,
        "cup" => it.Data.Name.Contains("milk", StringComparison.OrdinalIgnoreCase) || it.Data.Name.Contains("protein", StringComparison.OrdinalIgnoreCase) ? 30 : 0, _ => 0,
    };
    bool Feeding(Inventory inv, ItemNode sel, ItemNode target)
    {
        var gun = Is(target.Data.TempName) ? target : Is(sel.Data.TempName) ? sel : null; if (gun == null) return false; var food = gun == target ? sel : target; if (Food(food) <= 0) return false;
        using var __f = Players.FocusOn(inv.Player); return Give(gun, food);
    }
    bool Give(ItemNode gun, ItemNode food)
    {
        if (gun.Data.State >= Full) { Say("It isn't hungry.", 3); Inv.SelectedItem = null; return true; }
        _fed[gun] = (_fed.TryGetValue(gun, out var f) ? f : 0) + Food(food); Inv.SelectedItem = null; Inv.RemoveItem(food);
        Sfx.Play3D(Player, AnnexMesh.AssetPath("wet127.wav"), 8, 0.9f); Say("You hold it to the ejection port. It's gone at once. There's a wet, contented noise.", 5); if (Log) GD.Print($"[127] fed {_fed[gun]}"); return true;
    }

    // ---------------------------------------------------------------- in hand (PlayerGun)

    public static bool Semi(ItemNode g) => ((int)g.Data.State2 & 1) != 0;
    public static bool Spent(ItemNode g) => ((int)g.Data.State2 & 2) != 0;
    public static void Toggle(PlayerController p, ItemNode g)
    {
        g.Data.State2 = (int)g.Data.State2 ^ 1; if (!p.CantHear || !p.IsLocal) Sfx.Play3D(p, AnnexMesh.AssetPath("groan127.wav"), 14, 0.9f);
        NpcHuman.Noise(p.GlobalPosition, 14); Messages.Show(Semi(g) ? "It groans. (Semi-automatic.)" : "It groans. (Automatic.)", 70 * 3);
    }
    /// <summary>The last tooth is out.</summary>
    public static void Dry(PlayerController p, ItemNode g) { g.Data.State2 = (int)g.Data.State2 | 2; Sfx.Play3D(p, AnnexMesh.AssetPath("whine127.wav"), 12, 0.9f); NpcHuman.Noise(p.GlobalPosition, 10); }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return;
        if (_hung != null && !GodotObject.IsInstanceValid(_hung)) { _hung = null; if (_hungGun != null) _hungGun.Visible = false; }
        if (_hungGun is { Visible: true }) _hungGun.Position = TankAt + new Vector3(0, 0.985f + Mathf.Sin(_t * 1.3f) * 0.006f, 0);
        if ((_grow += dt) >= 0.5f)
        {
            _grow -= 0.5f;
            foreach (var it in Facility.Items)
            {
                if (!GodotObject.IsInstanceValid(it) || !Is(it.Data.TempName)) continue;
                float rate = 0.1f; if (it == _hung) rate = 1; if (_fed.TryGetValue(it, out var f) && f > 0) { rate += 1; _fed[it] = f - 1; }      // per half second: one in five seconds, two a second fed
                it.Data.State = Mathf.Min(Full, it.Data.State + rate);
                if (Spent(it) && it.Data.State >= Rested) { it.Data.State2 = (int)it.Data.State2 & ~2; if (Log) GD.Print("[127] ready again"); }
            }
        }
        if ((_noise -= dt) <= 0)
        {
            _noise = Rnd(14, 40); var who = Players.All.FirstOrDefault(p => p.Inv != null && p.Inv.Slots.Any(i => i != null && Is(i.Data.TempName)));
            if (who != null) Sfx.Play3D(who, AnnexMesh.AssetPath("wet127.wav"), 5, 0.35f); else if (_hung != null) Sound(AnnexMesh.AssetPath("wet127.wav"), TankAt + Vector3.Up, 6, 0.5f);
        }
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex127.hung"] = _hung == null ? "-1" : FormattableString.Invariant($"{_hung.Data.State:0.0}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex127.hung", out var s)) return; float n = float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        if (n < 0) { _hung = null; if (_hungGun != null) _hungGun.Visible = false; return; }
        if (_hung == null || !GodotObject.IsInstanceValid(_hung)) Hang(Item("SCP-127", Temp, TankAt + new Vector3(0, 1.3f, 0)), 0); _hung!.Data.State = n;
    }
    public override string Describe() => $"hung {_hung?.Data.State.ToString("0.0") ?? "-"} held {string.Join(",", Inv.Slots.Where(i => i != null && Is(i.Data.TempName)).Select(i => $"{i!.Data.State:0.0}/{i.Data.State2:0}"))}";

    int _tst;
    public override int StepTest => 20;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 127 {arg}: {s}");
        _tst++; ItemNode? G() => Inv.Slots.FirstOrDefault(i => i != null && Is(i.Data.TempName)); var gun = Player.GetNodeOrNull<PlayerGun>("PlayerGun") ?? Root.GetTree().Root.FindChildren("*", "", true, false).OfType<PlayerGun>().FirstOrDefault(p => p.Player == Player);
        if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, 6.1f)), Mathf.DegToRad(RootYawDeg + 180));
        if (_tst == 2) { P(A.PressAt(W(TankAt + new Vector3(0, 1.0f, 0)))); Inv.SelectedItem = G(); }
        switch (arg)
        {
            case "hold": break;
            case "fire":
                if (_tst == 4) gun!.ForceTrigger = true; if (_tst is 6 or 12) P($"{Describe()} fired {gun!.ShotsFired} hit {gun.LastHit}"); if (_tst == 12) gun!.ForceTrigger = false; if (_tst == 13) { var j = Item("Jar of Calcium Powder", "calcium127", new Vector3(0, 0.9f, 2)); Inv.PickItem(j); P($"fed {Feeding(Inv, j, G()!)}"); }
                if (_tst == 18) P(Describe()); break;
            case "mode": if (_tst == 3) gun!.ForceReload = true; if (_tst == 4) { P($"semi {Semi(G()!)}"); gun!.ForceTrigger = true; } if (_tst == 6) P($"fired {gun!.ShotsFired} with the trigger held down"); break;
            case "tank": if (_tst == 3) { G()!.Data.State = 5; P("back in: " + A.UseAt(G()!, W(TankAt + new Vector3(0, 1.0f, 0)))); } if (_tst is 4 or 9) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-127

Object Class: Safe

Special Containment Procedures: SCP-127 is kept in Weapons Locker 7-C, hanging in a tank of water rich in calcium and protein. Only the staff assigned to its research may handle it.

Description: SCP-127 looks like an MP5K-PDW submachine gun. The outside is what you would expect. The inside is alive. No part of the mechanism has been replaced; it seems to have been grown.

It fires what look very much like human teeth. No DNA match has been found for any of them.

The gun can be fired single shot or automatic. Moving the selector makes it groan, audibly. The magazine can't be removed. It holds 60 rounds, which grow back over time, faster when it is well fed. It will not fire while it is resting.

It makes small wet sounds at irregular intervals. This is normal.";

    const string Recovery = @"RECOVERY REPORT

Found at the house of a Mr. James [REDACTED], after neighbours reported gunfire on the 17th of November 1991. Officers were fired at from an upstairs room, and returned fire.

Mr. James was in a chair by the window, with SCP-127 across his knees. He had not been hit. The cause of death was a heart attack.

The date of death was the 8th of November.

No answer has been found to who did the shooting.";

    const string Feed = @"FEEDING SHEET, SCP-127

Twice a week, a spoonful of each jar in the tank. Not both spoons at once: it gets greedy.

It will also take:
  milk (warm is best; the machine on the other side of the zone does a good one)
  bread, dates, anything soft
  the contents of a first aid kit. We don't know which part. It takes all of it.

It will not take: coffee, batteries, Dr. Hale's sandwiches.

If it has been shot empty, let it be. It whines. It isn't in pain, as far as we know. When it has ten or so teeth again it'll be itself.";
}
