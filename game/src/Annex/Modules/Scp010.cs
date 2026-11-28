using System.Collections.Generic;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-010 "Collars of Control" (Le Blue Dude). LCZ test chamber and observation booth; a locker
/// of six numbered collar boxes (some open); a collared D-class frozen mid-test; a dead
/// researcher with the remote (SCP-010-1). Tune the remote to the right collar (2-7) to take
/// control: Follow / Go there / Hold (stare) / Attack (armed wearers). The remote drains its
/// battery; a dead battery or a dropped remote makes the puppet panic and run. Sneaking: crouch to
/// lower noise and guards' detection range; sneak up behind an unaware guard and click with a
/// spare collar to take control of them. If they see you, they shoot. (A guard post in this
/// module is the test.)
/// </summary>
public sealed class Scp010 : AnnexModule
{
    public override string Number => "010";
    public override string Title => "Collars of Control";
    public override float Width => 18f;
    public override float Depth => 18f;

    const float H = 3.6f, Booth = 5f;

    sealed class Puppet
    {
        public NpcHuman Npc = null!;
        public int Collar;
        public enum Cmd { Idle, Follow, Goto, Hold, Panic }
        public Cmd Mode = Cmd.Idle;
        public Vector3 Target;      // world
        public float HoldYaw, PanicTimer;
    }

    readonly List<Puppet> _wearers = new();   // everyone wearing a collar
    Puppet? _tuned;                          // the one the remote controls
    int _remoteCollar = 2;
    NpcHuman _guard = null!;
    bool _guardAlert;
    int _collarsLeft = 2;

    public override void Build()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(floor, wall, AnnexKit.Mat("ceiling.jpg"), H);
        float hw = Width / 2;
        // booth/chamber wall with a window and a doorway
        Partition(new Vector3(-hw, 0, Booth), new Vector3(3, 0, Booth), H, wall,
            new AnnexKit.Hole(1f, 6f, 1.0f, 2.4f, true),
            new AnnexKit.Hole(8.6f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-hw + 8.6f + Annex.DoorHoleW / 2, 0, Booth), 0);
        // guard post: x 3..9 along the whole depth, doorway from the booth
        Partition(new Vector3(3, 0, 0), new Vector3(3, 0, Depth), H, wall, new AnnexKit.Hole(1.2f, 2.4f, 0, 2.9f));
        Kit.Light(new Vector3(-3, H - 0.15f, 2.5f), new Color(1f, 0.97f, 0.9f), 0.9f, 9);
        Kit.Light(new Vector3(-3, H - 0.15f, 11.5f), new Color(1f, 0.97f, 0.9f), 1.0f, 11);
        Kit.Light(new Vector3(6, H - 0.15f, 9), new Color(1f, 0.93f, 0.8f), 0.8f, 10);
        Kit.Sign("SCP-010 TEST CHAMBER", new Vector3(-5, 2.8f, Booth - 0.12f), 180, 0.0035f);
        Kit.Sign("SECURITY POST 4", new Vector3(3.12f, 3.1f, 2.4f), 90, 0.003f);

        // booth: console, the dead researcher, the remote, the collar locker
        Kit.Box(new Vector3(-5, 0.5f, Booth - 0.6f), new Vector3(5.5f, 1.0f, 0.8f), AnnexKit.Mat("metalpanels.jpg"));
        var doc = Corpse(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 2.6f), 120, "Dr. Oyelaran");
        doc.ChangeTexture(2); doc.SetFrame(0); doc.SetFrame(19);
        Item("SCP-010-1 Remote", "scp010remote", new Vector3(-0.8f, 0.05f, 2.2f)).Data.State = 100;
        Kit.Box(new Vector3(-8.3f, 0.9f, 2.5f), new Vector3(1.0f, 1.8f, 2.6f), AnnexKit.Mat("metal_darker.jpg"));
        Kit.Sign("SCP-010 COLLARS\n#1 RETIRED  #2-#7 IN USE", new Vector3(-7.78f, 1.6f, 2.5f), 90, 0.0028f);
        Click(new Vector3(-7.75f, 1.0f, 2.5f), 1.8f, Locker);
        int subjectCollar = Rand(2, 7);
        Doc("SCP-010 Test Log", TestLog(subjectCollar), new Vector3(-6, 1.02f, Booth - 0.6f));
        Doc("Document SCP-010", DocText, new Vector3(-4.2f, 1.02f, Booth - 0.6f));

        // the collared D-class, frozen mid-test
        var d = Human(NpcHuman.Kind.ClassD, new Vector3(-4, 0, 12), 180, "Collared D-class");
        _wearers.Add(new Puppet { Npc = d, Collar = subjectCollar, Mode = Puppet.Cmd.Hold, HoldYaw = d.Yaw });
        FitCollar(d);

        // the guard, facing away from the booth door
        _guard = Human(NpcHuman.Kind.Guard, new Vector3(6, 0, 13), 0, "Guard");
        _guard.Yaw = RootYawDeg + 180; // looks toward local +z (away from the doorway at z ~2.4)
        _guard.State = 99;
        Kit.Box(new Vector3(7.5f, 0.4f, 14.5f), new Vector3(1.6f, 0.8f, 0.8f), AnnexKit.Mat("wood.jpg"));
        Item("9V Battery", "bat", new Vector3(7.4f, 0.82f, 14.5f));
    }

    static string TestLog(int collar) =>
        "SCP-010 — Test 010-14\n\n" +
        $"Subject: D-4471. Collar: #{collar}. Remote: SCP-010-1, tuned to #{collar}.\n\n" +
        "13:02 Collar fitted. Subject resisted, then calmed.\n" +
        "13:05 'Walk to the far wall.' Subject complied. Reports 'my legs are doing it.'\n" +
        "13:09 'Hold.' Subject froze in place, eyes open.\n" +
        "13:11 ALARM. Lockdown. Dr. Oyelaran went to the door with the remote.\n" +
        "13:12 [no further entries]\n";

    const string DocText =
        "Item #: SCP-010\nObject Class: Safe\n\n" +
        "Special Containment Procedures: the collars are stored in numbered boxes in the test chamber's locker; " +
        "SCP-010-1 (the remote) is kept separately. Collars are only to be fitted to Class-D personnel.\n\n" +
        "Description: SCP-010 is a set of collars controlled by SCP-010-1. Once a collar is fitted it cannot be " +
        "removed without its key, and the wearer's body follows commands given through the remote, though " +
        "their mind stays their own. The remote runs on standard batteries. If the signal is lost, wearers " +
        "regain control of their bodies, usually in a state of panic.\n\n" +
        "— original article by Le Blue Dude (CC BY-SA 3.0)";

    static void FitCollar(NpcHuman n)
    {
        var mi = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.075f, OuterRadius = 0.115f }, Position = new Vector3(0, n.Type == NpcHuman.Kind.Guard ? 0.85f : 0.78f, -0.01f),
            MaterialOverride = AnnexKit.Flat(new Color(0.15f, 0.15f, 0.17f)) };
        n.AddChild(mi);
        var led = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.012f, Height = 0.024f }, Position = mi.Position + new Vector3(0, 0, -0.1f), MaterialOverride = AnnexKit.Flat(new Color(1, 0.2f, 0.1f), true) };
        n.AddChild(led);
    }

    void Locker()
    {
        if (_collarsLeft <= 0) { Say("The remaining boxes are empty."); return; }
        _collarsLeft--;
        var it = Item("SCP-010 Collar", "scp010collar", new Vector3(-7.6f, 1.0f, 2.5f));
        Inv.PickItem(it);
        Say("Six numbered boxes, some open. You take a spare collar.", 5);
    }

    // ---------------------------------------------------------------- the remote

    ItemNode? Remote()
    {
        foreach (var s in Inv.Slots) if (s?.Data.TempName == "scp010remote") return s;
        return null;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "scp010collar") return TryCollar();
        if (item.Data.TempName != "scp010remote") return false;
        Inv.SelectedItem = null;
        if (item.Data.State <= 0) { Say("The remote's screen is dead. It needs a battery."); return true; }
        var opts = new List<string>();
        string head = $"SCP-010-1 — tuned to collar #{_remoteCollar}. Battery {item.Data.State:0}%.";
        if (_tuned != null) { opts.AddRange(new[] { "Follow me", "Go there (where I'm looking)", "Hold and stare (where I'm looking)", "Attack" }); }
        opts.Add("Tune to the next collar");
        A.Ui.ShowDialog("", head + (_tuned != null ? $"\nSignal: {_tuned.Npc.Name} responds." : "\nNo response on this channel."), opts.ToArray(), pick =>
        {
            if (pick < 0) return;
            string o = opts[pick];
            if (o.StartsWith("Tune")) { _remoteCollar = _remoteCollar % 7 + 1; if (_remoteCollar == 1) _remoteCollar = 2; Retune(); Sfx.Play2D(Player, "SFX\\Interact\\Button2.ogg"); UseItem(item); return; }
            if (_tuned == null) return;
            Sfx.Play2D(Player, "SFX\\Interact\\Button.ogg");
            if (o.StartsWith("Follow")) _tuned.Mode = Puppet.Cmd.Follow;
            else if (o.StartsWith("Go")) { _tuned.Mode = Puppet.Cmd.Goto; _tuned.Target = AimPoint(); }
            else if (o.StartsWith("Hold")) { _tuned.Mode = Puppet.Cmd.Hold; _tuned.HoldYaw = Player.YawDeg; Say($"{_tuned.Npc.Name} turns and stares, unblinking."); }
            else if (o.StartsWith("Attack")) Say(_tuned.Npc.Type == NpcHuman.Kind.Guard ? "The guard raises their weapon, but there's no target in sight." : "The D-class is unarmed.");
        });
        return true;
    }

    void Retune()
    {
        _tuned = _wearers.Find(w => w.Collar == _remoteCollar && GodotObject.IsInstanceValid(w.Npc) && !w.Npc.IsDead);
        if (_tuned != null) { _tuned.Mode = Puppet.Cmd.Idle; Say($"Collar #{_remoteCollar}: signal acquired. {_tuned.Npc.Name} goes rigid."); }
    }

    Vector3 AimPoint()
    {
        var cam = Player.Camera;
        var to = cam.GlobalPosition - cam.GlobalBasis.Z * 25f;
        var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, to, 1, new Godot.Collections.Array<Rid> { Player.GetRid() }));
        return hit.Count > 0 ? (Vector3)hit["position"] : to;
    }

    // ---------------------------------------------------------------- sneaking and collaring

    bool TryCollar()
    {
        Inv.SelectedItem = null;
        foreach (var h in A.Humans)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || _wearers.Exists(w => w.Npc == h)) continue;
            if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) > 1.6f) continue;
            if (!Behind(h)) { Say("They'd see you coming. Get behind them."); return true; }
            if (!Player.Crouch && h.Type == NpcHuman.Kind.Guard) { Alert(h); return true; }
            var it = FindSlot("scp010collar");
            if (it != null) Inv.RemoveItem(it);
            int free = 2; while (_wearers.Exists(w => w.Collar == free) && free < 7) free++;
            _wearers.Add(new Puppet { Npc = h, Collar = free, Mode = Puppet.Cmd.Hold, HoldYaw = h.Yaw });
            h.State = 99;
            FitCollar(h);
            if (h == _guard) _guardAlert = false;
            Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg");
            Say($"The collar snaps shut around {h.Name}'s neck. It's #{free}.", 6);
            return true;
        }
        Say("There's no one close enough to put it on.");
        return true;
    }

    ItemNode? FindSlot(string tn) { foreach (var s in Inv.Slots) if (s?.Data.TempName == tn) return s; return null; }

    /// <summary>Is the player behind the NPC (more than ~110 degrees off its facing)?</summary>
    bool Behind(NpcHuman h)
    {
        float ya = Mathf.DegToRad(h.Yaw);
        var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
        var to = Player.GlobalPosition - h.GlobalPosition; to.Y = 0;
        return fwd.Dot(to.Normalized()) < -0.35f;
    }

    void Alert(NpcHuman g)
    {
        if (_guardAlert) return;
        _guardAlert = true;
        g.State = 1; // CB guard: turn and shoot while it can see you
        Sfx.Play3D(g, "SFX\\Character\\MTF\\Stop" + Rand(1, 6) + ".ogg", 12);
        Say("\"Hey! Freeze!\"", 3);
    }

    void UpdateGuardSenses(float ft)
    {
        if (!GodotObject.IsInstanceValid(_guard) || _guard.IsDead || _guardAlert || _wearers.Exists(w => w.Npc == _guard)) return;
        _guard.Animate(77, 201, 0.2f);
        float d = _guard.GlobalPosition.DistanceTo(Player.GlobalPosition);
        float ya = Mathf.DegToRad(_guard.Yaw);
        var fwd = new Vector3(-Mathf.Sin(ya), 0, -Mathf.Cos(ya));
        var to = (Player.GlobalPosition - _guard.GlobalPosition); to.Y = 0;
        bool front = fwd.Dot(to.Normalized()) > 0.3f;
        float sight = Player.Crouch ? 4f : 9f;
        bool loud = Player.CurrSpeed > 0.02f && !Player.Crouch && d < 8f;   // sprinting nearby
        if ((front && d < sight) || loud || d < (Player.Crouch ? 0.8f : 1.6f) && !Behind(_guard)) Alert(_guard);
    }

    // ---------------------------------------------------------------- puppets

    public override void Tick(float ft)
    {
        UpdateGuardSenses(ft);
        var remote = Remote();
        if (_tuned != null)
        {
            if (remote == null || remote.Data.State <= 0)
            {
                Say(remote == null ? "Without the remote, the collar's signal fails." : "The remote's battery dies.", 5);
                _tuned.Mode = Puppet.Cmd.Panic; _tuned.PanicTimer = 70 * 12;
                _tuned = null;
            }
            else remote.Data.State = Mathf.Max(0, remote.Data.State - 0.006f * ft);
        }
        foreach (var w in _wearers)
        {
            var n = w.Npc;
            if (!GodotObject.IsInstanceValid(n) || n.IsDead) continue;
            if (n == _guard && _guardAlert) continue;
            n.State = 99;
            Drive(w, ft);
        }
    }

    void Drive(Puppet w, float ft)
    {
        var n = w.Npc;
        bool guard = n.Type == NpcHuman.Kind.Guard;
        float speed = 0; Vector3? goal = null;
        switch (w.Mode)
        {
            case Puppet.Cmd.Follow:
                if (n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 2.6f) goal = Player.GlobalPosition;
                break;
            case Puppet.Cmd.Goto:
                if (new Vector2(n.GlobalPosition.X - w.Target.X, n.GlobalPosition.Z - w.Target.Z).Length() > 0.8f) goal = w.Target;
                else w.Mode = Puppet.Cmd.Hold;
                break;
            case Puppet.Cmd.Hold:
                n.Yaw = Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(w.HoldYaw), 0.1f) * 180 / Mathf.Pi;
                break;
            case Puppet.Cmd.Panic:
                w.PanicTimer -= ft;
                if (w.PanicTimer > 0) { var away = n.GlobalPosition * 2 - Player.GlobalPosition; goal = away; speed = 0.03f; }
                else w.Mode = Puppet.Cmd.Idle;
                break;
        }
        if (goal is { } g)
        {
            n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.DegToRad(YawToward(n.GlobalPosition, g)), 0.15f));
            if (speed == 0) speed = w.Mode == Puppet.Cmd.Follow && n.GlobalPosition.DistanceTo(Player.GlobalPosition) > 6 ? 0.03f : 0.016f;
            n.ExtraMove = speed;
            if (guard) n.Animate(speed > 0.02f ? 39 : 1, speed > 0.02f ? 76 : 38, speed * 18);
            else n.Animate(speed > 0.02f ? 301 : 236, speed > 0.02f ? 319 : 260, speed * 18);
        }
        else
        {
            if (guard) n.Animate(77, 201, 0.2f); else n.Animate(210, 235, 0.1f);
        }
    }

    public override void Test(string arg)
    {
        var r = Item("SCP-010-1 Remote", "scp010remote", PlayerLocal + Vector3.Up); r.Data.State = 100; Inv.PickItem(r);
        _remoteCollar = _wearers[0].Collar; Retune();
        if (_tuned != null && arg == "follow") _tuned.Mode = Puppet.Cmd.Follow;
        if (arg == "drop") { Inv.RemoveItem(r); }
    }

    public override string Describe() => $"remote #{_remoteCollar} tuned {(_tuned?.Npc.Name ?? "-")} {(_tuned?.Mode.ToString() ?? "")} guard {(_guardAlert ? "ALERT" : "calm")} wearers {_wearers.Count}";
}
