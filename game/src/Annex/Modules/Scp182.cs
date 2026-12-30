using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-182 "Rider" (Yours Truly, rewritten by Pair Of Ducks, Josef Kald, and Doctor Whiteface). User-approved card 2026-12-22, as written:
/// a deaf and mute man of about forty-five in a sealed little house at the end of a cold hall. Inside thirty metres he can talk in your
/// head, and he tells you what the others round about can see and hear, and what those that can't speak would say. Stay a few minutes and
/// you begin to see things that aren't there. When he's frightened, or dreams, everybody in range is frightened with him.
/// </summary>
public sealed class Scp182 : AnnexModule
{
    public override string Number => "182";
    public override string Title => "\"Rider\"";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.6f;
    public override float Depth => 22f;
    public override int EntranceKey => 3;

    const float H = 4.2f, HouseH = 2.7f, Hz = 17.2f, Hx = 2.4f, Range = 30, Sure = 10, Onset = 150; static readonly Vector3 Seat = new(-0.95f, 0, 20.4f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Seat + new Vector3(0.25f, -0.35f, -1.55f), Seat + new Vector3(0, 1.0f, 0)); public override float? PhotoFov => 44;

    /// <summary>Each player's own: seconds spent with him in their head, and what they're seeing.</summary>
    float _head; public override string[] Afflictions => new[] { "_head" }; public override string[] PerPlayer => new[] { "_head", "_nextVis", "_say", "_told" };
    NpcHuman? _him; float _t, _asleep, _fright, _nap = 260, _dream, _say = 9, _startle, _told; int _tape, _metN; float _tapeT; AudioStreamPlayer3D? _wind; Heard? _hw; Node3D? _reels;
    Vector3 HimAt => W(Seat);
    bool Up => _him != null && GodotObject.IsInstanceValid(_him) && !_him.IsDead;

    public override void Build()
    {
        float hw = Width / 2; var con = AnnexKit.Mat("concretefloor.jpg", new Color(0.85f, 0.88f, 0.92f)); var wall = AnnexKit.Mat("metalpanels.jpg", new Color(0.62f, 0.68f, 0.74f)); Shell(con, wall, AnnexKit.Mat("metalpanels.jpg", new Color(0.42f, 0.46f, 0.5f)), H);
        Kit.Light(new Vector3(0, H - 0.12f, 2.2f), new Color(0.85f, 0.92f, 1f), 6.5f, 9); foreach (float z in new[] { 8.2f, 14.2f }) Kit.Light(new Vector3(0, H - 0.12f, z), new Color(0.72f, 0.84f, 1f), 5.5f, 9.5f); Kit.Light(new Vector3(0.5f, HouseH - 0.35f, 19.6f), new Color(1f, 0.8f, 0.52f), 2.6f, 6f, false, false); Kit.Light(new Vector3(-2.0f, 1.05f, 19.55f), new Color(1f, 0.72f, 0.4f), 1.6f, 4f, false, false);
        // the guards' hut, as far off as the hall allows
        Model("hut182", new Vector3(-hw + 0.004f, 0, 3.0f), -90); Kit.Collider(new Vector3(-hw + 1.0f, 1.2f, 1.72f), new Vector3(2.0f, 2.4f, 0.08f)); Kit.Collider(new Vector3(-hw + 1.0f, 1.2f, 4.28f), new Vector3(2.0f, 2.4f, 0.08f)); Kit.Collider(new Vector3(-hw + 0.3f, 0.45f, 3.0f), new Vector3(0.6f, 0.9f, 1.6f));
        Turn(Doc("Document SCP-182", DocText, new Vector3(-hw + 0.36f, 0.93f, 3.3f)), 88); Turn(Doc("Interview 182-3", Talk3, new Vector3(-hw + 0.38f, 0.93f, 2.72f)), 97); WallMount(Model("roster182", new Vector3(hw - 0.004f, 1.6f, 3.2f), 90), "182 roster"); ClickBox(new Vector3(hw - 0.05f, 1.6f, 3.2f), new Vector3(0.05f, 0.45f, 0.65f), 2.4f, () => Say("Five to a shift, and nobody for more than six months. Beside some of the names somebody has written what they saw. It's nearly always spiders.", 6));
        Human(NpcHuman.Kind.Guard, new Vector3(-1.7f, 0, 3.6f), 180, "Agent Sorel").PostIn(this, 180); Human(NpcHuman.Kind.Guard, new Vector3(1.9f, 0, 4.6f), 180, "Agent Bright-Lane").PostIn(this, 180);
        // the recorder from that night
        Model("table182", new Vector3(hw - 0.42f, 0, 6.4f), 90, true); _reels = Model("recorder182", new Vector3(hw - 0.42f, 0.76f, 6.4f), 90); ClickBox(new Vector3(hw - 0.42f, 0.86f, 6.4f), new Vector3(0.2f, 0.12f, 0.25f), 2.2f, Play);
        // the floor says how far off you are
        foreach (var (z, s) in new[] { (Hz - 10f, "line182_10"), (Hz - 5f, "line182_5") }) Model(s, new Vector3(0, 0, z), 0); WallMount(Kit.Plate("BEYOND THE YELLOW LINE\nHE CAN ALWAYS HEAR YOU.\nTHINK ABOUT SOMETHING PLEASANT.", new Vector3(hw - 0.014f, 1.8f, Hz - 9.0f), -90, 1.15f, AnnexPlates.Style.Caution), "182 yellow line");
        WallMount(Kit.Plate("DO NOT ASK SCP-182 ABOUT:\nSCP-076-2.   SCP-682.\nWHERE HE WAS BEFORE.", new Vector3(-1.82f, 1.65f, Hz - WallT / 2 - 0.014f), 180, 0.84f, AnnexPlates.Style.Danger), "182 don't ask");
        // the house
        var bd = AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.64f, 0.66f)); Partition(new Vector3(-Hx, 0, Hz), new Vector3(Hx, 0, Hz), HouseH, bd, new AnnexKit.Hole(Hx + 1.2f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(Hx - 1.25f, 0.85f, 1.15f, 2.05f, true)); foreach (int s in new[] { -1, 1 }) Partition(new Vector3(s * Hx, 0, Depth), new Vector3(s * Hx, 0, Hz), HouseH, bd);
        Door(new Vector3(1.2f, 0, Hz), 0, 3).Vertical = true; Model("roof182", new Vector3(0, HouseH, (Hz + Depth) / 2), 0); Model("rug002", new Vector3(0, 0, 19.6f), 0); Model("armchair182", Seat, 0); Kit.Collider(Seat + new Vector3(0, 0.6f, 0.45f), new Vector3(0.74f, 1.2f, 0.14f)); Model("house182", new Vector3(0, 0, Depth), 0); Kit.Collider(new Vector3(1.55f, 0.45f, Depth - 0.4f), new Vector3(1.4f, 0.9f, 0.7f)); Kit.Collider(new Vector3(-2.0f, 0.3f, 19.6f), new Vector3(0.45f, 0.6f, 0.45f));
        _him = Human(NpcHuman.Kind.ClassD, Seat, 0, "SCP-182"); _him.Reskin("rider182.jpg"); Settle(); _wind = Loop(AnnexMesh.AssetPath("cold182.wav"), new Vector3(0, 3, 10), 12, -16); _hw = new Heard(_wind, -16);
    }
    void Settle() { if (_him == null) return; _him.State = 99; _him.Role = HumanRole.None; _him.NoGroup = true; _him.Anchored = true; _him.CustomTalk = Talk; _him.Gravity = false; _him.SetFrame(210); _him.PoseHook = Pose; }
    /// <summary>Sitting up, hands on his knees; asleep he goes forward over them; frightened, he shakes.</summary>
    void Pose(NpcHuman n) { float s = Mathf.SmoothStep(0, 1, _drop); Scp056.SitChair(n, W(Seat + new Vector3(0, 0.56f, -0.02f)), Mathf.Lerp(0.1f, 0.55f, s) + (_fright > 0 ? 0.3f + Mathf.Sin(_t * 31) * 0.04f : 0)); }
    float _drop;

    // ---------------------------------------------------------------- his voice

    static void Head(string s, float secs = 6) => Say($"(Somebody else, in your head:) {s}", secs);
    static string Pick(params string[] s) => s[Rng.Next(s.Length)];
    void Talk()
    {
        if (!Up) return; if (_asleep > 0) { Say("He's asleep. His hands aren't.", 4); return; } if (_fright > 0) { Say("He has his arms round his head. There's no getting through to him.", 4); return; } _metN++; var o = new List<(string t, Action a)>
        {
            ("Who's near here?", () => { if (!Tell(true)) Head("\"Nobody. Only you, and you're loud enough.\""); }), ("Can you hear what I'm thinking?", () => Head(Pick("\"When you put it like that, it's all I can hear.\"", "\"You've had that tune in there since you came in. It's all right. I like it.\"", "\"I hear what you hear. I like it when people have music on.\""), 7)),
            ("How do you stand it?", () => Head("\"It's cold, and it's quiet, and they don't come close. That's what I asked for. The first three houses had people in them.\"", 8)), ("What happened to you, before?", () => { Head("\"No.\" It's very loud. \"No, don't. Please don't, I can't stop it when \"", 4); Fright(14, "past"); }), ("Have you met SCP-682?", () => { Head("\"Why would you think of THAT, now I can see it, now I can see what it \"", 4); Fright(20, "682"); }), ("Take care.", () => Head("\"You go home now. You've been in here long enough. You'll be seeing legs.\"", 6)),
        };
        A.Ui.ShowDialog("SCP-182", _metN == 1 ? "His mouth doesn't move. \"Hello. Don't shout. You weren't going to, but you were going to think it.\"" : _head > Onset ? "\"You should go. There isn't anything on the wall. I can see it too, and there isn't.\"" : "\"You again. Your feet hurt.\"", o.Select(x => x.t).ToArray(), i => { if (i >= 0 && i < o.Count) o[i].a(); });
    }

    /// <summary>What somebody else near by is seeing or hearing just now. Those you can see for yourself aren't worth telling.</summary>
    bool Tell(bool asked)
    {
        var me = Player.GlobalPosition; var eye = Player.Camera.GlobalPosition; string Way(Vector3 at) { var d = at - me; float a = Mathf.RadToDeg(Player.Camera.GlobalBasis.Z.SignedAngleTo(new Vector3(-d.X, 0, -d.Z), Vector3.Up)); return Mathf.Abs(a) < 45 ? "in front of you" : Mathf.Abs(a) > 135 ? "behind you" : a > 0 ? "on your left" : "on your right"; }
        // the ones that can't speak first: he can do it for them
        var far = AnnexVoid.Monsters(A).Where(m => m.Visible && !AnnexVoid.Holds(m)).Select(m => (n: m, k: m switch { Npc173 => "173", Npc096 => "096", Npc049 => "049", Npc106 => "106", Npc939 => "939", Npc966 => "966", _ => "" }))
            .Concat(NpcHuman.AnnexThreats.Where(t => t.IsActive && t.Label != "").Select(t => (n: t.Node, k: t.Label))).Where(x => GodotObject.IsInstanceValid(x.n) && x.n.GlobalPosition.DistanceTo(me) < Range).OrderBy(x => x.n.GlobalPosition.DistanceSquaredTo(me)).ToList();
        if (far.Count > 0 && (asked || Rng.Next(3) > 0)) { var (n, k) = far[Rng.Next(Math.Min(2, far.Count))]; float d = n.GlobalPosition.DistanceTo(me); var f = -n.GlobalBasis.Z; bool toward = f.Dot(n.GlobalPosition.DirectionTo(me)) > 0.7f; Head($"\"{(d < 12 ? "Close" : "There")}, {Way(n.GlobalPosition)}. {Voice(k)}{(toward && d < 16 ? " It's turned your way." : "")}\"", 7); return true; }
        var who = NpcHuman.All.Where(h => h != _him && GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && h.Autonomous && !h.InParty && h.GlobalPosition.DistanceTo(me) < Range && !AnnexWorld.Clear(A, eye, h.GlobalPosition + Vector3.Up * 0.5f)).OrderBy(h => h.GlobalPosition.DistanceSquaredTo(me)).FirstOrDefault(); if (who == null) return false; string w = who.Role switch { HumanRole.Guard => "a guard", HumanRole.Scientist => "one of the doctors", HumanRole.ClassD => "one in orange", _ => "somebody" };
        Head($"\"There's {w}, {Way(who.GlobalPosition)}. {(who.KnockedOut > 0 ? "Dark in there. Not dead." : who.FightsPlayer ? "Looking for you." : who.Fear > 45 ? "Running. Can't hear anything but breath." : who.Role == HumanRole.Guard ? Pick("Looking at a door. It's an ordinary door.", "Bored. Counting tiles.", "Can hear somebody walking. I think it's you.") : who.Role == HumanRole.ClassD ? Pick("Listening at a door.", "Hungry. Looking at a card that isn't his.") : Pick("Reading the same line again.", "Hiding under a desk, I think. I can see shoes."))}\"", 7); return true;
    }
    static string Voice(string k) => k switch
    {
        "173" => "It isn't looking at anything. It's waiting for you to stop.", "096" => "He's got his face in his hands. He would like, so much, not to be looked at.", "049" => "He's sorry for you. That's the worst part.", "106" => "He's in no hurry. He thinks it's funny.", "939" => "Doesn't see. It's got somebody's voice, and it's practising.", "966" => "They're waiting for you to be tired.",
        "131" => "They like you. They haven't got a word for it.", "079" => "It's bored.", "053" => "She's only little. Don't look at her.", "058" => "Words, words, words. It never stops.", "019" => "So many, and they all want the same thing.", "082" => "He's thinking about lunch. He thinks you'd be good company.", _ => Pick("It hasn't got words. It's hungry, or something near hungry.", "It'd like to say something. I don't think you'd like it.", "I don't want to be in there long. It's cold and it goes on."),
    };

    // ---------------------------------------------------------------- when he's frightened

    void Fright(float secs, string why)
    {
        if (!Up) return; if (_fright <= 0) _startle = 0; _fright = Mathf.Max(_fright, secs); Fx("fright", secs); if (Log) GD.Print($"[182] fright {secs:0} ({why})");
    }
    public override void PlayFx(string fx, float[] a) { if (Me is not { } p) return; if (fx == "see") { if (Players.IsMe(a[0])) See(a[1], a[2] > 0); return; } if (fx != "fright") return; if (p.KillTimer >= 0 && Heard182(p.GlobalPosition)) { Sfx.Play2D(p, AnnexMesh.AssetPath("dread182.wav"), 0.9f); Say("You are more frightened than you have ever been, and you've no idea what of.", 6); for (int i = 0; i < 3; i++) See(0, true); } }
    static PlayerController? Me => Players.Local;
    /// <summary>Whether he can be heard there: in his room, or just outside its door (user 2026-12-29: he was heard all over the place). How far he hears is another matter (Range).</summary>
    bool Heard182(Vector3 at) { var l = L(at); return InsideLocal(l, 0.2f) || l.Y is > -2 and < 4 && new Vector2(l.X, l.Z).Length() < 5; }

    /// <summary>Everybody in range has it: they run, or hide, and those with guns use them on nothing.</summary>
    void Panic(float dt)
    {
        if ((_startle -= dt) > 0) return; _startle = Rnd(1.2f, 2.2f); foreach (var h in NpcHuman.All)
        {
            if (h == _him || !GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0 || h.Vanished || h.Role == HumanRole.None || h.Fearless || h.GlobalPosition.DistanceTo(HimAt) > Range) continue; var at = h.GlobalPosition; var no = new Vector3(Rnd(-1, 1), 0, Rnd(-1, 1)).Normalized();
            if (h.HasGun && Rng.Next(3) > 0) { h.StandDown(); h.Yaw = YawToward(at, at + no); h.ReachR = at + no * 2 + Vector3.Up * 0.3f; Shots(h, no); if (Rng.Next(5) == 0) SayNear(h, $"{h.DisplayName}: \"{Pick("Get it off the wall! Get it OFF!", "Contact! There! THERE!", "There's hundreds of them!")}\"", 3, 12); if (Log) GD.Print($"[182] {h.DisplayName} shoots at nothing"); }
            else { h.TestScare(at + no * 1.6f); if (Rng.Next(6) == 0) SayNear(h, $"{h.DisplayName} is screaming at an empty corner.", 3, 9); }
        }
    }
    void Shots(NpcHuman h, Vector3 dir)
    {
        var tw = A.CreateTween(); for (int i = 0; i < Rng.Next(2, 5); i++) { tw.TweenCallback(Callable.From(() => { if (!GodotObject.IsInstanceValid(h) || h.IsDead) return; Sfx.Play3D(h, "SFX\\General\\Gunshot.ogg", 25); Flash(h.GlobalPosition + dir * 0.6f + Vector3.Up * 0.35f); })); tw.TweenInterval(0.16f); } tw.TweenInterval(0.5f); tw.TweenCallback(Callable.From(() => { if (GodotObject.IsInstanceValid(h)) h.ReachR = null; }));
    }
    void Flash(Vector3 at) { var l = new OmniLight3D { LightColor = new Color(1, 0.8f, 0.45f), LightEnergy = 3, OmniRange = 5 }; A.AddChild(l); l.GlobalPosition = at; var t = A.CreateTween(); t.TweenInterval(0.06f); t.TweenCallback(Callable.From(l.QueueFree)); }

    // ---------------------------------------------------------------- things that aren't there (each player's own machine)

    sealed class Vision { public Node3D N = null!; public int Kind; public float Life, T, Speed; public Vector3 Dir, Up; }
    readonly List<Vision> _vis = new(); float _nextVis = 6;
    static readonly (string path, float scale, float up, float yaw)[] False = { ("GFX\\npcs\\173_2.b3d", 0, 0, Mathf.Pi), ("GFX\\npcs\\scp-049.b3d", 2.4f, 0, 0), ("GFX\\npcs\\scp096.b3d", 0.4f, 0, 0) };
    void Mine(Node3D n) { foreach (var g in n.FindChildren("*", "GeometryInstance3D", true, false).Append(n).OfType<GeometryInstance3D>()) { g.Layers = AnnexHeldView.ViewLayer; g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } }
    void See(float head, bool now)
    {
        if (_vis.Count > 26 || Annex.PhotoMode || Me is not { } me) return; var cam = me.Camera; var eye = cam.GlobalPosition; var sp = A.GetWorld3D().DirectSpaceState; float k = Mathf.Clamp((head - Onset) / 150, 0, 1); int kind = Rng.Next(10) switch { < 5 => 0, < 8 => k > 0.25f || now ? 1 : 0, _ => 2 };
        if (kind == 0)
        {
            // a scatter of spiders on whatever's in front of you
            var d = (-cam.GlobalBasis.Z + cam.GlobalBasis.X * Rnd(-0.7f, 0.7f) + cam.GlobalBasis.Y * Rnd(-0.35f, 0.4f)).Normalized(); if (sp.Cast(Ray.Q(eye, eye + d * 7, 1)) is not { Count: > 0 } hit) return;
            for (int i = 0; i < 5; i++) { var up = hit.Normal; var a = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var b = up.Cross(a); var n = AnnexModels.Make("spider182")!; Mine(n); A.AddChild(n); n.Scale = Vector3.One * Rnd(0.8f, 1.7f); var dir = (a * Rnd(-1, 1) + b * Rnd(-1, 1)).Normalized(); n.GlobalPosition = hit.Position + up * 0.004f + a * Rnd(-0.35f, 0.35f) + b * Rnd(-0.35f, 0.35f); _vis.Add(new Vision { N = n, Kind = 0, Life = Rnd(4, 9), Speed = Rnd(0.25f, 0.9f), Dir = dir, Up = up }); }
        }
        else if (kind == 1)
        {
            // something standing where you nearly weren't looking
            for (int t = 0; t < 8; t++)
            {
                var d = (-cam.GlobalBasis.Z).Rotated(Vector3.Up, Rnd(0.5f, 1.1f) * (Rng.Next(2) * 2 - 1)); d.Y = 0; d = d.Normalized(); var to = eye + d * Rnd(4, 11); if (sp.Cast(Ray.Q(eye, to + d * 0.6f, 1)) is { Count: > 0 } || sp.Cast(Ray.Q(to, to + Vector3.Down * 3, 1)) is not { Count: > 0 } fl || fl.Normal.Y < 0.9f) continue;
                var (p, sc, _, yaw) = False[Rng.Next(3)]; var o = ModelBuilder.Instantiate(GamePaths.Resolve(p)); if (o == null) return; var box = MeshBox(o); if (sc == 0) sc = 0.7f / Mathf.Max(box.Size.Z, 0.001f); var n = new Node3D(); n.AddChild(o); o.Scale = Vector3.One * sc; o.Rotation = new Vector3(0, yaw, 0); Mine(n); A.AddChild(n); n.GlobalPosition = fl.Position; var bb = MeshBox(n); if (ModelBuilder.GetData(GamePaths.Resolve(p)) is { } md && !p.Contains("173")) ModelAnimator.For(o, md)?.SetFrame(p.Contains("096") ? 936 : 269); o.Position = new Vector3(0, -bb.Position.Y, 0); n.Rotation = new Vector3(0, Mathf.DegToRad(YawToward(n.GlobalPosition, eye)), 0); _vis.Add(new Vision { N = n, Kind = 1, Life = Rnd(5, 10) }); if (Rng.Next(2) == 0) Sfx.Play2D(me, AnnexMesh.AssetPath("breath182.wav"), 0.6f); break;
            }
        }
        else
        {
            // a door where there's only wall
            for (int t = 0; t < 8; t++) { var d = (-cam.GlobalBasis.Z).Rotated(Vector3.Up, Rnd(-0.8f, 0.8f)); d.Y = 0; d = d.Normalized(); if (sp.Cast(Ray.Q(eye, eye + d * 9, 1)) is not { Count: > 0 } hit || Mathf.Abs(hit.Normal.Y) > 0.05f || hit.Position.DistanceTo(eye) < 2.2f) continue; var s = hit.Normal.Cross(Vector3.Up).Normalized(); if (new[] { -0.7f, 0.7f }.Any(q => sp.Cast(Ray.Q(hit.Position + s * q + hit.Normal * 0.4f + Vector3.Up * 0.5f, hit.Position + s * q - hit.Normal * 0.2f + Vector3.Up * 0.5f, 1)) is not { Count: > 0 } h2 || h2.Position.DistanceTo(hit.Position + s * q + Vector3.Up * 0.5f) > 0.12f)) continue; var n = AnnexModels.Make("falsedoor182")!; Mine(n); A.AddChild(n); n.GlobalPosition = new Vector3(hit.Position.X, AnnexWorld.Floor(A, hit.Position + hit.Normal * 0.3f), hit.Position.Z) + hit.Normal * 0.05f; n.Rotation = new Vector3(0, Mathf.Atan2(-hit.Normal.X, -hit.Normal.Z), 0); _vis.Add(new Vision { N = n, Kind = 2, Life = Rnd(9, 16) }); break; }
        }
        if (Log) GD.Print($"[182] vision {kind}, {_vis.Count} about, head {_head:0}");
    }
    void Visions(float dt)
    {
        if (_vis.Count == 0 || Me is not { } me) return; var eye = me.Camera.GlobalPosition; for (int i = _vis.Count - 1; i >= 0; i--)
        {
            var v = _vis[i]; if (!GodotObject.IsInstanceValid(v.N)) { _vis.RemoveAt(i); continue; } v.T += dt; if (v.Kind == 0) { v.N.GlobalPosition += v.Dir * v.Speed * dt * (Mathf.Sin(v.T * 5 + i) > -0.3f ? 1 : 0); if (v.T % 1.1f < dt) v.Dir = v.Dir.Rotated(v.Up, Rnd(-0.9f, 0.9f)); v.N.GlobalBasis = Basis.LookingAt(v.Dir, v.Up).Scaled(Vector3.One * v.N.Scale.X); }
            // gone as soon as you're sure of it: walked up to, or looked at for long enough
            bool gone = v.T > v.Life || me.KillTimer < 0; if (v.Kind > 0) { var d = v.N.GlobalPosition + Vector3.Up - eye; float l = d.Length(); if (l < 2.0f) gone = true; if (v.Kind == 1 && (-me.Camera.GlobalBasis.Z).Dot(d / l) > 0.96f) v.Life -= dt * 7; } if (gone) { v.N.QueueFree(); _vis.RemoveAt(i); }
        }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || Player.KillTimer < 0) return; float d = Player.GlobalPosition.DistanceTo(HimAt); bool near = Heard182(Player.GlobalPosition), on = near && Up && _asleep <= 0; float was = _head;
        _head = on ? Mathf.Min(_head + dt * (d < Sure ? 1.25f : 1), 420) : Mathf.Max(0, _head - dt * 0.8f); if (was < Onset && _head >= Onset) { Say("There's something small on the wall. There are several.", 6); }
        if (_fright > 0 && near) { Player.CameraShake = Mathf.Max(Player.CameraShake, 1.6f); Player.Sanity = Mathf.Max(Player.Sanity - dt * 22, -600); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 120); }
        if (_head > Onset || _fright > 0 && near) { if ((_nextVis -= dt) <= 0) { _nextVis = _fright > 0 ? Rnd(0.8f, 2) : Mathf.Lerp(17, 5, Mathf.Clamp((_head - Onset) / 200, 0, 1)) * Rnd(0.6f, 1.4f); Fx("see", Player.Slot, _head, _fright > 0 ? 1 : 0); if (on && _fright <= 0 && Rng.Next(5) == 0) Head(Pick("\"That one isn't real. I think it's mine.\"", "\"Don't look at the corner.\"", "\"I'm sorry. It's what I've got in here.\""), 5); } }
        if (!on || _fright > 0 || A.Ui.DialogOpen) return; if ((_say -= dt) > 0) return; _say = Rnd(18, 34); if (_told <= 0) { _told = 1; Head("\"Hello. I'm in the little house. You needn't come any closer. I'll tell you if there's something.\"", 8); return; } if (!Tell(false) && Rng.Next(3) == 0) Head(Pick("\"It's cold where you are too.\"", "\"You've stopped. Is that for me?\"", "\"Nobody else about. It's nice.\""), 5);
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; Look(dt); if (Annex.PhotoMode || !Up) return; if (_fright > 0) { _fright -= dt; Panic(dt); }
        if (_asleep > 0) { _asleep -= dt; if (_dream > 0 && (_dream -= dt) <= 0) Fright(12, "dream"); if (_asleep <= 0) { _nap = Rnd(320, 520); if (Log) GD.Print("[182] wakes"); } }
        else if (_fright <= 0 && (_nap -= dt) <= 0) { _asleep = Rnd(60, 90); _dream = Rnd(25, 45); if (Log) GD.Print("[182] sleeps"); if (Heard182(Player.GlobalPosition)) Head("\"I'm so tired. You ought to go, before I \"", 5); }
    }
    public override void JoinerTick(float dt) => Look(dt);
    void Look(float dt)
    {
        _t += dt; Visions(dt); _hw?.Hear(this, dt); _drop = Mathf.MoveToward(_drop, _asleep > 0 ? 1 : 0, dt * 0.4f); if (_tape <= 0) return; if (_reels != null) foreach (var s in new[] { "ReelL", "ReelR" }) if (_reels.FindChild(s, true, false) is Node3D r) r.RotateY(dt * 1.7f);
        if ((_tapeT -= dt) > 0) return; if (_tape > Tape.Length) { _tape = 0; Sound("SFX\\General\\LightSwitch.ogg", new Vector3(Width / 2 - 0.42f, 0.9f, 6.4f), 5, 0.7f); return; } SayNear(W(new Vector3(Width / 2 - 0.42f, 0.9f, 6.4f)), Tape[_tape - 1], 6.5f, 6); _tapeT = 7; _tape++;
    }
    /// <summary>The tape stops where the card says it has to: before the end.</summary>
    static readonly string[] Tape = { "RECORDER: \"Incident 182-7. Night shift. Four of us in the hut and one asleep.\"", "RECORDER: \"He's dreaming, I think. The lamp's gone funny. No. No, the lamp's all right.\"", "RECORDER: (Somebody laughs.) \"Look at that. Look at the size of it. Is that... are you getting that too?\"", "RECORDER: \"Everybody sit down. It's him. It's only him. Put that DOWN, Arlo, there's nobody at the door \"", "RECORDER: \"Can someone go and wake him up? Can someone please go and \"", "The tape has been cut there. Somebody has written on the box: THREE DAYS TO GET EVERYBODY CALM. ALL WELL NOW. DON'T PLAY THE REST." };
    void Play() { if (_tape > 0) { _tape = 0; Say("You stop the tape.", 3); return; } _tape = 1; _tapeT = 0.4f; Sound("SFX\\General\\LightSwitch.ogg", new Vector3(Width / 2 - 0.42f, 0.9f, 6.4f), 5, 0.7f); }

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("182")] = Live.Of(_asleep, _nap, _dream, _fright, _metN, _told); into[Live.Key("182") + ".him"] = Live.Person(_him); }
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "182", 6, out var s)) return; _asleep = s.F(0); _nap = s.F(1); _dream = s.F(2); _fright = s.F(3); _metN = s.I(4); _told = s.F(5); }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { if (Live.Back(this, from, ".him", ref _him, items) && _him != null && !_him.IsDead) Settle(); }
    public override string Describe() => $"him {(_him == null ? "-" : $"{L(_him.GlobalPosition):0.00}")} head {_head:0} seen {_vis.Count} ({string.Join(",", _vis.GroupBy(v => v.Kind).Select(g => $"{g.Key}x{g.Count()}"))}) asleep {_asleep:0} nap {_nap:0} dream {_dream:0} fright {_fright:0} tape {_tape} sanity {Player.Sanity:0} dist {Player.GlobalPosition.DistanceTo(HimAt):0.0} | {Messages.Text}";

    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 182 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, arg is "talk" ? 18.6f : 9)), Mathf.DegToRad(RootYawDeg + 180));
        if (_tst == 1 && arg != "fright" && arg != "sleep") foreach (var g in NpcHuman.All.Where(h => h != _him && h.Role == HumanRole.Guard).ToList()) g.Vanish();   // (or they shoot a Class-D in here)
        switch (arg)
        {
            case "see": _head = Mathf.Max(_head, 330); _nextVis = Mathf.Min(_nextVis, 1.5f); if (_tst % 3 == 0) P(Describe()); break;
            // (9 m from his door, then 3 m, then inside: who hears him?)
            case "away": { float z = _tst < 10 ? -9 : _tst < 20 ? -3 : 9; if (_tst is 1 or 10 or 20) { Player.Teleport(W(new Vector3(0, 0.7f, z)), 0); _told = 1; _fright = 0; Say("-", 1); } if (_tst is 3 or 12 or 22) Fright(3, "test"); if (_tst is 5 or 14 or 24) P($"at {z}: heard {Heard182(Player.GlobalPosition)} | {Messages.Text}"); break; }
            case "fright": if (_tst == 4) Fright(20, "test"); if (_tst % 4 == 0) P(Describe()); break;
            case "sleep": if (_tst == 2) { _nap = 0; } if (_tst == 4) _dream = 1; if (_tst % 5 == 0) P(Describe()); break;
            case "tell": if (_tst == 2) { AnnexVoid.TestMonster(A, Player, W(new Vector3(0, 0.7f, -6))); } if (_tst > 2) { bool b = Tell(true); if (_tst < 12) P($"{b} {Messages.Text}"); } break;
            case "tape": if (_tst == 2) { Player.Teleport(W(new Vector3(3, 0.7f, 6)), 0); Play(); } if (_tst % 6 == 0) P(Describe()); break;
            case "long": if (_tst == 2) _head = 146; if (_tst == 30) Player.Teleport(W(new Vector3(0, 0.7f, -40)), 0); if (_tst % 6 == 0) P(Describe()); break;
            default: if (_tst == 2) Talk(); if (_tst % 6 == 0) P(Describe()); break;
        }
    }

    const string DocText = "Item #: SCP-182\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-182 lives in a small house of his own, away from other people, as he has asked to. The guard post is to be no less than thirty metres from it where the building allows. No more than five guards at a time, and none of them for longer than six months. They're to be examined every week. Anybody who reports seeing something that others don't is to be moved at once, however small it is.\n\nDescription: SCP-182 is a man of about forty-five. He is deaf, and he can't speak; there's a great deal of old scarring to the head, neck and hands. He can hear and see through anybody within about ten metres, and often through people up to thirty metres away. He can speak to them in the same way. They describe it as somebody else's thought in their own voice.\n\nIt works with some of the others we hold. He has given us the only interviews we have with several SCPs that have no mouth.\n\nIt isn't free. After some minutes, or in some people some weeks, those near him begin to see things: spiders, movement, people they know. They stop when he's far enough away. SCP-182 sees them as well. He believes they're his.\n\nWhen he's badly frightened, or has a nightmare, everybody in range has it with him.\n\nHe's polite. He has never tried to leave.";
    const string Talk3 = "INTERVIEW 182-3 (extract)\nDr. Venn writes the questions down. SCP-182's answers are as Dr. Venn heard them.\n\nDR. VENN: What's it like?\nSCP-182: Do you know when you're on a bus, and somebody behind you is reading their paper out loud? It's a very full bus.\nDR. VENN: We'd like you to sit with one or two of the others here.\nSCP-182: The little ones with the wheels were nice. I don't mind those.\nDR. VENN: And the rest?\nSCP-182: One of them doesn't think anything. It just waits. I had to come out again. I'd forgotten how to do anything else.\nDR. VENN: Is there anybody you won't sit with?\nSCP-182: (He's looking at Dr. Venn's file, which is shut.) You've got two pages in there about it. Don't open it. Please. You're thinking about it.\n\n[The interview was stopped here. Dr. Venn and three others were found under the table some time later. All of them were well. None of them would say what they'd seen, but they all pointed to the same corner.]";
}
