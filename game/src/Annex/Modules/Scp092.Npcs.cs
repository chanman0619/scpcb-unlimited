using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>SCP-092 on the people around the player (user 2026-12-18: "effects should effect all npcs in range except other
/// scps"): every disc's effect now really happens to the Class-D, staff, guards and MTF caught by the song, for as long as it
/// lasts on the player - extra eyes on their faces, paper-thin, staggering under quintuple vision, sneezing loud enough to
/// draw SCPs, slowed to an old film's crawl, weighed down with boron, a head taller, turned into a child, a crawling baby or a
/// newborn; pentasection, Himalia and "five days" still kill. SCPs are not caught at all.</summary>
public sealed partial class Scp092
{
    sealed class NpcFxState { public int E; public float T, Tick; public Node3D? Extra; }
    readonly Dictionary<NpcHuman, NpcFxState> _npcFx = new();

    /// <summary>How long each effect lasts on a person (ticks; -1 = for good), the same as on the player.</summary>
    static float FxTicks(int e) => e switch { Eyes => 70 * 180, Flat => 70 * 60, Five => 70 * 90, Sneeze => 70 * 300, Film => 70 * 120, Boron => 70 * 180, Tall => 70 * 180, _ => -1 };

    void StartNpcFx(NpcHuman h, int e)
    {
        if (e is Penta or Himalia or Days) return;   // already dead or gone (NpcEffect)
        EndNpcFx(h);
        var st = new NpcFxState { E = e, T = FxTicks(e) };
        switch (e)
        {
            case Eyes:
            {
                // more eyes, all over the face: a ring of small staring eyes at head height
                var n = new Node3D { Name = "Eyes092" };
                h.AddChild(n); n.TopLevel = true;
                var white = AnnexMesh.Solid(new Color(0.95f, 0.93f, 0.88f), 0.3f);
                var pupil = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.3f);
                var rng = new System.Random((int)(h.GetInstanceId() % 9999));
                for (int k = 0; k < 9; k++)
                {
                    // over the forehead, cheeks and temples
                    float a = -0.85f + 1.7f * k / 8f + (float)(rng.NextDouble() - 0.5) * 0.12f, y = 0.07f + (float)(rng.NextDouble() - 0.5) * 0.09f;
                    var dir = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));   // the face is -z of the body's yaw
                    var at = new Vector3(0, 0, -0.02f) + dir * (h.Type == NpcHuman.Kind.Guard ? 0.13f : 0.1f) + Vector3.Up * y;   // out past a guard's visor
                    AnnexMesh.Ball(n, at, 0.02f, white);
                    AnnexMesh.Ball(n, at + dir * 0.016f, 0.009f, pupil);
                }
                st.Extra = n;
                break;
            }
            case Flat: h.ModelBulk = 0.06f; break;                        // a cut-out of themselves
            case Five: h.SpeedScale = 0.45f; break;                        // staggering, everything in fives
            case Film: h.SpeedScale = 0.55f; break;                        // moving like an old reel
            case Boron: h.SpeedScale = 0.4f; h.ModelBulk = 1.12f; break;   // heavy grey crystal
            case Tall: h.ModelScale = 1.3f; break;
            case Years: h.ModelScale = 0.58f; h.SpeedScale = 0.8f; break;
            case Months:
                h.ModelScale = 0.32f; h.SpeedScale = 0.2f;
                h.ModelTilt = new Vector3(-1.05f, Mathf.Pi, 0); h.ModelShift = new Vector3(0, 0.05f, 0);   // on hands and knees
                break;
            case Weeks: h.ModelScale = 0.22f; h.KnockedOut = 70 * 600; break;   // on its back, crying
        }
        _npcFx[h] = st;
        if (Log) GD.Print($"[092] {h.DisplayName}: {Names[e]}");
    }

    void EndNpcFx(NpcHuman h)
    {
        if (!_npcFx.Remove(h, out var st)) return;
        if (st.Extra != null && GodotObject.IsInstanceValid(st.Extra)) st.Extra.QueueFree();
        if (!GodotObject.IsInstanceValid(h)) return;
        h.ModelBulk = 1; h.ModelScale = 1; h.SpeedScale = 1; h.ModelTilt = null; h.ModelShift = Vector3.Zero;
        if (st.E == Five) h.CompelAt = null;
    }

    void ClearNpcFx() { foreach (var h in _npcFx.Keys.ToList()) EndNpcFx(h); _npcFx.Clear(); }

    void NpcFx(float ft)
    {
        if (_npcFx.Count == 0) return;
        foreach (var (h, st) in _npcFx.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) { EndNpcFx(h); continue; }
            if (st.T > 0 && (st.T -= ft) <= 0)
            {
                SayNear(h, $"{h.DisplayName} shakes it off - whatever the song did, it's wearing off.", 3, 10);
                EndNpcFx(h);
                continue;
            }
            st.Tick += ft;
            if (st.Extra != null && GodotObject.IsInstanceValid(st.Extra))
            {
                // the extra eyes ride on the head: its bone each tick (the face is -z of the body, which is turned by yaw)
                var head = h.BonePos("Bip01_Head") ?? h.GlobalPosition + Vector3.Up * 1.55f;
                st.Extra.GlobalTransform = new Transform3D(new Basis(Vector3.Up, h.GlobalRotation.Y), head);
                st.Extra.Visible = h.Visible;
            }
            switch (st.E)
            {
                case Sneeze:
                    if (st.Tick > 70 * 12)
                    {
                        st.Tick = Rnd(-70 * 3, 0);
                        Sfx.Play3D(h, AnnexMesh.AssetPath($"sneeze092_{Rand(0, 2)}.wav"), 14, 0.9f);
                        NpcHuman.Noise(h.GlobalPosition, 25);   // loud enough to bring things running
                    }
                    break;
                case Five:
                    // can't tell which of the five corridors is real: lurching from one to another
                    if (st.Tick > 70 * 3 && h.KnockedOut <= 0)
                    {
                        st.Tick = 0;
                        h.CompelAt = h.GlobalPosition + new Vector3(Rnd(-2f, 2f), 0, Rnd(-2f, 2f));
                    }
                    break;
                case Film:
                    // the flicker of an old reel
                    if (st.Tick > 7) { st.Tick = 0; h.Visible = Rng.NextDouble() > 0.12; }
                    break;
                case Months:
                    h.ModelTilt = new Vector3(-1.05f, Mathf.Pi, 0);
                    break;
                case Weeks:
                    if (h.KnockedOut < 70 * 30) h.KnockedOut = 70 * 600;   // a newborn doesn't get up
                    if (st.Tick > 70 * 9) { st.Tick = 0; Sfx.Play3D(h, AnnexMesh.AssetPath("cry092.wav"), 12, 0.7f); NpcHuman.Noise(h.GlobalPosition, 18); }
                    break;
            }
            if (st.E != Film && !h.Visible && !h.IsDead) h.Visible = true;
        }
    }

    /// <summary>MTF caught by the song: the killing effects kill, the aging ones leave a child in body armour who won't fight;
    /// the rest show (a message) but an operative works through them.</summary>
    void MtfEffect(NpcMtf m, int e)
    {
        string who = "An MTF operative";
        switch (e)
        {
            case Penta: SayNear(m.GlobalPosition, $"{who} says \"Wow, that was real cool\" - and falls apart into five equal sections.", 5, 15); m.TakeBullet(9999); break;
            case Days: SayNear(m.GlobalPosition, $"{who} shrinks into a newborn inside the body armour, then into nothing alive.", 5, 15); m.TakeBullet(9999); break;
            case Himalia: SayNear(m.GlobalPosition, $"{who} is gone - only a breath of freezing air where they stood.", 5, 15); m.TakeBullet(9999); m.Visible = false; break;
            case Years: case Months: case Weeks:
                SayNear(m.GlobalPosition, $"Where {who.ToLowerInvariant()} stood there's a {(e == Years ? "small child" : "baby")} in a heap of body armour.", 5, 15);
                m.TakeBullet(9999); m.Visible = false; m.ProcessMode = Node.ProcessModeEnum.Disabled;   // (alive, they came back unseen on a reload)
                break;
            default: SayNear(m.GlobalPosition, $"\"Wow, that was real cool,\" says {who.ToLowerInvariant()} - {Names[e]}. They shake their head and raise the rifle again.", 4, 15); break;
        }
    }
}
