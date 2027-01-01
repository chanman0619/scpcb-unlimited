using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// An event room of one hostile, roaming SCP, as CB has them for SCP-173, 106 and 096 (user 2026-12-30: "give every hostile
/// roaming scp its own event room ... should only trigger if the scp has breached containment ... each seed should have one of each",
/// and "unique in which they show each of the hostile scp's unique scp ability"). It is a hallway cell with an open doorway at either end
/// (HallRoomSpecs.Events), dressed here. The SCP in it is the real one, brought there, never a copy; nothing happens while it's
/// contained, dead, busy with somebody or watched by anybody. Once a game.
/// Frame: as a module's: z runs from 0 at one doorway to Depth at the other, x across, the floor at y 0.
/// </summary>
public abstract partial class EventRoom : AnnexModule
{
    /// <summary>The SCP it belongs to.</summary>
    public abstract string Scp { get; }
    public sealed override string Number => "ev" + Scp;
    public string RoomName => HallRoomSpecs.Prefix + Number;
    public override string Title => "";
    public override float Width => 9f;
    public override float Depth => 15.6f;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 0, 0.6f), new Vector3(0, 1.2f, 9));
    protected static readonly bool Log = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;

    public enum Phase { Waiting, Running, Over }
    public Phase Now { get; private set; }
    /// <summary>Seconds since it began.</summary>
    protected float T { get; private protected set; }
    /// <summary>The player came in by the far doorway (z = Depth).</summary>
    protected bool Far { get; private protected set; }
    bool _in; float _empty;

    /// <summary>A spot 'along' metres in from the doorway the player came by, x to the same hand either way.</summary>
    protected Vector3 In(float x, float along, float y = 0) => new(Far ? -x : x, y, Far ? Depth - along : along);
    /// <summary>How far in from that doorway the player is.</summary>
    protected float Along => Far ? Depth - PlayerLocal.Z : PlayerLocal.Z;
    protected float YawIn => Far ? 180 : 0;

    // ---- what each room says about its SCP
    /// <summary>It is out of its cell, alive and not at somebody already.</summary>
    protected abstract bool Out { get; }
    /// <summary>Where it is (not brought here from under somebody's eyes).</summary>
    protected abstract Vector3 ScpAt { get; }
    /// <summary>How far in the player is when it begins.</summary>
    /// <summary>Test: --ev-hold=SEC, none begins before the game has been up that long (so that a joined player is there for it).</summary>
    static readonly ulong _holdOff = Array.Find(ScpcbD.Core.CmdArgs.All, q => q.StartsWith("--ev-hold=")) is { } eh ? ulong.Parse(eh[10..]) * 1000 : 0;
    protected virtual float StartAt => 2.6f;
    /// <summary>Seconds it goes on with nobody in the room. Then the SCP is off about the place and the room is done with: each plays once (user 2026-12-30)...</summary>
    protected virtual float Patience => 3;
    /// <summary>...but for an SCP that stays in its room, waiting for whoever comes back.</summary>
    protected virtual bool Stays => false;
    protected abstract void Begin();
    /// <summary>One tick of it; false when it's over.</summary>
    protected abstract bool Run(float dt, float ft);
    /// <summary>It's over, or everybody has left: the SCP goes back to its own ways.</summary>
    protected abstract void End(bool left);
    /// <summary>A game loaded after it: the room as it was left.</summary>
    protected virtual void Aftermath() { }
    /// <summary>The test wing: as if it had never happened.</summary>
    protected virtual void Again() { }
    /// <summary>Anything else that has to be so before it can begin.</summary>
    protected virtual bool Ready => true;
    /// <summary>What moves in here whatever happens (only while somebody is near).</summary>
    protected virtual void Idle(float dt) { }
    /// <summary>The test wing's button: its SCP out, however long that would have taken.</summary>
    protected virtual void LetOut(AnnexModule m) { if (!m.CanBreach || !m.ForceBreach()) m.OutTest(); }

    protected T? Its<T>() where T : AnnexModule => A.Modules.OfType<T>().FirstOrDefault();
    /// <summary>It's in the game at all (SCP-008-1 is no annex module, but CB's own).</summary>
    internal virtual bool Known => A.Modules.Any(m => m.Number == Scp);
    protected virtual string About => A.Modules.Find(m => m.Number == Scp)?.Describe() ?? "";
    bool Free => Known && !Scp170.Holds(Scp) && !Scp158.Holds(Scp) && Out;

    /// <summary>Somewhere a good way off that can be walked to: where it is once its part here is over (or the doorway the player didn't come by).</summary>
    /// And never near a player: in the wing "the other doorway" was the one they had just left by (SCP-140's men stood behind the user; 2026-12-30).
    protected Vector3 Gone()
    {
        float Off(Vector3 at) => Players.All.Count == 0 ? at.DistanceTo(Player.GlobalPosition) : Players.All.Min(p => p.GlobalPosition.DistanceTo(at));
        for (int i = 0; i < 10; i++) if (AnnexWorld.Somewhere(A, W(In(0, Depth - 0.6f)), _ => true, 14, 60) is { } s) { if (Off(s) > 16 && !Watched(s)) return s; } else break;
        var at = new List<Vector3> { W(new Vector3(0, 0, 0.6f)), W(new Vector3(0, 0, Depth - 0.6f)) }; if (A.Modules.Find(q => q.Number == Scp) is { } m) at.Add(m.W(new Vector3(0, 0, m.Depth * 0.5f)));
        return at.MaxBy(Off);
    }

    /// <summary>Somebody is looking at a spot from within 30 m.</summary>
    protected bool Watched(Vector3 at)
    {
        foreach (var p in Players.All.Count > 0 ? (IEnumerable<PlayerController>)Players.All : new[] { Player })
        {
            if (p.KillTimer < 0 || p.EyesClosed) continue;
            var eye = p.Camera.GlobalPosition; var to = at + Vector3.Up - eye; float d = to.Length();
            if (d < 30 && to.Dot(-p.Camera.GlobalBasis.Z) > d * 0.4f && !ScpcbD.Core.Ray.Hits(A.GetWorld3D().DirectSpaceState, eye, at + Vector3.Up, 1 | DoorNode.DoorLayer)) return true;
        }
        return false;
    }

    public sealed override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f; bool inside = PlayerInside;
        ShutDoors(dt);
        if (Now != Phase.Running && !inside && PlayerLocal.DistanceTo(new Vector3(0, 0, Depth / 2)) > 30) { _in = false; return; }
        Idle(dt); Motion(dt);
        if (Now == Phase.Waiting)
        {
            if (!inside) _in = false; else if (!_in) { _in = true; _ready = Free; if (!_opened) Far = PlayerLocal.Z > Depth / 2; }
            int by = Opened(); if (Time.GetTicksMsec() < _holdOff) return;
            if (_resume) { if (!Free || Player.KillTimer < 0) return; _resume = false; by = -1; Far = PlayerLocal.Z > Depth / 2; Start(true, ", as it was saved"); return; }
            if (by >= 0 && !inside) Far = by == 1;
            // (an end with no door to it: as they come in)
            else if (!inside || _doors[Far ? 1 : 0] != null || !_ready || Along < StartAt) return;
            if (Player.KillTimer < 0 || !Free || !Ready || Watched(ScpAt)) return;
            Start(inside, by >= 0 ? ", at the door" : ""); return;
        }
        if (Now != Phase.Running) return;
        T += dt; _empty = inside ? 0 : _empty + dt; _entered |= inside;
        // opened and not gone into: it goes on for them to see, and once nobody is looking its SCP is off elsewhere
        bool left = !Stays && (_entered ? _empty > Patience : _empty > 12 && !Seen());
        if (!left && Run(dt, ft)) return;
        Now = Phase.Over; End(left);
        if (Log) GD.Print($"[event] SCP-{Scp}'s room over after {T:0.0} s{(left ? " (nobody in it)" : "")}");
    }

    void Start(bool entered, string how)
    {
        Now = Phase.Running; T = 0; _empty = 0; _entered = entered;
        if (Log) GD.Print($"[event] SCP-{Scp}'s room begins (from the {(Far ? "far" : "near")} end{how})");
        Begin();
    }

    // ---- the doors (user 2026-12-30: it starts as the door is opened, "so the pop-in is not noticed")
    readonly DoorNode?[] _doors = new DoorNode?[2]; readonly bool[] _was = new bool[2]; readonly float[] _openFor = new float[2]; bool _entered, _ready, _opened; float _doorT;
    /// <summary>The door at the near end and the one at the far end.</summary>
    internal void SetDoors(DoorNode? near, DoorNode? far) { _doors[0] = near; _doors[1] = far; for (int i = 0; i < 2; i++) _was[i] = _doors[i]?.Open == true; }
    internal DoorNode? DoorAt(bool far) => _doors[far ? 1 : 0];
    /// <summary>Which door has this moment been opened with a player outside it; -1 none. It hasn't moved yet: nothing of the room is to be seen.</summary>
    int Opened()
    {
        int by = -1; for (int i = 0; i < 2; i++)
        {
            if (_doors[i] is not { } d || !GodotObject.IsInstanceValid(d)) continue; bool open = d.Open;
            if (open && !_was[i] && d.OpenState < 25 && Players.All.Any(p => p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(d.GlobalPosition) < 5.5f && (i == 0 ? L(p.GlobalPosition).Z < 0.2f : L(p.GlobalPosition).Z > Depth - 0.2f)) && !(_doors[1 - i]?.Open == true && Seen())) by = i;
            _was[i] = open;
        }
        _opened = by >= 0; return by;
    }
    /// <summary>Somebody can see into the room.</summary>
    bool Seen() { foreach (float z in new[] { 1.5f, Depth / 2, Depth - 1.5f }) if (Watched(W(new Vector3(0, 0, z)))) return true; return false; }
    /// <summary>One that somebody has left open is shut again while no player is about, so that it can be opened.</summary>
    void ShutDoors(float dt)
    {
        if (Now != Phase.Waiting || (_doorT += dt) < 1) return; float t = _doorT; _doorT = 0;
        for (int i = 0; i < 2; i++)
        {
            if (_doors[i] is not { } d || !GodotObject.IsInstanceValid(d)) continue; if (!d.Open) { _openFor[i] = 0; _was[i] = false; continue; } if ((_openFor[i] += t) < 8) continue; var at = d.GlobalPosition;
            if (Players.All.Any(p => p.GlobalPosition.DistanceTo(at) < 11) || NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && h.GlobalPosition.DistanceSquaredTo(at) < 6)) continue; d.Open = false; _openFor[i] = 0; _was[i] = false;
        }
    }

    public sealed override void SaveLive(Dictionary<string, string> into) { if (Now != Phase.Waiting || _resume) into["AnnexEv." + Scp] = _resume || Now == Phase.Running && Stays ? "stays" : "1"; }
    bool _resume;   // (saved with its SCP waiting in it: it waits there again)
    public sealed override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("AnnexEv." + Scp, out var was)) return; if (was == "stays") { _resume = true; return; } Now = Phase.Over; Aftermath(); }
    public override string Describe() => $"event {Scp} {Now} {T:0.0}s free {Free} watched {(Known && Out ? Watched(ScpAt) : false)}";

    // ---------------------------------------------------------------- all of them

    public static List<EventRoom> All() => new() { new Ev054(), new Ev080(), new Ev098(), new Ev137(), new Ev157(), new Ev056(), new Ev082(),
        new Ev017(), new Ev019(), new Ev023(), new Ev058(), new Ev060(), new Ev121(), new Ev075(), new Ev088(), new Ev008(), new Ev149(), new Ev153(), new Ev165(), new Ev140(), new Ev150(), new Ev160(), new Ev966(), new Ev200() };

    internal Node3D? WingShell;
    /// <summary>The test wing: the way in, and the two buttons by it.</summary>
    internal void WingPanel()
    {
        float x = Width / 2;
        const float Zp = -0.42f;   // (outside the door: it starts as that opens)
        Kit.Plate($"EVENT ROOM\nSCP-{Scp}", new Vector3(1.95f, 2.3f, Zp - 0.006f), 180, 0.9f, AnnexPlates.Style.White);
        void Button(float z, string label, Color c, Action act)
        {
            Kit.Box(new Vector3(z, 1.35f, Zp - 0.03f), new Vector3(0.2f, 0.2f, 0.06f), AnnexMesh.Solid(new Color(0.25f, 0.26f, 0.28f), 0.6f), 1f, false);
            Kit.Box(new Vector3(z, 1.35f, Zp - 0.07f), new Vector3(0.11f, 0.11f, 0.03f), AnnexMesh.Solid(c, 0.5f), 1f, false);
            Kit.Plate(label, new Vector3(z, 1.66f, Zp - 0.006f), 180, 0.62f, AnnexPlates.Style.Black);
            ClickBox(new Vector3(z, 1.35f, Zp - 0.06f), new Vector3(0.16f, 0.16f, 0.09f), 2f, act);
        }
        Button(1.65f, $"LET SCP-{Scp}\nOUT", new Color(0.65f, 0.1f, 0.08f), () =>
        {
            var m = A.Modules.Find(q => q.Number == Scp)!; if (!Known) { Say($"SCP-{Scp} isn't in this wing.", 4); return; }
            if (!Out) LetOut(m);
            Say(Out ? $"SCP-{Scp} is out. Open the door." : $"SCP-{Scp} is on its way out. Give it a moment.", 4);
        });
        Button(2.25f, "START OVER", new Color(0.1f, 0.4f, 0.16f), () => Restart());
    }
    internal void Restart() { if (Now == Phase.Running) End(true); Still(); Now = Phase.Waiting; T = 0; _in = _resume = false; Again(); foreach (var d in _doors) if (d != null) d.Open = false; Say("The room is as it was. The doors are shut: open one.", 3); }

    public override int StepTest => 40;
    int _step, _waits;
    /// <summary>"go[:far]": its SCP out, the player in the doorway, then walked slowly in; the room's own words after that (TestStep).</summary>
    public override void Test(string arg)
    {
        if (_step == 2 && !Free && !arg.EndsWith("held") && ++_waits < 25) return;   // (not out yet)
        if (_step == 2 && Time.GetTicksMsec() < _holdOff) return;
        _step++; var m = A.Modules.Find(q => q.Number == Scp)!; if (!Known) { GD.Print($"[evtest] no SCP-{Scp}"); return; }
        bool far = arg.StartsWith("far"); Vector3 At(float along) => W(new Vector3(0, 0.7f, far ? Depth - along : along)); float yaw = Mathf.DegToRad(RootYawDeg + (far ? 0 : 180));
        if (_step == 1) { if (!Out && !arg.EndsWith("held")) LetOut(m); Player.Teleport(At(-1.7f), yaw); }
        else if (_step == 3) { if (DoorAt(far) is { } d) d.Open = true; GD.Print($"[evtest] door {DoorAt(far) != null} other {DoorAt(!far) != null}"); if (DoorAt(far) == null) Player.Teleport(At(StartAt + 0.4f), yaw); }
        else if (_step == 5 && !arg.Contains("stay")) Player.Teleport(At(StartAt + 0.4f), yaw);
        else TestStep(_step, arg, a => { if (!arg.Contains("stay")) Player.Teleport(At(a), yaw); });
        GD.Print($"[evtest] {Scp} {_step}: {Describe()} | {About} | player {PlayerLocal:0.0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0} | {Messages.Text}");
    }
    protected virtual void TestStep(int step, string arg, Action<float> to) { }
}
