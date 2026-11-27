using System;

namespace ScpcbD.Sim.Map;

/// <summary>SCP-860-1 forest: CB's GenForestGrid path/branch grid and the random draws of
/// PlaceForest's tile detail scatter (trees and rocks read from the tile heightmaps).</summary>
public sealed class Forest
{
    public const int GridSize = 10;
    /// <summary>fr\grid: 0 empty, 1 path, 3 door. Index (row * GridSize) + column, row 0 at the far end.</summary>
    public readonly int[] Grid = new int[GridSize * GridSize + 11];
    /// <summary>Log documents created on the tiles (item, tile x, tile y).</summary>
    public readonly System.Collections.Generic.List<(ScpcbD.Sim.Items.ItemInstance item, int tx, int ty)> Logs = new();

    /// <summary>A tree (trunk + four branch copies) or rock placed on a tile, in the tile mesh's own
    /// units before the tile is turned, moved and scaled (PlaceForest's PositionEntity ...,True).</summary>
    public sealed class Detail
    {
        public bool Rock;
        public float X, Y, Z, Scale, Pitch, Yaw;
        public readonly float[] BranchYaw = new float[4];
    }

    /// <summary>The details of each path tile, keyed tx + ty * GridSize.</summary>
    public readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Detail>> Details = new();
    /// <summary>Heightmap width per tile type (ROOM1..ROOM4 = 1..5), for the detail coordinates.</summary>
    public readonly int[] HmapWidth = new int[6];
}

public static class ForestGen
{
    const int GridSize = Forest.GridSize;
    const int DeviationChance = 40, BranchChance = 65, BranchMaxLife = 4, BranchDieChance = 18;
    const int MaxDeviationDistance = 3, ReturnChance = 27, Center = 5;
    const int CobbleChance = 0; // CB: Const cobble_chance% = 0 is not declared; an undeclared name is 0

    static int MoveForward(int dir, int px, int py, bool retY)
    {
        if (dir == 1) return retY ? py + 1 : px;
        return retY ? py : px - 1 + dir;
    }

    static (int dir, bool deviated) TurnIfDeviating(int px, int dir)
    {
        int dev = Center - px;
        if ((dir == 0 && dev >= MaxDeviationDistance) || (dir == 2 && dev <= -MaxDeviationDistance))
            return ((dir + 2) % 4, true);
        return (dir, false);
    }

    /// <summary>GenForestGrid(fr).</summary>
    public static Forest Generate(RoomFiller _, BlitzRandom rng)
    {
        var fr = new Forest();
        var g = fr.Grid;
        bool Chance(int c) => rng.Rand(0, 100) <= c;
        int Get(int i) => i >= 0 && i < g.Length ? g[i] : 0;
        void Set(int i, int v) { if (i >= 0 && i < g.Length) g[i] = v; }

        int door1 = rng.Rand(3, 7);
        int door2 = rng.Rand(3, 7);
        Set(door1, 3);
        Set((GridSize - 1) * GridSize + door2, 3);

        int px = door2, py = 1, dir = 1;
        Set((GridSize - 1 - py) * GridSize + px, 1);

        while (py < GridSize - 4)
        {
            if (dir == 1)
            {
                if (Chance(DeviationChance))
                {
                    dir = 2 * rng.Rand(0, 1);
                    // turn_if_deviating is called twice: once for the direction, once for the flag.
                    dir = TurnIfDeviating(px, dir).dir;
                    bool deviated = TurnIfDeviating(px, dir).deviated;
                    if (deviated) Set((GridSize - 1 - py) * GridSize + px, 1);
                    px = MoveForward(dir, px, py, false);
                    py = MoveForward(dir, px, py, true);
                }
            }
            else
            {
                dir = TurnIfDeviating(px, dir).dir;
                bool deviated = TurnIfDeviating(px, dir).deviated;
                bool ret = Chance(ReturnChance); // Or: both operands evaluated
                if (deviated || ret) dir = 1;
                px = MoveForward(dir, px, py, false);
                py = MoveForward(dir, px, py, true);
                if (dir == 1)
                {
                    Set((GridSize - 1 - py) * GridSize + px, 1);
                    px = MoveForward(dir, px, py, false);
                    py = MoveForward(dir, px, py, true);
                }
            }
            Set((GridSize - 1 - py) * GridSize + px, 1);
        }

        dir = 1;
        while (py < GridSize - 2)
        {
            px = MoveForward(dir, px, py, false);
            py = MoveForward(dir, px, py, true);
            Set((GridSize - 1 - py) * GridSize + px, 1);
        }

        if (px != door1)
        {
            dir = door1 > px ? 2 : 0;
            while (px != door1)
            {
                px = MoveForward(dir, px, py, false);
                py = MoveForward(dir, px, py, true);
                Set((GridSize - 1 - py) * GridSize + px, 1);
            }
        }

        int newY = -3;
        while (newY < GridSize - 6)
        {
            newY += 4;
            int tempY = newY, newX = 0;
            if (!Chance(BranchChance)) continue;
            int branchType = -1;
            if (Chance(CobbleChance)) branchType = -2;
            int branchPos = 2 * rng.Rand(0, 1);
            int leftmost = GridSize, rightmost = 0;
            for (int i = 0; i <= GridSize; i++)
                if (Get((GridSize - 1 - newY) * GridSize + i) == 1)
                {
                    if (i < leftmost) leftmost = i;
                    if (i > rightmost) rightmost = i;
                }
            newX = branchPos == 0 ? leftmost - 1 : rightmost + 1;
            // Exit here leaves the whole branch loop.
            bool a = tempY != 0 && Get((GridSize - 1 - tempY + 1) * GridSize + newX) == 1;
            bool b = Get((GridSize - 1 - tempY - 1) * GridSize + newX) == 1;
            if (a || b) break;
            Set((GridSize - 1 - tempY) * GridSize + newX, branchType);
            newX = branchPos == 0 ? leftmost - 2 : rightmost + 2;
            Set((GridSize - 1 - tempY) * GridSize + newX, branchType);
            int life = 2;
            while (life < BranchMaxLife)
            {
                life++;
                if (Chance(BranchDieChance)) break;
                if (rng.Rand(0, 3) == 0) newX += branchPos == 0 ? -1 : 1;
                else tempY++;
                int n = (GridSize - 1 - tempY + 1) * GridSize + newX;
                if (n < GridSize - 1 && tempY != 0 && Get(n) == 1) break;
                n = (GridSize - 1 - tempY - 1) * GridSize + newX;
                if (n > 0 && Get(n) == 1) break;
                Set((GridSize - 1 - tempY) * GridSize + newX, branchType);
                if (tempY >= GridSize - 2) break;
            }
        }

        for (int i = 0; i < GridSize * GridSize; i++)
            if (g[i] == -1 || g[i] == -2) g[i] = 1;
        return fr;
    }

    /// <summary>The random draws of PlaceForest: per path tile, an optional log document, then
    /// for every heightmap pixel Rand(100,260) and, when the pixel is brighter, a tree (Rand(0,7)
    /// 0-6) or rock (7) with their Rnd scale/position/rotation draws.</summary>
    public static void Place(RoomFiller _, MapGenerator g, Forest fr, Func<string, (int width, int height, Func<int, int, int> red)?>? loadHeightmap)
    {
        var rng = g.Rng;
        string[] hmap = { "", "GFX\\map\\forest\\forest1h.png", "GFX\\map\\forest\\forest2h.png", "GFX\\map\\forest\\forest2Ch.png",
                          "GFX\\map\\forest\\forest3h.png", "GFX\\map\\forest\\forest4h.png" };
        var cache = new (int width, int height, Func<int, int, int> red)?[6];
        int G(int i) => i >= 0 && i < fr.Grid.Length ? fr.Grid[i] : 0;
        int B(bool v) => v ? 1 : 0;

        for (int tx = 1; tx <= GridSize - 1; tx++)
            for (int ty = 1; ty <= GridSize - 1; ty++)
            {
                if (G(ty * GridSize + tx) != 1) continue;
                int tile = 0;
                if (tx + 1 < GridSize) tile = B(G(ty * GridSize + tx + 1) > 0);
                if (tx - 1 >= 0) tile += B(G(ty * GridSize + tx - 1) > 0);
                if (ty + 1 < GridSize) tile += B(G((ty + 1) * GridSize + tx) > 0);
                if (ty - 1 >= 0) tile += B(G((ty - 1) * GridSize + tx) > 0);
                int type = tile switch
                {
                    1 => 1,
                    2 => (G((ty - 1) * GridSize + tx) > 0 && G((ty + 1) * GridSize + tx) > 0) ||
                         (G(ty * GridSize + tx + 1) > 0 && G(ty * GridSize + tx - 1) > 0) ? 2 : 3,
                    3 => 4,
                    4 => 5,
                    _ => tile,
                };
                if (type <= 0) continue;

                // Local itemPlaced[4] is re-declared (zeroed) for every tile in Blitz.
                if (ty % 3 == 2)
                {
                    var it = g.CreateItem("Log #" + (ty / 3 + 1), "paper", 0, 0.5f, 0, null, parented: false);
                    it.Hidden = true; // lives on a forest tile; placed when the forest is built
                    fr.Logs.Add((it, tx, ty));
                }

                if (type > 5) continue;
                var hm = cache[type] ??= loadHeightmap?.Invoke(hmap[type]);
                if (hm == null) continue; // without the image the draws cannot be reproduced
                int width = hm.Value.width;
                fr.HmapWidth[type] = width;
                var list = new System.Collections.Generic.List<Forest.Detail>();
                fr.Details[tx + ty * GridSize] = list;
                float meshW = width - 1;            // tempf3 = MeshWidth (x = ImageWidth-1 units)
                float step = meshW / width;         // tempf4
                for (int lx = 3; lx <= width - 2; lx++)
                    for (int ly = 3; ly <= width - 2; ly++)
                    {
                        int red = hm.Value.red(lx, width - ly);
                        if (red <= rng.Rand(100, 260)) continue;
                        var d = new Forest.Detail { X = lx * step - meshW / 2f, Z = ly * step - meshW / 2f };
                        if (rng.Rand(0, 7) <= 6)
                        {
                            d.Scale = rng.Rnd(0.25f, 0.4f);
                            for (int i = 0; i <= 3; i++) d.BranchYaw[i] = 90 * i + rng.Rnd(-20, 20);
                            d.Y = red * 0.03f - rng.Rnd(3.0f, 3.2f);
                            d.Pitch = rng.Rnd(-5, 5); d.Yaw = rng.Rnd(360);
                        }
                        else
                        {
                            // the rock's Rnd(0.01,0.012) scale is drawn but never applied
                            d.Rock = true; d.Scale = 1;
                            rng.Rnd(0.01f, 0.012f);
                            d.Y = red * 0.03f - 1.3f;
                            d.Yaw = rng.Rnd(360);
                        }
                        list.Add(d);
                    }
            }
    }
}
