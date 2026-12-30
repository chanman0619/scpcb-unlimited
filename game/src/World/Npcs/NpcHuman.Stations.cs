using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// NPCs working the facility's machines (user 2026-12-20: "allow npcs to use scp-914 and ariel"): a station job is a
/// list of steps - walk to a spot, stand a moment, do something there (polled until it says it's done). Planners
/// (SCP-914's event, SCP-030's module) offer jobs to an NPC that has nothing better to do; Goal.Station walks them.
/// </summary>
public partial class NpcHuman
{
    public sealed class StationStep
    {
        /// <summary>Where to stand (global); null: wherever it is now (inside a booth while the machine runs).</summary>
        public Vector3? At;
        public Vector3? Face;
        /// <summary>Ticks to stand there before acting.</summary>
        public float Wait;
        /// <summary>Polled once it's there and has waited: true = done, on to the next step.</summary>
        public System.Func<NpcHuman, bool>? Act;
        public float Timeout = 70 * 45;
    }

    public sealed class StationJob
    {
        public string Name = "";
        public readonly List<StationStep> Steps = new();
        /// <summary>Called once, when the job ends early (fled, hurt, timed out) or finishes.</summary>
        public System.Action<NpcHuman, bool>? End;
        public StationJob Step(Vector3? at, float wait, System.Func<NpcHuman, bool>? act, Vector3? face = null, float timeout = 70 * 45)
        { Steps.Add(new StationStep { At = at, Wait = wait, Act = act, Face = face, Timeout = timeout }); return this; }
    }

    /// <summary>Job offers by machine ("914", "030"). A planner returns null when it has nothing for this NPC.</summary>
    public static readonly Dictionary<string, System.Func<NpcHuman, StationJob?>> StationPlanners = new();

    StationJob? _job;
    int _jobStep;
    float _jobWait, _jobT, _jobPlanCd;
    float _stationCd = 70 * 20 + (float)System.Random.Shared.NextDouble() * 70 * 60;
    public bool OnStationJob => _job != null;
    public string? StationJobName => _job?.Name;
    public string StationState => _job == null ? "-" : $"{_job.Name} step {_jobStep + 1}/{_job.Steps.Count}";

    /// <summary>Waits before it looks for another machine job.</summary>
    public void StationRest(float ticks) => _stationCd = Mathf.Max(_stationCd, ticks);

    /// <summary>Gives this NPC a job now (a planner's helper: a Class-D volunteer pulled in by its leader).</summary>
    public void StartStationJob(StationJob job)
    {
        if (_job != null) EndJob(false);
        _job = job; _jobStep = 0; _jobWait = 0; _jobT = 0;
        SetGoal(Goal.Station);
        if (PopLog) GD.Print($"[STATION] {Name} ({Role}) starts {job.Name}");
    }

    void EndJob(bool done)
    {
        var j = _job; _job = null;
        if (j == null) return;
        if (PopLog) GD.Print($"[STATION] {Name} {(done ? "finished" : "left")} {j.Name} at step {_jobStep + 1}");
        j.End?.Invoke(this, done);
    }

    /// <summary>From Decide/DecideGuard once fights and flight are dealt with: true while it's on a job (or starts one).</summary>
    bool DecideStation()
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.DecideStation");
        if (_job != null)
        {
            if (_goal == Goal.Station) return true;
            EndJob(false);   // something else took over (fled, ordered, hurt)
            return false;
        }
        if ((_stationCd -= 10) > 0 || StationPlanners.Count == 0) return false;
        _stationCd = 70 * 15;
        if (InParty || Down || Surrendered || Detained || (Group != null && Group.Leader != this)) return false;
        foreach (var p in StationPlanners.Values)
            if (p(this) is { } job) { StartStationJob(job); return true; }
        return false;
    }

    /// <summary>Goal.Station: walk to the step's spot, stand, act.</summary>
    float ActStation()
    {
        var j = _job;
        if (j == null || _jobStep >= j.Steps.Count) { EndJob(j != null); SetGoal(Goal.Idle); return 0; }
        var st = j.Steps[_jobStep];
        if ((_jobT += 1) > st.Timeout) { EndJob(false); SetGoal(Goal.Idle); return 0; }
        if (st.At is { } at && new Vector2(at.X - P.X, at.Z - P.Z).Length() > 0.6f)
        {
            if (_jobPlanCd > 0) _jobPlanCd--;
            if ((_route.Count == 0 || _routeGoal.DistanceTo(at) > 1f) && _jobPlanCd <= 0)
            {
                _jobPlanCd = 70;
                if (!PlanTo(at)) { _route.Clear(); _route.Add(at); _routeGoal = at; }
            }
            _running = false;
            if (_route.Count > 0) return Walk();
            TurnTo(at, 5);
            return StuckCheck(WalkSpeed);
        }
        _route.Clear();
        if (st.Face is { } f) TurnTo(f, 6);
        if ((_jobWait += 1) < st.Wait) return 0;
        if (st.Act == null || st.Act(this))
        {
            _jobStep++; _jobWait = 0; _jobT = 0;
            if (_jobStep >= j.Steps.Count) { EndJob(true); if (_goal == Goal.Station) SetGoal(Goal.Idle); }
        }
        return 0;
    }

    // ---------------------------------------------------------------- items in and out of the pack

    /// <summary>Puts a pack item down at a point (global, on the floor): the key level and what it's seen carrying
    /// follow.</summary>
    public void SetDown(ItemNode it, Vector3 at)
    {
        Pack.Remove(it);
        it.Data.Picked = false; it.Data.Dropped = 1; it.Data.DropSpeed = 0;
        it.Data.X = at.X / Units.BlitzToMeters; it.Data.Y = (at.Y + 0.15f) / Units.BlitzToMeters; it.Data.Z = -at.Z / Units.BlitzToMeters;
        it.SyncFromData();
        it.Visible = true;
        it.Wake();
        if (Carried == it.Data.TempName) Carried = null;
        PackChanged();
    }

    /// <summary>Takes an item into the pack: a keycard raises its key level, a gun is carried.</summary>
    public void TakeIntoPack(ItemNode it)
    {
        Stash(it);
        int lvl = CardLevel(it.Data.TempName);
        if (lvl > 0) { KeyLevel = Mathf.Max(KeyLevel, lvl); if (lvl >= CardLevel(Carried ?? "")) Carried = it.Data.TempName; }
        if (ScpcbD.World.Guns.IsGun(it.Data.TempName)) Carried = it.Data.TempName;
        if (lvl > 0) _knownShut.Clear();
    }

    public static int CardLevelOf(string temp) => CardLevel(temp);

    /// <summary>Test: b joins a's group (a leads).</summary>
    public static void TestGroup(NpcHuman a, NpcHuman b) => Merge(new[] { a }, new[] { b });
}
