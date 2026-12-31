using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-157's event room. Its ability: you see what you need, and a camera sees what it is. An issue counter with the shutter up and things
/// laid out on it. The stock card says how many there are, and there are more. Over the counter hangs the monitor of the camera that
/// watches it: on the screen, some of what you're looking at is grey and breathing. Take the right things and leave.
/// </summary>
public sealed class Ev157 : EventRoom
{
    public override string Scp => "157";
    Scp157? It => Its<Scp157>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override float StartAt => 1.2f;
    const float Top = 0.98f, Cx = -2.75f; static readonly float[] Places = { 5.7f, 6.4f, 7.1f, 7.8f, 8.5f, 9.2f, 9.9f };
    readonly List<ItemNode> _stock = new(); int[] _false = { 1, 3, 6 }; bool _told, _bitten, _moved; float _still, _fid, _t, _bad; OmniLight3D _over = null!; Fader _breath = null!;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.54f), 0.5f, 0.5f); var green = AnnexMesh.Solid(new Color(0.27f, 0.36f, 0.3f), 0.85f); var dark = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.8f);
        foreach (float z in new[] { 2.6f, 13.0f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.97f, 0.9f), 1.4f, 9); _over = Kit.Light(new Vector3(-1.7f, h - 0.15f, 7.8f), new Color(1f, 0.97f, 0.9f), 1.9f, 9f); _breath = Drone("ev157_breath.wav", new Vector3(Cx, Top + 0.1f, 7.8f), 9, -2);
        // the counter, its end walls and the rolled-up shutter; stores behind it
        Kit.Box(new Vector3(Cx, Top / 2 - 0.02f, 7.8f), new Vector3(0.62f, Top - 0.04f, 5.2f), green, 1f, true); Kit.Box(new Vector3(Cx, Top - 0.02f, 7.8f), new Vector3(0.78f, 0.04f, 5.3f), steel, 1f, false);
        foreach (float z in new[] { 5.0f, 10.6f }) Kit.Box(new Vector3(-3.45f, h / 2, z), new Vector3(2.08f, h - 0.01f, 0.2f), AnnexKit.Mat("whitewall.jpg"), 2f, true);
        Kit.Box(new Vector3(Cx, h - 0.36f, 7.8f), new Vector3(0.36f, 0.71f, 5.38f), steel, 1f, false); Kit.Box(new Vector3(Cx, h - 0.74f, 7.8f), new Vector3(0.05f, 0.05f, 5.38f), dark, 1f, false); foreach (float z in new[] { 5.13f, 10.47f }) Kit.Box(new Vector3(Cx, h / 2, z), new Vector3(0.09f, h - 0.02f, 0.05f), dark, 1f, false);
        foreach (float z in new[] { 6.4f, 9.2f }) Model("shelf109", new Vector3(-hw + 0.24f, 0, z), -90, true); Model("crate133", new Vector3(-hw + 0.55f, 0, 7.8f), 8, false);
        // the card, and the picture. The camera is above the counter's far edge, the screen over the counter where you stand
        Kit.Plate("ISSUE COUNTER\nON THE COUNTER: 4 ITEMS\nCOUNT THEM. THEN LOOK UP.", new Vector3(-2.33f, h - 0.36f, 6.2f), 90, 1.15f, AnnexPlates.Style.Caution);
        CamFeed(new Vector3(-1.5f, h - 0.02f, 7.8f), 90, 50, 0, new Vector3(-2.75f, 1.99f, 8.3f), 90, 3, size: 2.1f); Kit.Box(new Vector3(-2.85f, 1.97f, 8.3f), new Vector3(0.7f, 0.04f, 1.3f), dark, 1f, false); foreach (float z in new[] { 7.68f, 8.92f }) Kit.Box(new Vector3(-2.85f, 2.55f, z), new Vector3(0.04f, 1.12f, 0.04f), dark, 1f, false);
        (string n, string t)[] things = { ("9V Battery", "bat"), ("ReVision Eyedrops", "eyedrops"), ("First Aid Kit", "firstaid"), ("Radio Transceiver", "radio") }; int k = 0;
        for (int i = 0; i < Places.Length && k < things.Length; i++) if (!_false.Contains(i)) { _stock.Add(Item(things[k].n, things[k].t, new Vector3(Cx + 0.06f, Top + 0.03f, Places[i]))); k++; }
        // the queue's side
        foreach (float z in new[] { 5.6f, 7.8f, 10.0f }) Model("bench144", new Vector3(hw - 0.4f, 0, z), 90, true); Model("locker", new Vector3(hw - 0.3f, 0, 2.4f), 90, true); Model("locker", new Vector3(hw - 0.3f, 0, 3.36f), 90, true); Model("vending", new Vector3(-hw + 0.5f, 0, 2.6f), 90, true); Model("bin125", new Vector3(-hw + 0.4f, 0, 12.0f), 0, true); Model("plant187", new Vector3(hw - 0.5f, 0, 13.6f), 0, true);
        Kit.Plate("IF YOU NEEDED IT\nAND THERE IT IS:\nIT ISN'T", new Vector3(hw - 0.006f, 1.8f, 12.2f), -90, 0.8f, AnnexPlates.Style.White);
    }

    protected override void Idle(float dt)
    {
        _t += dt; _bad = Mathf.Max(0, _bad - dt); _over.LightEnergy = 1.9f * (_bad <= 0 ? 1 : Mathf.Sin(_t * 47) + Mathf.Sin(_t * 29) > 0.2f ? 0.2f : 1.1f);
        // near enough, and quiet enough, you can hear that the counter is breathing
        _breath.Want = Now == Phase.Running && !_bitten ? Mathf.Clamp(1.3f - DistTo2D(new Vector3(Cx, 0, Mathf.Clamp(PlayerLocal.Z, 5.4f, 10.2f))) / 3.6f, 0, 1) : 0;
    }
    protected override void Begin() { _told = _bitten = _moved = false; _still = 0; _fid = 3; It!.EvLay(_false.Select(i => W(new Vector3(Cx + 0.06f, Top + 0.005f, Places[i]))).ToList()); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; bool at = PlayerLocal.X < 0 && PlayerLocal.Z is > 4.6f and < 11f;
        if (at && !_told) { _told = true; Say("Somebody has left the shutter up. The things you've been short of are lying on the counter.", 5); }
        // turn your back, and they aren't quite where they were: nearer the edge, nearer you
        if (at && !_bitten && (_fid -= dt) <= 0)
        {
            _fid = Rnd(2.6f, 4.2f); int k = Rand(0, _false.Length - 1); float z = Places[_false[k]]; it.EvWant(k, W(new Vector3(Cx + 0.24f, Top + 0.005f, z + Mathf.Clamp(PlayerLocal.Z - z, -0.27f, 0.27f)))); if (!_moved && T > 9) { _moved = true; _bad = 0.35f; Hear("ev157_static.wav", new Vector3(Cx, 2.5f, 8.3f), 12); }
        }
        if (it.EvTaken) { if (!_bitten) { _bitten = true; _still = 0; _bad = 1.6f; Hear("ev157_reveal.wav", PlayerLocal with { Y = 1.1f }, 22); After(0.25f, () => Hear("ev157_static.wav", new Vector3(Cx, 2.5f, 8.3f), 16)); After(0.9f, () => Hear("ev157_static.wav", new Vector3(Cx, 2.5f, 8.3f), 16, 0.7f)); } if ((_still += dt) > 1.2f) { Say("On the monitor you're holding something grey, and it's holding you.", 5); return false; } }
        return true;
    }

    protected override void End(bool left) { if (Its<Scp157>() is { } it) { if (left && !_bitten && _told) SayNear(W(PlayerLocal), "Behind you, something that weighs about as much as a loaf drops off a counter.", 5); it.EvEnd(Off); } }
    Vector3 Off => W(new Vector3(0.95f, 0, 0)) - W(Vector3.Zero);
    protected override void Again() => It?.EvEnd(Off);
    protected override void TestStep(int step, string arg, Action<float> to) { if (step == 5) Player.Teleport(W(new Vector3(-1.2f, 0.7f, 7.1f)), Mathf.DegToRad(RootYawDeg + (arg.Contains("away") && step == 5 ? -90 : 90))); if (step == 5 || step == 13) GD.Print("[evtest] fakes at " + string.Join(" ", It!.EvPlaces().Select(p => L(p).ToString("0.00")))); if (step == 12 && arg.Contains("take")) GD.Print("[evtest] press " + A.PressAt(W(new Vector3(Cx + 0.06f, Top + 0.13f, Places[3])))); if (step == 16 && !arg.Contains("take") && !arg.Contains("stay")) Player.Teleport(W(new Vector3(0, 0.7f, -4)), 0); }
}
