using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.World;
namespace ScpcbD.Game;

/// <summary>
/// Test --itemcheck (with --menustart: v0.27's invisible items only showed in games from the menu): every item lying about, then every
/// kind of item put down and held, counting the ones whose shape is still AnnexDetail's stand-in. Then the same in a second game.
/// </summary>
public partial class GameRoot
{
    static readonly bool ItemCheckOn = CmdArgs.All.Contains("--itemcheck"); static int _icGame;
    int _icT = -1; List<ItemTemplate> _icAll = null!; ItemNode? _icIt; readonly SortedSet<string> _icBad = new(); int _icShapes, _icSeen, _icNone, _icHeld;

    static (int real, int standIn) Shapes(Node? n)
    {
        if (n == null) return (0, 0); int r = 0, s = 0;
        if ((n is MeshInstance3D mi ? mi.Mesh : n is MultiMeshInstance3D mm ? mm.Multimesh?.Mesh : null) is { } m && m.GetSurfaceCount() > 0)
        { if (m is ArrayMesh am && am.SurfaceGetArrayLen(0) == 3 && ScpcbD.Annex.AnnexDetail.StandInNow(am)) s++; else r++; }
        foreach (var c in n.GetChildren()) { var (a, b) = Shapes(c); r += a; s += b; }
        return (r, s);
    }

    void ItemCheckTick()
    {
        if (!ItemCheckOn || _loadScreen != null || _player == null || ++_icT < 60) return;
        void Look(Node n, string what) { var (r, s) = Shapes(n); _icShapes += r; if (s > 0) _icBad.Add($"{what} ({s} of {r + s})"); }
        if (_icT == 60)
        {
            ScpcbD.Player.PlayerController.GodMode = true; foreach (var it in _facility.Items) { _icSeen++; Look(it, "lying: " + it.Data.Name); }
            var st = ScpcbD.Annex.AnnexDetail.Strays(); GD.Print($"itemcheck: {st.Count} other things INVISIBLE {string.Join("; ", st.GroupBy(x => x).Select(g => g.Key).Take(400))}");
            _icAll = ItemTemplates.All.GroupBy(t => t.Name + t.TempName).Select(g => g.First()).ToList(); return;
        }
        int k = (_icT - 61) / 3, step = (_icT - 61) % 3;
        if (k >= _icAll.Count)
        {
            var st = ScpcbD.Annex.AnnexDetail.Strays(); GD.Print($"itemcheck: at the end {st.Count} other things INVISIBLE {string.Join("; ", st.GroupBy(x => x).Select(g => g.Key).Take(400))}");
            GD.Print($"itemcheck game {++_icGame}: {_icSeen} lying about, {_icAll.Count} kinds put down and held ({_icHeld} show in the hand), {_icShapes} shapes, {_icNone} kinds with none, {_icBad.Count} INVISIBLE {string.Join("; ", _icBad)}");
            GD.Print($"itemcheck memory {System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 >> 20} MB");
            if (_icGame > 1) { GetTree().Quit(); _icT = -100000; return; }
            GameSettings.Launch = true; GameSettings.LaunchSeed = "itemcheck2"; GameSettings.LaunchLoad = ""; LastSeed = null; _icT = -100000; GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene); return;
        }
        var t = _icAll[k];
        if (step == 0)
        {
            var b = _player.GlobalPosition / Units.BlitzToMeters; _icIt = _facility.SpawnItem(t.Name, t.TempName, b.X, b.Y, -b.Z);
            if (Shapes(_icIt) == (0, 0)) { _icNone++; GD.Print($"itemcheck: no shape at all: {t.Name} ({t.TempName})"); }
            Look(_icIt, "put down: " + t.Name); _icIt.Data.Picked = true; _icIt.Visible = false; _inventory.SelectedItem = _icIt;
        }
        else if (step == 2)
        {
            var cam = GetViewport().GetCamera3D(); if (Shapes(cam) != (0, 0)) _icHeld++; Look(cam, "held: " + t.Name);
            _inventory.SelectedItem = null; if (_icIt != null && IsInstanceValid(_icIt)) _facility.RemoveItem(_icIt); _icIt = null;
        }
    }
}
