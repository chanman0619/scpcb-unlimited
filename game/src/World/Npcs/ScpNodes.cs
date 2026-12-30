using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>Every body of CB's own SCPs (and the kitten, SCP-035's mask, the helicopter), kept as they're made. The many
/// "which SCPs are about" looks went through all the children of the scene instead: each look made .NET objects for
/// thousands of plain nodes, and clearing those away was the 10-20 ms pauses (2026-12-29). A new kind of SCP body calls
/// Add(this) in its constructor.</summary>
public static class ScpNodes
{
    static readonly List<Node3D> All = new();
    static readonly bool Check = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--scpnodescheck") >= 0; static int _ok, _bad;
    public static void Add(Node3D n) => All.Add(n);

    /// <summary>All of them in the scene, wherever they hang.</summary>
    public static List<Node3D> InTree() { All.RemoveAll(n => !GodotObject.IsInstanceValid(n)); return All.FindAll(n => n.IsInsideTree()); }

    /// <summary>The ones right under this node, as a list of their own (safe to add and remove while going through it).</summary>
    public static List<Node3D> Under(Node? parent)
    {
        var l = new List<Node3D>(); if (parent == null) return l;
        for (int i = All.Count - 1; i >= 0; i--) if (!GodotObject.IsInstanceValid(All[i])) All.RemoveAt(i);
        foreach (var n in All) if (n.GetParent() == parent) l.Add(n);
        if (Check)
        {
            var old = new HashSet<Node3D>(); foreach (var c in parent.GetChildren()) if (c is Kitten066 or NpcBasic or Npc049 or Npc096 or Npc106 or Npc173 or Npc939 or NpcZombie or Scp035Mask or NpcApache) old.Add((Node3D)c);
            if (old.SetEquals(l)) _ok++; else { _bad++; GD.Print($"[scpnodes] missing {string.Join(",", System.Linq.Enumerable.Except(old, l))} extra {string.Join(",", System.Linq.Enumerable.Except(l, old))}"); }
            if ((_ok + _bad) % 50 == 0) GD.Print($"[scpnodes] {_ok} the same, {_bad} not");
        }
        return l;
    }
}
