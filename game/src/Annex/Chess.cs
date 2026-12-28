using System;
using System.Collections.Generic;

namespace ScpcbD.Annex;

/// <summary>
/// A small, complete chess rules engine for SCP-007's games: legal moves (castling, en passant,
/// promotion), check/mate/stalemate, the 50-move rule, threefold repetition and bare-king draws, and
/// a negamax alpha-beta player with quiescence search and piece-square tables. Squares are 0..63,
/// rank * 8 + file, rank 0 = white's back rank. Pieces: 1 pawn, 2 knight, 3 bishop, 4 rook, 5 queen,
/// 6 king; positive = white, negative = black.
/// </summary>
public sealed class ChessBoard
{
    public const int P = 1, N = 2, B = 3, R = 4, Q = 5, K = 6;

    public readonly int[] Sq = new int[64];
    public bool WhiteToMove = true;
    public int Castle = 15; // 1 white O-O, 2 white O-O-O, 4 black O-O, 8 black O-O-O
    public int Ep = -1;     // en-passant target square, or -1
    public int Halfmove;    // for the 50-move rule
    public int Fullmove = 1;
    readonly List<string> _history = new();

    public struct Move
    {
        public int From, To, Promo;
        public Move(int f, int t, int promo = 0) { From = f; To = t; Promo = promo; }
        public override string ToString() => $"{Name(From)}{Name(To)}{(Promo != 0 ? "nbrq"[Promo - 2].ToString() : "")}";
    }

    struct Undo { public int Piece, Captured, CapSq, Castle, Ep, Halfmove; }

    public static string Name(int s) => $"{(char)('a' + (s & 7))}{(s >> 3) + 1}";

    public static ChessBoard Start()
    {
        var b = new ChessBoard();
        int[] back = { R, N, B, Q, K, B, N, R };
        for (int f = 0; f < 8; f++)
        {
            b.Sq[f] = back[f]; b.Sq[8 + f] = P;
            b.Sq[48 + f] = -P; b.Sq[56 + f] = -back[f];
        }
        b._history.Add(b.Key());
        return b;
    }

    public ChessBoard Clone()
    {
        var b = new ChessBoard { WhiteToMove = WhiteToMove, Castle = Castle, Ep = Ep, Halfmove = Halfmove, Fullmove = Fullmove };
        Array.Copy(Sq, b.Sq, 64);
        b._history.AddRange(_history);
        return b;
    }

    string Key()
    {
        var c = new char[68];
        for (int i = 0; i < 64; i++) c[i] = (char)('G' + Sq[i]);
        c[64] = WhiteToMove ? 'w' : 'b'; c[65] = (char)('a' + Castle); c[66] = (char)('A' + Ep + 1); c[67] = '|';
        return new string(c);
    }

    // ------------------------------------------------------------------ attacks

    static readonly (int df, int dr)[] KnightD = { (1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2) };
    static readonly (int df, int dr)[] KingD = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
    static readonly (int df, int dr)[] DiagD = { (1, 1), (-1, 1), (-1, -1), (1, -1) };
    static readonly (int df, int dr)[] OrthD = { (1, 0), (0, 1), (-1, 0), (0, -1) };

    static bool On(int f, int r) => (uint)f < 8 && (uint)r < 8;

    /// <summary>Is square s attacked by the given side?</summary>
    public bool Attacked(int s, bool byWhite)
    {
        int f = s & 7, r = s >> 3, sg = byWhite ? 1 : -1;
        // pawns attack diagonally forward: a white pawn on (f±1, r-1) attacks s
        int pr = r - sg;
        if (On(f - 1, pr) && Sq[pr * 8 + f - 1] == sg * P) return true;
        if (On(f + 1, pr) && Sq[pr * 8 + f + 1] == sg * P) return true;
        foreach (var (df, dr) in KnightD) if (On(f + df, r + dr) && Sq[(r + dr) * 8 + f + df] == sg * N) return true;
        foreach (var (df, dr) in KingD) if (On(f + df, r + dr) && Sq[(r + dr) * 8 + f + df] == sg * K) return true;
        foreach (var (df, dr) in DiagD)
            for (int x = f + df, y = r + dr; On(x, y); x += df, y += dr)
            {
                int p = Sq[y * 8 + x];
                if (p == 0) continue;
                if (p == sg * B || p == sg * Q) return true;
                break;
            }
        foreach (var (df, dr) in OrthD)
            for (int x = f + df, y = r + dr; On(x, y); x += df, y += dr)
            {
                int p = Sq[y * 8 + x];
                if (p == 0) continue;
                if (p == sg * R || p == sg * Q) return true;
                break;
            }
        return false;
    }

    public int KingSq(bool white)
    {
        int k = white ? K : -K;
        for (int i = 0; i < 64; i++) if (Sq[i] == k) return i;
        return -1;
    }

    public bool InCheck(bool white) { int k = KingSq(white); return k >= 0 && Attacked(k, !white); }

    // ------------------------------------------------------------------ move generation

    /// <summary>Pseudo-legal moves (may leave the king in check). capturesOnly also keeps promotions.</summary>
    public void Pseudo(List<Move> list, bool capturesOnly = false)
    {
        bool w = WhiteToMove; int sg = w ? 1 : -1;
        for (int s = 0; s < 64; s++)
        {
            int p = Sq[s];
            if (p == 0 || (p > 0) != w) continue;
            int t = Math.Abs(p), f = s & 7, r = s >> 3;
            switch (t)
            {
                case P:
                {
                    int r1 = r + sg, last = w ? 7 : 0, start = w ? 1 : 6;
                    if (On(f, r1) && Sq[r1 * 8 + f] == 0)
                    {
                        if (r1 == last) AddPromos(list, s, r1 * 8 + f, capturesOnly);
                        else if (!capturesOnly)
                        {
                            list.Add(new Move(s, r1 * 8 + f));
                            int r2 = r + 2 * sg;
                            if (r == start && Sq[r2 * 8 + f] == 0) list.Add(new Move(s, r2 * 8 + f));
                        }
                    }
                    for (int df = -1; df <= 1; df += 2)
                    {
                        if (!On(f + df, r1)) continue;
                        int to = r1 * 8 + f + df, q = Sq[to];
                        if ((q != 0 && (q > 0) != w) || to == Ep)
                        {
                            if (r1 == last) AddPromos(list, s, to, false);
                            else list.Add(new Move(s, to));
                        }
                    }
                    break;
                }
                case N: Steps(list, s, KnightD, capturesOnly); break;
                case K:
                    Steps(list, s, KingD, capturesOnly);
                    if (!capturesOnly) Castles(list, s);
                    break;
                case B: Slides(list, s, DiagD, capturesOnly); break;
                case R: Slides(list, s, OrthD, capturesOnly); break;
                case Q: Slides(list, s, DiagD, capturesOnly); Slides(list, s, OrthD, capturesOnly); break;
            }
        }
    }

    static void AddPromos(List<Move> list, int from, int to, bool queenOnly)
    {
        list.Add(new Move(from, to, Q));
        if (queenOnly) return;
        list.Add(new Move(from, to, N));
        list.Add(new Move(from, to, R));
        list.Add(new Move(from, to, B));
    }

    void Steps(List<Move> list, int s, (int df, int dr)[] ds, bool capturesOnly)
    {
        int f = s & 7, r = s >> 3; bool w = Sq[s] > 0;
        foreach (var (df, dr) in ds)
        {
            if (!On(f + df, r + dr)) continue;
            int to = (r + dr) * 8 + f + df, q = Sq[to];
            if (q == 0 ? !capturesOnly : (q > 0) != w) list.Add(new Move(s, to));
        }
    }

    void Slides(List<Move> list, int s, (int df, int dr)[] ds, bool capturesOnly)
    {
        int f = s & 7, r = s >> 3; bool w = Sq[s] > 0;
        foreach (var (df, dr) in ds)
            for (int x = f + df, y = r + dr; On(x, y); x += df, y += dr)
            {
                int to = y * 8 + x, q = Sq[to];
                if (q == 0) { if (!capturesOnly) list.Add(new Move(s, to)); continue; }
                if ((q > 0) != w) list.Add(new Move(s, to));
                break;
            }
    }

    void Castles(List<Move> list, int s)
    {
        bool w = WhiteToMove; int home = w ? 4 : 60;
        if (s != home || Attacked(home, !w)) return;
        int ks = w ? 1 : 4, qs = w ? 2 : 8, rk = w ? R : -R;
        if ((Castle & ks) != 0 && Sq[home + 1] == 0 && Sq[home + 2] == 0 && Sq[home + 3] == rk
            && !Attacked(home + 1, !w) && !Attacked(home + 2, !w))
            list.Add(new Move(home, home + 2));
        if ((Castle & qs) != 0 && Sq[home - 1] == 0 && Sq[home - 2] == 0 && Sq[home - 3] == 0 && Sq[home - 4] == rk
            && !Attacked(home - 1, !w) && !Attacked(home - 2, !w))
            list.Add(new Move(home, home - 2));
    }

    public List<Move> Legal()
    {
        var all = new List<Move>(48); Pseudo(all);
        var legal = new List<Move>(all.Count);
        bool w = WhiteToMove;
        foreach (var m in all)
        {
            var u = Make(m);
            if (!InCheck(w)) legal.Add(m);
            Unmake(m, u);
        }
        return legal;
    }

    // ------------------------------------------------------------------ make / unmake

    static readonly int[] CastleMask = BuildCastleMask();
    static int[] BuildCastleMask()
    {
        var m = new int[64];
        for (int i = 0; i < 64; i++) m[i] = 15;
        m[4] = 15 & ~3; m[0] = 15 & ~2; m[7] = 15 & ~1;
        m[60] = 15 & ~12; m[56] = 15 & ~8; m[63] = 15 & ~4;
        return m;
    }

    Undo Make(Move m)
    {
        int piece = Sq[m.From], sg = piece > 0 ? 1 : -1;
        var u = new Undo { Piece = piece, Captured = Sq[m.To], CapSq = m.To, Castle = Castle, Ep = Ep, Halfmove = Halfmove };
        if (Math.Abs(piece) == P && m.To == Ep)
        {
            u.CapSq = m.To - 8 * sg; u.Captured = Sq[u.CapSq]; Sq[u.CapSq] = 0;
        }
        Sq[m.To] = m.Promo != 0 ? m.Promo * sg : piece;
        Sq[m.From] = 0;
        if (Math.Abs(piece) == K && Math.Abs(m.To - m.From) == 2)
        {
            if (m.To > m.From) { Sq[m.From + 1] = Sq[m.From + 3]; Sq[m.From + 3] = 0; }
            else { Sq[m.From - 1] = Sq[m.From - 4]; Sq[m.From - 4] = 0; }
        }
        Castle &= CastleMask[m.From] & CastleMask[m.To];
        Ep = Math.Abs(piece) == P && Math.Abs(m.To - m.From) == 16 ? (m.From + m.To) / 2 : -1;
        Halfmove = Math.Abs(piece) == P || u.Captured != 0 ? 0 : Halfmove + 1;
        WhiteToMove = !WhiteToMove;
        return u;
    }

    void Unmake(Move m, Undo u)
    {
        WhiteToMove = !WhiteToMove;
        Sq[m.From] = u.Piece;
        Sq[m.To] = 0;
        Sq[u.CapSq] = u.Captured;
        if (Math.Abs(u.Piece) == K && Math.Abs(m.To - m.From) == 2)
        {
            if (m.To > m.From) { Sq[m.From + 3] = Sq[m.From + 1]; Sq[m.From + 1] = 0; }
            else { Sq[m.From - 4] = Sq[m.From - 1]; Sq[m.From - 1] = 0; }
        }
        Castle = u.Castle; Ep = u.Ep; Halfmove = u.Halfmove;
    }

    /// <summary>Plays a move for real (kept in the game's history for repetition).</summary>
    public void Play(Move m)
    {
        if (!WhiteToMove) Fullmove++;
        Make(m);
        _history.Add(Key());
    }

    /// <summary>Loads a FEN position (tests).</summary>
    public static ChessBoard FromFen(string fen)
    {
        var b = new ChessBoard();
        var parts = fen.Split(' ');
        int r = 7, f = 0;
        foreach (char c in parts[0])
        {
            if (c == '/') { r--; f = 0; continue; }
            if (char.IsDigit(c)) { f += c - '0'; continue; }
            int t = "pnbrqk".IndexOf(char.ToLower(c)) + 1;
            b.Sq[r * 8 + f++] = char.IsUpper(c) ? t : -t;
        }
        b.WhiteToMove = parts[1] == "w";
        b.Castle = (parts[2].Contains('K') ? 1 : 0) | (parts[2].Contains('Q') ? 2 : 0) | (parts[2].Contains('k') ? 4 : 0) | (parts[2].Contains('q') ? 8 : 0);
        b.Ep = parts[3] == "-" ? -1 : (parts[3][1] - '1') * 8 + parts[3][0] - 'a';
        b._history.Add(b.Key());
        return b;
    }

    /// <summary>Counts leaf positions to a depth (checks the move generator against known totals).</summary>
    public long Perft(int depth)
    {
        if (depth == 0) return 1;
        long n = 0;
        foreach (var m in Legal()) { var u = Make(m); n += Perft(depth - 1); Unmake(m, u); }
        return n;
    }

    // ------------------------------------------------------------------ results

    public enum Result { None, WhiteMates, BlackMates, Stalemate, FiftyMoves, Repetition, Material }

    public Result Outcome()
    {
        if (Legal().Count == 0) return InCheck(WhiteToMove) ? (WhiteToMove ? Result.BlackMates : Result.WhiteMates) : Result.Stalemate;
        if (Halfmove >= 100) return Result.FiftyMoves;
        string k = _history[^1]; int seen = 0;
        foreach (var h in _history) if (h == k) seen++;
        if (seen >= 3) return Result.Repetition;
        // bare kings, or a king and one minor piece against a king
        int minors = 0;
        foreach (var p in Sq)
        {
            int t = Math.Abs(p);
            if (t == P || t == R || t == Q) return Result.None;
            if (t == N || t == B) minors++;
        }
        return minors <= 1 ? Result.Material : Result.None;
    }

    // ------------------------------------------------------------------ evaluation

    static readonly int[] Value = { 0, 100, 320, 330, 500, 900, 0 };

    // piece-square tables from white's side, rank 8 first (the usual printed layout)
    static readonly int[][] Pst =
    {
        new int[64],
        new[] { 0,0,0,0,0,0,0,0, 50,50,50,50,50,50,50,50, 10,10,20,30,30,20,10,10, 5,5,10,25,25,10,5,5, 0,0,0,20,20,0,0,0, 5,-5,-10,0,0,-10,-5,5, 5,10,10,-20,-20,10,10,5, 0,0,0,0,0,0,0,0 },
        new[] { -50,-40,-30,-30,-30,-30,-40,-50, -40,-20,0,0,0,0,-20,-40, -30,0,10,15,15,10,0,-30, -30,5,15,20,20,15,5,-30, -30,0,15,20,20,15,0,-30, -30,5,10,15,15,10,5,-30, -40,-20,0,5,5,0,-20,-40, -50,-40,-30,-30,-30,-30,-40,-50 },
        new[] { -20,-10,-10,-10,-10,-10,-10,-20, -10,0,0,0,0,0,0,-10, -10,0,5,10,10,5,0,-10, -10,5,5,10,10,5,5,-10, -10,0,10,10,10,10,0,-10, -10,10,10,10,10,10,10,-10, -10,5,0,0,0,0,5,-10, -20,-10,-10,-10,-10,-10,-10,-20 },
        new[] { 0,0,0,0,0,0,0,0, 5,10,10,10,10,10,10,5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, -5,0,0,0,0,0,0,-5, 0,0,0,5,5,0,0,0 },
        new[] { -20,-10,-10,-5,-5,-10,-10,-20, -10,0,0,0,0,0,0,-10, -10,0,5,5,5,5,0,-10, -5,0,5,5,5,5,0,-5, 0,0,5,5,5,5,0,-5, -10,5,5,5,5,5,0,-10, -10,0,5,0,0,0,0,-10, -20,-10,-10,-5,-5,-10,-10,-20 },
        new[] { -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -30,-40,-40,-50,-50,-40,-40,-30, -20,-30,-30,-40,-40,-30,-30,-20, -10,-20,-20,-20,-20,-20,-20,-10, 20,20,0,0,0,0,20,20, 20,30,10,0,0,10,30,20 },
    };
    static readonly int[] KingEnd = { -50,-40,-30,-20,-20,-30,-40,-50, -30,-20,-10,0,0,-10,-20,-30, -30,-10,20,30,30,20,-10,-30, -30,-10,30,40,40,30,-10,-30, -30,-10,30,40,40,30,-10,-30, -30,-10,20,30,30,20,-10,-30, -30,-30,0,0,0,0,-30,-30, -50,-30,-30,-30,-30,-30,-30,-50 };

    /// <summary>Static evaluation in centipawns from the side to move's point of view.</summary>
    public int Evaluate()
    {
        int score = 0, heavy = 0;
        foreach (var p in Sq) { int t = Math.Abs(p); if (t == Q) heavy += 2; else if (t == R || t == B || t == N) heavy++; }
        bool endgame = heavy <= 4;
        for (int s = 0; s < 64; s++)
        {
            int p = Sq[s]; if (p == 0) continue;
            int t = Math.Abs(p), f = s & 7, r = s >> 3;
            int idx = p > 0 ? (7 - r) * 8 + f : r * 8 + f;
            int v = Value[t] + (t == K && endgame ? KingEnd[idx] : Pst[t][idx]);
            score += p > 0 ? v : -v;
        }
        return WhiteToMove ? score : -score;
    }

    // ------------------------------------------------------------------ search

    public const int Mate = 100000;
    long _nodes, _nodeLimit;
    DateTime _deadline;
    bool _stop;

    static int Order(ChessBoard b, Move m)
    {
        int cap = Math.Abs(b.Sq[m.To]);
        int score = cap != 0 ? 10 * Value[cap] - Value[Math.Abs(b.Sq[m.From])] / 10 : 0;
        if (m.Promo != 0) score += Value[m.Promo];
        return score;
    }

    int Quiesce(int alpha, int beta, int ply)
    {
        if (++_nodes > _nodeLimit || ((_nodes & 1023) == 0 && DateTime.UtcNow > _deadline)) { _stop = true; return 0; }
        int stand = Evaluate();
        if (stand >= beta) return beta;
        if (stand > alpha) alpha = stand;
        if (ply > 12) return alpha;
        var moves = new List<Move>(16); Pseudo(moves, true);
        moves.Sort((a, c) => Order(this, c).CompareTo(Order(this, a)));
        bool w = WhiteToMove;
        foreach (var m in moves)
        {
            var u = Make(m);
            if (InCheck(w)) { Unmake(m, u); continue; }
            int sc = -Quiesce(-beta, -alpha, ply + 1);
            Unmake(m, u);
            if (_stop) return 0;
            if (sc >= beta) return beta;
            if (sc > alpha) alpha = sc;
        }
        return alpha;
    }

    int Negamax(int depth, int alpha, int beta, int ply, bool quiesce)
    {
        if (depth <= 0) return quiesce ? Quiesce(alpha, beta, ply) : Evaluate();
        if (++_nodes > _nodeLimit || ((_nodes & 1023) == 0 && DateTime.UtcNow > _deadline)) { _stop = true; return 0; }
        if (ply > 0 && Halfmove >= 100) return 0;
        var moves = new List<Move>(48); Pseudo(moves);
        moves.Sort((a, c) => Order(this, c).CompareTo(Order(this, a)));
        bool w = WhiteToMove, any = false;
        foreach (var m in moves)
        {
            var u = Make(m);
            if (InCheck(w)) { Unmake(m, u); continue; }
            any = true;
            int sc = -Negamax(depth - 1, -beta, -alpha, ply + 1, quiesce);
            Unmake(m, u);
            if (_stop) return 0;
            if (sc >= beta) return beta;
            if (sc > alpha) alpha = sc;
        }
        if (!any) return InCheck(w) ? -Mate + ply : 0;
        return alpha;
    }

    static readonly (double stray, int depth, int noise)[] Board177 = { (0.45, 1, 120), (0.25, 1, 90), (0.12, 1, 60), (0.10, 2, 60), (0.05, 2, 35), (0, 2, 15), (0, 3, 10), (0, 3, 0), (0, 4, 0), (0, 5, 0), (0, 6, 0) };
    public const int Levels177 = 11;

    /// <summary>A piece put where it has no business being (cheating at SCP-177, while Black thinks). Not onto a king or your own
    /// piece, and not so that your own king could be taken. False: it can't stand there.</summary>
    public bool Misplace(int from, int to)
    {
        if (from == to || Sq[from] <= 0 || Sq[to] > 0 || Sq[to] == -K) return false;
        int had = Sq[to], ep = Ep, castle = Castle; Sq[to] = Sq[from] == P && to >> 3 == 7 ? Q : Sq[from]; int was = Sq[from]; Sq[from] = 0;
        if (Sq[to] == P && to >> 3 == 0 || InCheck(true)) { Sq[from] = was; Sq[to] = had; return false; }
        Ep = -1; if (Sq[4] != K) Castle &= ~3; if (Sq[7] != R) Castle &= ~1; if (Sq[0] != R) Castle &= ~2; if (Sq[63] != -R) Castle &= ~4; if (Sq[56] != -R) Castle &= ~8;
        _history.Clear(); return true;
    }

    /// <summary>
    /// Picks a move for the side to move. level 0 (easy): shallow, noisy and often careless;
    /// 1 (intermediate): two plies with captures resolved; 2 (expert): iterative deepening to
    /// six plies within the time budget.
    /// </summary>
    public Move? Think(int level, Random rng, double seconds = 2.5)
    {
        var root = Legal();
        if (root.Count == 0) return null;
        // SCP-177 (levels 10 to 20): a little stronger after each game - how often it moves at random, how far it looks, how far out it misjudges
        var (stray, maxDepth, noise) = level >= 10 ? Board177[Math.Min(level - 10, Board177.Length - 1)] : level switch { 0 => (0.3, 1, 90), 1 => (0.0, 2, 25), _ => (0.0, 6, 0) };
        if (rng.NextDouble() < stray) return root[rng.Next(root.Count)];
        bool quiesce = level is not (0 or 10 or 11), full = level == 2 || maxDepth > 3;
        _deadline = DateTime.UtcNow.AddSeconds(full ? seconds : 5);
        _nodeLimit = full ? 4_000_000 : 400_000;
        _nodes = 0; _stop = false;
        root.Sort((a, c) => Order(this, c).CompareTo(Order(this, a)));
        Move best = root[0];
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = -Mate - 1; Move? bestHere = null; int bestScore = int.MinValue;
            foreach (var m in root)
            {
                var u = Make(m);
                // full window when noisy (every root score must be real to add noise to it)
                int sc = -Negamax(depth - 1, -Mate - 1, noise > 0 ? Mate + 1 : -alpha, 1, quiesce);
                Unmake(m, u);
                if (_stop) break;
                if (noise > 0) sc += rng.Next(-noise, noise + 1);
                if (sc > bestScore) { bestScore = sc; bestHere = m; }
                if (sc > alpha) alpha = sc;
            }
            if (_stop) break;
            if (bestHere is { } bh)
            {
                best = bh;
                // search the best move first next iteration
                root.Remove(bh); root.Insert(0, bh);
            }
            if (bestScore > Mate - 100) break; // found a mate
        }
        return best;
    }
}
