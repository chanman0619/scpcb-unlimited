using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// Resting on a bed (SCP-072's card, user 2026-12-14: "a new Rest action on beds facility-wide"): click any bed in an annex
/// room, lie down for ~20 s with the screen dimmed. Afterwards stamina is full, blurred vision goes and light bleeding
/// stops. Something nearby (a threat) wakes you early. Modules can take a rest over (SCP-072's hand in the dark) through
/// <see cref="Resting"/>, and hear about a full night's rest through <see cref="Rested"/> (SCP-080's nightmares lift).
/// </summary>
public static class AnnexRest
{
    public const float RestTicks = 70 * 20;
    /// <summary>The head propped on the pillow (m above lying flat): high enough to see your shoes over your stomach.</summary>
    public const float EyeRaise = 0.15f;

    sealed class Bed { public AnnexModule M = null!; public Node3D Node = null!; public Vector3 Lie; public float Yaw; }
    static readonly List<Bed> _beds = new();

    /// <summary>(the bed's node, ticks rested so far): true if the module took the rest over (it ends it itself with <see cref="End"/>).</summary>
    public static event Func<Node3D, float, bool>? Resting;
    /// <summary>A full rest finished on this bed.</summary>
    public static event Action<Node3D>? Rested;

    static Bed? _on;
    /// <summary>Who's lying on it (co-op: a joined player's rest ran on the host, and they never got up again; 2026-12-24).</summary>
    static PlayerController? _who;
    static float _t;
    static Vector3 _from;
    static float _fromYaw;

    public static bool IsResting => _on != null;
    public static Node3D? RestingOn => _on?.Node;
    /// <summary>Where the body lies and which way the head points (local to the bed's module), for the bed being rested on.</summary>
    public static (Vector3 lie, float yaw)? RestingPose => _on is { } b ? (b.Lie, b.Yaw) : null;
    public static float RestedFor => _t;

    public static void Reset() { RestBody.Hide(); RestBody.Missing = null; _beds.Clear(); Resting = null; Rested = null; _on = null; _t = 0; }

    /// <summary>A bed the player can rest on: 'lie' is where the body goes (local), 'yawDeg' the way the head points (local).</summary>
    public static void Register(AnnexModule m, Node3D bed, Vector3 lie, float yawDeg)
    {
        var b = new Bed { M = m, Node = bed, Lie = lie, Yaw = yawDeg };
        _beds.Add(b);
        // a box over the whole mattress (user 2026-12-15: "beds cannot be interacted with" - the old click point was the
        // model's origin on the floor, hidden behind the bed's own collision)
        var rot = Mathf.DegToRad(yawDeg);
        var mid = lie + new Vector3(0, -0.12f, -0.55f).Rotated(Vector3.Up, rot);   // halfway down the bed, mattress height
        m.ClickBox(mid, new Vector3(0.55f, 0.3f, 1.1f), 2.2f, () => Offer(b), () => _on == null && m.A.Player.KillTimer >= 0, yawDeg);
    }

    /// <summary>Lies down on a registered bed at once (test hooks).</summary>
    public static bool StartOn(Node3D node)
    {
        var b = _beds.Find(x => x.Node == node);
        if (b == null) return false;
        Start(b);
        return true;
    }

    static void Offer(Bed b)
    {
        var a = b.M.A;
        if (a.Player.UnderThreat) { AnnexModule.Say("Not now. Not with something this close.", 3); return; }
        a.Ui.ShowDialog("", "A bed. You could lie down for a bit - your legs would thank you for it.",
            new[] { "Rest a while", "Not now" }, k => { a.Ui.CloseDialog(); if (k == 0) Start(b); });
    }

    static void Start(Bed b)
    {
        var p = b.M.A.Player;
        _on = b; _t = 0; _who = p;
        _from = p.GlobalPosition; _fromYaw = p.YawDeg;
        p.Crouch = false;
        p.Teleport(b.M.W(b.Lie), Mathf.DegToRad(b.M.RootYawDeg + b.Yaw));
        p.Playable = false;
        p.LiePitch = -0.3f;    // head propped on the pillow, looking down the length of the body to the foot of the bed
        p.LieEyeRaise = EyeRaise;
        p.LieNow();            // already down at mattress height, not lowered from standing
        RestBody.Show(b.M.A, p);
        if (b.M.A.Inventory.InvOpen) b.M.A.Inventory.ToggleInventory();
        AnnexModule.Say("You lie down. The mattress is thin, but it's the softest thing you've touched all day.", 4);
    }

    /// <summary>Gets up off the bed (a module that took the rest over ends it with this too).</summary>
    public static void End(string? msg = null)
    {
        if (_on == null) return;
        var a = _on.M.A;
        using var __f = Players.FocusOn(GodotObject.IsInstanceValid(_who) ? _who : null);
        _on = null;
        RestBody.Hide();
        a.Player.Lying = false;
        a.Player.LiePitch = 1.5f; a.Player.LieEyeRaise = 0;
        a.Player.Playable = a.Player.KillTimer >= 0;
        a.Ui.Fade = 0;
        if (msg != null) AnnexModule.Say(msg, 5);
    }

    /// <summary>Every tick (from the annex).</summary>
    public static void Tick(Annex a, float ft)
    {
        if (_on is not { } b) return;
        if (_who == null || !GodotObject.IsInstanceValid(_who)) { _on = null; RestBody.Hide(); return; }   // (left the game)
        using var __f = Players.FocusOn(_who);
        var p = a.Player;
        if (p.KillTimer < 0) { _on = null; RestBody.Hide(); p.Lying = false; p.LiePitch = 1.5f; p.LieEyeRaise = 0; return; }
        _t += ft;
        RestBody.Place(p);
        p.Playable = false;
        if (Resting?.Invoke(b.Node, _t) == true) return;
        a.Ui.Fade = Mathf.Clamp(Mathf.Min(_t / 200f, (RestTicks - _t) / 120f), 0, 0.45f);   // heavy-eyed, but you can still see the room
        if (p.UnderThreat && _t > 70)
        {
            End("Something's moving close by. You're on your feet before you've thought about it.");
            return;
        }
        if (_t < RestTicks) return;
        p.Stamina = 100;
        Drinks.BlurTimer = 0;
        if (p.Injuries < 1f) { p.Injuries = 0; p.Bloodloss = Mathf.Max(0, p.Bloodloss - 10); }
        var node = b.Node;
        End("You get up. Your legs feel like your own again.");
        Rested?.Invoke(node);
    }
}

/// <summary>The player's own body while lying on a bed (user 2026-12-15: "have the view include the players upper body and
/// legs"): an orange jumpsuit laid along the bed from the eye, arms at the sides, legs out, the shoes standing up at the end.
/// Each foot is built of thin layers from the toes down so something can take it off a slice at a time (SCP-072).
/// Frame: origin at the eye, +x the player's left, +y up, +z down the bed toward the feet.</summary>
public static class RestBody
{
    public const int Layers = 5;
    const float LayerH = 0.045f;
    static Node3D? _n;
    static readonly List<Node3D>[] _foot = { new(), new() };
    static readonly MeshInstance3D?[] _cut = new MeshInstance3D?[2];
    static StandardMaterial3D? _shoe, _raw;
    /// <summary>A foot already gone (side 0 left, 1 right) - SCP-072's earlier visit.</summary>
    public static Func<int, bool>? Missing;
    /// <summary>Layers left on each foot.</summary>
    public static int Left(int side) => _foot[side].Count;
    public static Node3D? Node => _n;

    static AnnexFigure? _fig;
    static readonly Vector3[] _footAt = new Vector3[2];   // body frame: the bottom of each shoe's layer stack (the heel)
    static readonly Vector3[] _footDir = { Vector3.Up, Vector3.Up };   // body frame: heel to toe

    public static void Show(Node parent, PlayerController p)
    {
        Hide();
        _shoe ??= AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.65f);
        _raw ??= AnnexMesh.Solid(new Color(0.5f, 0.05f, 0.05f), 0.35f);
        _n = new Node3D { Name = "RestBody", TopLevel = true };
        parent.AddChild(_n);
        // the player's own body: CB's Class-D model in its jumpsuit (user 2026-12-15: "the same look and textures as a
        // d-class body"), standing pose laid on its back - head up the bed, face to the ceiling, feet down the bed
        _fig = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 19);    // CB's body-on-its-back frame
        _n.AddChild(_fig);
        _fig.Reach(new Vector3(0, -0.12f, 1f), 1f, 0.12f);           // its flung-out arms brought in along the sides (in the tree: the skeleton's live)
        // frame 19 lies with its head toward +z: turned end for end, the head comes round to the eye (the head bone just
        // behind it) and the feet go down the bed; the spine 0.2 m under the eye, the back on the mattress
        _fig.Basis = new Basis(Vector3.Up, Mathf.Pi);
        _fig.Position = new Vector3(0, -0.3f - AnnexRest.EyeRaise - 0.02f, 1.6f);   // flat on the mattress (0.3 m under a flat-lying eye)
        // no head: the eye is in it (it would only show its inside)
        if (_fig.Sk is { } sk && _fig.Bone("_head", "head") is int hb and >= 0) sk.SetBonePoseScale(hb, Vector3.One * 0.001f);
        Place(p); _n.Visible = p.IsLocal;   // (it has no head: only for the eye in it)
        // frame 19 has the knees drawn up: legs out straight down the bed, toes to the ceiling
        var down = _n.GlobalBasis.Z.Normalized(); var up = _n.GlobalBasis.Y.Normalized();
        foreach (var sd in new[] { "l", "r" })
        {
            _fig.AimWorld(new[] { $"{sd}_thigh", $"thigh.{sd}" }, new[] { $"{sd}_calf", $"shin.{sd}" }, down - up * 0.04f);
            _fig.AimWorld(new[] { $"{sd}_calf", $"shin.{sd}" }, new[] { $"{sd}_foot", $"foot.{sd}" }, down - up * 0.02f);
            _fig.AimWorld(new[] { $"{sd}_foot", $"foot.{sd}" }, new[] { $"{sd}_toe0", $"toe.{sd}" }, up + down * 0.45f);
        }
        for (int side = 0; side < 2; side++)
        {
            _foot[side].Clear(); _cut[side] = null;
            string sd = side == 0 ? "l" : "r";
            int fb = _fig.Bone($"{sd}_foot", $"foot.{sd}");
            var footW = _fig.BoneWorld($"{sd}_foot", $"foot.{sd}");
            var fl = _n.ToLocal(footW);
            var tl = _n.ToLocal(_fig.BoneWorld($"{sd}_toe0", $"toe.{sd}"));
            _footDir[side] = (tl - fl).Normalized();
            _footAt[side] = fl - _footDir[side] * 0.03f + new Vector3(0, 0, 0.03f);   // the stack in the real shoe's place
            if (Missing?.Invoke(side) == true)
            {
                Unfoot(side);
                AnnexMesh.Cyl(_n, new Vector3(fl.X, -0.22f, fl.Z), 0.045f, 0.012f, _raw, new Vector3(90, 0, 0), 12);   // the stump
            }
        }
    }

    /// <summary>Takes the model's own foot off (a cut-able shoe of layers stands in for it, or nothing at all).</summary>
    static void Unfoot(int side)
    {
        string sd = side == 0 ? "l" : "r";
        if (_fig?.Sk is { } sk && _fig.Bone($"{sd}_foot", $"foot.{sd}") is int fb and >= 0) sk.SetBonePoseScale(fb, Vector3.One * 0.001f);
    }

    /// <summary>Swaps one of the model's shoes for one built in thin layers, sole up to toes, so it can be cut away.</summary>
    public static void Layer(int side)
    {
        if (_n == null || _foot[side].Count > 0) return;
        Unfoot(side);
        var at = _footAt[side];
        var d = _footDir[side];
        var basis = new Basis(Vector3.Right, d, Vector3.Right.Cross(d).Normalized());
        for (int i = 0; i < Layers; i++)
        {
            var b = AnnexMesh.Box(_n, at + d * (i + 0.5f) * LayerH, new Vector3(0.1f - i * 0.005f, LayerH - 0.002f, 0.12f - i * 0.012f), _shoe!);
            b.Basis = basis;
            _foot[side].Add(b);
        }
    }

    /// <summary>Keeps the body under the eye (call every tick while lying).</summary>
    public static void Place(PlayerController p)
    {
        if (_n == null) return;
        var f = -p.GlobalBasis.Z; f.Y = 0; f = f.Normalized();
        var left = f.Cross(Vector3.Up).Normalized() * -1;   // -(f x up) = the player's left
        _n.GlobalTransform = new Transform3D(new Basis(left, Vector3.Up, f), p.Camera.GlobalPosition);
    }

    /// <summary>Where the top (toe end) of a foot is now, world.</summary>
    public static Vector3 FootTop(int side)
    {
        if (_n == null) return Vector3.Zero;
        int n = _foot[side].Count;
        return _n.GlobalTransform * (_footAt[side] + _footDir[side] * (n == 0 ? Layers : n) * LayerH);
    }

    /// <summary>Snips off the top layer of a foot: it drops away, and the cut shows raw. False when there's nothing left.</summary>
    public static bool Snip(int side, Node parent)
    {
        if (_n == null || _foot[side].Count == 0) return false;
        var l = _foot[side][^1];
        _foot[side].RemoveAt(_foot[side].Count - 1);
        // it falls off the end of the bed
        var g = l.GlobalTransform;
        l.GetParent().RemoveChild(l);
        parent.AddChild(l);
        l.TopLevel = true;
        l.GlobalTransform = g;
        var fwd = _n.GlobalBasis.Z.Normalized();
        var tw = l.CreateTween();
        var land = g.Origin + fwd * 0.55f;
        land.Y = Floor(l, land + Vector3.Up * 0.05f) + 0.02f;
        tw.TweenProperty(l, "global_position", g.Origin + fwd * 0.3f + Vector3.Up * 0.04f, 0.18f);
        tw.TweenProperty(l, "global_position", land, 0.3f).SetEase(Tween.EaseType.In);
        // the cut face
        int n = _foot[side].Count;
        _cut[side] ??= AnnexMesh.Box(_n, Vector3.Zero, new Vector3(0.09f, 0.006f, 0.1f), _raw!);
        _cut[side]!.Position = _footAt[side] + _footDir[side] * (n * LayerH + 0.002f);
        _cut[side]!.Basis = _foot[side].Count > 0 ? _foot[side][^1].Basis : _cut[side]!.Basis;
        return true;
    }

    static float Floor(Node3D from, Vector3 at)
    {
        var hit = from.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(at, at + Vector3.Down * 3, 1));
        return hit.Count > 0 ? ((Vector3)hit["position"]).Y : at.Y - 0.7f;
    }

    public static void Hide()
    {
        if (_n != null && GodotObject.IsInstanceValid(_n)) _n.QueueFree();
        _n = null; _fig = null;
        _foot[0].Clear(); _foot[1].Clear(); _cut[0] = _cut[1] = null;
    }
}
