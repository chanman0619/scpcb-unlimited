using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-025 "Broken Wardrobe" (thattallfellow; image PxHere). A keypad storage room (the entry code
/// goes only to research and security staff); the wardrobe's door hangs ajar, garments spilled on
/// the floor, and the abridged test log. Every garment belonged to someone who died, and wearing it
/// starts that death over: after a while the garment's flaw shapes an ordinary accident. The moth-
/// eaten 1970s sweater vest (worn, it takes the edge off a blow) lets the next bullets straight
/// through its holes; the wool scarf makes the next thing that grabs you kill you; the glove with a
/// fingertip missing gets the hand caught in the next door that closes beside you; the boots with
/// the split sole take the next sharp thing on the floor clean through. Taking it off changes
/// nothing: the fate has to be lived through. One garment, the scarf, has wandered off: it's on a
/// desk somewhere else.
/// </summary>
public sealed class Scp025 : AnnexModule
{
    public override string Number => "025";
    public override string Title => "Broken Wardrobe";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 7f;
    // the article: entry codes to authorised research and security staff only (a keypad, no keycard)
    public override string EntranceCode => Code;
    /// <summary>The wardrobe room's entrance code: rolled from the map seed when the module is created (was once per
    /// process, so a later load changed it while the player's notes and the hints elsewhere had the old one).</summary>
    public static string Code = "0000";
    public Scp025() { Code = Rng.Next(1000, 10000).ToString(); }

    const float H = 3f;
    static readonly Vector3 WardAt = new(0, 0, 6.2f);

    sealed class Fate { public string Name = ""; public bool Worn, Armed, Done; public float T; }
    readonly Dictionary<string, Fate> _fates = new();
    float _lastInj, _walked;
    Vector3 _lastPos;
    readonly Dictionary<DoorNode, bool> _doorWas = new();
    List<Node3D> _hostiles = new();
    float _scanT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.8f, 0, 1.4f), new Vector3(0, 1.0f, WardAt.Z - 0.3f));

    static readonly string[] Garments = { "1970s Sweater Vest", "Wool Scarf", "Leather Work Gloves", "Old Work Boots" };

    public override void Build()
    {
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.8f), new Color(1f, 0.96f, 0.88f), 1.0f, 8);
        foreach (var g in Garments) _fates[g] = new Fate { Name = g };

        BuildWardrobe();

        // spilled garments (the scarf is missing: it's on a desk elsewhere)
        Item("1970s Sweater Vest", "scp025", WardAt + new Vector3(-0.6f, 0.05f, -1.2f));
        Item("Leather Work Gloves", "scp025", WardAt + new Vector3(0.4f, 0.05f, -1.0f));
        Item("Old Work Boots", "scp025", WardAt + new Vector3(1.1f, 0.05f, -1.6f));
        // a coat in a heap, half out of the wardrobe
        AnnexModels5.Cloth(Root, new Vector2[] { new(-0.34f, -0.2f), new(0.05f, -0.3f), new(0.36f, -0.14f), new(0.3f, 0.22f), new(-0.05f, 0.3f), new(-0.38f, 0.12f) },
            0.05f, AnnexMesh.Solid(new Color(0.24f, 0.26f, 0.32f), 1f), 0.035f, 251, WardAt + new Vector3(-0.25f, 0, -1.25f), new Vector3(0, 20, 0), puff: 0.05f);
        Model("desk", new Vector3(-Width / 2 + 0.9f, 0, 2.0f), -90, true);   // knee side to the room (user 2026-12-11)
        Doc("Document SCP-025", DocText, new Vector3(-Width / 2 + 0.9f, 0.78f, 1.7f));
        Doc("025 Test Log (abridged)", TestLog, new Vector3(-Width / 2 + 0.9f, 0.78f, 2.4f));
        Kit.Plate("SCP-025\nTESTING ONLY - KEEP SHUT", new Vector3(WardAt.X, 2.62f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution); // on the back wall, over the wardrobe (user 2026-12-11)
    }

    /// <summary>The wardrobe (user 2026-12-11: "needs better modeling"): an old two-door walnut wardrobe on
    /// a plinth with bun feet, a stepped cornice, frame-and-panel doors with brass handles and a keyhole
    /// escutcheon. The left door hangs open, dropped on a broken top hinge, a mirror on its inside; a
    /// crack runs down the right door. Inside: a hanging rail with empty wooden hangers, a shelf.</summary>
    void BuildWardrobe()
    {
        var wood = AnnexMesh.Tex("walnut025.png", 1f, 0.7f);
        var darkWood = AnnexMesh.Tex("walnut025.png", 1f, 0.75f, 0f, new Color(0.6f, 0.55f, 0.5f));
        var inside = AnnexMesh.Solid(new Color(0.09f, 0.06f, 0.04f), 1f);
        var brass = AnnexMesh.Solid(new Color(0.62f, 0.48f, 0.22f), 0.45f);
        float ww = 1.4f, wh = 2.0f, wd = 0.6f, baseH = 0.14f, t = 0.03f;
        var c = WardAt + new Vector3(0, 0, -wd / 2 + 0.25f);   // the carcass centre (x, floor, z)
        float front = c.Z - wd / 2, y0 = baseH;
        // the plinth on four bun feet
        foreach (float fx in new[] { -ww / 2 + 0.1f, ww / 2 - 0.1f }) foreach (float fz in new[] { front + 0.08f, c.Z + wd / 2 - 0.08f })
            AnnexMesh.Ball(Root, new Vector3(c.X + fx, 0.045f, fz), 0.05f, darkWood, new Vector3(1, 0.9f, 1));
        Kit.Box(new Vector3(c.X, 0.065f + 0.04f, c.Z), new Vector3(ww + 0.06f, 0.08f, wd + 0.04f), darkWood, 1f, true);
        Kit.Box(new Vector3(c.X, 0.17f - 0.04f + 0.005f, c.Z - 0.005f), new Vector3(ww + 0.02f, 0.03f, wd + 0.02f), wood, 1f, false);
        // the carcass: sides, back, bottom, top (collision on the outside shell)
        Kit.Box(new Vector3(c.X - ww / 2 + t / 2, y0 + wh / 2, c.Z), new Vector3(t, wh, wd), wood, 1f, true);
        Kit.Box(new Vector3(c.X + ww / 2 - t / 2, y0 + wh / 2, c.Z), new Vector3(t, wh, wd), wood, 1f, true);
        Kit.Box(new Vector3(c.X, y0 + wh / 2, c.Z + wd / 2 - 0.01f), new Vector3(ww - 2 * t, wh, 0.02f), inside, 1f, true);
        Kit.Box(new Vector3(c.X, y0 + t / 2, c.Z), new Vector3(ww - 2 * t, t, wd - 0.02f), wood, 1f, true);
        Kit.Box(new Vector3(c.X, y0 + wh - t / 2, c.Z), new Vector3(ww - 2 * t, t, wd - 0.02f), wood, 1f, true);
        Kit.Box(new Vector3(c.X, y0 + wh / 2, c.Z + wd / 2 - 0.022f), new Vector3(ww - 2 * t - 0.002f, wh - 2 * t, 0.002f), inside, 1f, false);
        // the stepped cornice
        for (int k = 0; k < 3; k++)
            Kit.Box(new Vector3(c.X, y0 + wh + 0.025f + k * 0.04f, c.Z - 0.01f * k), new Vector3(ww + 0.04f + k * 0.035f, 0.04f, wd + 0.03f + k * 0.03f), k == 1 ? darkWood : wood, 1f, false);
        // inside: a shelf, the hanging rail and two empty hangers
        Kit.Box(new Vector3(c.X, y0 + wh - 0.32f, c.Z + 0.02f), new Vector3(ww - 2 * t - 0.004f, 0.02f, wd - 0.08f), wood, 1f, false);
        AnnexMesh.Cyl(Root, new Vector3(c.X, y0 + wh - 0.42f, c.Z + 0.02f), 0.012f, ww - 2 * t - 0.004f, brass, new Vector3(0, 0, 90), 10);
        foreach (float hx in new[] { -0.35f, 0.12f })
        {
            var hy = y0 + wh - 0.42f; var hz = c.Z + 0.02f;
            AnnexMesh.Inst(AnnexMesh.Tube(new List<Vector3> { new(c.X + hx, hy, hz), new(c.X + hx, hy - 0.05f, hz) }, _ => 0.003f, 5), brass, Root);
            AnnexMesh.Inst(AnnexMesh.Tube(new List<Vector3> { new(c.X + hx - 0.2f, hy - 0.16f, hz), new(c.X + hx, hy - 0.06f, hz), new(c.X + hx + 0.2f, hy - 0.16f, hz) }, _ => 0.008f, 6), wood, Root);
        }
        // a door: stiles and rails round two raised panels, a brass handle on the meeting edge
        void Door(Node3D parent, float w, bool left, bool cracked)
        {
            float h = wh - 0.02f, dt = 0.025f, st = 0.07f;
            Vector3 P(float x, float y) => new(x, y, 0);
            Kit.Box(P(0, h / 2), new Vector3(w, h, dt * 0.6f), darkWood, 1f, false, parent);                              // the panel board behind
            Kit.Box(P(-w / 2 + st / 2, h / 2), new Vector3(st, h, dt), wood, 1f, false, parent);                            // stiles
            Kit.Box(P(w / 2 - st / 2, h / 2), new Vector3(st, h, dt), wood, 1f, false, parent);
            foreach (float ry in new[] { st / 2, h * 0.42f, h - st / 2 })
                Kit.Box(P(0, ry), new Vector3(w - 2 * st + 0.002f, st, dt - 0.002f), wood, 1f, false, parent);          // rails
            foreach (var (py0, py1) in new[] { (st, h * 0.42f - st / 2), (h * 0.42f + st / 2, h - st) })
            {
                float ph = py1 - py0 - 0.05f;
                Kit.Box(new Vector3(0, (py0 + py1) / 2, -0.004f), new Vector3(w - 2 * st - 0.05f, ph, dt * 0.6f + 0.008f), wood, 1f, false, parent); // raised field
            }
            float hxp = left ? w / 2 - 0.05f : -w / 2 + 0.05f;
            AnnexMesh.Cyl(parent, new Vector3(hxp, h * 0.5f, -dt / 2 - 0.02f), 0.008f, 0.12f, brass, null, 10);
            foreach (float yy in new[] { h * 0.5f - 0.06f, h * 0.5f + 0.06f })
                AnnexMesh.Box(parent, new Vector3(hxp, yy, -dt / 2 - 0.01f), new Vector3(0.012f, 0.012f, 0.02f), brass);
            if (!left)
            {
                AnnexMesh.Box(parent, new Vector3(hxp, h * 0.44f, -dt / 2 - 0.002f), new Vector3(0.03f, 0.05f, 0.003f), brass);   // escutcheon
                AnnexMesh.Box(parent, new Vector3(hxp, h * 0.44f, -dt / 2 - 0.0045f), new Vector3(0.006f, 0.02f, 0.002f), inside);
            }
            if (cracked)
            {
                var crack = new Node3D { Position = new Vector3(0.05f, h * 0.68f, -dt / 2 - 0.006f), RotationDegrees = new Vector3(0, 0, 12) };
                parent.AddChild(crack);
                AnnexMesh.Box(crack, Vector3.Zero, new Vector3(0.006f, h * 0.5f, 0.003f), inside);
            }
        }
        // the right door shut, the left one open, sagging on its broken top hinge, a mirror inside it
        var right = new Node3D { Position = new Vector3(c.X + ww / 4, y0 + 0.01f, front - 0.014f) };
        Root.AddChild(right);
        Door(right, ww / 2 - 0.01f, false, true);
        var hinge = new Node3D { Position = new Vector3(c.X - ww / 2 + 0.005f, y0 + 0.01f, front - 0.014f), RotationDegrees = new Vector3(0, -62, 3) };
        Root.AddChild(hinge);
        var leftDoor = new Node3D { Position = new Vector3(ww / 4, 0, 0) };
        hinge.AddChild(leftDoor);
        Door(leftDoor, ww / 2 - 0.01f, true, false);
        var mirror = AnnexMesh.Box(leftDoor, new Vector3(0, (wh - 0.02f) * 0.62f, 0.016f), new Vector3(ww / 2 - 0.2f, 0.9f, 0.004f), AnnexMesh.Solid(new Color(0.55f, 0.58f, 0.6f), 0.12f, 0.6f));
        foreach (float hy in new[] { 0.15f, wh - 0.2f })
            AnnexMesh.Box(Root, new Vector3(c.X - ww / 2 + 0.01f, y0 + hy, front - 0.02f), new Vector3(0.016f, 0.07f, 0.02f), brass);
    }

    bool _scarfPlaced;
    void PlaceScarf()
    {
        _scarfPlaced = true;
        // on a desk in another annex room, or in its own corridor if it stands alone
        var other = A.Modules.Where(m => m != this && m.Root != null).OrderBy(_ => Rng.Next()).FirstOrDefault();
        if (other != null) { var at = other.W(new Vector3(other.Width / 2 - 0.6f, 0.05f, 1.0f)); Item("Wool Scarf", "scp025", L(at)); GD.Print($"[025] the scarf is in SCP-{other.Number}'s room"); }
        else Item("Wool Scarf", "scp025", new Vector3(1.5f, 0.05f, -1.5f));
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "scp025") return false;
        string g = Garments.FirstOrDefault(n => item.Data.Name.StartsWith(n)) ?? "";
        if (!_fates.TryGetValue(g, out var f)) return false;
        f.Worn = !f.Worn;
        item.Data.Name = f.Worn ? g + " (worn)" : g;
        Sfx.Play2D(Root, "SFX\\Interact\\PickItem0.ogg");
        if (f.Worn && f.T == 0 && !f.Done)
        {
            f.T = 70 * Rnd(50, 140);
            GD.Print($"[025] {g} put on: fate in {f.T / 70:0}s");
        }
        Say(f.Worn ? g switch
        {
            "1970s Sweater Vest" => "You pull the vest on. It's thicker than it looks - it'd take the sting out of a blow. Two moth holes sit right over your stomach.",
            "Wool Scarf" => "You wind the scarf round your neck. It's warm, and much longer than it needs to be.",
            "Leather Work Gloves" => "The gloves fit like they were made for you. The right one is missing the tip of its middle finger.",
            _ => "You lace the boots up. The left sole is split across the ball of the foot; you can feel the floor through it.",
        } : $"You take the {g.ToLowerInvariant()} off. It doesn't feel like it makes any difference.", 6);
        Inv.SelectedItem = null;
        return true;
    }

    float _doorScanT; List<DoorNode>? _doorsNear;
    public override void Tick(float ft)
    {
        if (!_scarfPlaced) PlaceScarf();
        var p = Player;
        float inj = p.Injuries, dInj = inj - _lastInj;
        // the vest worn: a blow does a quarter less
        if (dInj > 0 && _fates["1970s Sweater Vest"].Worn && !_fates["1970s Sweater Vest"].Armed) { p.Injuries -= dInj * 0.25f; inj = p.Injuries; dInj *= 0.75f; }

        foreach (var f in _fates.Values)
        {
            if (f.T > 0 && !f.Armed && !f.Done && (f.T -= ft) <= 0) { f.Armed = true; GD.Print($"[025] {f.Name}: the fate is waiting"); }
        }
        if ((_scanT -= ft) <= 0) { _scanT = 70; _hostiles = Hostiles(); }

        // the vest: the next shot goes through a moth hole, and the next, and the next
        var vest = _fates["1970s Sweater Vest"];
        if (vest.Armed && !vest.Done && dInj > 0.05f && ArmedNear(30))
        {
            vest.Done = true;
            p.Injuries += 2.2f; p.Bloodloss = Mathf.Min(100, p.Bloodloss + 35);
            Say("The bullet goes in clean through one of the moth holes. So does the next one.", 6);
            GD.Print("[025] the vest's fate: shot through the holes");
        }
        // the scarf: the next thing to grab you has you by the scarf
        var scarf = _fates["Wool Scarf"];
        if (scarf.Armed && !scarf.Done && p.KillTimer >= 0 && _hostiles.Any(h => GodotObject.IsInstanceValid(h) && h.Visible && h.GlobalPosition.DistanceTo(p.GlobalPosition) < 1.4f))
        {
            scarf.Done = true;
            GD.Print("[025] the scarf's fate");
            p.KillAs(DeathKind.Choke, null, "Subject D-9341 was found strangled with a long wool scarf, its other end caught fast. The scarf was later identified as an item from SCP-025.");
        }
        // the glove: the next door to close beside you takes the hand
        var glove = _fates["Leather Work Gloves"];
        // only doors within 12 m, found twice a second (all ~1400 every tick was 3 ms; 2026-12-13)
        if ((_doorScanT -= ft) <= 0 || _doorsNear == null)
        {
            _doorScanT = 35;
            _doorsNear = Facility.Doors.Where(d => d.GlobalPosition.DistanceSquaredTo(p.GlobalPosition) < 144).ToList();
            foreach (var k in _doorWas.Keys.Where(k => !_doorsNear.Contains(k)).ToList()) _doorWas.Remove(k);
        }
        foreach (var d in _doorsNear)
        {
            if (!GodotObject.IsInstanceValid(d)) continue;
            if (d.GlobalPosition.DistanceTo(p.GlobalPosition) > 1.8f) { _doorWas.Remove(d); continue; }
            bool was = _doorWas.TryGetValue(d, out var w) && w;
            _doorWas[d] = d.Open;
            if (glove.Armed && !glove.Done && was && !d.Open)
            {
                glove.Done = true;
                p.Injuries += 1.1f; p.Bloodloss = Mathf.Min(100, p.Bloodloss + 25);
                p.CameraShake = Mathf.Max(p.CameraShake, 4);
                Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg");
                Say("The door slams on your hand, right where the glove's fingertip is missing. The tip of your finger goes with it.", 6);
                GD.Print("[025] the glove's fate: a door");
            }
        }
        // the boots: something sharp on the floor, through the split
        var boots = _fates["Old Work Boots"];
        if (boots.Armed && !boots.Done)
        {
            _walked += new Vector2(p.GlobalPosition.X - _lastPos.X, p.GlobalPosition.Z - _lastPos.Z).Length();
            if (_walked > 25)
            {
                boots.Done = true;
                p.Injuries += 0.9f; p.Bloodloss = Mathf.Min(100, p.Bloodloss + 18);
                AnnexEffects.Slow(0.6f, 70 * 70);
                Sfx.Play2D(Root, "SFX\\General\\GlassBreak.ogg", 0.5f);
                Say("Something on the floor crunches, and a sliver of glass goes straight up through the split in your sole.", 6);
                GD.Print("[025] the boots' fate: glass");
            }
        }
        _lastPos = p.GlobalPosition;
        _lastInj = p.Injuries;
    }

    bool ArmedNear(float r) =>
        NpcMtf.All.Any(m => GodotObject.IsInstanceValid(m) && m.GlobalPosition.DistanceTo(Player.GlobalPosition) < r)
        || NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Guard && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < r);

    List<Node3D> Hostiles()
    {
        var list = new List<Node3D>();
        // the roaming SCPs live beside the human NPCs under one parent: scan that one level. Walking the whole
        // scene (~50k nodes) once a second was a 60-100 ms hitch every second (user 2026-12-11: "frame drops")
        var root = NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent();
        if (root == null) return list;
        foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(root))
            if (c is Npc173 or Npc106 or Npc049 or NpcZombie or Npc939 or Npc966 or Npc096) list.Add((Node3D)c);
        return list;
    }

    public override string Describe() => string.Join(" ", _fates.Values.Select(f => $"{f.Name.Split(' ')[^1]}:{(f.Done ? "done" : f.Armed ? "ARMED" : f.T > 0 ? $"{f.T / 70:0}s" : f.Worn ? "worn" : "-")}")) + $" code {Code}";

    public override void Test(string arg)
    {
        foreach (var f in _fates.Values)
            if (arg == "arm" || f.Name.ToLowerInvariant().Contains(arg)) { f.Worn = true; f.Armed = true; }
        if (arg == "arm") GD.Print("[025] every fate armed (test)");
    }

    const string DocText = @"Item #: SCP-025

Object Class: Safe

Special Containment Procedures: SCP-025 is to be kept closed except during testing, as is the room it is stored in. Entry codes are given only to authorised research and security staff. No further protocols are required.

Description: SCP-025 is a broken-down wardrobe of no special make. Its contents change each time it is opened: always clothing, always worn before, and always - where traced - the property of someone who has since died.

A subject who wears an item from SCP-025 will, after a period, meet with an accident that mirrors the death of the item's previous owner, shaped by some flaw in the garment. Removing the garment does not prevent the accident. Subjects who survive the accident suffer no further effect.";

    const string TestLog = @"025 TEST LOG (abridged)

D-4412 - sweater vest, moth holes. Fine for 3 days. Shot in a security drill with blanks. A live round had been loaded by mistake. Through the hole.
D-4417 - silk tie. Lift doors.
D-4419 - boots, split sole. Stepped on a lab slide in Bio. Lived. Limped.
D-4425 - gloves, one fingertip missing. Blast door, Sector 3. Lived, minus the fingertip.
D-4431 - wool scarf. Wouldn't take it off. Found it later round the neck of a plush toy in the break room, of all places - nobody admits to putting it there.

Taking it off does NOTHING. Live through it, or don't.";
}
