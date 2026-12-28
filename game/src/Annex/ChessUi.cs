using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// The chessboard you play SCP-007 on: you have White, he has Black. Click a piece and then a
/// square (legal squares are marked; pawns promote to a queen). He thinks on a worker thread. Right-
/// click or Esc gets up from the table (the game is abandoned). The finished callback gets +1 for
/// your win, 0 for a draw, -1 for a loss and null when you leave.
/// </summary>
public partial class ChessUi : Control
{
    static readonly string[] LevelName = { "Easy", "Intermediate", "Expert" };
    // filled glyphs for both sides; white ones are drawn light with a dark outline
    static readonly string[] Glyph = { "", "♟", "♞", "♝", "♜", "♛", "♚" };

    ChessBoard _b = ChessBoard.Start();
    int _level;
    Action<int?>? _done;
    int _sel = -1;
    List<ChessBoard.Move> _legal = new();
    ChessBoard.Move? _last;
    Task<ChessBoard.Move?>? _thinking;
    float _thinkShown;   // he waits a moment even when the move is easy, so it reads as thinking
    string _status = "";
    float _endTimer = -1;
    int? _result;
    readonly Random _rng = new();
    Font? _pieceFont, _textFont;
    public Font? TextFont;
    public Func<string, string>? Remark; // optional: a line from him after a move ("" = nothing)
    string _remark = "";
    // SCP-177's board (levels 10 and up): no one across the table, and a chance to cheat while it thinks
    public const int Cheated = -2;
    bool Board177 => _level >= 10;
    float _pause; int _cheats;
    /// <summary>The position on the table as it stands (or as the last game ended).</summary>
    public ChessBoard Position => _b;

    public bool Open => Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        _pieceFont = new SystemFont { FontNames = new[] { "Segoe UI Symbol", "DejaVu Sans", "Noto Sans Symbols2" } };
        _textFont = TextFont ?? ThemeDB.FallbackFont;
    }

    public void Begin(int level, Action<int?> done)
    {
        _b = ChessBoard.Start();
        _level = level; _done = done;
        _sel = -1; _last = null; _thinking = null; _endTimer = -1; _result = null; _remark = ""; _cheats = 0;
        _legal = _b.Legal();
        _status = "Your move.";
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        QueueRedraw();
    }

    void Finish(int? result)
    {
        Visible = false;
        _thinking = null;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        var cb = _done; _done = null;
        cb?.Invoke(result);
    }

    // ------------------------------------------------------------------ layout

    float Cell => Mathf.Floor(Mathf.Min(Size.X, Size.Y) * 0.72f / 8);
    Vector2 Origin => new((Size.X - Cell * 8) / 2, (Size.Y - Cell * 8) / 2 + Cell * 0.35f);

    int SquareAt(Vector2 p)
    {
        var o = Origin; float c = Cell;
        int f = (int)Mathf.Floor((p.X - o.X) / c), row = (int)Mathf.Floor((p.Y - o.Y) / c);
        if (f < 0 || f > 7 || row < 0 || row > 7) return -1;
        return (7 - row) * 8 + f;
    }

    Rect2 SquareRect(int s) { var o = Origin; float c = Cell; return new Rect2(o.X + (s & 7) * c, o.Y + (7 - (s >> 3)) * c, c, c); }

    // ------------------------------------------------------------------ input

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            GetViewport().SetInputAsHandled();
            Finish(_endTimer >= 0 ? _result : null);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb) return;
        AcceptEvent();
        if (_endTimer >= 0) { Finish(_result); return; }
        if (Board177 && _thinking != null && !_b.WhiteToMove) { Cheat(SquareAt(mb.Position)); return; }
        if (!_b.WhiteToMove || _thinking != null) return;
        int s = SquareAt(mb.Position);
        if (s < 0) { _sel = -1; QueueRedraw(); return; }
        if (_sel >= 0)
        {
            foreach (var m in _legal)
                if (m.From == _sel && m.To == s && (m.Promo == 0 || m.Promo == ChessBoard.Q))
                {
                    PlayMove(m);
                    return;
                }
        }
        _sel = _b.Sq[s] > 0 ? s : -1;
        string[] names = { "", "Pawn", "Knight", "Bishop", "Rook", "Queen", "King" };
        _status = _sel >= 0 ? $"{names[_b.Sq[_sel]]} on {ChessBoard.Name(_sel)} - pick a square." : (_b.InCheck(true) ? "Check! Your move." : "Your move.");
        QueueRedraw();
    }

    /// <summary>Your hand on a white piece while Black is thinking: the first click takes hold of it, the second puts it down anywhere.
    /// It notices more often than not, and more often each time.</summary>
    void Cheat(int s)
    {
        if (s < 0 || _sel < 0 || _b.Sq[s] > 0) { _sel = s >= 0 && _b.Sq[s] > 0 ? s : -1; _status = _sel >= 0 ? "It isn't your turn. Nobody would see." : "The black pieces are still."; QueueRedraw(); return; }
        if (!_b.Misplace(_sel, s)) { _status = "It won't stand there."; _sel = -1; QueueRedraw(); return; }
        _sel = -1; _last = null; ScpcbD.World.Sfx.Play2D(this, AnnexMesh.AssetPath($"chessmove{_rng.Next(3)}.wav"), 0.35f);
        if (_rng.NextDouble() < 0.62 + 0.14 * _cheats++) { Finish(Cheated); return; }
        _status = "Nothing happens. The black pieces are still."; _thinking = null; if (!CheckEnd()) Ponder(); QueueRedraw();
    }

    void Ponder()
    {
        var copy = _b.Clone(); int lvl = _level; var rng = new Random(_rng.Next());
        _thinking = Task.Run(() => copy.Think(lvl, rng));
        _thinkShown = 0; _pause = Board177 ? 1.6f + 2.2f * (float)_rng.NextDouble() : 0.6f;
    }

    void PlayMove(ChessBoard.Move m)
    {
        // a wooden tock as the piece goes down; a clack-and-tock for a capture (en passant too)
        bool capture = _b.Sq[m.To] != 0 || (System.Math.Abs(_b.Sq[m.From]) == ChessBoard.P && (m.To & 7) != (m.From & 7));
        ScpcbD.World.Sfx.Play2D(this, AnnexMesh.AssetPath(capture ? "chesscapture.wav" : $"chessmove{_rng.Next(3)}.wav"), 0.8f);
        _b.Play(m);
        _last = m; _sel = -1;
        if (CheckEnd()) return;
        if (!_b.WhiteToMove)
        {
            _status = Board177 ? "A black piece is about to move." : "SCP-007 is thinking...";
            Ponder();
        }
        else
        {
            _legal = _b.Legal();
            _status = _b.InCheck(true) ? "Check! Your move." : "Your move.";
        }
        QueueRedraw();
    }

    bool CheckEnd()
    {
        var r = _b.Outcome();
        if (r == ChessBoard.Result.None) return false;
        (_result, _status) = r switch
        {
            ChessBoard.Result.WhiteMates => ((int?)1, "Checkmate - you win!"),
            ChessBoard.Result.BlackMates => (-1, Board177 ? "Checkmate - Black wins." : "Checkmate - SCP-007 wins."),
            ChessBoard.Result.Stalemate => (0, "Stalemate - a draw."),
            ChessBoard.Result.FiftyMoves => (0, "Fifty moves without progress - a draw."),
            ChessBoard.Result.Repetition => (0, "Threefold repetition - a draw."),
            _ => (0, "Not enough material to mate - a draw."),
        };
        _endTimer = 0;
        _legal.Clear();
        QueueRedraw();
        return true;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _thinkShown += (float)delta;
        if (_thinking is { IsCompleted: true } t && _thinkShown > _pause)
        {
            _thinking = null;
            var mv = t.Result;
            if (mv is { } m)
            {
                _remark = Remark?.Invoke(m.ToString()) ?? "";
                PlayMove(m);
            }
            else CheckEnd();
        }
        if (_endTimer >= 0) _endTimer += (float)delta;
        QueueRedraw();
    }

    // ------------------------------------------------------------------ drawing

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.72f));
        float c = Cell; var o = Origin;
        var light = new Color(0.86f, 0.80f, 0.68f); var dark = new Color(0.45f, 0.33f, 0.24f);
        // frame
        DrawRect(new Rect2(o - new Vector2(c * 0.12f, c * 0.12f), new Vector2(c * 8.24f, c * 8.24f)), new Color(0.2f, 0.13f, 0.08f));
        int checkSq = _b.InCheck(_b.WhiteToMove) ? _b.KingSq(_b.WhiteToMove) : -1;
        for (int s = 0; s < 64; s++)
        {
            var r = SquareRect(s);
            bool isLight = ((s & 7) + (s >> 3)) % 2 == 1;
            DrawRect(r, isLight ? light : dark);
            if (_last is { } lm && (lm.From == s || lm.To == s)) DrawRect(r, new Color(0.9f, 0.8f, 0.2f, 0.35f));
            if (s == _sel) DrawRect(r, new Color(0.3f, 0.75f, 0.35f, 0.5f));
            if (s == checkSq) DrawRect(r, new Color(0.9f, 0.1f, 0.1f, 0.5f));
        }
        // legal targets of the selected piece
        if (_sel >= 0)
            foreach (var m in _legal)
                if (m.From == _sel && (m.Promo == 0 || m.Promo == ChessBoard.Q))
                {
                    var r = SquareRect(m.To);
                    if (_b.Sq[m.To] != 0) DrawArc(r.GetCenter(), c * 0.44f, 0, Mathf.Tau, 32, new Color(0.1f, 0.4f, 0.1f, 0.7f), c * 0.06f);
                    else DrawCircle(r.GetCenter(), c * 0.14f, new Color(0.1f, 0.4f, 0.1f, 0.55f));
                }
        // pieces
        int fs = (int)(c * 0.78f);
        for (int s = 0; s < 64; s++)
        {
            int p = _b.Sq[s]; if (p == 0) continue;
            var r = SquareRect(s);
            string g = Glyph[Math.Abs(p)];
            var sz = _pieceFont!.GetStringSize(g, HorizontalAlignment.Left, -1, fs);
            var pos = new Vector2(r.Position.X + (c - sz.X) / 2, r.Position.Y + c * 0.5f + _pieceFont.GetAscent(fs) * 0.5f - c * 0.06f);
            if (p > 0)
            {
                DrawStringOutline(_pieceFont, pos, g, HorizontalAlignment.Left, -1, fs, Mathf.Max(2, (int)(c * 0.07f)), new Color(0.08f, 0.06f, 0.05f));
                DrawString(_pieceFont, pos, g, HorizontalAlignment.Left, -1, fs, new Color(0.97f, 0.95f, 0.9f));
            }
            else
            {
                DrawStringOutline(_pieceFont, pos, g, HorizontalAlignment.Left, -1, fs, Mathf.Max(2, (int)(c * 0.05f)), new Color(0.75f, 0.7f, 0.62f, 0.8f));
                DrawString(_pieceFont, pos, g, HorizontalAlignment.Left, -1, fs, new Color(0.1f, 0.08f, 0.07f));
            }
            // the font's king (small cross) and queen (coronet) are easy to mix up: tag them
            if (Math.Abs(p) >= ChessBoard.Q)
            {
                string tag = Math.Abs(p) == ChessBoard.K ? "K" : "Q";
                int ts = Mathf.Max(13, (int)(c * 0.3f));
                var tp = new Vector2(r.Position.X + c * 0.06f, r.Position.Y + c * 0.06f + _textFont!.GetAscent(ts));
                DrawStringOutline(_textFont, tp, tag, HorizontalAlignment.Left, -1, ts, 5, new Color(0, 0, 0, 0.9f));
                DrawString(_textFont, tp, tag, HorizontalAlignment.Left, -1, ts, new Color(1f, 0.85f, 0.35f));
            }
        }
        // file / rank letters
        int ls = Mathf.Max(10, (int)(c * 0.2f));
        for (int i = 0; i < 8; i++)
        {
            DrawString(_textFont!, new Vector2(o.X + i * c + c * 0.42f, o.Y + 8 * c + c * 0.34f), ((char)('a' + i)).ToString(), HorizontalAlignment.Left, -1, ls, new Color(0.85f, 0.8f, 0.7f));
            DrawString(_textFont!, new Vector2(o.X - c * 0.4f, o.Y + (7 - i) * c + c * 0.58f), (i + 1).ToString(), HorizontalAlignment.Left, -1, ls, new Color(0.85f, 0.8f, 0.7f));
        }
        // header and footer
        int hs = Mathf.Max(14, (int)(c * 0.32f));
        DrawString(_textFont!, new Vector2(0, o.Y - c * 0.75f), Board177 ? $"SCP-177  (game {_level - 9}{(_level - 9 >= ChessBoard.Levels177 ? " or later" : "")})" : $"Chess with SCP-007  ({LevelName[_level]})", HorizontalAlignment.Center, Size.X, hs, Colors.White);
        DrawString(_textFont!, new Vector2(0, o.Y - c * 0.3f), _status, HorizontalAlignment.Center, Size.X, (int)(hs * 0.8f),
            _endTimer >= 0 ? new Color(1f, 0.85f, 0.4f) : new Color(0.85f, 0.85f, 0.85f));
        if (_remark != "")
            DrawString(_textFont!, new Vector2(o.X + 8.4f * c, o.Y + c * 0.5f), _remark, HorizontalAlignment.Left, Mathf.Max(80, Size.X - (o.X + 8.5f * c) - 10), (int)(hs * 0.6f), new Color(0.7f, 0.85f, 1f));
        string foot = _endTimer >= 0 ? "Click to get up from the table." : "Click a piece, then a square.   Right-click / Esc: leave the game" + (Board177 ? "   NO CHEATING." : "");
        DrawString(_textFont!, new Vector2(0, o.Y + 8 * c + c * 0.75f), foot, HorizontalAlignment.Center, Size.X, (int)(hs * 0.6f), new Color(0.7f, 0.7f, 0.7f));
    }

    // ------------------------------------------------------------------ tests

    /// <summary>Test hook: the engine plays both sides for a few moves at a level (no input).</summary>
    public string SelfPlay(int level, int plies)
    {
        var b = ChessBoard.Start(); var rng = new Random(1); var log = new System.Text.StringBuilder();
        for (int i = 0; i < plies; i++)
        {
            var t0 = DateTime.UtcNow;
            var m = b.Think(level, rng);
            if (m is not { } mv) break;
            b.Play(mv);
            log.Append($"{mv}({(DateTime.UtcNow - t0).TotalMilliseconds:0}ms) ");
            if (b.Outcome() != ChessBoard.Result.None) { log.Append(b.Outcome()); break; }
        }
        return log.ToString();
    }

    /// <summary>Test hook: play a move for White by its coordinates (e.g. "a1a8").</summary>
    public void TestMove(string uci) { foreach (var m in _legal) if (m.ToString() == uci) { PlayMove(m); return; } }
    /// <summary>The board put away without a word to whoever began the game (they died over it).</summary>
    public void Abandon() { if (!Visible) return; _done = null; Finish(null); }

    /// <summary>Test hook: get up from the table as if clicked.</summary>
    public void TestFinish() => Finish(_result);

    /// <summary>Test hook: jump into a won/lost position to check the end of a game.</summary>
    public void LoadForTest(string fen) { _b = ChessBoard.FromFen(fen); _legal = _b.Legal(); _status = "Your move."; QueueRedraw(); }
}
