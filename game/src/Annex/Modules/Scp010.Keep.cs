using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using ScpcbD.Game;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-010 in a save (user 2026-12-24: "scp-010's collared guard disappeared after the remote died and i reloaded": he was back
/// at his desk without a collar): everyone wearing a collar, wherever they are and whoever's they were, with their number, name,
/// orders and what they carry; the channel the remote is on; the collars taken from the locker; the guard, if he's dead.
/// </summary>
public sealed partial class Scp010
{
    sealed class Worn
    {
        public NpcSaves.NpcSave P = new();
        public string Name = "", Shown = "", Skin = "", Color = "";
        public int Own, Nth, Kind, Num, Mode;   // Own: 1 the guard at the desk, 2 D-4471
        public bool InAnnex, Linked, Tuned, Collar;
        public float HoldYaw, Panic; public float[] Target = new float[3];
    }
    sealed class Kept { public List<Worn> Worn = new(); public List<string> Taken = new(); public int Remote; public NpcSaves.NpcSave? Guard; }
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    NpcHuman? _subject;                                               // D-4471
    readonly List<(Node3D node, Annex.Clickable? click)> _boxes = new();   // the locker's spare collars

    List<NpcHuman> Same(string shown, NpcHuman.Kind kind) => A.Humans.Where(h => GodotObject.IsInstanceValid(h) && h.Type == kind && h.DisplayName == shown).ToList();

    public override void SaveLive(Dictionary<string, string> into)
    {
        var k = new Kept { Remote = _remoteCollar, Taken = _boxes.Where(b => !b.node.Visible).Select(b => b.node.Name.ToString()).ToList() };
        foreach (var w in _wearers)
        {
            var n = w.Npc;
            if (w.Scp != "" || !GodotObject.IsInstanceValid(n) || n.IsQueuedForDeletion()) continue;   // (Able and Iris: Omega-7's)
            k.Worn.Add(new Worn
            {
                P = NpcSaves.PersonOut(n), Name = w.Name, Shown = n.DisplayName, Skin = n.Skin, Color = w.Color.ToHtml(), Kind = (int)n.Type,
                Own = n == _guard ? 1 : n == _subject ? 2 : 0, InAnnex = A.Humans.Contains(n), Nth = Same(n.DisplayName, n.Type).IndexOf(n),
                Num = w.Collar, Mode = (int)(w.Mode is Puppet.Cmd.Attack or Puppet.Cmd.Hunt ? Puppet.Cmd.Hold : w.Mode), HoldYaw = w.Mode is Puppet.Cmd.Attack ? n.Yaw : w.HoldYaw, Panic = w.PanicTimer,
                Target = new[] { w.Target.X, w.Target.Y, w.Target.Z }, Linked = w.Linked, Tuned = w == _tuned, Collar = n.GetNodeOrNull("Collar") is { } c && !c.IsQueuedForDeletion(),
            });
        }
        if (GodotObject.IsInstanceValid(_guard) && _guard.IsDead && !_wearers.Exists(w => w.Npc == _guard)) k.Guard = NpcSaves.PersonOut(_guard);
        into["Annex010.kept"] = JsonSerializer.Serialize(k, Json);
    }

    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        bool joined = ScpcbD.Net.CoopNet.Active && !ScpcbD.Net.CoopNet.IsHost;   // (the host runs them; no name tags of its remote here)
        if (from.TryGetValue("Annex010.kept", out var j) && JsonSerializer.Deserialize<Kept>(j, Json) is { } k)
        {
            _remoteCollar = k.Remote;
            foreach (var (node, click) in _boxes) if (k.Taken.Contains(node.Name.ToString())) { node.Visible = false; if (click != null) click.Removed = true; _collarsLeft--; }
            if (k.Guard != null) NpcSaves.PersonIn(_guard, k.Guard, items);
            var found = new HashSet<NpcHuman>();
            foreach (var s in k.Worn)
            {
                var kind = (NpcHuman.Kind)s.Kind; var at = new Vector3(s.P.Pos[0], s.P.Pos[1], s.P.Pos[2]);
                NpcHuman? n;
                if (s.Own > 0) n = s.Own == 1 ? _guard : _subject;
                else if (!s.InAnnex) n = NpcHuman.All.Where(h => !A.Humans.Contains(h) && !found.Contains(h) && h.Name == s.P.Name).OrderBy(h => h.GlobalPosition.DistanceTo(at)).FirstOrDefault();
                else { var same = Same(s.Shown, kind); n = s.Nth >= 0 && s.Nth < same.Count && !found.Contains(same[s.Nth]) ? same[s.Nth] : same.Find(h => !found.Contains(h)); }
                if (n == null) { n = Human(kind, new Vector3(0, 0, 8), 0, s.Shown); if (s.Skin != "") n.Reskin(s.Skin); }   // (someone their own module doesn't bring back)
                found.Add(n);
                NpcSaves.PersonIn(n, s.P, items);
                if (s.P.Name != "" && !s.P.Name.Contains('@') && n.Name != s.P.Name) n.Name = s.P.Name;
                var c = n.GetNodeOrNull<Node3D>("Collar");
                if (s.Collar && c == null) FitCollar(n); else if (!s.Collar && c != null) { n.RemoveChild(c); c.QueueFree(); }
                var w = _wearers.Find(x => x.Npc == n);
                if (w == null) _wearers.Add(w = new Puppet { Npc = n });
                w.Collar = s.Num; w.Name = s.Name; w.Mode = (Puppet.Cmd)s.Mode; w.HoldYaw = s.HoldYaw; w.PanicTimer = s.Panic; w.Target = new Vector3(s.Target[0], s.Target[1], s.Target[2]);
                if (joined) continue;
                if (s.Linked && !n.IsDead) { Link(w); w.Color = Color.FromHtml(s.Color); if (w.Tag != null) w.Tag.Modulate = w.Color; }
                if (w.Mode == Puppet.Cmd.Goto && !n.IsDead) PlaceMarker(w, w.Target);
                if (s.Tuned && !n.IsDead) _tuned = w;
            }
            GD.Print($"[010] load: {k.Worn.Count} in collars: {string.Join(", ", _wearers.Select(w => $"#{w.Collar} {w.Name} {w.Mode} at {w.Npc.GlobalPosition:0.0}{(w.Npc.IsDead ? " dead" : "")}"))}");
        }
        // saves from before this: the facility's people still have the mark of a collar, but none on, and stood there for good
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.WearsScp || h.Is035 || h.Role != HumanRole.None || h.State != 99 || A.Humans.Contains(h) || _wearers.Exists(w => w.Npc == h)) continue;
            int free = 2; while (_wearers.Exists(w => w.Collar == free) && free < 7) free++;
            FitCollar(h);
            var w2 = new Puppet { Npc = h, Collar = free, Mode = Puppet.Cmd.Hold, HoldYaw = h.Yaw, Name = h.Type == NpcHuman.Kind.Guard ? "Guard" : h.DisplayName };
            _wearers.Add(w2); if (!joined) Link(w2);
            GD.Print($"[010] load: an older save: {h.Name} is on collar #{free} again");
        }
    }

    // ---------------------------------------------------------------- tests

    /// <summary>keep / keepdead: the guard and a facility Class-D collared, given something, led out of the room; keepdead: the
    /// remote's battery dies. Then the run saves (--savetest). keepstate: after the load, who is wearing what.</summary>
    bool KeepTest(string arg)
    {
        if (arg is not ("keep" or "keepdead" or "keepstate")) return false;
        var tree = (SceneTree)Engine.GetMainLoop();
        void After(double s, System.Action a) => tree.CreateTimer(s).Timeout += () => { using var f = ScpcbD.Player.Players.FocusOn(Player); a(); };
        void Log(string what) => GD.Print($"[st] 010 {what}: remote {Remote()?.Data.State:0.0} on #{_remoteCollar}, tuned {_tuned?.Name ?? "-"}, collars left {_collarsLeft} | " + string.Join(" | ", _wearers.Where(w => GodotObject.IsInstanceValid(w.Npc)).Select(w =>
            $"#{w.Collar} {w.Name} {w.Mode} {w.Npc.Type} at {L(w.Npc.GlobalPosition):0.0} dead {w.Npc.IsDead} collar {w.Npc.GetNodeOrNull("Collar") != null} wears {w.Npc.WearsScp} linked {w.Linked} pack [{string.Join(",", w.Items.Where(GodotObject.IsInstanceValid).Select(i => i.Data.TempName))}]")));
        for (int i = 1; i <= 8; i++) { int n = i; After(i * 2, () => Log($"{arg} t{n * 2}")); }
        if (arg == "keepstate") return true;
        var r = Item("SCP-010-1 Remote", "scp010remote", PlayerLocal + Vector3.Up); r.Data.State = 100; Inv.PickItem(r);
        TakeCollar(_boxes[0].node); if (_boxes[0].click is { } ck) ck.Removed = true;
        var d = NpcHuman.All.FirstOrDefault(h => !A.Humans.Contains(h) && !h.IsDead && h.Role == HumanRole.ClassD);
        foreach (var (h, num) in new[] { (_guard, 8), (d, 9) })
        {
            if (h == null) { GD.Print("[st] 010 no facility Class-D here"); continue; }
            if (h.Autonomous) { h.Role = HumanRole.None; h.Release(); }
            h.State = 99; FitCollar(h); h.Stash(Item("First Aid Kit", "firstaid", PlayerLocal + Vector3.Up));
            var w = new Puppet { Npc = h, Collar = num, Mode = Puppet.Cmd.Hold, HoldYaw = h.Yaw, Name = h == _guard ? "Guard" : h.DisplayName };
            _wearers.Add(w); Link(w);
        }
        Rename(_wearers.Find(w => w.Npc == _guard)!, "Steve");
        _remoteCollar = 8; Retune();
        if (_tuned != null) { _guard.GlobalPosition = W(new Vector3(0, 0.7f, 2)); _tuned.Mode = Puppet.Cmd.Follow; }
        if (arg == "keepdead") After(3, () => { r.Data.State = 0; GD.Print("[st] 010 the remote's battery is dead"); });
        return true;
    }
}
