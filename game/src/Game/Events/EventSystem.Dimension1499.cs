using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.Sim;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-1499's dimension (UpdateDimension1499, UpdateChunks, the scp1499 item and UpdateLeave1499).
/// Putting the mask on takes you to the shelter at y = 800 among endless 40-unit chunks of
/// 1499objectN pieces (Data\1499chunks.INI, laid out from the map seed), under the 1499 sky, with
/// up to 64 SCP-1499-1 wandering about. The first visits also hold the king's court: the crowd of
/// dummies, the king and his guards, HaveMercyOnMe, and the guards turning on you when you
/// approach. Taking the mask off brings you back where you put it on.
/// </summary>
public partial class EventSystem
{
    // ---- the mask
    RoomInstance? _1499PrevRoom;
    Vector3 _1499Prev, _1499Saved;

    void Toggle1499(int kind)
    {
        if (kind == 0) return; // taking it off: UpdateLeave1499 next tick
        var r = _events.Find(x => x.Name == "dimension1499")?.Room;
        if (r == null) return;
        Player.WearingGasMask = 0; Player.WearingNightVision = 0;
        Player.BlinkTimer = -1;
        _1499PrevRoom = PlayerRoom;
        _1499Prev = PC;
        if (_1499Saved == Vector3.Zero)
        {
            PutPlayer(r.X + 6086 * RS, r.Y + 304 * RS, r.Z + 2292.5f * RS);
            Player.YawDeg = 90;
        }
        else PutPlayer(_1499Saved.X, _1499Saved.Y + 0.05f, _1499Saved.Z);
        PlayerRoom = r; Facility.PlayerRoom = r;
        Sfx.Play2D(this, @"SFX\SCP\1499\Enter.ogg");
        _1499Saved = Vector3.Zero;
        if (_events.Find(x => x.Name == "dimension1499") is { } e && new Vector3(r.X, r.Y, r.Z).DistanceTo(_1499Prev) > 8300 * RS && e.State2 < 5) e.State2++;
    }

    /// <summary>UpdateLeave1499.</summary>
    void Leave1499()
    {
        if (Player.Wearing1499 != 0 || PlayerRoom?.Template.Name != "dimension1499" || _1499PrevRoom == null) return;
        var r1499 = PlayerRoom;
        Player.BlinkTimer = -1;
        _1499Saved = PC;
        PutPlayer(_1499Prev.X, _1499Prev.Y + 0.05f, _1499Prev.Z);
        PlayerRoom = _1499PrevRoom; Facility.PlayerRoom = _1499PrevRoom;
        if (Atmosphere != null) { Atmosphere.Outdoor = null; Atmosphere.OutdoorSky = null; }
        // a mask dropped in the dimension comes back with you
        foreach (var it in Facility.Items)
            if (!it.Data.Picked && it.Data.Template.TempName is "scp1499" or "super1499" && it.Data.Y >= r1499.Y - 5)
            {
                it.Data.X = _1499Prev.X; it.Data.Y = _1499Prev.Y + (it.Data.Y - r1499.Y); it.Data.Z = _1499Prev.Z;
                it.GlobalPosition = Units.FromBlitz(it.Data.X, it.Data.Y, it.Data.Z);
                break;
            }
        Sfx.Play2D(this, @"SFX\SCP\1499\Exit.ogg");
        _1499PrevRoom = null;
    }

    // ---- the chunks
    sealed class ChunkPart { public int Id; public readonly List<(int obj, float x, float z, float yaw)> Objs = new(); }
    sealed class Chunk { public float X, Z; public bool Spawn; public Node3D Pivot = null!; }
    List<ChunkPart>? _chunkParts;
    int[,]? _chunkData;
    int _chunkCount;
    readonly List<Chunk> _chunks = new();
    readonly Dictionary<string, (Node3D model, ConcavePolygonShape3D? shape)> _1499Meshes = new();
    Node3D? _1499Cull;

    (Node3D model, ConcavePolygonShape3D? shape)? Mesh1499(string file, float scale)
    {
        string key = file + "|" + scale;
        if (_1499Meshes.TryGetValue(key, out var m)) return m;
        var model = ModelBuilder.Instantiate(GamePaths.Resolve($"GFX\\map\\dimension1499\\{file}"));
        if (model == null) return null;
        model.Scale = Vector3.One * scale * K;
        var faces = new List<Vector3>();
        ModelBuilder.AppendCollisionFaces(model, model.Transform, faces);
        ConcavePolygonShape3D? shape = null;
        if (faces.Count > 0) { shape = new ConcavePolygonShape3D { BackfaceCollision = true }; shape.SetFaces(faces.ToArray()); }
        return _1499Meshes[key] = (model, shape);
    }

    Node3D Solid1499(string file, float scale, Vector3 localB, float yaw, bool visible = true)
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = Units.FromBlitz(localB.X, localB.Y, localB.Z), Rotation = new Vector3(0, Mathf.DegToRad(yaw), 0) };
        if (Mesh1499(file, scale) is { } m)
        {
            if (visible) body.AddChild(m.model.Duplicate());
            if (m.shape != null) body.AddChild(new CollisionShape3D { Shape = m.shape });
        }
        return body;
    }

    /// <summary>SetChunkDataValues and CreateChunkParts, both from SeedRnd GenerateSeedNumber(RandomSeed).</summary>
    void Init1499Chunks()
    {
        var ini = IniFile.Load(GamePaths.Resolve(@"Data\1499chunks.INI"));
        _chunkCount = ini["general"]?.GetInt("count") ?? 0;
        int seed = BlitzRandom.SeedFromString(Facility.Layout.Seed);
        var rng = new BlitzRandom(seed);
        _chunkData = new int[64, 64];
        for (int i = 0; i <= 63; i++) for (int j = 0; j <= 63; j++) _chunkData[i, j] = rng.Rand(0, _chunkCount);
        rng = new BlitzRandom(seed);
        _chunkParts = new List<ChunkPart>();
        int nextId = 0;
        for (int i = 0; i <= _chunkCount; i++)
        {
            if (ini["chunk" + i] is not { } sec) continue;
            var cp = new ChunkPart { Id = nextId++ };
            int count = sec.GetInt("count");
            for (int j = 0; j <= count; j++)
            {
                string yaw = sec.Get($"obj{j}-yaw");
                float y = yaw.Equals("random", System.StringComparison.OrdinalIgnoreCase) ? rng.Rnd(360) : float.TryParse(yaw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 0;
                cp.Objs.Add((sec.GetInt($"obj{j}"), sec.GetFloat($"obj{j}-x"), sec.GetFloat($"obj{j}-z"), y));
            }
            _chunkParts.Add(cp);
        }
    }

    Chunk CreateChunk(int obj, float x, float y, float z, bool spawn)
    {
        var ch = new Chunk { X = x, Z = z, Spawn = spawn, Pivot = new Node3D { Position = Units.FromBlitz(x + 20, y, z + 20) } };
        AddChild(ch.Pivot);
        if (obj > -1 && _chunkParts != null)
            foreach (var cp in _chunkParts)
                if (cp.Id == obj)
                    foreach (var (id, ox, oz, yaw) in cp.Objs) ch.Pivot.AddChild(Solid1499($"1499object{id}.b3d", RS, new Vector3(ox, 0, oz), yaw));
        ch.Pivot.AddChild(Solid1499("1499plane.b3d", 1, Vector3.Zero, 0));
        _chunks.Add(ch);
        return ch;
    }

    static int BlitzIndex(float v) => (int)System.MathF.Round(System.MathF.Abs(v), System.MidpointRounding.ToEven);

    void UpdateChunks(RoomInstance r)
    {
        const float max = 3 * 40;
        var pc = PC;
        float cx = (int)(pc.X / 40), cz = (int)(pc.Z / 40);
        float y = r.Y, x = -max + cx * 40, z = -max + cz * 40;
        do
        {
            bool found = false;
            foreach (var ch in _chunks) if (ch.X == x && ch.Z == z) { found = true; break; }
            if (!found && _chunkData != null)
            {
                // CHUNKDATA(Abs(((x+32)/40) Mod 64), ...): float Mod, then rounded as an index
                int data = _chunkData[BlitzIndex(((x + 32) / 40) % 64) % 64, BlitzIndex(((z + 32) / 40) % 64) % 64];
                CreateChunk(data, x, y, z, false);
            }
            x += 40;
            if (x > max + cx * 40) { z += 40; x = -max + cx * 40; }
        } while (z <= max + cz * 40);
        for (int i = _chunks.Count - 1; i >= 0; i--)
        {
            var ch = _chunks[i];
            if (ch.Spawn) continue;
            // CB deletes the grid's own corner chunks here (their centres are 141 units out) and
            // makes them again next frame; keeping them looks the same and saves the churn
            bool inGrid = ch.X >= -max + cx * 40 && ch.X <= max + cx * 40 && ch.Z >= -max + cz * 40 && ch.Z <= max + cz * 40;
            if (!inGrid && new Vector2(pc.X - (ch.X + 20), pc.Z - (ch.Z + 20)).Length() > max) { ch.Pivot.QueueFree(); _chunks.RemoveAt(i); }
        }

        int maxNpcs = _1499King != null ? 16 : 64;
        if (Npc1499.All.Count < maxNpcs)
        {
            var (dx, dz) = Rand(1, 8) switch
            {
                1 => (Rnd(40, 80), Rnd(40, 80)), 2 => (Rnd(40, 80), Rnd(-40, 40)), 3 => (Rnd(40, 80), Rnd(-80, -40)), 4 => (Rnd(-40, 40), Rnd(-80, -40)),
                5 => (Rnd(-80, -40), Rnd(-80, -40)), 6 => (Rnd(-80, -40), Rnd(-40, 40)), 7 => (Rnd(-80, -40), Rnd(40, 80)), _ => (Rnd(-40, 40), Rnd(40, 80)),
            };
            var n = SpawnNpc<Npc1499>(new Vector3(pc.X + dx, r.Y + 0.5f, pc.Z + dz), "SCP-1499-1");
            if (Rand(2) == 1) n.State2 = 500 * 3;
            n.Angle = Rnd(0, 360);
        }
        else
            foreach (var n in Npc1499.All.ToArray())
                if (n.PrevState == 0 && (n.B.DistanceTo(pc) > max || n.B.Y < r.Y - 5)) n.QueueFree();
    }

    void HideChunks()
    {
        for (int i = _chunks.Count - 1; i >= 0; i--)
            if (!_chunks[i].Spawn) { _chunks[i].Pivot.QueueFree(); _chunks.RemoveAt(i); }
    }

    // ---- the court
    Npc1499? _1499King, _1499Guard;
    readonly Npc1499?[] _1499Pairs = new Npc1499?[4];
    readonly List<(NpcDummy obj, int anim)> _dummies = new();
    AudioStreamPlayer? _mercy;
    AudioStreamPlayer3D? _mercyChoir;
    Sky? _1499Sky;

    /// <summary>Dummy1499: an animated copy of the 1499-1 model in the crowd, not an NPC.</summary>
    public sealed partial class NpcDummy : Node3D
    {
        public ModelAnimator? Anim;
        public float Frame;
        public void SetFrame(float f) { Frame = f; Anim?.SetFrame(f); }
        public void Animate2(float start, float quit, float speed, bool loop = true)
        {
            float t = Mathf.Max(Mathf.Min(Frame + speed, quit), start);
            if (loop && t >= quit) t = start;
            SetFrame(t);
        }
    }

    Npc1499 Court(RoomInstance r, float x, float y, float z, int role, float angle)
    {
        var n = SpawnNpc<Npc1499>(new Vector3(r.X + x * RS, r.Y + y * RS, r.Z + z * RS), "SCP-1499-1");
        n.PrevState = role; n.Angle = angle; n.Yaw = angle;
        return n;
    }

    void SpawnCourt(EventInstance e)
    {
        var r = e.Room;
        var n = Court(r, 4055, 240, 1884, 3, 270); var n2 = Court(r, 4055, 240, 2876, 3, 270);
        n.Target = n2; n2.Target = n; _1499Pairs[0] = n; _1499Pairs[1] = n2;
        n = Court(r, -1877, 192, 1071, 3, 270); n2 = Court(r, -1877, 192, 3503, 3, 270);
        n.Target = n2; n2.Target = n; _1499Pairs[2] = n; _1499Pairs[3] = n2;
        var still = Court(r, -2761, 240, 3204, 1, 180); still.Speed = 0;
        _1499King = Court(r, -1917, 1904, 2308, 2, 270);
        _1499King.SetTexture(@"GFX\npcs\1499_King.jpg");
        _1499Guard = Court(r, -1917, 1904, 2052, 1, 270);
        // the crowd before the throne
        var abs = GamePaths.Resolve(@"GFX\npcs\1499-1.b3d");
        void Dummy(float px, float pz)
        {
            var model = ModelBuilder.Instantiate(abs);
            if (model == null) return;
            float scale = 0.08f / 4f * Rnd(0.8f, 1.0f);
            var d = new NpcDummy { Position = Units.FromBlitz(px, r.Y, pz), Rotation = new Vector3(0, Mathf.DegToRad(270), 0) };
            model.Scale = Vector3.One * scale * K;
            void Fx(Node q) { if (q is MeshInstance3D mi && mi.Mesh != null) for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++) if ((mi.GetActiveMaterial(s)?.Duplicate() as StandardMaterial3D) is { } m) { m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; mi.SetSurfaceOverrideMaterial(s, m); } foreach (var c in q.GetChildren()) Fx(c); }
            Fx(model);
            d.AddChild(model);
            if (ModelBuilder.GetData(abs) is { } md) d.Anim = ModelAnimator.For(model, md);
            AddChild(d);
            _dummies.Add((d, Rand(0, 1)));
        }
        for (int x = 0; x <= 7; x++)
            for (int y = 0; y <= 2; y++)
                Dummy(Mathf.Clamp(r.X + (1887 - 2560f / 7f * x) * RS + Rnd(-0.5f, 0.5f), r.X - 873 * RS, r.X + 1887 * RS),
                      Mathf.Clamp(r.Z + (1796 - 384f * y) * RS + Rnd(-0.5f, 0.5f), r.Z + 1028 * RS, r.Z + 1796 * RS));
        for (int x = 0; x <= 6; x++)
            for (int y = 0; y <= 2; y++)
                Dummy(Mathf.Clamp(r.X + (1375 - 2048f / 6f * x) * RS + Rnd(-0.5f, 0.5f), r.X - 873 * RS, r.X + 1375 * RS),
                      Mathf.Clamp(r.Z + (3588 - 384f * y) * RS + Rnd(-0.5f, 0.5f), r.Z + 2820 * RS, r.Z + 3588 * RS));
    }

    bool Dimension1499(EventInstance e)
    {
        var r = e.Room;
        Leave1499();
        if (Player.Wearing1499 == 2) Player.Stamina = Mathf.Min(100, Player.Stamina + (100 - Player.Stamina) * 0.01f);
        if (PlayerRoom != r)
        {
            if (e.State == 2)
            {
                _mercy?.Stop(); _mercyChoir?.Stop();
                HideChunks();
                foreach (var n in Npc1499.All.ToArray()) n.QueueFree();
                foreach (var (d, _) in _dummies) d.QueueFree();
                _dummies.Clear();
                _1499King = null; _1499Guard = null;
                if (e.State3 < 70 * 30) e.State3 = 0;
                e.State = 1;
                if (_1499Cull is CollisionObject3D co0) co0.CollisionLayer = 0;
            }
            return false;
        }

        if (e.State < 2)
        {
            if (e.State == 0)
            {
                // QuickLoad: the plane, the sky, the objects, the chunk parts, the four spawn chunks
                Init1499Chunks();
                _1499Sky = LoadSky(@"GFX\map\sky\1499sky");
                _1499Cull = Solid1499("1499object0_cull.b3d", RS, new Vector3(r.X, r.Y, r.Z), r.Angle, false);
                // one-sided like Blitz's collisions: the hull lets you walk into the court and keeps you in
                foreach (var cs in _1499Cull.GetChildren().OfType<CollisionShape3D>())
                    if (cs.Shape is ConcavePolygonShape3D cp) { var one = (ConcavePolygonShape3D)cp.Duplicate(); one.BackfaceCollision = false; cs.Shape = one; }
                AddChild(_1499Cull);
                for (int i = -2; i <= 0; i += 2) CreateChunk(-1, r.X * (i * 2.5f), r.Y, r.Z, true);
                for (int i = -2; i <= 0; i += 2) CreateChunk(-1, r.X * (i * 2.5f), r.Y, r.Z - 40, true);
            }
            e.State = 2;
            int value = Rand(2, 3);
            if (e.State2 == value || e.State2 == 4)
            {
                // an ambush: eight of them around you
                var pc = PC;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        if (i == 0 && j == 0) continue;
                        float d = i != 0 && j != 0 ? 0.75f : 1;
                        var n = SpawnNpc<Npc1499>(new Vector3(pc.X + d * i, pc.Y + 0.05f, pc.Z + d * j), "SCP-1499-1");
                        n.Yaw = YawTo(n.B, pc);
                        n.State = 2;
                    }
                e.State2 = 5;
            }
            if (e.State3 < 70 * 30) { SpawnCourt(e); if (_1499Cull is CollisionObject3D co1) co1.CollisionLayer = 1; }
            else if (_1499Cull is CollisionObject3D co0) co0.CollisionLayer = 0;
            for (int i = 0; i <= 14; i++)
            {
                var pc = PC;
                var n = SpawnNpc<Npc1499>(new Vector3(pc.X + Rnd(-20, 20), pc.Y + 0.1f, pc.Z + Rnd(-20, 20)), "SCP-1499-1");
                n.Angle = Rnd(0, 360);
                n.State2 = 0;
                if (n.B.DistanceTo(pc) < 10) n.State = 2;
            }
        }

        if (Atmosphere != null)
        {
            Atmosphere.Outdoor = (40, 80, Color.Color8(96, 97, 104), Colors.White, 90);
            Atmosphere.OutdoorSky = _1499Sky;
        }
        UpdateChunks(r);
        if (Audio != null) Audio.EventMusic = Npc1499.Danger ? 19 : 18;
        Npc1499.Danger = false;
        if (PC.Y < 800) PutPlayer(PB.X, 800.5f, PB.Z);
        foreach (var it in Facility.Items)
            if (!it.Data.Picked && it.Data.Y > 750 && it.Data.Y < 800) { it.Data.Y = 800.5f; it.GlobalPosition = Units.FromBlitz(it.Data.X, it.Data.Y, it.Data.Z); }

        foreach (var (d, anim) in _dummies)
        {
            if (e.State3 < 70 * 30)
            {
                if (anim == 0)
                {
                    if (d.Frame <= 360.5f) d.Animate2(321, 361, 0.2f, false);
                    else if (d.Frame > 361.5f && d.Frame <= 401.5f) d.Animate2(362, 402, 0.2f, false);
                    else d.SetFrame(Rand(0, 1) == 0 ? 321 : 362);
                }
                else
                {
                    if (d.Frame <= 452.5f) d.Animate2(413, 453, 0.2f, false);
                    else if (d.Frame > 453.5f && d.Frame <= 497.5f) d.Animate2(454, 498, 0.2f, false);
                    else d.SetFrame(Rand(0, 1) == 0 ? 413 : 454);
                }
            }
            else
            {
                // the crowd turns to watch you
                if (anim == 0) { if (d.Frame <= 411.5f && d.Frame > 320.5f) d.Animate2(403, 412, 0.2f, false); else d.Animate2(296, 320, 0.2f); }
                else { if (d.Frame <= 507.5f && d.Frame > 320.5f) d.Animate2(499, 508, 0.2f, false); else d.Animate2(296, 320, 0.2f); }
                float cur = Mathf.RadToDeg(d.Rotation.Y);
                d.Rotation = new Vector3(0, Mathf.DegToRad(CurveAngle(YawTo(B(d.GlobalPosition), PB), cur - 180, 10) + 180), 0);
            }
        }

        var pcn = PC;
        if (e.State3 < 70 * 10)
        {
            if (Mathf.Abs(pcn.X - (r.X - 56 * RS)) < 2160 * RS && Mathf.Abs(pcn.Z - (r.Z + 2287 * RS)) < 1408 * RS) e.State3 += 1;
        }
        else if (e.State3 < 70 * 20)
        {
            if (_1499King != null) _1499King.Reload = 1;
            if (_1499Guard != null) _1499Guard.Reload = 1;
            e.State3 = 70 * 20;
        }
        else if (e.State3 == 70 * 20 && _1499King != null && _1499King.Frame > 854.5f)
        {
            // the king gives the order
            for (int i = 0; i < 4; i++)
            {
                if (_1499Pairs[i] is not { } p || !IsInstanceValid(p)) continue;
                if (i == 0) Sfx.Play3D(p, @"SFX\SCP\1499\Triggered.ogg", 50);
                p.State = 1;
                p.SetFrame(203);
            }
            e.State3 = 70 * 30;
        }
        if (_1499King != null)
        {
            if (e.State3 < 70 * 30)
            {
                if (Audio != null) Audio.EventMusic = 66;
                if (_mercy == null || !IsInstanceValid(_mercy))
                {
                    _mercy = new AudioStreamPlayer { Bus = "Master" };
                    if (System.IO.File.Exists(GamePaths.Resolve(@"SFX\Music\HaveMercyOnMe(NoChoir).ogg")))
                    {
                        var s = AudioStreamOggVorbis.LoadFromFile(GamePaths.Resolve(@"SFX\Music\HaveMercyOnMe(NoChoir).ogg"));
                        s.Loop = true; _mercy.Stream = s;
                    }
                    AddChild(_mercy); _mercy.Play();
                }
                var throne = new Vector3(r.X + 205 * RS, r.Y + 200 * RS, r.Z + 2287 * RS);
                var anchor = Anchor1499(throne);
                LoopAt(ref _mercyChoir, anchor, @"SFX\Music\HaveMercyOnMe(Choir).ogg", 10, 1);
            }
            else
            {
                if (Audio != null) Audio.EventMusic = 19;
                _mercy?.Stop(); _mercyChoir?.Stop();
            }
        }
        bool near = PC.DistanceTo(new Vector3(r.X, r.Y, r.Z)) <= 40;
        foreach (var (d, _) in _dummies) d.Visible = near;
        Player.CurrStepSFX = 0; // CurrStepSFX = 3: ordinary steps
        return false;
    }

    Node3D? _1499Anchor;
    Node3D Anchor1499(Vector3 b)
    {
        if (_1499Anchor == null) { _1499Anchor = new Node3D(); AddChild(_1499Anchor); }
        _1499Anchor.Position = Units.FromBlitz(b.X, b.Y, b.Z);
        return _1499Anchor;
    }
}
