using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-177 "Checkmate" (Unknown author, rewritten by Anonymous). User-approved card 2026-12-22. An ivory chessboard in Dr. Calib's
/// room whose black men move by themselves. You're White (ChessUi). It starts weak and is a little stronger after each game you
/// finish; each win opens the next drawer of his chest, each better than the last. When it wins, the black men dance and the white
/// ones fall over. A white piece can be moved wrongly while Black thinks: now and then it works, mostly the board comes at your
/// head. Dr. Calib plays it when nobody else does, and others who come by have a few moves. The site's clock runs on meanwhile.
/// </summary>
public sealed class Scp177 : AnnexModule
{
    public override string Number => "177";
    public override string Title => "Checkmate";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 6.6f;
    public override float Depth => 7.4f;
    public override int EntranceKey => 4;   // the article: moved only by Dr. Calib or a Level 4 administrator, kept in a Level-4 locker

    const float H = 2.9f, Seated = 0.56f;
    static readonly Vector3 T = new(-0.5f, 0, 4.1f), Top = T + new Vector3(0, 0.7435f, 0), White = T + new Vector3(0, 0, -0.78f), Aside = T + new Vector3(1.25f, 0, 0.1f), Chest = new(2.95f, 0, 4.9f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.05f, 0.0f, 3.15f), Top + new Vector3(0, 0.03f, 0));
    public override float? PhotoFov => 40;

    int _games, _wins, _taken, _caught; bool _busy; PlayerController? _who;
    NpcHuman _doc = null!; bool _aside; float _t;

    // ---------------------------------------------------------------- the room

    public override void Build()
    {
        float hw = Width / 2; var paper = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.74f, 0.64f)); Shell(AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.5f, 0.42f)), paper, AnnexKit.Mat("ceiling.jpg"), H);
        foreach (var (x, z, e) in new[] { (-0.5f, 4.1f, 1.7f), (1.6f, 1.7f, 1.1f), (1.4f, 6.3f, 0.9f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.89f, 0.72f), e, 6.5f);
        Model("rug002", T + new Vector3(0, 0, -0.2f), 0); Model("table177", T, 0, true); Model("chair177", White, 180); Model("chair177", T + new Vector3(0, 0, 0.8f), 0, true); Model("clock177", Top + new Vector3(0.33f, 0, 0.12f), -58);
        _board = Model("board177", Top, 0); Men();
        ClickBox(Top + new Vector3(0, 0.06f, 0), new Vector3(0.24f, 0.09f, 0.24f), 2.2f, Offer, () => _thrown <= 0);
        // his desk, the locker the board is meant to be in, the shelves
        Model("desk", new Vector3(hw - 0.55f, 0, 1.75f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.75f), -84, 1f, true);
        Turn(Doc("Document SCP-177", DocText, new Vector3(hw - 0.6f, 0.79f, 1.95f)), -84); Turn(Doc("Dr. Calib's Scorebook", Scores, new Vector3(hw - 0.6f, 0.79f, 1.45f)), -98);
        Model("locker177", new Vector3(-hw + 0.004f, 0, 1.3f), -90); Kit.Collider(new Vector3(-hw + 0.24f, 0.5f, 1.3f), new Vector3(0.48f, 1f, 0.64f));
        Model("bookshelf114", new Vector3(-hw + 0.004f, 0, 3.0f), -90); Kit.Collider(new Vector3(-hw + 0.17f, 1f, 3.0f), new Vector3(0.34f, 2f, 1f));
        WallMount(Model("trophies177", new Vector3(-0.5f, 1.35f, Depth - 0.004f), 0), "177 trophies"); WallMount(Model("chart177", new Vector3(-hw + 0.004f, 1.6f, 4.9f), -90), "177 chart");
        Model("andersenn177", new Vector3(1.75f, 0, Depth - 0.36f), 0, true); WallMount(Kit.Plate("ANDERSENN\n(IT TRIED AN L-SHAPED QUEEN)", new Vector3(1.75f, 1.95f, Depth - 0.014f), 180, 0.62f, AnnexPlates.Style.Steel), "177 andersenn");
        WallMount(Kit.Plate("NO CHEATING.\nDO I EVEN NEED TO SAY WHY?", new Vector3(hw - 0.014f, 1.75f, 3.45f), -90, 0.85f, AnnexPlates.Style.Danger), "177 no cheating");
        _chest = Model("drawers177", new Vector3(hw - 0.21f, 0, Chest.Z), 90, true); for (int i = 0; i < 6; i++) { int k = i; _drawer[i] = (Node3D)_chest.FindChild("D" + i, true, false); ClickBox(new Vector3(hw - 0.42f, 1.0445f - i * 0.175f, Chest.Z), new Vector3(0.16f, 0.085f, 0.2f), 2f, () => Take(k)); }
        // Dr. Calib, in White's chair
        _doc = Human(NpcHuman.Kind.ClassD, White, 180, "Dr. Calib"); _doc.Reskin("m_s_16.jpg"); if (Annex.PhotoMode) _doc.Visible = false; Sit(); _doc.CustomTalk = Talk; NpcHuman.StationPlanners["177"] = Plan;
    }

    static readonly (string name, string temp)[] Prize = { ("First Aid Kit", "firstaid"), ("18V Battery", "18vbat"), ("Night Vision Goggles", "nvgoggles"), ("Heavy Ballistic Vest", "finevest"), ("Level 5 Key Card", "key5"), ("SCP-500-01", "scp500") };
    Node3D _chest = null!; readonly Node3D[] _drawer = new Node3D[6];
    void Take(int k)
    {
        if (k >= _wins) { Say(k == _wins ? "Locked. The little brass plate has a tally scratched on it, one more than you've won." : "Locked. There's no keyhole.", 4); return; }
        if ((_taken >> k & 1) != 0) { Say("Empty, down to the green cloth.", 3); return; }
        if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }
        _taken |= 1 << k; Inv.PickItem(Item(Prize[k].name, Prize[k].temp, PlayerLocal + Vector3.Up * 0.3f));
    }

    // ---------------------------------------------------------------- the men on the board

    Node3D _board = null!; float _thrown; Vector3 _flyTo;
    /// <summary>The 32 men, always the same nodes (a joined player's machine has the same): type, side, where each is going.</summary>
    readonly Node3D[] _man = new Node3D[32]; readonly Node3D[] _queen = new Node3D[32], _own = new Node3D[32]; readonly int[] _type = new int[32]; readonly Vector3[] _to = new Vector3[32]; readonly int[] _on = new int[64];
    ChessBoard _pos = ChessBoard.Start(); float _dance; int _danced; int _lostW, _lostB;
    static readonly int[] Back = { 4, 2, 3, 5, 6, 3, 2, 4 };
    void Men()
    {
        for (int i = 0; i < 32; i++)
        {
            bool w = i < 16; int t = i % 16 < 8 ? Back[i % 8] : 1; _type[i] = w ? t : -t; var n = new Node3D { Name = "Man" + i }; _board.AddChild(n); _man[i] = n; _own[i] = AnnexModels20.Piece(n, t, w); if (w) _own[i].RotationDegrees = new Vector3(0, 180, 0);
            if (t == 1) { _queen[i] = AnnexModels20.Piece(n, 5, w); _queen[i].Visible = false; }
        }
        Lay(ChessBoard.Start(), true);
    }
    /// <summary>The men set out as a position has them; the rest stand in rows beside the board.</summary>
    void Lay(ChessBoard b, bool now)
    {
        _pos = b.Clone(); Array.Fill(_on, -1); _lostW = _lostB = 0; var used = new bool[32]; for (int i = 0; i < 32; i++) if (_queen[i] != null) { _queen[i].Visible = false; _own[i].Visible = true; }
        void Put(int i, int s) { used[i] = true; _on[s] = i; _to[i] = AnnexModels20.Square(s); }
        // whoever stands on the right square already stays there
        for (int s = 0; s < 64; s++) if (b.Sq[s] != 0) for (int i = 0; i < 32; i++) if (!used[i] && _type[i] == b.Sq[s] && (_to[i] - AnnexModels20.Square(s)).Length() < 0.001f) { Put(i, s); break; }
        for (int s = 0; s < 64; s++) if (b.Sq[s] != 0 && _on[s] < 0)
            {
                int i = Array.FindIndex(_type, 0, 32, t => t == b.Sq[s]); while (i >= 0 && used[i]) i = i == 31 ? -1 : Array.FindIndex(_type, i + 1, t => t == b.Sq[s]);
                if (i < 0) for (int k = 0; k < 32 && i < 0; k++) if (!used[k] && _type[k] == Math.Sign(b.Sq[s])) { i = k; Crown(k); }   // a pawn that got there
                if (i >= 0) Put(i, s);
            }
        for (int i = 0; i < 32; i++) if (!used[i]) Off(i); if (now) for (int i = 0; i < 32; i++) { _man[i].Position = _to[i]; _man[i].Rotation = default; }
    }
    void Crown(int i) { if (_queen[i] == null) return; _queen[i].Visible = true; _own[i].Visible = false; }
    void Off(int i) { bool w = _type[i] > 0; int n = w ? _lostW++ : _lostB++; _to[i] = new Vector3((w ? -1 : 1) * (0.222f + n / 8 * 0.028f), 0.0015f, (n % 8 - 3.5f) * 0.034f); }
    void Move(ChessBoard.Move m)
    {
        int i = _on[m.From], hit = _on[m.To]; if (i < 0) { _pos.Play(m); Lay(_pos, false); return; } bool pawn = Math.Abs(_pos.Sq[m.From]) == ChessBoard.P, castle = Math.Abs(_pos.Sq[m.From]) == ChessBoard.K && Math.Abs(m.To - m.From) == 2;
        if (pawn && hit < 0 && (m.To & 7) != (m.From & 7)) { int s = (m.From & ~7) + (m.To & 7); hit = _on[s]; _on[s] = -1; }
        if (hit >= 0) Off(hit); _on[m.To] = i; _on[m.From] = -1; _to[i] = AnnexModels20.Square(m.To); if (m.Promo != 0) Crown(i);
        if (castle) { int a = m.To > m.From ? m.From + 3 : m.From - 4, z = m.To > m.From ? m.From + 1 : m.From - 1; if (_on[a] is >= 0 and var r) { _to[r] = AnnexModels20.Square(z); _on[z] = r; _on[a] = -1; } }
        _pos.Play(m); Sound(AnnexMesh.AssetPath(hit >= 0 ? "chesscapture.wav" : $"chessmove{Rng.Next(3)}.wav"), Top, 6, 0.6f);
    }
    void Pieces(float dt)
    {
        if (_dance > 0)
        {
            // Black has won: White's men lie down, Black's hop on their squares, each a beat behind the next
            _dance -= dt; float t = 7 - _dance; for (int i = 0; i < 32; i++) { bool w = _type[i] > 0; float k = Mathf.Clamp(t * 2.2f - i * 0.07f, 0, 1) * Mathf.Clamp(_dance * 1.5f, 0, 1); if (w && _danced > 0 || _danced == 0) { _man[i].Rotation = new Vector3((w ? 1 : -1) * 1.52f * k, 0, 0); _man[i].Position = _to[i] + new Vector3(0, 0.008f * k, 0); } else { float h = Mathf.Abs(Mathf.Sin(t * 5.4f + (i % 8) * 0.5f)); _man[i].Position = _to[i] + new Vector3(Mathf.Sin(t * 2.7f + i) * 0.004f * k, h * 0.022f * k, 0); _man[i].Rotation = new Vector3(0, t * 3.2f * k * (i % 2 * 2 - 1), Mathf.Sin(t * 5.4f + i) * 0.16f * k); } }
            if (_danced > 0 && (int)(t * 3.44f) != (int)((t - dt) * 3.44f)) Sound(AnnexMesh.AssetPath($"chessmove{Rng.Next(3)}.wav"), Top, 7, 0.5f); if (_dance <= 0) Lay(ChessBoard.Start(), false); return;
        }
        for (int i = 0; i < 32; i++)
        {
            var p = _man[i].Position; var d = (_to[i] - p) with { Y = 0 }; float far = d.Length(); if (far < 0.0005f && Mathf.Abs(p.Y - _to[i].Y) < 0.0005f) { if (_man[i].Rotation != default) _man[i].Rotation = default; continue; }
            var q = p + d * Mathf.Min(1, 0.24f * dt / Mathf.Max(far, 0.0001f)); q.Y = Mathf.Lerp(p.Y, _to[i].Y + (far > 0.02f && Math.Abs(_type[i]) == 2 ? 0.05f : 0), Mathf.Min(1, dt * 9)); if (far < 0.002f && Mathf.Abs(q.Y - _to[i].Y) < 0.001f) q = _to[i]; _man[i].Position = q; _man[i].Rotation = _man[i].Rotation.MoveToward(default, dt * 4);
        }
    }

    // ---------------------------------------------------------------- a game with you

    void Offer()
    {
        if (_busy) { Say("Somebody is in the middle of a game.", 3); return; }
        string line = _games == 0 ? "Thirty-two ivory men, set out for a game. The white ones lift easily. The black ones might be part of the building." : _wins == 0 ? "The black pieces are back in their places. They look rested." : $"The board is set out again. You've won {_wins} of {_games}. It has been learning.";
        A.Ui.ShowDialog("SCP-177", line, new[] { "Sit down and open the game.", "Leave it." }, k => { if (k == 0) Begin(); });
    }
    void Begin()
    {
        if (_busy) return; _busy = true; _who = Player; _demo = null; _thinking = null; Lay(ChessBoard.Start(), false); if (Live.Here(_doc) && !_doc.IsDead) StandAside(); Player.Playable = false; int level = 10 + Mathf.Min(_games, ChessBoard.Levels177 - 1);
        if (AnnexUi.ForRemote("Chess", level, null, new Action<int>(r => Over(r == 99 ? null : r, null)))) return;
        A.Ui.Chess.Remark = null; A.Ui.Chess.Begin(level, r => Over(r, A.Ui.Chess.Position));
    }
    void Over(int? result, ChessBoard? end)
    {
        _busy = false; _who = null; Player.Playable = true; if (Log) GD.Print($"[177] game {_games + 1} over: {result?.ToString() ?? "left"}");
        if (result == null) { Lay(ChessBoard.Start(), false); Say("You get up. Behind you, one after another, the pieces go back to where they started.", 5); return; }
        if (result == ChessUi.Cheated) { Throw(); return; }
        _games++; if (end != null) Lay(end, true);
        if (result > 0)
        {
            _wins++; if (_wins <= 6) { Sound(AnnexMesh.AssetPath("drawer177.wav"), Chest + Vector3.Up, 9); Say("Checkmate. The black king tips his head, and they all walk home. Across the room, a drawer slides open.", 7); } else Say("Checkmate. The black pieces walk home without a word. There are no drawers left.", 6); Line(new[] { "Well, well. You've beaten it. It'll be thinking about that.", "Again? It'll be harder next time. It's always harder next time." }[Math.Min(_wins - 1, 1)]);
            Lay(ChessBoard.Start(), false);
        }
        else { _danced = result < 0 ? 1 : 0; _dance = 7; Say(result < 0 ? "Checkmate. The white pieces fall down. The black ones dance." : "A draw. All the pieces fall down, black and white, and lie there for a moment.", 6); if (result < 0) Line("It always does that. I try not to take it personally."); }
    }
    void Line(string s) { if (Live.Here(_doc) && !_doc.IsDead) { var d = _doc; A.GetTree().CreateTimer(3.5).Timeout += () => { if (Live.Here(d) && !d.IsDead) SayNear(d, $"Dr. Calib: \"{s}\"", 6); }; } }

    void Throw()
    {
        _caught++; var at = Player.Camera.GlobalPosition; Lay(ChessBoard.Start(), true); Fx("throw", at.X, at.Y, at.Z); Player.HurtBy(DeathKind.Default, W(Top)); Player.Injuries += 1.5f; Player.CameraShake = Mathf.Max(Player.CameraShake, 9); A.Ui.Vignette(new Color(0.7f, 0.05f, 0.02f), 0.8f); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 420);
        if (Player.Injuries >= 4.4f) { Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found beside SCP-177 with the imprint of a chessboard on his forehead. The board had set itself up again. White to move.\""); return; }
        Say("The black pieces are perfectly still. Then the whole board comes off the table and hits you in the face.", 7); Line("The sign is right there. The computer is right there.");
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "throw") return; _flyTo = L(new Vector3(a[0], a[1], a[2])); _thrown = 18; Sound(AnnexMesh.AssetPath("board177.wav"), _flyTo, 14);
    }
    /// <summary>The board in the air, then on the floor, then - nobody sees it go - back on the table.</summary>
    void Flight(float dt)
    {
        if (_thrown <= 0) return; _thrown -= dt; float t = 18 - _thrown; Vector3 rest = new(Mathf.Clamp(_flyTo.X + 0.5f, -Width / 2 + 0.5f, Width / 2 - 0.7f), 0.004f, Mathf.Clamp(_flyTo.Z - 0.4f, 0.8f, Depth - 0.6f));
        if (t < 0.22f) { _board.Position = Top.Lerp(_flyTo, t / 0.22f); _board.Rotation = new Vector3(t * 7, t * 3, 0); }
        else if (t < 0.8f) { float k = (t - 0.22f) / 0.58f; _board.Position = _flyTo.Lerp(rest, k) with { Y = Mathf.Lerp(_flyTo.Y, rest.Y, k * k) }; _board.Rotation = new Vector3(1.54f * (1 - k), 0.66f + k * 0.5f, 0); }
        else if (_thrown > 0.02f) { if (t < 0.9f) { _board.Position = rest; _board.Rotation = new Vector3(0, 1.16f, 0); } if (t > 6 && Players.All.All(p => p.GlobalPosition.DistanceTo(W(rest)) > 3 || (-p.Camera.GlobalBasis.Z).Dot((W(rest) - p.Camera.GlobalPosition).Normalized()) < 0.4f)) _thrown = 0.02f; }
        if (_thrown <= 0.02f) { _thrown = 0; _board.Position = Top; _board.Rotation = default; Sound(AnnexMesh.AssetPath("chessmove1.wav"), Top, 6); }
    }

    // ---------------------------------------------------------------- Dr. Calib, and whoever else comes to play

    void Sit() { _aside = false; _doc.State = 99; _doc.SetFrame(0); _doc.Yaw = RootYawDeg + 180; var seat = W(White + new Vector3(0, Seated, 0.02f)); _doc.PoseHook = n => { if (!n.IsDead) Scp056.SitChair(n, seat, 0.28f); }; }
    void StandAside() { if (_aside) return; _aside = true; _doc.PoseHook = null; _doc.WarpTo(W(Aside)); _doc.State = 99; _doc.Yaw = YawToward(W(Aside), W(T)); _doc.SetFrame(0); }
    void Talk()
    {
        string[] about = { "It lost every game for the first thirteen. Now it beats champions, and I've been in this chair since Tuesday.", "It beat me in a hundred and fifty-four moves. Best damn game I ever played." };
        A.Ui.ShowDialog("Dr. Calib", _games == 0 ? "Shh. No, never mind, it can't hear. I think. Do you play?" : _wins > 0 ? "You again. It's been waiting, you know." : "It'll let you have another go. It lets everybody have another go.", new[] { "Can I have your chair?", "What is it?", "What happened to the computer?", "Goodbye." }, k =>
        {
            if (k == 0) Offer();
            else if (k == 1) A.Ui.ShowDialog("Dr. Calib", about[Rng.Next(2)], new[] { "..." }, null);
            else if (k == 2) A.Ui.ShowDialog("Dr. Calib", "Andersenn. My own design. Turn sixty-three, it moved its queen like a knight, to see what would happen. That's what happened.", new[] { "I'll play fair, then." }, null);
        });
    }

    ChessBoard? _demo; Task<ChessBoard.Move?>? _thinking; float _next; NpcHuman? _guest;
    /// <summary>A game nobody's watching closely: White's hand is Dr. Calib's (or a visitor's), Black moves itself. Cheap levels, and only with a player near.</summary>
    void Demo(float dt)
    {
        bool hand = _guest != null || Live.Here(_doc) && !_doc.IsDead && !_aside; if (_busy || _thrown > 0 || _dance > 0 || !hand || Players.NearestDistance(W(T)) > 14) return;
        if (_demo == null) { _demo = ChessBoard.Start(); Lay(_demo, false); _next = 3; }
        if ((_next -= dt) > 0) return; if (_thinking == null) { var b = _demo.Clone(); int lv = _demo.WhiteToMove ? 14 : 13 + Math.Min(2, _games); var g = new Random(Rng.Next()); _thinking = Task.Run(() => b.Think(lv, g)); return; }
        if (!_thinking.IsCompleted) return; var mv = _thinking.Result; _thinking = null; if (mv is not { } m) { _demo = null; return; }
        if (_demo.WhiteToMove && !_aside) _reach = 0.9f; Move(m); _demo.Play(m); _next = _demo.WhiteToMove ? Rnd(3, 8) : Rnd(1.2f, 3);
        var o = _demo.Outcome(); if (o == ChessBoard.Result.None && _demo.Fullmove < 70) return; _demo = null; _next = 9; _danced = o == ChessBoard.Result.BlackMates ? 1 : 0; if (o is ChessBoard.Result.BlackMates or not ChessBoard.Result.WhiteMates) _dance = 7; else Lay(ChessBoard.Start(), false);
    }
    float _reach;

    NpcHuman.StationJob? Plan(NpcHuman h)
    {
        if (!GodotObject.IsInstanceValid(Root) || _busy || _guest != null || _thrown > 0 || Entrance is { Open: false } && h.DoorLevel < 4 || Rng.Next(3) != 0) return null; var door = W(default); if (h.GlobalPosition.DistanceTo(door) > 10 || Mathf.Abs(h.GlobalPosition.Y - door.Y) > 2.5f || Live.Here(_doc) && !_doc.IsDead && h.Role == HumanRole.Guard) return null;
        Vector3 F(Vector3 l) => W(l) with { Y = h.GlobalPosition.Y }; float until = 0; var job = new NpcHuman.StationJob { Name = "177", End = (_, _) => _guest = null };
        job.Step(F(new Vector3(0, 0, 1.3f)), 0, null); job.Step(F(T + new Vector3(-0.95f, 0, 0)), 10, n => { if (until == 0) { until = _t + Rnd(25, 45); _guest = n; SayNear(n, $"{n.DisplayName}: \"{(Live.Here(_doc) && !_doc.IsDead ? "Knight. No, the other knight." : "Just a quick one.")}\"", 5); } return _t > until || _busy; }, F(T)); return job;
    }

    // ---------------------------------------------------------------- ticks and saves

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Flight(dt); Pieces(dt); Demo(dt); Drawers(dt);
        if (_busy && (_who == null || !GodotObject.IsInstanceValid(_who) || _who.KillTimer < 0)) { _busy = false; if (_who is { IsLocal: true }) A.Ui.Chess.Abandon(); _who = null; }
        if (!Live.Here(_doc) || _doc.IsDead) return; if (_aside) { if (!_busy && Players.NearestDistance(W(T)) > 5) Sit(); else if (!_busy) _doc.Yaw = YawToward(_doc.GlobalPosition, Player.GlobalPosition); }
        _reach = Mathf.Max(0, _reach - dt); _doc.ReachR = !_aside && _reach > 0 ? W(Top + new Vector3(0, 0.07f, -0.08f)) : null;
    }
    void Drawers(float dt) { for (int i = 0; i < 6; i++) if (_drawer[i] != null) { var p = _drawer[i].Position; float z = Mathf.MoveToward(p.Z, i < _wins ? -0.24f : 0, dt * 0.5f); if (z != p.Z) _drawer[i].Position = p with { Z = z }; } }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("177")] = Live.Of(_games, _wins, _taken, _caught);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "177", 4, out var s)) return; _games = s.I(0); _wins = s.I(1); _taken = s.I(2); _caught = s.I(3); for (int i = 0; i < 6 && i < _wins; i++) _drawer[i].Position = _drawer[i].Position with { Z = -0.24f }; }
    public override string Describe() => $"games {_games} wins {_wins} taken {_taken} caught {_caught} busy {_busy} aside {_aside} demo {(_demo == null ? "-" : "move " + _demo.Fullmove)} guest {_guest?.DisplayName ?? "-"} thrown {_thrown:0.0} dance {_dance:0.0} board {_board.Position:0.00} inj {Player.Injuries:0.00}";

    int _tst; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 177 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = -20; } if (_tst == 1) Go(White + new Vector3(-0.7f, 0, -0.5f));
        switch (arg)
        {
            case "demo": if (_tst % 4 == 0) P(Describe()); break;
            case "win": case "lose": case "draw": if (_tst == 3) { _busy = true; Over(arg == "win" ? 1 : arg == "lose" ? -1 : 0, ChessBoard.FromFen("6k1/5ppp/8/3Q4/8/8/5PPP/R5K1 b - - 0 1")); } if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); if (_tst == 10 && arg == "win") { Take(0); P("took: " + Messages.Text); } break;
            case "cheat": if (_tst == 3) { _busy = true; Over(ChessUi.Cheated, null); } if (_tst % 3 == 0) P(Describe() + " | " + Messages.Text); break;
            case "play": if (_tst == 3) { _games = 4; Begin(); A.Ui.Chess.TestMove("e2e4"); } if (_tst == 12) A.Ui.Chess.TestFinish(); if (_tst % 3 == 0) P(Describe() + " open " + A.Ui.Chess.Open); break;
            case "misplace": if (_tst == 1) { var b = ChessBoard.Start(); foreach (var m in b.Legal()) if (m.ToString() == "e2e4") { b.Play(m); break; } P($"queen d1 to f7 {b.Misplace(3, 53)}, onto own pawn {b.Misplace(0, 8)}, rook onto the king {b.Misplace(0, 60)}; black replies {b.Think(15, new Random(1))}"); } break;
            case "levels": if (_tst == 1) for (int a = 0; a + 3 < ChessBoard.Levels177 - 2; a += 2) { int s = 0; for (int g = 0; g < 6; g++) { var b = ChessBoard.Start(); var r = new Random(g); while (b.Outcome() == ChessBoard.Result.None && b.Fullmove < 80) { bool strong = b.WhiteToMove == (g % 2 == 0); if (b.Think(10 + (strong ? a + 3 : a), r) is not { } m) break; b.Play(m); } var o = b.Outcome(); s += o == ChessBoard.Result.WhiteMates ? (g % 2 == 0 ? 1 : -1) : o == ChessBoard.Result.BlackMates ? (g % 2 == 0 ? -1 : 1) : 0; } P($"level {a + 3} against {a}: {s:+0;-0;0} of 6"); } break;
            default: if (_tst == 1) Offer(); break;
        }
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-177\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-177 is kept in a Level-4 storage locker in Dr. Calib's room. Only Dr. Calib or a Level 4 administrator may have it moved. The ordinary rules of chess apply at all times. **Anyone who tries to cheat is to be taken out of the room, for their own sake.**\n\nDescription: SCP-177 is a chess set carved from elephant ivory, on a board 40 cm square. The white pieces can be picked up like any others. The black pieces cannot be moved by any force we have tried; the last attempt broke the machine.\n\nOnce White makes a legal opening move, Black answers by itself, and plays to the end by the usual rules. Captured pieces walk off the board. If White wins, the black pieces go back to their places. If Black wins, the white pieces fall down and the black ones dance. A draw knocks everybody over.\n\nIt lost its first thirteen games to a member of D-class. It has not lost many since. **It learns from every game.**\n\n— original article: Unknown author, rewritten by Anonymous (CC BY-SA 3.0)";
    const string Scores = "GAMES AGAINST SCP-177 (my own hand, C.)\n\n001   D-177-01. Lost in 60 moves. (It lost, I mean.)\n014   D-177-01 again. She resigned at 50. Its first win.\n051   A former national champion. He got up and said it was broken, and too damn slow.\n167   Me. Mated at 154. The best game I ever played. Asked for a rematch.\n200   A famous computer. It lost, narrowly. It has been noticeably better ever since.\n406   Me. I won in ELEVEN. It must have cheated. The film says it didn't.\n975   Andersenn. See the corner.\n\nNew rule after 975. Do I need to write down what it would do to a person?\n\nP.S. The chest of drawers came with it from the shop. Nobody has the keys. They open when it loses to somebody new.";
}
