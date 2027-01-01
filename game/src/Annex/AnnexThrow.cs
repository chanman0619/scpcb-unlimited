using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// An item thrown from the hand (SCP-104, SCP-123): the item itself flies, so a joined player sees it like any other item
/// that moves. It bounces off the map (doors too unless <see cref="ThroughDoors"/>), rolls to a stop and is an item lying
/// there again. The owner module steps it.
/// </summary>
public sealed class AnnexThrow
{
    public ItemNode Item = null!;
    public PlayerController By = null!;
    public Vector3 P, V;                    // its middle, and its speed (world, m/s)
    public float R, Bounce = 0.45f, Age;
    public bool ThroughDoors, Done;
    /// <summary>It met someone (a player, or an NPC). True = it stops being thrown there and drops.</summary>
    public Func<PlayerController?, NpcHuman?, bool>? Hit;
    /// <summary>Every small step of the way: from, to.</summary>
    public Action<Vector3, Vector3>? Moved;
    public Action<float>? Struck;           // it hit the map, at this speed
    readonly HashSet<GodotObject> _met = new();
    Transform3D _model;
    Quaternion _turn = Quaternion.Identity;

    public static AnnexThrow Throw(Inventory inv, ItemNode item, float speed, float r)
    {
        var p = inv.Player; var cam = p.Camera;
        AnnexHeldView.Toss(p);
        inv.SelectedItem = null;
        inv.DropItem(item);
        var dir = -cam.GlobalBasis.Z;
        // out of the hand: a little to the right and below the eye, unless that's inside a wall
        var eye = cam.GlobalPosition; var from = eye + dir * (0.35f + r) + cam.GlobalBasis.X * 0.12f - Vector3.Up * 0.12f;
        if (cam.GetWorld3D().DirectSpaceState.CastHits(Ray.Q(eye, from + (from - eye).Normalized() * r, ItemNode.MapMask))) from = eye;
        return Launch(item, from, dir * speed + Vector3.Up * 1.4f, r, p);
    }

    public static AnnexThrow Launch(ItemNode item, Vector3 from, Vector3 v, float r, PlayerController by)
    {
        var t = new AnnexThrow { Item = item, By = by, P = from, V = v, R = r, _model = item.Model.Transform };
        item.Flying = true;
        t.Place();
        return t;
    }

    void Place()
    {
        Item.GlobalPosition = P - Vector3.Up * R;
        // turned about its middle (the model stands on the item's origin)
        var b = new Basis(_turn);
        Item.Model.Transform = new Transform3D(b * _model.Basis, Vector3.Up * R + b * (_model.Origin - Vector3.Up * R));
    }

    public void Stop()
    {
        if (Done) return;
        Done = true;
        if (!GodotObject.IsInstanceValid(Item)) return;
        Item.Model.Transform = _model;
        Item.Flying = false; Item.Data.DropSpeed = 0;
        Item.Wake();
    }

    public void Step(float dt)
    {
        if (Done) return;
        if (!GodotObject.IsInstanceValid(Item)) { Done = true; return; }
        if (Item.Data.Picked) { Stop(); return; }
        Age += dt;
        var space = Item.GetWorld3D().DirectSpaceState;
        uint mask = ThroughDoors ? 1u : ItemNode.MapMask;
        int n = Mathf.Clamp(Mathf.CeilToInt(V.Length() * dt / 0.06f), 1, 40);
        float h = dt / n;
        for (int i = 0; i < n && !Done; i++)
        {
            V += Vector3.Down * 9.8f * h;
            var step = V * h;
            float len = step.Length();
            if (len < 1e-6f) continue;
            var from = P; var d = step / len;
            var hit = space.Cast(Ray.Q(P, P + step + d * R, mask));
            bool floor = false;
            if (hit.Count > 0)
            {
                var nrm = (Vector3)hit["normal"];
                float into = V.Dot(nrm);
                if (into < 0)
                {
                    P += d * Mathf.Max(0, P.DistanceTo((Vector3)hit["position"]) - R - 0.002f);
                    V -= nrm * into * (1 + Bounce);
                    if (-into > 0.8f) Struck?.Invoke(-into); else V -= nrm * V.Dot(nrm);
                    V *= 0.93f;
                    floor = nrm.Y > 0.7f;
                }
                else P += step;
            }
            else P += step;
            // never let it sink into the floor as it rolls
            var down = space.Cast(Ray.Q(P, P + Vector3.Down * (R + 0.01f), mask));
            if (down.Count > 0) { floor = true; P = P with { Y = ((Vector3)down["position"]).Y + R + 0.002f }; if (V.Y < 0) V.Y = 0; }
            if (floor) V *= 1 - 0.9f * h;                                        // rolling
            var flat = V with { Y = 0 };
            if (flat.LengthSquared() > 1e-4f) _turn = (new Quaternion(Vector3.Up.Cross(flat).Normalized(), flat.Length() * h / R) * _turn).Normalized();
            Moved?.Invoke(from, P);
            if (Done) return;
            Meet();
            if (Done) return;
            if (floor && V.Length() < 0.25f) { Stop(); break; }
            if (P.Y < By.GlobalPosition.Y - 60 || Age > 25) { P = By.GlobalPosition; Stop(); break; }   // out of the world: back at the thrower's feet
        }
        if (GodotObject.IsInstanceValid(Item)) { if (Done) Item.GlobalPosition = P - Vector3.Up * (R - 0.02f); else Place(); }
    }

    void Meet()
    {
        if (Hit == null) return;
        bool Near(Vector3 feet) => P.Y > feet.Y - R && P.Y < feet.Y + 1.85f + R && new Vector2(P.X - feet.X, P.Z - feet.Z).Length() < 0.32f + R;
        foreach (var p in Players.All)
        {
            if (!GodotObject.IsInstanceValid(p) || p.KillTimer < 0 || (p == By && Age < 0.6f) || _met.Contains(p)) continue;
            if (!Near(p.GlobalPosition + Vector3.Down * 0.66f)) continue;
            _met.Add(p);
            if (Hit(p, null)) { V *= 0.15f; Hit = null; return; }
        }
        foreach (var npc in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(npc) || npc.IsDead || !npc.Visible || _met.Contains(npc) || !Near(npc.GlobalPosition + Vector3.Down * 0.64f)) continue;
            _met.Add(npc);
            if (Hit(null, npc)) { V *= 0.15f; Hit = null; return; }
        }
    }
}

/// <summary>The moment before a throw: the arm goes back, then the thing leaves the hand (nothing happens if it's been put
/// away meanwhile).</summary>
public sealed class AnnexWindup
{
    public const float Secs = 0.24f;
    public ItemNode? Item; public PlayerController? By;
    float _t;
    public bool Busy => Item != null;
    public void Start(ItemNode i, PlayerController by) { if (Busy) return; Item = i; By = by; _t = 0; }
    /// <summary>True on the tick it is let go; the caller throws <paramref name="item"/> with the thrower in focus.</summary>
    public bool Step(float dt, out ItemNode item, out PlayerController by)
    {
        item = Item!; by = By!;
        if (Item == null) return false;
        if (!GodotObject.IsInstanceValid(Item) || !GodotObject.IsInstanceValid(By) || By!.KillTimer < 0 || By.Inv is not { } inv || inv.InvOpen || !System.Array.Exists(inv.Slots, s => s == Item) || inv.SelectedItem != null && inv.SelectedItem != Item) { Item = null; return false; }
        _t += dt;
        AnnexHeldView.Drive(By, "windup", _t);
        if (_t < Secs) return false;
        Item = null;
        return true;
    }
}

/// <summary>What SCP-123 and SCP-103's opening take: a thing gone for good, or a creature nothing can destroy, gone for a
/// few minutes. The creature stays where it was, unseen and untouchable, so a save made meanwhile loses nothing.</summary>
public static class AnnexVoid
{
    sealed class Away { public Node3D N = null!; public float T; public uint Layer, Mask; public Node.ProcessModeEnum Mode; }
    static readonly List<Away> _away = new();
    public static void Clear() { _away.Clear(); _stun.Clear(); }
    public static int Count => _away.Count;
    public static bool Holds(Node3D n) => _away.Exists(a => a.N == n);

    /// <summary>The facility's own creatures, loose or not.</summary>
    public static IEnumerable<Node3D> Monsters(Annex a)
    {
        ulong f = ScpcbD.Core.Tick.Frame; if (_monstersAt != f || _monstersOf != a) { _monsters = FindMonsters(a).ToList(); _monstersAt = f; _monstersOf = a; }   // looked for once a tick, whoever asks
        foreach (var m in _monsters) if (GodotObject.IsInstanceValid(m)) yield return m;
    }
    static List<Node3D> _monsters = new(); static ulong _monstersAt = ulong.MaxValue; static Annex? _monstersOf;
    static IEnumerable<Node3D> FindMonsters(Annex a)
    {
        var parents = new HashSet<Node?> { a.Facility, a.Facility.GetParent(), NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent() };
        foreach (var p in parents)
            if (p != null)
                foreach (var c in ScpNodes.Under(p))   // (never GetChildren: every stain and item in the facility, each tick - the game got slower the longer it ran, 2026-12-31)
                    if (c is Npc173 or Npc106 or Npc096 or Npc049 or Npc939 or Npc966 or NpcZombie or Npc860) yield return (Node3D)c;
    }

    /// <summary>Tests only: a CB monster for a wing that has none, standing still.</summary>
    public static Node3D TestMonster(Annex a, ScpcbD.Player.PlayerController p, Vector3 at)
    {
        var m = Monsters(a).FirstOrDefault(x => x is Npc173); if (m == null) { _monstersAt = ulong.MaxValue; m = new Npc173 { Name = "SCP-173-T", Player = p, Facility = a.Facility }; a.Facility.AddChild(m); }
        m.ProcessMode = Node.ProcessModeEnum.Disabled; m.Visible = true; m.GlobalPosition = at; return m;
    }

    public static void Take(Node3D n, float seconds)
    {
        if (Holds(n)) return;
        if (n is Npc106 m) { m.State = 70 * seconds + 7000; m.B = new Vector3(0, 500, 0); return; }   // he waits under the map, as he does anyway
        var a = new Away { N = n, T = seconds, Mode = n.ProcessMode };
        if (n is CollisionObject3D c) { a.Layer = c.CollisionLayer; a.Mask = c.CollisionMask; c.CollisionLayer = c.CollisionMask = 0; }
        n.Visible = false; n.ProcessMode = Node.ProcessModeEnum.Disabled;
        _away.Add(a);
    }

    static readonly List<(Node3D n, float t, Node.ProcessModeEnum mode)> _stun = new();
    public static int Stunned => _stun.Count;
    /// <summary>A creature stops dead for a moment (SCP-111's flame in its face).</summary>
    public static void Stun(Node3D n, float seconds)
    {
        if (Holds(n) || _stun.Exists(s => s.n == n) || n is not (Npc106 or Npc096 or Npc049 or Npc939 or Npc966 or NpcZombie or Npc860)) return;
        _stun.Add((n, seconds, n.ProcessMode)); n.ProcessMode = Node.ProcessModeEnum.Disabled;
    }

    public static void Tick(float dt)
    {
        for (int i = _stun.Count - 1; i >= 0; i--)
        {
            var s = _stun[i]; s.t -= dt; _stun[i] = s;
            if (s.t > 0 && GodotObject.IsInstanceValid(s.n)) continue;
            if (GodotObject.IsInstanceValid(s.n)) s.n.ProcessMode = s.mode;
            _stun.RemoveAt(i);
        }
        for (int i = _away.Count - 1; i >= 0; i--)
        {
            var a = _away[i];
            if (!GodotObject.IsInstanceValid(a.N)) { _away.RemoveAt(i); continue; }
            a.T -= dt;
            // back once its time is up and nobody is standing near
            if (a.T > 0 || Players.NearestDistance(a.N.GlobalPosition) < 14) continue;
            a.N.Visible = true; a.N.ProcessMode = a.Mode;
            if (a.N is CollisionObject3D c) { c.CollisionLayer = a.Layer; c.CollisionMask = a.Mask; }
            _away.RemoveAt(i);
        }
    }

    public static void RemoveItem(Annex a, ItemNode it)
    {
        foreach (var p in Players.All)
            using (Players.FocusOn(p))
            {
                a.Inventory.WorldItems.Remove(it);
                for (int i = 0; i < a.Inventory.Slots.Length; i++) if (a.Inventory.Slots[i] == it) a.Inventory.Slots[i] = null;
                if (a.Inventory.SelectedItem == it) a.Inventory.SelectedItem = null;   // out of the hand too (user 2026-12-23: a P90 given to 121 stayed on screen)
            }
        a.Facility.Items.Remove(it);
        if (GodotObject.IsInstanceValid(it)) it.QueueFree();
    }
}

/// <summary>Thick gloves (a pair carried counts as worn when handling things) or a hazmat suit: no bare skin.</summary>
public static class AnnexGloves
{
    public const string Temp = "gloves104";
    public static bool On(PlayerController p, Inventory inv) => p.WearingHazmat > 0 || inv.Slots.Any(s => s?.Data.TempName == Temp);
}
