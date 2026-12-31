using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>What the event rooms move with (user 2026-12-30: "very good animations as well as better sounds for the events"): things
/// that happen after a while, eased movements, flung drops and bolts (made with the room, so co-op mirrors them), sound that fades.</summary>
public abstract partial class EventRoom
{
    protected static float Ease(float u) { u = Mathf.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    protected static float In2(float u) { u = Mathf.Clamp(u, 0, 1); return u * u; }
    /// <summary>Past the mark and back to it.</summary>
    internal static float Back(float u, float s = 1.7f) { u = Mathf.Clamp(u, 0, 1) - 1; return 1 + (s + 1) * u * u * u + s * u * u; }
    /// <summary>1 at a, 1 at b, eased in and out over 'e' either side; 0 outside.</summary>
    protected static float Hold(float t, float a, float b, float e = 0.4f) => Ease((t - a) / e) * (1 - Ease((t - b) / e));

    readonly List<(float left, Action act)> _cues = new(); readonly List<(float len, float t, Action<float> step, Action? done)> _moves = new();
    protected void After(float sec, Action act) => _cues.Add((sec, act));
    /// <summary>Calls 'step' with 0..1 over that long.</summary>
    protected void Move(float len, Action<float> step, Action? done = null) { step(0); _moves.Add((len, 0, step, done)); }
    void Motion(float dt)
    {
        for (int i = _cues.Count - 1; i >= 0; i--) { var c = _cues[i]; c.left -= dt; _cues[i] = c; if (c.left > 0) continue; _cues.RemoveAt(i); c.act(); if (i > _cues.Count) i = _cues.Count; }
        for (int i = _moves.Count - 1; i >= 0; i--) { var m = _moves[i]; m.t += dt; float u = Mathf.Min(1, m.t / m.len); _moves[i] = m; m.step(u); if (u < 1) continue; _moves.RemoveAt(i); m.done?.Invoke(); }
        for (int i = _puffs.Count - 1; i >= 0; i--) { var (p, t) = _puffs[i]; if ((t -= dt) > 0) { _puffs[i] = (p, t); continue; } _puffs.RemoveAt(i); if (GodotObject.IsInstanceValid(p)) p.QueueFree(); }
        foreach (var d in _flung) d.Tick(dt);
        foreach (var f in _faders) { f.Tick(dt); if (f.S != null) f.Mark.Position = f.S.Position; f.Mark.Visible = f.Want > 0.01f; f.Mark.Scale = Vector3.One * Mathf.Max(0.02f, f.Want); }
        Tell(); _tell.Visible = Now == Phase.Running;
    }

    // ---- co-op: a joined player's machine doesn't run the event. AnnexRoomSync mirrors the room's nodes, so what else it needs - how loud
    // each loop is, how far through their parts the people are - goes over as the places of a few empty nodes
    Node3D _tell = null!; readonly Node3D[] _told = new Node3D[6];
    internal void Markers() { _tell = new Node3D { Name = "Tell", Visible = false }; Root.AddChild(_tell); for (int i = 0; i < _told.Length; i++) { _told[i] = new Node3D { Name = "Tell" + i }; _tell.AddChild(_told[i]); } }
    protected void Send(int i, float a, float b, float c) => _told[i].Position = new Vector3(a, b, c);
    protected Vector3 Told(int i) => _told[i].Position;
    /// <summary>Host: what the joined players' machines need for the poses. Theirs: put to use, while it's running and once after.</summary>
    protected virtual void Tell() { }
    protected virtual void Hears(bool running) { }
    bool _heard;
    /// <summary>Test: --ev-visit=NNN, a joined player taken to that room once the host has let them in.</summary>
    static readonly string? _visit = Array.Find(ScpcbD.Core.CmdArgs.All, q => q.StartsWith("--ev-visit="))?[11..]; int _visitIn = 420;
    public override void JoinerTick(float dt)
    {
        if (_visit == Scp && _visitIn > 0 && --_visitIn == 0) Player.Teleport(W(new Vector3(1.7f, 0.7f, 4.5f)), Mathf.DegToRad(RootYawDeg + 180));
        foreach (var f in _faders) { if (f.S != null) f.S.Position = f.Mark.Position; f.Want = f.Mark.Visible ? f.Mark.Scale.X : 0; f.Tick(dt); }
        bool on = _tell.Visible; if (on || _heard) Hears(on); _heard = on; if (Log && on && Engine.GetPhysicsFrames() % 140 == 0) GD.Print($"[event] joined: {Scp} {Told(0):0.0} {Told(1):0.0} loops {string.Join(",", _faders.ConvertAll(f => f.Want.ToString("0.0") + (f.S?.Playing == true ? "+" : "-")))} posed {NpcHuman.All.FindAll(n => GodotObject.IsInstanceValid(n) && n.PoseHook != null && InsideLocal(L(n.GlobalPosition))).Count}");
    }
    protected void Still() { _cues.Clear(); foreach (var m in _moves.ToArray()) m.step(1); _moves.Clear(); }

    /// <summary>A red lever on a wall (side: -1 left, 1 right) that is thrown and springs back; its label over it.</summary>
    protected void Lever(string name, int side, float z, string label, Action act)
    {
        var steel = AnnexMesh.Solid(new Color(0.38f, 0.4f, 0.42f), 0.6f, 0.35f); var red = AnnexMesh.Solid(new Color(0.62f, 0.09f, 0.06f), 0.55f); float x = side * Width / 2; Kit.Box(new Vector3(x - side * 0.05f, 1.3f, z), new Vector3(0.1f, 0.5f, 0.24f), steel, 1f, false); Kit.Box(new Vector3(x - side * 0.103f, 1.3f, z), new Vector3(0.006f, 0.4f, 0.05f), AnnexMesh.Solid(new Color(0.03f, 0.03f, 0.03f), 1f), 1f, false);
        var n = new Node3D { Name = name, Position = new Vector3(x - side * 0.09f, 1.3f, z), Rotation = new Vector3(0, 0, -side * 0.75f) }; Root.AddChild(n); AnnexMesh.Cyl(n, new Vector3(-side * 0.13f, 0, 0), 0.013f, 0.26f, steel, new Vector3(0, 0, 90), 10); AnnexMesh.Cyl(n, new Vector3(-side * 0.27f, 0, 0), 0.024f, 0.13f, red, new Vector3(90, 0, 0), 14); foreach (int s in new[] { -1, 1 }) AnnexMesh.Ball(n, new Vector3(-side * 0.27f, 0, s * 0.065f), 0.024f, red);
        Kit.Plate(label, new Vector3(x - side * 0.006f, 1.83f, z), side < 0 ? 90 : -90, 0.75f, AnnexPlates.Style.Danger); ClickBox(new Vector3(x - side * 0.2f, 1.35f, z), new Vector3(0.36f, 0.56f, 0.3f), 2.3f, () => { Move(0.9f, u => n.Rotation = new Vector3(0, 0, -side * 0.75f + side * 1.5f * Hold(u, 0.0f, 0.5f, 0.28f))); Hear("ev_lever.wav", n.Position, 14); act(); });
    }

    /// <summary>Somebody here is killed: one of CB's screams.</summary>
    protected Sfx3D Scream(Vector3 at, float range = 30) => Sound(NpcHuman.ScreamOf(false), at, range, 1);
    protected Sfx3D Hear(string wav, Vector3 at, float range = 18, float vol = 1) => Sound(AnnexMesh.AssetPath(wav), at, range, vol);

    /// <summary>A loop that comes up and dies away rather than being switched.</summary>
    protected sealed class Fader
    {
        public AudioStreamPlayer3D? S; public Node3D Mark = null!; public float Db, Want; float _k;
        public void Tick(float dt) { if (S == null) return; _k = Mathf.MoveToward(_k, Want, dt / 0.7f); if (_k <= 0.001f) { if (S.Playing) S.Stop(); return; } if (!S.Playing) S.Play(); S.VolumeDb = Db + Mathf.LinearToDb(_k); }
        public void Cut() { _k = Want = 0; S?.Stop(); }
    }
    readonly List<Fader> _faders = new();
    protected Fader Drone(string wav, Vector3 at, float range, float db) { var s = Loop(AnnexMesh.AssetPath(wav), at, range, db); if (s != null) { s.Autoplay = false; s.Stop(); } var f = new Fader { S = s, Db = db, Mark = new Node3D { Name = "Drone" + _faders.Count, Position = at, Visible = false } }; Root.AddChild(f.Mark); _faders.Add(f); return f; }

    /// <summary>A handful of small things thrown up, that fall, bounce a little if they're hard, and are gone (or stay lying).</summary>
    protected sealed class Flung
    {
        readonly Node3D[] _n; readonly Vector3[] _v, _spin; readonly float _bounce; readonly bool _stay; float _t = 99; readonly Random _r = new();
        public Flung(Node3D[] n, float bounce, bool stay) { _n = n; _v = new Vector3[n.Length]; _spin = new Vector3[n.Length]; _bounce = bounce; _stay = stay; foreach (var x in n) x.Visible = false; }
        public Action<Vector3>? Hit;
        public void Go(Vector3 at, float up, float wide)
        {
            _t = 0; float F(float a, float b) => a + (float)_r.NextDouble() * (b - a);
            for (int i = 0; i < _n.Length; i++) { float a = F(0, Mathf.Tau), w = F(0.25f, 1) * wide; _n[i].Position = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.08f; _n[i].Scale = Vector3.One; _n[i].Visible = true; _v[i] = new Vector3(Mathf.Cos(a) * w, F(0.35f, 1) * up, Mathf.Sin(a) * w); _spin[i] = new Vector3(F(-14, 14), F(-9, 9), F(-14, 14)); }
        }
        public void Hide() { _t = 99; foreach (var x in _n) x.Visible = false; }
        public void Tick(float dt)
        {
            if (_t > 3) return; _t += dt;
            for (int i = 0; i < _n.Length; i++)
            {
                var n = _n[i]; if (!n.Visible) continue; _v[i].Y -= 9.8f * dt; var p = n.Position + _v[i] * dt;
                if (p.Y < 0.02f && _v[i].Y < 0) { p.Y = 0.02f; if (_bounce <= 0) { n.Visible = false; continue; } if (_v[i].Y < -0.6f) Hit?.Invoke(p); _v[i] = new Vector3(_v[i].X * 0.6f, -_v[i].Y * _bounce, _v[i].Z * 0.6f); _spin[i] *= 0.6f; if (Mathf.Abs(_v[i].Y) < 0.3f) { _v[i] = Vector3.Zero; _spin[i] = Vector3.Zero; if (!_stay && _t > 2) n.Visible = false; } }
                n.Position = p; n.Rotation += _spin[i] * dt;
            }
        }
    }
    /// <summary>A cloud that is let off, spreads and is gone (AnnexFx.Steam never stops: that's for a room that is always full of it).</summary>
    protected void Puff(Vector3 at, Vector3 half, int amount, float alpha, Color c, float life = 2.2f, float rise = 0.35f)
    {
        var p = new CpuParticles3D { Name = "Puff", Position = at, OneShot = true, Explosiveness = 0.85f, Amount = amount, Lifetime = life, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = half, Direction = Vector3.Up, Spread = 80, InitialVelocityMin = 0.15f, InitialVelocityMax = 0.7f, DampingMin = 0.3f, DampingMax = 0.6f, Gravity = new Vector3(0, rise, 0), AngleMin = 0, AngleMax = 360, AngularVelocityMin = -20, AngularVelocityMax = 20, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.5f,
            ColorRamp = new Gradient { Offsets = new[] { 0f, 0.15f, 0.5f, 1f }, Colors = new[] { c with { A = 0 }, c with { A = alpha }, c with { A = alpha * 0.6f }, c with { A = 0 } } }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Size = Vector2.One, Material = new StandardMaterial3D { AlbedoTexture = ScpcbD.World.TextureCache.Load(ScpcbD.Core.GamePaths.Resolve("GFX\\smoke2.png")), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale = true, VertexColorUseAsAlbedo = true, DisableReceiveShadows = true } } };
        var sc = new Curve(); sc.AddPoint(new Vector2(0, 0.35f)); sc.AddPoint(new Vector2(1, 1)); p.ScaleAmountCurve = sc; Root.AddChild(p); Sent(p); p.Emitting = true; _puffs.Add((p, life + 0.6f));
    }
    readonly List<(CpuParticles3D p, float t)> _puffs = new(); protected static readonly Color SteamWhite = new(0.8f, 0.82f, 0.82f), AcidMist = new(0.55f, 0.66f, 0.3f), ColdMist = new(0.68f, 0.78f, 0.86f);
    readonly List<Flung> _flung = new();
    protected Flung Throws(int count, Func<Node3D> make, float bounce = 0, bool stay = false) { var n = new Node3D[count]; for (int i = 0; i < count; i++) { n[i] = make(); n[i].Name = "Flung" + _flung.Count + "_" + i; if (n[i].GetParent() == null) Root.AddChild(n[i]); } var f = new Flung(n, bounce, stay); _flung.Add(f); return f; }
}

/// <summary>Poses over the walking animation, for both rigs (CB's Class-D and clerks, and the guard): called from NpcHuman.PoseHook.</summary>
internal static class BodyPose
{
    static bool Bip(NpcHuman n) => n.BoneIndex("Bip01_Spine1") >= 0;
    /// <summary>The back, from the hips up, bent towards a direction (up = straight).</summary>
    public static void Spine(NpcHuman n, Vector3 dir, float w)
    {
        if (w <= 0) return; dir = dir.Normalized();
        if (!Bip(n)) { n.AimBone("Chest", "Neck", dir, w); return; }
        // (from the second joint: the thighs hang off the first)
        n.AimBone("Bip01_Spine1", "Bip01_Spine2", dir, w);
        if (n.BoneIndex("Bip01_Spine3") >= 0) { n.AimBone("Bip01_Spine2", "Bip01_Spine3", dir, w); n.AimBone("Bip01_Spine3", "Bip01_Neck", dir, w); } else n.AimBone("Bip01_Spine2", "Bip01_Neck", dir, w);
    }
    public static void Head(NpcHuman n, Vector3 dir, float w) { if (w > 0) if (Bip(n)) n.AimBone("Bip01_Neck", "Bip01_Head", dir.Normalized(), w); else n.AimBone("Neck", "Head", dir.Normalized(), w); }
    public static void Arm(NpcHuman n, bool right, Vector3 upper, Vector3 fore, float w)
    {
        if (w <= 0) return; string s = right ? "R" : "L"; upper = upper.Normalized(); fore = fore.Normalized();
        if (Bip(n)) { n.AimBone($"Bip01_{s}_UpperArm", $"Bip01_{s}_Forearm", upper, w); n.AimBone($"Bip01_{s}_Forearm", $"Bip01_{s}_Hand", fore, w); n.AimBone($"Bip01_{s}_Hand", $"Bip01_{s}_Finger0", fore, w * 0.7f); }
        else { n.AimBone($"Upper Arm.{s}", $"Lower Arm.{s}", upper, w); n.AimBone($"Lower Arm.{s}", $"Hand.{s}", fore, w); }
    }
    public static void Leg(NpcHuman n, bool right, Vector3 thigh, Vector3 calf, float w)
    {
        if (w <= 0) return; string s = right ? "R" : "L"; if (Bip(n)) { n.AimBone($"Bip01_{s}_Thigh", $"Bip01_{s}_Calf", thigh.Normalized(), w); n.AimBone($"Bip01_{s}_Calf", $"Bip01_{s}_Foot", calf.Normalized(), w); } else { n.AimBone($"Upper Leg.{s}", $"Lower Leg.{s}", thigh.Normalized(), w); n.AimBone($"Lower Leg.{s}", $"Foot.{s}", calf.Normalized(), w); }
    }
    public static (Vector3 f, Vector3 r) Frame(NpcHuman n) { var f = n.Forward3(); return (f, f.Cross(Vector3.Up).Normalized()); }
}
