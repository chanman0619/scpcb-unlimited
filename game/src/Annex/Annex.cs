using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The SCP annex: a test wing built away from the CB map (started with --annex) holding one
/// code-built containment module per approved SCP. A corridor runs along +x; modules open off
/// both sides, numbered in registry order. Map integration comes later (user, 2026-11-28).
/// </summary>
public partial class Annex : Node3D
{
    public static Annex? Current { get; private set; }
    /// <summary>Godot-space origin of the annex, far from the 18x18 map and the other dimensions.</summary>
    public static readonly Vector3 Origin = new(-1200, 0, 400);

    public Facility Facility = null!;
    public PlayerController Player = null!;
    public Inventory Inventory = null!;
    public Interaction Interaction = null!;
    public AnnexUi Ui = null!;
    public readonly List<AnnexModule> Modules = new();
    /// <summary>Human NPCs the annex spawned (for "is anyone else here" checks).</summary>
    public readonly List<ScpcbD.World.Npcs.NpcHuman> Humans = new();
    AnnexKit _kit = null!;

    public const float CorrW = 6f, CorrH = 3.6f;
    float _corrLen;
    Aabb _bounds;

    public static List<AnnexModule> CreateAll() => new()
    {
        new Scp002(), new Scp003(), new Scp004(), new Scp005(), new Scp006(),
        new Scp007(), new Scp009(), new Scp010(), new Scp011(),
    };

    public static Annex Build(Facility f, PlayerController p, Inventory inv, Interaction inter, Node parent)
    {
        AnnexItems.RegisterAll();
        var a = new Annex { Name = "Annex", Facility = f, Player = p, Inventory = inv, Interaction = inter, Position = Origin, ProcessMode = ProcessModeEnum.Pausable };
        Current = a;
        parent.AddChild(a);
        a.Ui = new AnnexUi { Name = "AnnexUi", Player = p, ProcessMode = ProcessModeEnum.Always };
        parent.AddChild(a.Ui);
        a.BuildAll();
        Inventory.ExtraUse = a.UseItem;
        Facility.InAnnex = g => a._bounds.HasPoint(g - Origin);
        return a;
    }

    void BuildAll()
    {
        _kit = new AnnexKit(this);
        Modules.AddRange(CreateAll());
        // Slots: odd modules on the +z side, even ones on the -z side, each slot as wide as its module + 2 m.
        float xPos = 12f, xNeg = 12f;
        for (int i = 0; i < Modules.Count; i++)
        {
            var m = Modules[i];
            bool south = i % 2 == 0;
            float slot = m.Width + 2f;
            float cx = (south ? xPos : xNeg) + slot / 2;
            if (south) xPos += slot; else xNeg += slot;
            m.A = this;
            // local +z points away from the corridor: yaw 0 on the +z side, pi on the -z side
            m.Root = new Node3D { Name = $"SCP-{m.Number}", Position = new Vector3(cx, 0, south ? CorrW / 2 : -CorrW / 2), Rotation = new Vector3(0, south ? 0 : Mathf.Pi, 0) };
            AddChild(m.Root);
        }
        _corrLen = Mathf.Max(xPos, xNeg) + 4f;

        BuildCorridor();
        SpawnSupplies();
        // --annex-show=name[:scale][:y],...: models side by side in front of the corridor start (model check)
        if (Args.FirstOrDefault(a => a.StartsWith("--annex-show=")) is { } show)
        {
            var names = show[13..].Split(',');
            for (int i = 0; i < names.Length; i++)
            {
                var p = names[i].Split(':');
                var mdl = AnnexModels.Make(p[0]);
                if (mdl == null) continue;
                float sc = p.Length > 1 ? float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 1f;
                float y = p.Length > 2 ? float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                mdl.Scale = Vector3.One * sc;
                mdl.Position = new Vector3(1.5f, y, (i - (names.Length - 1) / 2f) * (5.4f / Mathf.Max(1, names.Length - 1)));
                mdl.RotationDegrees = new Vector3(0, p.Length > 3 ? float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture) : 90, 0);
                AddChild(mdl);
            }
            _kit.Light(new Vector3(-0.5f, 3.2f, 0), Colors.White, 2.5f, 10);
        }
        foreach (var m in Modules)
        {
            m.Kit = new AnnexKit(m.Root) { Cage = m.Zone == "HCZ" };
            try { m.Build(); }
            catch (Exception ex) { GD.PushError($"Annex SCP-{m.Number} build failed: {ex}"); }
            BuildFront(m);
        }
        // Bounds for "the player is in the annex" (local to the annex origin).
        float maxDepth = Modules.Count > 0 ? Modules.Max(m => m.Depth) : 0;
        _bounds = new Aabb(new Vector3(-20, -60, -CorrW / 2 - maxDepth - 40), new Vector3(_corrLen + 40, 160, CorrW + maxDepth * 2 + 80));
        if (OS.GetCmdlineUserArgs().Contains("--annex-doorsize") && Modules.Count > 0 && Modules[0].Entrance is { } dn)
        {
            var box = new Aabb(); bool first = true;
            foreach (var mi in dn.FindChildren("*", "MeshInstance3D", true, false))
            {
                var m3 = (MeshInstance3D)mi;
                var b = m3.GlobalTransform * m3.GetAabb();
                var lb = new Aabb(Modules[0].Root.ToLocal(b.Position), Vector3.Zero).Expand(Modules[0].Root.ToLocal(b.End));
                GD.Print($"door part {m3.GetParent().Name}/{m3.Name}: {lb}");
                box = first ? lb : box.Merge(lb); first = false;
            }
            GD.Print($"door total: {box}");
        }
        GD.Print($"Annex: {Modules.Count} modules ({string.Join(", ", Modules.Select(m => m.Number))}), corridor {_corrLen:0} m");
    }

    void BuildCorridor()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        var ceil = AnnexKit.Mat("ceiling.jpg");
        var open = new AnnexKit.Openings();
        for (int i = 0; i < Modules.Count; i++)
        {
            var m = Modules[i];
            open.Door(i % 2 == 0 ? 2 : 0, m.Root.Position.X, DoorHoleW, DoorHoleH);
        }
        _kit.Room(-6, -CorrW / 2, _corrLen, CorrW / 2, 0, CorrH, floor, wall, ceil, open, reveals: false); // the modules' front walls line the doorways
        for (float x = -2; x < _corrLen; x += 8) _kit.Light(new Vector3(x, CorrH - 0.15f, 0), new Color(1f, 0.97f, 0.9f), 1.1f, 9f);
        _kit.Plate("SCP ANNEX\nTEST WING", new Vector3(-5.98f, 2.55f, 0), 90, 1.4f, AnnexPlates.Style.Hazard);
        _kit.Plate(string.Join("\n", Modules.Select((m, i) => $"SCP-{m.Number}  {(i % 2 == 0 ? "RIGHT" : "LEFT")}")), new Vector3(-5.98f, 1.35f, 0), 90, 0.9f, AnnexPlates.Style.White);
        // supply shelf at the corridor's start for testing
        _kit.Box(new Vector3(-4.5f, 0.45f, -2.2f), new Vector3(2.5f, 0.9f, 0.9f), AnnexKit.Mat("wood.jpg"));
    }

    /// <summary>Test supplies on the shelf at the corridor's start.</summary>
    void SpawnSupplies()
    {
        (string n, string t)[] kit = { ("Level 3 Key Card", "key3"), ("Level 5 Key Card", "key5"), ("First Aid Kit", "firstaid"), ("Radio Transceiver", "radio"), ("9V Battery", "bat"), ("Hazmat Suit", "hazmatsuit") };
        for (int i = 0; i < kit.Length; i++)
        {
            var g = ToGlobal(new Vector3(-5.5f + i * 0.4f, 0.95f, -2.2f));
            Facility.SpawnItem(kit[i].n, kit[i].t, g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);
        }
    }

    /// <summary>CB's normal door frame is 1.5 m wide and 2.5 m tall (measured with --annex-doorsize).</summary>
    public const float DoorHoleW = 1.5f, DoorHoleH = 2.47f;

    void BuildFront(AnnexModule m)
    {
        // The corridor wall is the module's front wall (z = 0, doorway cut there); this adds the
        // entrance door and its sign. The rest of the module is the module's own Build, which
        // should leave its side walls open at z = 0 (they meet the corridor wall).
        // The door stands in the middle of the WallT-thick front wall (corridor face z = 0, the
        // module's own face z = WallT). Every SCP's classification poster hangs outside its door.
        m.Entrance = m.Door(new Vector3(0, 0, AnnexModule.WallT / 2), 0, m.EntranceKey, m.EntranceCode);
        m.Kit.Plate($"SCP-{m.Number}", new Vector3(0, 2.92f, -0.004f), 180, 0.62f, AnnexPlates.Style.Black);
        m.Kit.LabelPlate(m.Number, new Vector3(1.75f, 1.6f, -0.004f), 180, 0.8f);
    }

    /// <summary>Where the player starts: the corridor's start, facing down it (or at a module's door).</summary>
    public (Vector3 pos, float yaw) SpawnPoint(string? number)
    {
        // "NNN@x,z,yaw": a local spot inside the module (yaw in degrees, 0 = facing local +z)
        string? at = null;
        if (number != null && number.Contains('@')) { at = number[(number.IndexOf('@') + 1)..]; number = number[..number.IndexOf('@')]; }
        var m = number == null ? null : Modules.Find(x => x.Number == number);
        if (m == null) return (ToGlobal(new Vector3(-3.5f, 0.05f, 0)), -Mathf.Pi / 2);
        if (at != null)
        {
            var p = at.Split(',');
            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            var pos = m.W(new Vector3(F(0), 0.05f, F(1)));
            float yaw = m.Root.GlobalRotation.Y + Mathf.Pi + Mathf.DegToRad(p.Length > 2 ? F(2) : 0);
            return (pos, yaw);
        }
        var front = m.W(new Vector3(0, 0.05f, -1.6f));
        var into = m.W(new Vector3(0, 0, 1)) - m.W(Vector3.Zero);
        return (front, Mathf.Atan2(-into.X, -into.Z));
    }

    // ---------------------------------------------------------------- clickables

    public sealed class Clickable
    {
        public AnnexModule Owner = null!;
        public Node3D Node = null!;
        public float Range;
        public Action Act = null!;
        public Func<bool>? Enabled;
        public bool Removed;
    }
    readonly List<Clickable> _clicks = new();

    public Clickable AddClickable(AnnexModule owner, Node3D node, float range, Action act, Func<bool>? enabled)
    {
        var c = new Clickable { Owner = owner, Node = node, Range = range, Act = act, Enabled = enabled };
        _clicks.Add(c);
        return c;
    }

    bool _clickWas;
    bool ClickedThisTick()
    {
        bool down = Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured;
        bool hit = down && !_clickWas;
        _clickWas = down;
        return hit;
    }

    Clickable? PickClickable()
    {
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        Clickable? best = null; float bestScore = 0;
        foreach (var c in _clicks)
        {
            if (c.Removed || !IsInstanceValid(c.Node) || !c.Node.IsInsideTree() || c.Enabled?.Invoke() == false) continue;
            var to = c.Node.GlobalPosition - cam.GlobalPosition;
            float d = to.Length();
            if (d > c.Range) continue;
            float dot = to.Normalized().Dot(fwd);
            if (dot < 0.86f) continue;
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, c.Node.GlobalPosition, 1, new Godot.Collections.Array<Rid> { Player.GetRid() }));
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(c.Node.GlobalPosition) > 0.45f) continue;
            float score = dot - d * 0.01f;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // ---------------------------------------------------------------- ticking

    static readonly string[] Args = OS.GetCmdlineUserArgs();
    static readonly float TimeScale = Args.FirstOrDefault(a => a.StartsWith("--annex-ft=")) is { } fa ? float.Parse(fa[11..], System.Globalization.CultureInfo.InvariantCulture) : 1f;
    static readonly bool Log = Args.Contains("--annexlog");
    /// <summary>Taking a label photo: SCPs stay as they are under normal containment (no breaches).</summary>
    public static readonly bool PhotoMode = Args.Any(a => a.StartsWith("--annex-photo="));
    int _frame;

    public override void _PhysicsProcess(double delta)
    {
        float ft = (float)delta * 70f * TimeScale;
        _frame++;
        if (Args.FirstOrDefault(a => a.StartsWith("--annex-photo=")) is { } ph && Modules.Find(m => m.Number == ph[14..]) is { } pm && _frame >= 3)
        {
            Messages.Show("", 0);
            var (eye, at) = pm.Photo;
            var w = pm.W(at);
            if (_frame > 6) { Messages.Show("", 0); }
            else if (_frame == 3)
            {
                var from = pm.W(eye);
                Player.Teleport(from, Mathf.Atan2(-(w.X - from.X), -(w.Z - from.Z)));
            }
            else if (_frame == 6)
            {
                var c = Player.Camera.GlobalPosition;
                Player.SetPitch(Mathf.Atan2(w.Y - c.Y, new Vector2(w.X - c.X, w.Z - c.Z).Length()));
            }
        }
        if (_frame == 40 && Args.FirstOrDefault(x => x.StartsWith("--annex-platetest=")) is { } pt)
        {
            int k = 0;
            foreach (var st in new[] { AnnexPlates.Style.Black, AnnexPlates.Style.Caution, AnnexPlates.Style.Hazard, AnnexPlates.Style.Steel })
                AnnexPlates.Get(st == AnnexPlates.Style.Caution ? "CAUTION\nNO PERSONNEL MAY\nENTER ALONE" : "SCP-002\nCHAMBER", st).tex.GetImage().SavePng(pt[18..] + $"_{k++}.png");
        }
        if (_frame == 50 && Args.FirstOrDefault(x => x.StartsWith("--annex-doc=")) is { } dname)
        {
            var nm = dname[12..];
            Ui.ShowDocument(nm, AnnexItems.DocText.TryGetValue(nm, out var dt) ? dt : "(no such document)");
        }
        ShotsTick();
        if (_frame == 45 && Args.Contains("--annex-zfight")) ZFightReport();
        if (_frame == 30 && Args.Contains("--annex-opendoors"))
            foreach (var d in Facility.Doors) if (_bounds.HasPoint(d.GlobalPosition - Origin)) { d.Locked = false; d.Open = true; }
        if (_frame == 60)
            foreach (var t in Args.Where(a => a.StartsWith("--annex-test=")))
            {
                var spec = t[13..]; int c = spec.IndexOf(':');
                var mod = Modules.Find(m => m.Number == (c < 0 ? spec : spec[..c]));
                if (mod != null) { GD.Print($"annex test SCP-{mod.Number}: {(c < 0 ? "" : spec[(c + 1)..])}"); mod.Test(c < 0 ? "" : spec[(c + 1)..]); }
            }
        if (Log && _frame % 70 == 0)
            GD.Print($"annex t={_frame / 70}s: {Describe()} | kill {Player.KillTimer:0} msg \"{Messages.Text}\" death \"{Player.DeathMsg}\" pos {Modules.Find(m => m.PlayerInside)?.PlayerLocal.ToString("0.0") ?? "-"} g {(Player.GlobalPosition - Origin).ToString("0.0")}");
        bool click = ClickedThisTick();
        if (_frame % 35 == 0 && Args.Contains("--annex-pickdebug"))
        {
            var pc = PickClickable();
            GD.Print($"pickdebug: click={(pc == null ? "-" : pc.Owner.Number + "@" + pc.Owner.L(pc.Node.GlobalPosition).ToString("0.00"))} door={Interaction.ClosestDoor != null} item={Inventory.ClosestItem?.Data.Name ?? "-"} kill={Player.KillTimer} dialog={Ui.DialogOpen} cam={Player.Camera.GlobalPosition.ToString("0.00")}");
        }
        if (Player.KillTimer >= 0 && !Ui.DialogOpen && Interaction.ClosestDoor == null)
        {
            var c = PickClickable();
            if (c != null)
            {
                Interaction.EventHand = c.Node;
                if (click && !Inventory.InvOpen) c.Act();
            }
            else if (click && !Inventory.InvOpen && Inventory.SelectedItem is { } held)
                foreach (var m in Modules) if (m.HeldClick(held)) break;
        }
        foreach (var m in Modules)
        {
            try { m.Tick(ft); }
            catch (Exception ex) { GD.PushError($"Annex SCP-{m.Number} tick: {ex.Message}"); }
        }
        AnnexEffects.Tick(Player, ft);
    }

    bool UseItem(Inventory inv, ItemNode item)
    {
        if (item.Data.TempName == "adoc")
        {
            Ui.ShowDocument(item.Data.Name, AnnexItems.DocText.TryGetValue(item.Data.Name, out var t) ? t : "(blank)");
            inv.SelectedItem = null;
            return true;
        }
        foreach (var m in Modules) if (m.UseItem(item)) return true;
        return AnnexEffects.UseItem(this, inv, item);
    }

    public string Describe()
    {
        var here = Modules.Find(m => m.PlayerInside);
        return here == null ? "annex corridor" : $"SCP-{here.Number} {here.Describe()}";
    }

    public override void _ExitTree()
    {
        if (Current == this) { Current = null; Inventory.ExtraUse = null; Facility.InAnnex = null; }
    }
}
