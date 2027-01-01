using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-169 "The Leviathan" (Unknown Author). User-approved card 2026-12-22: the station that listens to it, a sea map with its outline
/// adrift, a seismograph, the hydrophones' loudspeaker, and satellite photographs being put right. Once or twice a game it breathes: the
/// needles go a minute ahead, and then the whole site shakes for some seconds. Effects only (the user's word): the view and the lights
/// shake, dust comes down, things rattle; nothing is opened, jammed or broken. Settled here: while it lasts nobody hears your footsteps.
/// </summary>
public sealed class Scp169 : AnnexModule
{
    public override string Number => "169";
    public override string Title => "The Leviathan";
    public override string Zone => "EZ";
    public override string ObjectClass => "Keter";
    public override float Width => 8f;
    public override float Depth => 8.4f;
    public override int EntranceKey => 4;   // the article gives no clearance; the card's Level 4 (Keter, and what the photographs are for)

    const float H = 3f, Warn = 60, Breath = 15; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; float _t, _next, _phase = -1, _amp, _gain, _groan = 20; int _had, _knob = 1;
    Node3D _beast = null!, _drum = null!, _knobN = null!; readonly Node3D[] _pen = new Node3D[3], _dial = new Node3D[3]; ShaderMaterial _paper = null!, _tube = null!; AudioStreamPlayer3D? _hiss; static readonly Vector3 Son = new(-2.2f, 0, 5.2f), Seis = new(3.45f, 0, 4.6f);
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 0, 4.4f), new Vector3(0, 1.72f, Depth));
    public override float? PhotoFov => 46;

    public override void Build()
    {
        float hw = Width / 2; _next = Rnd(14, 28) * 60; var wall = AnnexKit.Mat("metalpanels.jpg", new Color(0.62f, 0.68f, 0.72f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.62f, 0.64f, 0.68f)), wall, AnnexKit.Mat("ceiling.jpg", new Color(0.7f, 0.72f, 0.75f)), H);
        foreach (var (x, z, e) in new[] { (-2.2f, 2.2f, 1.7f), (2.2f, 2.2f, 1.7f), (-1.8f, 6f, 1.5f), (1.8f, 6f, 1.5f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.8f, 0.9f, 1f), e, 8f); Kit.Light(new Vector3(0, 1.8f, Depth - 0.8f), new Color(0.45f, 0.75f, 0.8f), 0.6f, 3.6f, false, false);
        var map = WallMount(Model("map169", new Vector3(0, 1.72f, Depth - 0.004f), 0), "169 map"); _beast = (Node3D)map.FindChild("Beast", true, false); ClickBox(new Vector3(0, 1.72f, Depth - 0.06f), new Vector3(1.5f, 0.85f, 0.06f), 3f, () => Say("Two thousand kilometres at the least. The scale bar at the bottom is a continent. The outline has moved since the last pin went in.", 7));
        var s = Model("seismo169", new Vector3(hw - 0.3f, 0, Seis.Z), 90, true); _drum = (Node3D)s.FindChild("Drum", true, false); _paper = (ShaderMaterial)((MeshInstance3D)s.FindChild("Paper", true, false)).MaterialOverride; for (int i = 0; i < 3; i++) { _pen[i] = (Node3D)s.FindChild("Pen" + i, true, false); _dial[i] = (Node3D)s.FindChild("Dial" + i, true, false); }
        ClickBox(new Vector3(hw - 0.3f, 0.95f, Seis.Z), new Vector3(0.28f, 0.2f, 0.5f), 2.2f, () => Say(_phase >= 0 && _phase < Warn ? "All three needles are going from stop to stop. Somebody has written on the glass: ONE MINUTE." : "Three lines, nearly straight. Far down the roll they turn into something like handwriting, for a minute, and then stop.", 6));
        var c = Model("sonar169", new Vector3(-hw + 0.36f, 0, Son.Z), -90, true); _tube = (ShaderMaterial)((MeshInstance3D)c.FindChild("Tube", true, false)).MaterialOverride; _knobN = (Node3D)c.FindChild("Knob", true, false); ClickBox(new Vector3(-hw + 0.36f, 1.0f, Son.Z + 0.27f), new Vector3(0.22f, 0.14f, 0.14f), 2.2f, Turn169); Turned(); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.2f, 0, Son.Z), 92, 1f, true);
        WallMount(Model("speaker169", new Vector3(-hw + 0.004f, 2.05f, Son.Z + 0.95f), -90), "169 speaker"); _hiss = Loop(AnnexMesh.AssetPath("sonar169.wav"), new Vector3(-hw + 0.3f, 2.05f, Son.Z + 0.95f), 8, -14);
        Model("light169", new Vector3(1.0f, 0, 2.55f), 180, true); Kit.Light(new Vector3(1.0f, 1.35f, 2.55f), new Color(0.9f, 1f, 0.95f), 0.35f, 1.8f, false, false); ClickBox(new Vector3(1.0f, 0.84f, 2.55f), new Vector3(0.5f, 0.06f, 0.3f), 2.2f, () => Say("Four photographs of the same sea. In two of them there are islands, in a line, very evenly spaced. In the other two somebody has painted water.", 7)); Model("stool121", new Vector3(1.0f, 0, 1.75f), 0, true);
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.4f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.4f), 86, 1f, true); Turn169Docs(-hw + 0.62f); foreach (float x in new[] { -3.1f, 3.1f }) Model("rack169", new Vector3(x, 0, Depth - 0.3f), 0, true); Model("bin125", new Vector3(hw - 0.3f, 0, 3.4f), 0, true); Model("cabinet129", new Vector3(hw - 0.005f, 1.45f, 2.1f), 90);
        WallMount(Kit.Plate("SCP-169 WATCH\nNEEDLES GO: HOLD ON TO SOMETHING.\nTELL NOBODY OUTSIDE IT WAS US.", new Vector3(hw - 0.014f, 1.9f, 4.6f), -90, 0.95f, AnnexPlates.Style.Caution), "169 watch");
    }
    void Turn169Docs(float x) { Turn(Doc("Document SCP-169", DocText, new Vector3(x, 0.79f, 2.6f)), 84); Turn(Doc("Watch Log 169", Watch, new Vector3(x + 0.02f, 0.79f, 2.12f)), 96); }

    /// <summary>The gain: off, low, high, all the way. All the way, it can be heard.</summary>
    void Turn169() { _knob = (_knob + 1) % 4; Turned(); Sound("SFX\\General\\LightSwitch.ogg", Son + new Vector3(-1.2f, 1, 0.3f), 4, 0.6f); Say(_knob switch { 0 => "The speaker clicks off.", 1 => "Low. Water, a very long way down.", 2 => "Higher. Something with a rhythm, under the hiss.", _ => "All the way. It isn't the sea you've been listening to." }, 4); if (_knob == 3) _groan = Mathf.Min(_groan, 3); }
    void Turned() { if (_knobN != null) _knobN.RotationDegrees = new Vector3(0, 0, 110 - _knob * 73); }

    // ---------------------------------------------------------------- it breathes

    float Env() { if (_phase < Warn) return 0; float t = _phase - Warn; return Mathf.Clamp(t / 3, 0, 1) * Mathf.Clamp((Breath - t) / 4, 0, 1); }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (_phase < 0) { if (_had < 2 && (_next -= dt) < 0 && !Annex.PhotoMode) Wake(); } else { float was = _phase; _phase += dt; if (was < Warn && _phase >= Warn) { Fx("breath"); ScpcbD.Game.Events.EventSystem.Current?.TripLifts(6, 1, "SCP-169"); if (Log) GD.Print($"[169] breath {_had}"); } if (_phase > Warn + Breath) { _phase = -1; _next = Rnd(18, 34) * 60; } }
        float want = _phase < 0 ? 0.04f : _phase < Warn ? 0.35f + 0.65f * Mathf.Min(1, _phase / 12) : 1; _amp = Mathf.Lerp(_amp, want, Mathf.Min(1, dt * 1.5f)); if (Players.NearestDistance(W(new Vector3(0, 0, 4))) > 20) return;
        _drum.RotateX(dt * (0.05f + _amp * 0.5f)); _paper.SetShaderParameter(Sn.Of("amp"), _amp); for (int i = 0; i < 3; i++) { float s = Mathf.Sin(_t * (11 + i * 2.3f)) * Mathf.Sin(_t * (3.1f + i)) * _amp; _pen[i].Rotation = new Vector3(0, s * 0.42f, 0); _dial[i].Rotation = new Vector3(0, 0, 0.9f - (_amp * 1.1f + s * 0.8f) * (0.8f + 0.1f * i)); }
        _beast.Position = new Vector3(0.12f + 0.05f * Mathf.Sin(_t / 90), -0.36f + 0.022f * Mathf.Sin(_t / 61 + 1), -0.036f); _beast.Rotation = new Vector3(0, 0, 0.03f * Mathf.Sin(_t / 75)); float bs = 1 + 0.012f * Mathf.Sin(_t * 0.7f) * (0.3f + _amp); _beast.Scale = new Vector3(bs, bs, 1); _tube.SetShaderParameter(Sn.Of("t"), _t); _tube.SetShaderParameter(Sn.Of("amp"), _knob * 0.08f + _amp * 0.3f);
        _gain = Mathf.MoveToward(_gain, _knob, dt * 2); if (_hiss != null) _hiss.VolumeDb = _gain < 0.05f ? -80 : -26 + _gain * 7; if (_knob >= 2 && (_groan -= dt) < 0) { _groan = _knob == 3 ? Rnd(11, 19) : Rnd(28, 50); Sound(AnnexMesh.AssetPath("groan169.wav"), new Vector3(-Width / 2 + 0.3f, 2.05f, Son.Z + 0.95f), _knob == 3 ? 16 : 7, _knob == 3 ? 1 : 0.4f); if (_knob == 3) SayNear(W(Son), "The speaker cone moves before you hear anything. Then you hear it.", 6, 7); }
    }
    void Wake() { _phase = 0; _had++; SayNear(W(Seis), "Across the room, all three needles begin to swing.", 6, 10); Sound(AnnexMesh.AssetPath("needles169.wav"), Seis + Vector3.Up, 9); if (Log) GD.Print($"[169] needles, {_had}"); }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "breath" || Players.Local is not { } me || me.Camera == null) return; Sfx.Play2D(me, AnnexMesh.AssetPath("breath169.wav"), 1f);
        // dust, down round whoever is looking
        var p = new CpuParticles3D { Amount = 260, Lifetime = 3.4f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(4.5f, 0.1f, 4.5f), Direction = Vector3.Down, Spread = 12, Gravity = new Vector3(0, -0.5f, 0), InitialVelocityMin = 0.1f, InitialVelocityMax = 0.5f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.6f, LocalCoords = false, Mesh = new QuadMesh { Size = new Vector2(0.018f, 0.018f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.57f, 0.5f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, Roughness = 1 } } };
        me.AddChild(p); p.Position = new Vector3(0, 1.7f, 0); var tw = p.CreateTween(); tw.TweenInterval(Breath - 4); tw.TweenCallback(Callable.From(() => p.Emitting = false)); tw.TweenInterval(4); tw.TweenCallback(Callable.From(p.QueueFree));
    }
    bool _told;
    public override string[] PerPlayer => new[] { "_told" };
    public override void PlayerTick(float ft)
    {
        float e = Env(); if (e <= 0) { _told = false; return; } if (Player.KillTimer < 0) return; if (!_told) { _told = true; Say("The floor moves. Not much, and all of it at once, as if the whole site had been picked up and put down again.", 8); }
        Player.CameraShake = Mathf.Max(Player.CameraShake, e * (0.9f + 0.7f * Mathf.Sin(_t * 1.7f))); if (Rng.Next(26) == 0) Player.LightBlink = Mathf.Max(Player.LightBlink, 0.5f + e * 0.9f); Player.PlayerSoundVolume = 0;   // nobody hears a footstep in this
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("169")] = Live.Of(_next, _phase, _had, _knob);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "169", 4, out var s)) return; _next = s.F(0); _phase = s.F(1); _had = s.I(2); _knob = s.I(3); Turned(); }
    public override string Describe() => $"next {_next:0} phase {_phase:0.0} had {_had} amp {_amp:0.00} env {Env():0.00} knob {_knob} shake {Player.CameraShake:0.0} noise {Player.PlayerSoundVolume:0.0} | {Messages.Text}";
    int _tst; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 169 {arg}: {s}"); _tst++;
        switch (arg) { case "breath": if (_tst == 1) { Wake(); _phase = Warn - 5; } if (_tst % 3 == 0) P(Describe()); break; case "warn": if (_tst == 1) Wake(); if (_tst % 4 == 0) P(Describe()); break; case "listen": if (_tst < 3) Turn169(); if (_tst % 4 == 0) P(Describe()); break; }
    }

    const string DocText = "Item #: SCP-169\nObject Class: Keter\n\nSpecial Containment Procedures: SCP-169 cannot be contained, and never will be: nothing on Earth is large enough to hold it. **What is contained is the news.** Satellite photographs of the area are to be found, corrected and put back before anyone compares two of them.\n\nDescription: SCP-169 is believed to be a sea creature, an arthropod, somewhere in the South Atlantic and possibly round the end of South America. Sailors have called it the Leviathan for as long as there have been sailors. The length is put at between 2,000 and 8,000 km.\n\nIt was found when a chain of islands was noticed to be three kilometres from where it had been. The islands are part of its back.\n\nIt drifts less than a kilometre a week. About every three months the instruments record tremors, very slow and very regular. **We think it is breathing. We think it is asleep.**\n\n— original article: Unknown Author (CC BY-SA 3.0)";
    const string Watch = "WATCH LOG (nights)\n\nNeedles go about ONE MINUTE before you feel it. That's the time to sit down.\n\nIt lasts a quarter of a minute. Dust comes down, lights flicker, nothing falls over. You can't hear yourself walk.\n\nThe doctor says every three months. It was every three months. It's had two this week.\n\nPhotographs: seventeen to do. Whoever painted number nine used the wrong blue.\n\nDon't turn the gain all the way up when you're on your own.\nI turned the gain all the way up.";
}
