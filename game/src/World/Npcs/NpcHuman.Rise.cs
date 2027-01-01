using System;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>Coming round and getting to their feet (<see cref="GetUp"/>). It used to be CB's fall played backwards in under a second (user 2027-01-01).
/// While it goes on, Frame is 1000 (lying) to 1100 (standing): saves and co-op have the animation frame already, so they have this too.</summary>
public partial class NpcHuman
{
    /// <summary>How long it takes, in ticks: the last of being knocked out.</summary>
    public const int RiseTicks = 265;
    public bool Rising => Frame >= 1000;
    float DownFrame => Type == Kind.Guard ? 286 : 19; float StandFrame => Type == Kind.Guard ? 77 : 210;
    GetUp? _rise; RisenBody.Rig? _riseRig; Transform3D[]? _riseLay, _riseG; Vector3 _rise0, _rise1; float _riseYaw0, _riseYaw1; int _riseFade; Quaternion[]? _riseWas; const int RiseFadeFor = 20;

    /// <summary>Falls, if they haven't yet. True: they're down.</summary>
    bool LieTick()
    {
        if (Type == Kind.Guard) { if (Frame < 249 || Frame > 288) SetFrame(249); if (Frame < 286) Animate(249, 286, 0.3f, false); return Frame >= 285.9f; }
        if (Frame > 19) SetFrame(1); Animate(1, 19, 0.25f, false); return Frame >= 18.9f;
    }

    /// <summary>A bit further up (or back down). True: on their feet.</summary>
    public bool RiseTick(bool up)
    {
        if (!Rising) { if (!up) return false; SetFrame(1000); RiseFrom(); }
        else if (_rise == null) RiseFrom();
        if (_rise == null) { SetFrame(up ? StandFrame : DownFrame); return up; }
        float u = (Frame - 1000) / 100, was = u; u = Mathf.Clamp(u + (up ? 1f / RiseTicks : -1f / 45), 0, 1);
        // (they don't get up where they fell but where their feet go: the collider comes along under them)
        float k = Mathf.SmoothStep(0, 1, Mathf.Clamp((u - 0.2f) / 0.7f, 0, 1)); var p = _rise0.Lerp(_rise1, k); GlobalPosition = new Vector3(p.X, GlobalPosition.Y, p.Z); _yaw = Mathf.RadToDeg(Mathf.LerpAngle(_riseYaw0, _riseYaw1, k));
        if (up && (was < 0.55f && u >= 0.55f || was < 0.84f && u >= 0.84f)) Step(Type == Kind.Guard ? 2 : 0, 0.15f, 0.3f);
        if (u <= 0 && !up) { _rise = null; SetFrame(DownFrame); return false; }
        Frame = 1000 + 100 * u; if (u < 1) return false; RiseEnd(); return true;
    }
    void RiseEnd() { if (_rise != null) _riseFade = RiseFadeFor; _rise = null; SetFrame(StandFrame); }
    /// <summary>Killed or struck down on the way up: from low down they sink back to how they lay; from higher up they fall as anyone does. True: the first.</summary>
    bool RiseBroken() { if (!Rising) return false; if (Frame < 1060) return true; RiseEnd(); return false; }

    /// <summary>Works out the way up from how they lie.</summary>
    void RiseFrom()
    {
        if (_anim == null || _skel == null) return; _riseFade = 0; PlaceModel();   // (just loaded, or new to a joined player: the model isn't down on the floor yet)
        // as they're drawn, if that's lying; else as they'd lie
        bool drawn = Mathf.Abs(_anim.Frame - DownFrame) < 2.1f; if (!drawn) { _anim.Invalidate(); _anim.SetFrame(DownFrame); }
        int n = _skel.GetBoneCount(); _riseLay = new Transform3D[n]; _riseG = new Transform3D[n]; var glob = new Transform3D[n]; var sk = _skel.GlobalTransform; for (int b = 0; b < n; b++) { _riseLay[b] = _skel.GetBonePose(b); glob[b] = _skel.GetBoneGlobalPose(b); }
        var rel = GlobalTransform.Orthonormalized().AffineInverse() * sk; float floor = _obj.GlobalPosition.Y;
        _anim.Invalidate(); _anim.SetFrame(StandFrame); if (Type == Kind.Guard) ArmsDown();
        _riseRig = RisenBody.Rig.Measure(_skel, rel, floor - GlobalPosition.Y); _anim.Invalidate(); if (_riseRig == null) return;
        _rise = RisenBody.RiseOf(_riseRig, sk, b => glob[b], floor, this, false, Name.ToString().Length * 7 + (int)(GlobalPosition.X * 3));
        var f = _rise.Face; float y = Mathf.Atan2(f.X, f.Z) - Mathf.Atan2(_riseRig.Front.X, _riseRig.Front.Z); var mid = (_riseRig.At[(int)RisenBody.P.ThighL] + _riseRig.At[(int)RisenBody.P.ThighR]) / 2; var o = new Basis(Vector3.Up, y) * mid;
        _rise0 = GlobalPosition; _rise1 = new Vector3(_rise.Spot.X - o.X, 0, _rise.Spot.Z - o.Z); _riseYaw0 = Rotation.Y; _riseYaw1 = y;
        if (RiseLog) GD.Print($"[rise] {Name}: off their {_rise.How}, {(_rise0 - _rise1 with { Y = _rise0.Y }).Length():0.00} m on, turning {Mathf.RadToDeg(Mathf.AngleDifference(_riseYaw0, _riseYaw1)):0}");
    }
    static readonly bool RiseLog = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--risenlog") >= 0;

    /// <summary>The body on its way up, drawn over whatever the animation has. False: it isn't.</summary>
    bool RisePose()
    {
        if (!Rising) { if (_rise != null) { _rise = null; _riseFade = RiseFadeFor; } return false; }   // (a joined player's: the host says when)
        if (_rise == null) RiseFrom(); if (_rise == null || _riseRig == null || _skel == null) return false;
        float u = (Frame - 1000) / 100; _rise.Solve(u); _riseRig.Write(_rise, _skel.GlobalTransform, _riseLay!, Mathf.SmoothStep(0, 1, Mathf.Clamp(u / 0.3f, 0, 1)), _riseG!);
        if (RiseLog && Engine.GetPhysicsFrames() % 35 == 0) GD.Print($"[rise] {Name} shown f {Frame:0} head {(BoneGlobal(_riseRig.Bone[(int)RisenBody.P.Head])?.Origin.Y ?? 0) - _obj.GlobalPosition.Y:0.00} m up");
        _riseWas ??= new Quaternion[_riseLay!.Length]; for (int b = 0; b < _riseWas.Length; b++) _riseWas[b] = _skel.GetBonePoseRotation(b); return true;
    }
    /// <summary>Out of it into whatever they do next.</summary>
    void RiseFade()
    {
        float k = Mathf.SmoothStep(0, 1, 1 - _riseFade / (float)(RiseFadeFor + 1)); _riseFade--; _anim!.Invalidate(); if (_riseWas == null || _skel == null) return;
        for (int b = 0; b < _riseWas.Length; b++) _skel.SetBonePoseRotation(b, _riseWas[b].Slerp(_skel.GetBonePoseRotation(b), k));
    }
}
