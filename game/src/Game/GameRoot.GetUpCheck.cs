using System;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>--getupcheck: everybody's model, lying every way round (each way down they have, rolled a full circle about their own length), got up off the floor step by
/// step: does any joint jump, go through the floor, or a hand or foot slide while there's weight on it, and does it begin as they lay and end as they stand?</summary>
public partial class GameRoot
{
    NpcHuman? _koN;
    void GetUpCheckTick()
    {
        // --netko: every nine seconds whoever is nearest is knocked out for a moment (a joined player's machine shows them getting up: --risenlog there)
        if (Array.IndexOf(CmdArgs.All, "--netko") >= 0 && _frames > 1400 && _frames % 630 == 0 && NpcHuman.All.Where(h => IsInstanceValid(h) && h.Visible && h.Autonomous && !h.Down && h.PdState <= 0).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault() is { } ko) { _koN = ko; ko.KnockOut(); ko.KnockedOut = NpcHuman.RiseTicks + 120; GD.Print($"[rise] {_frames}: {ko.Name} knocked out"); }
        if (_koN != null && IsInstanceValid(_koN) && _frames % 70 == 0) GD.Print($"[rise] host {_koN.Name} f {_koN.Frame:0} at {_koN.GlobalPosition:0.00}");
        if (_frames != 160 || Array.IndexOf(CmdArgs.All, "--getupcheck") < 0) return; int bad = 0, all = 0;
        foreach (var (kind, model, frames, stand) in new[] { (NpcHuman.Kind.ClassD, "classd.b3d", new[] { 19f, 10 }, 210f), (NpcHuman.Kind.Clerk, "clerk.b3d", new[] { 19f }, 210), (NpcHuman.Kind.Guard, "guard.b3d", new[] { 286f, 288, 270 }, 77) })
        {
            var path = GamePaths.Resolve("GFX\\npcs\\" + model); var o = ScpcbD.World.ModelBuilder.Instantiate(path); if (o == null) { GD.Print($"[getup] no {model}"); continue; }
            AddChild(o); NpcHuman.DressBody(o, (int)kind, "GFX\\npcs\\" + model, "", "", ""); var an = ScpcbD.World.ModelAnimator.For(o, ScpcbD.World.ModelBuilder.GetData(path)!)!; var sk = (Skeleton3D)o.FindChildren("*", "Skeleton3D", true, false)[0]; an.SetFrame(stand);
            var rig = RisenBody.Rig.Measure(sk, sk.GlobalTransform, 0); if (rig == null) { bad++; continue; }
            foreach (float fr in frames) for (int roll = 0; roll < 360; roll += 30) foreach (bool dead in new[] { false, true }) for (int seed = 0; seed < 2; seed++)
            {
                an.Invalidate(); an.SetFrame(fr); var g = Enumerable.Range(0, sk.GetBoneCount()).Select(b => sk.GetBoneGlobalPose(b)).ToArray(); Vector3 W(RisenBody.P p) => sk.GlobalTransform * g[rig.Bone[(int)p]].Origin;
                var hip = (W(RisenBody.P.ThighL) + W(RisenBody.P.ThighR)) / 2; var ax = (W(RisenBody.P.Neck) - hip).Normalized(); var r = new Basis(ax, Mathf.DegToRad(roll)); var s0 = sk.GlobalTransform; var t = new Transform3D(r * s0.Basis, hip + r * (s0.Origin - hip));
                float low0 = Mathf.Min((t * g[rig.Bone[0]].Origin).Y, (t * g[rig.Bone[(int)RisenBody.P.Neck]].Origin).Y); t.Origin += Vector3.Up * (0.12f - low0); low0 = Enumerable.Range(0, RisenBody.N).Where(i => rig.Bone[i] >= 0).Min(i => (t * g[rig.Bone[i]].Origin).Y);   // (on its trunk: a limb can be under the floor, that's only this turning about)
                var up = RisenBody.RiseOf(rig, t, b => g[b], 0, null, dead, seed * 3 + roll); var was = new Vector3[RisenBody.N]; float jump = 0, low = 9, slip = 0, start = 0, end = 0, spin = 0; string where = "", lowAt = "", spinAt = ""; var turn = new Basis[RisenBody.N]; const int Steps = NpcHuman.RiseTicks;
                for (int k = 0; k <= Steps; k++)
                {
                    float u = k / (float)Steps; up.Solve(u);
                    for (int i = 0; i < RisenBody.N; i++)
                    {
                        if (rig.Bone[i] < 0) continue; var at = up.Joint((RisenBody.P)i);
                        if (k == 0 && (t * g[rig.Bone[i]].Origin).Y > 0.06f) start = Mathf.Max(start, at.DistanceTo(t * g[rig.Bone[i]].Origin)); if (k > 0) { float d = at.DistanceTo(was[i]); if (d > jump) { jump = d; where = $"{(RisenBody.P)i} at {u:0.00}"; } float sp = Mathf.RadToDeg(up.Turn[i].GetRotationQuaternion().AngleTo(turn[i].GetRotationQuaternion())); if (sp > spin) { spin = sp; spinAt = $"{(RisenBody.P)i} at {u:0.00}"; } }
                        if (u > 0.2f && at.Y < low) { low = at.Y; lowAt = $"{(RisenBody.P)i} at {u:0.00}"; } was[i] = at; turn[i] = up.Turn[i];
                    }
                }
                for (int i = 0; i < RisenBody.N; i++) { var q = new Basis(Vector3.Up, Mathf.Atan2(up.Face.X, up.Face.Z) - Mathf.Atan2(rig.Front.X, rig.Front.Z)); end = Mathf.Max(end, Mathf.RadToDeg(up.Turn[i].GetRotationQuaternion().AngleTo(q.GetRotationQuaternion()))); }
                all++; bool no = jump > 0.075f || low < Mathf.Min(-0.03f, low0 - 0.01f) || start > 0.08f || end > 1 || spin > 18 || float.IsNaN(jump); if (no) bad++;
                if (no || roll % 90 == 0 && !dead && seed == 0) GD.Print($"[getup] {(no ? "BAD " : "")}{kind} {fr} rolled {roll}{(dead ? " dead" : "")} {seed}: {up.How}; fastest {jump * 7000 / 100:0.0} m/s ({where}), turns {spin:0.0} deg a tick ({spinAt}), lowest {low:0.00} ({lowAt}), begins {start:0.000} m off, ends {end:0.0} deg off");
            }
            o.QueueFree();
        }
        GD.Print($"[getup] {all} ways up, {bad} bad"); GetTree().Quit();
    }
}
