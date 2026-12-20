using Godot;
using System.Linq;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

public partial class GameRoot
{
    /// <summary>--buttonsweep: every door button tried from a ring of standing spots in front of it, with
    /// Interaction's own pick ray (camera to button, 0.6 units, walls/buttons/doors, must hit that button's
    /// pick). Buttons no spot can press are listed (user report 2026-12-12: "some door buttons in hcz do not
    /// work"). Quits when done.</summary>
    void ButtonSweep()
    {
        if (_frames == 3) SnapButtons();
        if (_frames == 150 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--buttonfloat")) is { } bfa) ButtonFloat(bfa.Contains('=') ? bfa[(bfa.IndexOf('=') + 1)..] : "");
        if (_frames != 150 || !CmdArgs.All.Contains("--buttonsweep")) return;
        var space = GetWorld3D().DirectSpaceState;
        float k = Units.BlitzToMeters;
        int n = 0, bad = 0;
        var byRoom = new System.Collections.Generic.Dictionary<string, int>();
        string[] zn = { "LCZ", "HCZ", "EZ" };
        // how high the player's middle stands over the floor, measured
        var pdown = space.IntersectRay(Ray.Q(_player.GlobalPosition, _player.GlobalPosition + Vector3.Down * 3f, 1u, new Godot.Collections.Array<Rid> { _player.GetRid() }));
        float standOff = pdown.Count > 0 ? _player.GlobalPosition.Y - ((Vector3)pdown["position"]).Y + 0.02f : 0.62f;
        GD.Print($"buttonsweep: player stands {standOff:0.00} m over the floor");
        var capQ = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = 0.15f * k * 0.9f, Height = 0.6f * k * 0.9f }, CollisionMask = 1 | DoorNode.DoorLayer | DoorNode.PlayerOnlyLayer };
        foreach (var dn in _facility.Doors)
            for (int i = 0; i < 2; i++)
            {
                var pick = dn.ButtonPicks[i];
                if (pick == null) continue;
                n++;
                var bp = pick.GlobalPosition;
                float floor = dn.Data.Y * k;
                // strict: only spots the player can stand on (floor under it, the capsule clear), at the
                // player's own height; Interaction's 0.7-unit reach measured from the body
                bool ok = false;
                for (int a = 0; a < 32 && !ok; a++)
                    foreach (float r in new[] { 0.2f, 0.35f, 0.5f, 0.65f })
                    {
                        float ang = a * Mathf.Tau / 32;
                        var top = new Vector3(bp.X + Mathf.Cos(ang) * r * k, floor + 1.0f, bp.Z + Mathf.Sin(ang) * r * k);
                        var down = space.IntersectRay(Ray.Q(top, top + Vector3.Down * 1.6f, 1u));
                        if (down.Count == 0) continue;
                        var origin = (Vector3)down["position"] + Vector3.Up * standOff;
                        capQ.Transform = new Transform3D(Basis.Identity, origin);
                        if (space.IntersectShape(capQ, 1).Count > 0) continue;
                        if (ScpcbD.Player.Interaction.CanPick(space, origin + Vector3.Up * 0.6f * k, pick, _player.GetRid(), dn.Data.ButtonYaw[i])) { ok = true; break; }
                    }
                if (ok) continue;
                bad++;
                var d = dn.Data;
                // why: from straight out in front of the button face, standing, what the pick ray meets
                {
                    float yaw = Mathf.DegToRad(d.ButtonYaw[i]);
                    string why = "";
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        var fwd = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * sgn; // try both, the model's front is unknown
                        var at = new Vector3(bp.X, floor, bp.Z) + fwd * 0.4f * k;
                        var down = space.IntersectRay(Ray.Q(at + Vector3.Up * 1f, at + Vector3.Down * 0.6f, 1u));
                        var origin = (down.Count > 0 ? (Vector3)down["position"] : at) + Vector3.Up * standOff;
                        capQ.Transform = new Transform3D(Basis.Identity, origin);
                        var blk = space.IntersectShape(capQ, 4);
                        var from = origin + Vector3.Up * 0.6f * k;
                        var hit = space.IntersectRay(Ray.Q(from, from + (bp - from).Normalized() * 0.6f * k, 1 | DoorNode.ButtonLayer | DoorNode.DoorLayer));
                        string hn = hit.Count == 0 ? "nothing" : hit["collider"].AsGodotObject() is Node hnode ? $"{hnode.GetParent()?.Name}/{hnode.Name} at {((Vector3)hit["position"] - bp).Length():0.00}m from btn" : "?";
                        why += $" [{(sgn > 0 ? "+" : "-")}: floor {(down.Count > 0 ? "yes" : "no")}, capsule blocked by {string.Join(",", blk.Select(b => b["collider"].AsGodotObject() is Node bn ? bn.GetParent()?.Name + "/" + bn.Name : "?"))}, ray hits {hn}]";
                    }
                    GD.Print($"buttonsweep why #{d.Index}/{i}:{why}");
                }
                string rn = d.Room?.Template.Name ?? "?";
                string z = d.Room != null && d.Room.Zone is >= 1 and <= 3 ? zn[d.Room.Zone - 1] : "?";
                byRoom[z + " " + rn] = (byRoom.TryGetValue(z + " " + rn, out int c) ? c : 0) + 1;
                GD.Print($"buttonsweep: dead button {i} door #{d.Index} in {z} {rn} at ({d.X:0.0},{d.Y:0.0},{d.Z:0.0}) btn y {bp.Y / k - d.Y:0.00} key {d.KeyCard} code '{d.Code}' kind {d.Kind}");
                {
                    var mb = ScpcbD.Player.Interaction.MountBack(bp);
                    var front = new Vector3(Mathf.Sin(Mathf.DegToRad(d.ButtonYaw[i])), 0, Mathf.Cos(Mathf.DegToRad(d.ButtonYaw[i])));
                    var hh = space.IntersectRay(Ray.Q(bp, bp + mb * 0.1f, 1u));
                    GD.Print($"buttonsweep mount #{d.Index}/{i}: back {mb.ToString("0.00")} yawdir {front.ToString("0.00")} hits {(hh.Count > 0 && hh["collider"].AsGodotObject() is Node hn ? hn.GetParent()?.Name + "/" + hn.Name + " n " + ((Vector3)hh["normal"]).ToString("0.00") : "-")}");
                }
            }
        {
            int same = 0, opp = 0, none = 0, other = 0;
            foreach (var dn2 in _facility.Doors)
                for (int j = 0; j < 2; j++)
                {
                    if (dn2.ButtonPicks[j] is not { } pk) continue;
                    ScpcbD.Player.Interaction.BehindMount(space, pk.GlobalPosition, pk.GlobalPosition + Vector3.Up, _player.GetRid(), (pk.GetParent() as Node3D)?.GlobalBasis);
                    var mb = ScpcbD.Player.Interaction.MountBack(pk.GlobalPosition);
                    var fr = new Vector3(Mathf.Sin(Mathf.DegToRad(dn2.Data.ButtonYaw[j])), 0, Mathf.Cos(Mathf.DegToRad(dn2.Data.ButtonYaw[j])));
                    if (mb.LengthSquared() < 0.01f) none++; else if (mb.Dot(fr) > 0.7f) same++; else if (mb.Dot(fr) < -0.7f) opp++; else other++;
                }
            GD.Print($"buttonsweep mounts: back==yawdir {same}, back==-yawdir {opp}, none {none}, other {other}");
        }
        GD.Print($"buttonsweep: {n} buttons, {bad} unpressable; by room: " + string.Join(", ", byRoom.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
        GetTree().Quit();
    }

    /// <summary>--buttonfloat[=room]: every door button with no wall right behind it (user 2026-12-12:
    /// "the buttons at room2servers are floating"). Rays out of the button's back along its local axes.</summary>
    void ButtonFloat(string room)
    {
        var space = GetWorld3D().DirectSpaceState;
        int n = 0, bad = 0;
        foreach (var dn in _facility.Doors)
            for (int i = 0; i < 2; i++)
            {
                if (dn.Buttons[i] is not { } b) continue;
                var r = _facility.RoomAt(b.GlobalPosition);
                string rn = r?.Template.Name ?? "-";
                if (room != "" && rn != room) continue;
                n++;
                var bp = b.GlobalPosition;
                float best = 9; string dir = "";
                foreach (var (ax, name) in new[] { (b.GlobalBasis.Z, "+z"), (-b.GlobalBasis.Z, "-z"), (b.GlobalBasis.X, "+x"), (-b.GlobalBasis.X, "-x") })
                {
                    var hit = space.IntersectRay(Ray.Q(bp, bp + ax.Normalized() * 0.6f, 1u));
                    if (hit.Count > 0) { float dd = ((Vector3)hit["position"]).DistanceTo(bp); if (dd < best) { best = dd; dir = name; } }
                }
                bool fl = best > 0.06f;
                if (fl) bad++;
                if (fl || room != "")
                    GD.Print($"buttonfloat: {(fl ? "FLOAT" : "ok   ")} {rn} door@({dn.Data.X:0.0},{dn.Data.Z:0.0}) ang {dn.Data.Angle} btn{i} wall {(best > 8 ? "none" : $"{best * 100:0} cm {dir}")} pos {bp.ToString("0.00")}");
            }
        GD.Print($"buttonfloat: {bad} of {n} buttons have no wall within 6 cm");
    }

    /// <summary>Door buttons that stand 6-12 cm proud of the wall behind them (CB placed them by door, not
    /// by wall: room2servers, room2doors, room1archive, room2poffices, room2ccont, room3gw) are pushed back
    /// to the usual 5 cm (user 2026-12-12: "the buttons at room2servers are floating").</summary>
    void SnapButtons()
    {
        var space = GetWorld3D().DirectSpaceState;
        int moved = 0;
        foreach (var dn in _facility.Doors)
            for (int i = 0; i < 2; i++)
            {
                if (dn.Buttons[i] is not { } b) continue;
                var bp = b.GlobalPosition;
                float best = 9; Vector3 dir = Vector3.Zero;
                foreach (var ax in new[] { b.GlobalBasis.Z.Normalized(), -b.GlobalBasis.Z.Normalized() })
                {
                    var hit = space.IntersectRay(Ray.Q(bp, bp + ax * 0.2f, 1u));
                    if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(bp) is var dd && dd < best) { best = dd; dir = ax; }
                }
                if (best <= 0.055f || best > 0.12f) continue;
                b.GlobalPosition = bp + dir * (best - 0.05f);
                moved++;
            }
        if (moved > 0) GD.Print($"buttons: {moved} pushed back against their walls");
    }
}

public partial class GameRoot
{
    /// <summary>--dooroverlap: doors standing in (nearly) the same spot, and door buttons / keypads that overlap
    /// each other (user report 2026-12-20 on seed mq3xbtgwpg33h: "a door overlayed by a door, the button and keypad
    /// overlayed each other"). Logs every pair and quits.</summary>
    void DoorOverlapAudit()
    {
        if (_frames != 160 || !CmdArgs.All.Contains("--dooroverlap")) return;
        float k = Units.BlitzToMeters;
        var doors = _facility.Doors.Where(d => IsInstanceValid(d)).ToList();
        string Where(DoorNode d) => $"#{d.Data.Index} {d.Data.Room?.Template.Name ?? _facility.RoomAt(d.GlobalPosition)?.Template.Name ?? "-"} kind {d.Data.Kind} key {d.Data.KeyCard} code '{d.Data.Code}' at ({d.Data.X:0.0},{d.Data.Y:0.0},{d.Data.Z:0.0}) ang {d.Data.Angle}";
        int dd = 0, bb = 0;
        for (int a = 0; a < doors.Count; a++)
            for (int b = a + 1; b < doors.Count; b++)
            {
                var pa = doors[a].GlobalPosition; var pb = doors[b].GlobalPosition;
                float dist = pa.DistanceTo(pb);
                if (dist < 0.6f * k)
                {
                    dd++;
                    GD.Print($"dooroverlap: DOORS {dist:0.00} m apart: {Where(doors[a])}  <->  {Where(doors[b])}");
                }
            }
        var btns = new System.Collections.Generic.List<(DoorNode d, int i, Node3D n)>();
        foreach (var d in doors) for (int i = 0; i < 2; i++) if (d.Buttons[i] is { } n && IsInstanceValid(n) && n.IsVisibleInTree()) btns.Add((d, i, n));
        for (int a = 0; a < btns.Count; a++)
            for (int b = a + 1; b < btns.Count; b++)
            {
                float dist = btns[a].n.GlobalPosition.DistanceTo(btns[b].n.GlobalPosition);
                if (dist >= 0.15f) continue;
                bb++;
                GD.Print($"dooroverlap: BUTTONS {dist * 100:0} cm apart: btn{btns[a].i} ({btns[a].n.Name}) of {Where(btns[a].d)}  <->  btn{btns[b].i} ({btns[b].n.Name}) of {Where(btns[b].d)}");
            }
        GD.Print($"dooroverlap: {doors.Count} doors, {btns.Count} buttons; {dd} door pairs and {bb} button pairs overlap");
        GetTree().Quit();
    }
}
