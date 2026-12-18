using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-004 "The 12 Rusted Keys and the Door" (deusprogrammer). LCZ room with the barn door
/// (SCP-004-1) and an office with a Level 4 key locker holding 2-3 random keys (-2..-13) and the
/// 1949 test log. A key on the door: most tear you apart; -7 opens the vast black room (only the
/// doorframe and you are lit) with SCP-004-14, the box that is bigger inside (a loot cache; things
/// left in it are lost); -12 lets you live, catatonic, after a glimpse of a huge green shape.
/// SCP-005 opens it safely into the -7 room (user).
/// </summary>
public sealed class Scp004 : AnnexModule
{
    public override int EntranceKey => 1; // lore: Level 1 for access to the door, Level 4 for the keys
    public override string Number => "004";
    public override string Title => "The 12 Rusted Keys and the Door";
    public override float Width => 16f;
    public override float Depth => 16f;
    public override Aabb? Realm => new Aabb(new Vector3(-61f, -61f, -61f), new Vector3(122f, 12f, 122f));   // measured with --annex-realms (2026-12-11)

    const float H = 4f;
    static readonly Vector3 DoorAt = new(-2.5f, 0, 15.85f);
    static readonly Vector3 Void = new(0, -60, 0); // the black room's floor centre (local)
    bool _lockerOpen;
    bool _boxOpened;
    float _fadeT;
    Node3D _voidRoot = null!;
    OmniLight3D _playerGlow = null!;
    Vector3 _boxAt;
    readonly List<ItemNode> _boxItems = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.5f, 0, 11.6f), new Vector3(-2.5f, 1.5f, 15.85f));

    public override void Build()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        var ceil = AnnexKit.Mat("ceiling.jpg");
        Shell(floor, wall, ceil, H);
        // office (x 3..8) with a doorway
        Partition(new Vector3(3, 0, 0), new Vector3(3, 0, 16), H, wall, new AnnexKit.Hole(3f, 2.4f, 0, 2.9f));
        Kit.Light(new Vector3(-2.5f, H - 0.15f, 8), new Color(1f, 0.96f, 0.9f), 1.1f, 11);
        Kit.Light(new Vector3(5.5f, H - 0.15f, 8), new Color(1f, 0.96f, 0.9f), 1.0f, 8);

        // the barn door (SCP-004-1) against the far wall, in its own timber frame
        Model("barndoor004", DoorAt + new Vector3(0, 0, -0.05f), 0, true);
        Kit.Plate("SCP-004-1\nDO NOT OPEN WITHOUT O5 APPROVAL", DoorAt + new Vector3(0, 3.35f, 0.13f), 180, 1.4f, AnnexPlates.Style.Danger);
        Kit.LabelPlate("004", DoorAt + new Vector3(2.0f, 1.75f, 0.13f), 180);
        // hazard markings on the floor in front of it
        Kit.Box(DoorAt + new Vector3(0, 0.005f, -1.2f), new Vector3(3f, 0.01f, 2.2f), AnnexMesh.Tex("hazard.png", 3f, 0.8f), collide: false);
        Click(DoorAt + new Vector3(0.12f, 1.25f, -0.2f), 2.2f, UseDoor);

        // office: desk, the key locker
        Model("desk", new Vector3(5.5f, 0, 13), 0, true); // knee side toward the chair (-z)
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(5.5f, 0, 12.1f), 180, 1f, false); // faces the desk
        Doc("SCP-004 Test Log, 1949", TestLog, new Vector3(5.2f, 0.85f, 13));
        Model("locker", new Vector3(7.62f, 0, 6), 90, true, 1.0f);
        Kit.Prop("GFX\\map\\ButtonKeycard.x", new Vector3(7.96f, 1.1f, 6.75f), -90, 1f, false); // on the wall beside it
        Kit.Plate("KEY LOCKER\nLEVEL 4", new Vector3(7.29f, 1.72f, 6), -90, 0.45f, AnnexPlates.Style.Black);
        Click(new Vector3(7.25f, 1.1f, 6), 1.8f, OpenLocker);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(7.4f, 0, 2), 90, 1f, true); // drawers to the room
        Item("Level 4 Key Card", "key4", new Vector3(-6.5f, 0.05f, 3)); // for testing (annex)

        BuildVoid();
    }

    const string TestLog =
        "SCP-004 — Test Log, ██/██/1949\n\n" +
        "Each key was tried in turn on SCP-004-1 by Class-D personnel.\n\n" +
        "Key -2: subject did not return. Remains recovered from several locations across the site.\n" +
        "Key -3, -4, -5, -6: as above.\n" +
        "Key -7: subject returned after 41 minutes. Describes a vast black room, only the doorframe and themselves " +
        "lit, and a wooden box 'larger inside than out' (designated SCP-004-14). Objects left in the box were not recovered.\n" +
        "Key -8 to -11: did not return.\n" +
        "Key -12: subject returned catatonic. Before losing speech, repeated 'green', 'the size of it'.\n" +
        "Key -13: did not return.\n\n" +
        "Recommendation: the keys are to be stored separately, Level 4 access.\n\n" +
        "— original article by deusprogrammer (CC BY-SA 3.0)";

    void OpenLocker()
    {
        if (_lockerOpen) { Say("The locker is open."); return; }
        if (Inv.SelectedKeyLevel() < 4) { Say("The locker needs a Level 4 keycard. (Hold one and click.)"); return; }
        Inv.SelectedItem = null;
        _lockerOpen = true;
        Sfx.Play2D(Player, "SFX\\Interact\\KeyCardUse1.ogg");
        var keys = Enumerable.Range(2, 12).OrderBy(_ => Rng.Next()).Take(Rand(2, 3)).ToList();
        for (int i = 0; i < keys.Count; i++) Item($"SCP-004-{keys[i]}", "scp004key", new Vector3(6.9f, 0.9f + i * 0.02f, 5.6f + i * 0.4f));
        Say($"The locker holds {keys.Count} rusted keys.", 5);
    }

    void UseDoor()
    {
        var held = Inv.SelectedItem;
        string tn = held?.Data.TempName ?? "";
        if (tn != "scp004key" && tn != "scp005") { Say("An old barn door, padlocked, with a dozen keyholes. (Hold a key and click.)"); return; }
        Inv.SelectedItem = null;
        Sfx.Play2D(Player, "SFX\\Door\\WoodenDoorOpen.ogg");
        if (tn == "scp005") { Say("The ornate key turns in a keyhole that wasn't there a moment ago.", 5); EnterVoid(); return; }
        int n = int.Parse(held!.Data.Name.Split('-').Last());
        if (n == 7) { EnterVoid(); return; }
        if (n == 12)
        {
            A.Ui.Caption("Beyond the door: a green so vast it has no edges. Something in it turns toward you.", 5);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 2500);
            AnnexEffects.Slow(0.35f, 70 * 60);
            Player.Sanity -= 700;
            Player.CameraShake = 3;
            Sfx.Play2D(Player, "SFX\\Horror\\Horror" + Rand(0, 16) + ".ogg");
            Say("You stumble back. You can't remember closing the door.", 8);
            return;
        }
        // pieces turn up across the site: blood in other rooms, some of them locked
        foreach (var m in A.Modules.FindAll(x => x != this).OrderBy(_ => Rng.Next()).Take(4))
        {
            var at = ToBlitz(m.W(new Vector3(Rnd(-m.Width / 3, m.Width / 3), 0.01f, Rnd(2, m.Depth - 2))));
            ScpcbD.World.Decals.Spawn(A, Rand(1, 2), at, 90, Rnd(0, 360), 0, Rnd(0.5f, 0.9f));
        }
        Player.KillAs(DeathKind.Crush, null, "Subject D-9341 opened SCP-004-1 with key SCP-004-" + n + ". Pieces of the subject were later recovered across the site, in rooms that had been locked at the time.");
    }

    // ---------------------------------------------------------------- the black room

    void BuildVoid()
    {
        _voidRoot = new Node3D { Name = "Void", Position = Void };
        Root.AddChild(_voidRoot);
        var black = AnnexKit.Flat(new Color(0.09f, 0.085f, 0.08f)); // a touch brighter (user 2026-12-08): the floor reads at the edge of your light
        var vk = new AnnexKit(_voidRoot);
        vk.Slab(-60, -60, 60, 60, 0, black, true, 8);
        // invisible walls far out so you can't walk forever
        foreach (var (c, s) in new[] { (new Vector3(0, 5, -60), new Vector3(120, 10, 1)), (new Vector3(0, 5, 60), new Vector3(120, 10, 1)), (new Vector3(-60, 5, 0), new Vector3(1, 10, 120)), (new Vector3(60, 5, 0), new Vector3(1, 10, 120)) })
            vk.Collider(c, s);
        // the doorframe you came through, lit from above
        var wood = AnnexKit.Mat("wood.jpg", new Color(0.8f, 0.66f, 0.52f)); // the way back stands out (user: brighter frame)
        vk.Box(new Vector3(-1.2f, 1.475f, 0), new Vector3(0.2f, 2.95f, 0.25f), wood); // posts stop under the lintel (no overlapping faces)
        vk.Box(new Vector3(1.2f, 1.475f, 0), new Vector3(0.2f, 2.95f, 0.25f), wood);
        vk.Box(new Vector3(0, 3.05f, 0), new Vector3(2.6f, 0.2f, 0.29f), wood);
        var lit = new SpotLight3D { Position = new Vector3(0, 6, 0.5f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0), SpotRange = 12, SpotAngle = 28, LightEnergy = 5 };
        _voidRoot.AddChild(lit);
        var back = new Node3D { Position = new Vector3(0, 1.3f, 0) };
        _voidRoot.AddChild(back);
        Click(back, 2.0f, LeaveVoid);
        // SCP-004-14, a plain wooden box some distance away (only visible up close)
        _boxAt = Void + new Vector3(Rnd(-5, 5), 0, 11);
        _voidRoot.AddChild(new OmniLight3D { Position = _boxAt - Void + new Vector3(0, 2.2f, 0), LightEnergy = 0.55f, OmniRange = 4.5f, LightColor = new Color(0.9f, 0.8f, 0.6f) });
        Kit.Box(_boxAt + new Vector3(0, 0.45f, 0), new Vector3(1.3f, 0.9f, 0.9f), AnnexMesh.Tex("planks.png", 1f, 0.95f, 0, new Color(0.75f, 0.65f, 0.55f)));
        Kit.Box(_boxAt + new Vector3(0, 0.92f, 0), new Vector3(1.1f, 0.03f, 0.7f), AnnexMesh.Solid(new Color(0, 0, 0)), collide: false); // the open top: pitch black inside
        Click(_boxAt + new Vector3(0, 0.95f, 0), 2.2f, OpenBox);
        _playerGlow = new OmniLight3D { LightEnergy = 0, OmniRange = 6f, LightColor = new Color(0.9f, 0.85f, 0.8f) };
        Root.AddChild(_playerGlow);
    }

    bool InVoid => PlayerLocal.Y < Void.Y + 20;

    void EnterVoid()
    {
        _fadeT = 1;
        Player.Teleport(W(Void + new Vector3(0, 0.05f, 1.5f)), Mathf.DegToRad(Player.YawDeg));
        Say("A vast black room. Only the doorframe behind you is lit.", 6);
    }

    void LeaveVoid()
    {
        Sfx.Play2D(Player, "SFX\\Door\\WoodenDoorClose.ogg");
        Player.Teleport(W(DoorAt + new Vector3(0, 0.05f, -1.4f)), Root.GlobalRotation.Y);
        _fadeT = 1;
    }

    void OpenBox()
    {
        if (_boxOpened) { Say("The box is deeper than it is tall. You can't see the bottom."); return; }
        _boxOpened = true;
        Sfx.Play2D(Player, "SFX\\Door\\WoodenDoorBudge.ogg");
        (string n, string t)[] loot = { ("S-NAV 310 Navigator", "nav"), ("Level 5 Key Card", "key5"), ("Gas Mask", "gasmask"), ("First Aid Kit", "firstaid"), ("9V Battery", "bat"), ("Ballistic Vest", "vest"), ("SCP-500-01", "scp500") };
        foreach (var (n, t) in loot.OrderBy(_ => Rng.Next()).Take(3))
            _boxItems.Add(Item(n, t, _boxAt + new Vector3(Rnd(-0.4f, 0.4f), 0.95f, Rnd(-0.25f, 0.25f))));
        Say("The box is bigger inside than out. Things rest on a ledge just below the rim.", 6);
    }

    public override void Tick(float ft)
    {
        if (_fadeT > 0) { _fadeT = Mathf.Max(0, _fadeT - 0.03f * ft); A.Ui.Fade = _fadeT; }
        bool inVoid = InVoid && Player.GlobalPosition.DistanceTo(W(Void)) < 120;
        _playerGlow.LightEnergy = inVoid ? 1.7f : 0;
        if (inVoid) _playerGlow.GlobalPosition = Player.Camera.GlobalPosition + Vector3.Up * 0.3f;
        if (!inVoid || !_boxOpened) return;
        // things left in the box are lost: dropped items that land in it vanish
        foreach (var it in Facility.Items.ToList())
        {
            if (_boxItems.Contains(it) || !GodotObject.IsInstanceValid(it)) continue;
            var lp = L(it.GlobalPosition);
            if (Mathf.Abs(lp.X - _boxAt.X) < 0.8f && Mathf.Abs(lp.Z - _boxAt.Z) < 0.6f && lp.Y < _boxAt.Y + 1.4f)
            {
                Facility.RemoveItem(it);
                Say("It slips into the box and is gone.", 4);
            }
        }
        _boxItems.RemoveAll(i => !GodotObject.IsInstanceValid(i) || !Facility.Items.Contains(i));
    }

    public override void Test(string arg)
    {
        if (arg.StartsWith("key"))
        {
            string name = arg == "key005" ? "SCP-005" : "SCP-004-" + arg[3..];
            var it = Item(name, arg == "key005" ? "scp005" : "scp004key", PlayerLocal + Vector3.Up);
            Inv.PickItem(it);
            Inv.SelectedItem = it;
            UseDoor();
        }
        else if (arg == "locker") { var c = Item("Level 4 Key Card", "key4", PlayerLocal + Vector3.Up); Inv.PickItem(c); Inv.SelectedItem = c; OpenLocker(); }
        else if (arg == "box") { EnterVoid(); OpenBox(); }
    }

    public override string Describe() => $"locker {(_lockerOpen ? "open" : "shut")} void {InVoid}";
}
