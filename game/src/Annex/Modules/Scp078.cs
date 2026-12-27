using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-078 "Guilt" (Gnosis). Euclid, no level or site stated: Light Containment, Level 3 (the Euclid default). A bare cell:
/// the pink neon sign on the back wall, its plug in the single outlet; inside the door a light switch with a taped path
/// to it from the doorway; "LEARN THE SWITCH BLIND" outside; a dead researcher still facing the sign, and a scientist
/// standing catatonic in front of it. The breach's power surge left the sign lit, and the cell door open: pink light
/// spills out into the corridor.
/// User-approved card 2026-12-14: looking at the lit sign for 10 s or more exposes you (a glance is safe). Switch it off
/// blind: hold Blink to keep your eyes shut and follow the tape. Exposure runs in stages over ~20 minutes: (1) peace -
/// soothing extra lines in a soft hand on your documents, and calm (blur fades faster, SCP-053's paranoia is held off);
/// (2) the lines start lying about danger; (3) every door and item takes long seconds (a progress bar); (4) you can't
/// make yourself use doors or items, or talk to any Class-D. SCP-500 cures it. Looking at the lit sign again while
/// exposed kills.
/// </summary>
public sealed class Scp078 : AnnexModule
{
    public override string Number => "078";
    public override string Title => "Guilt";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7f;
    public override float Depth => 9f;
    public override int EntranceKey => 3;   // Euclid, no level stated: the Level 3 default

    const float H = 3.0f, CellZ = 3.2f;
    const float ExposeAt = 70 * 10, StageLen = 70 * 60 * 5, Stage4At = 70 * 60 * 20, DeathLook = 70 * 1.5f;
    static readonly Vector3 SignAt = new(0, 1.75f, 8.84f), SwitchAt = new(2.4f, 1.25f, CellZ + WallT / 2 + 0.01f), OutletAt = new(1.6f, 0.3f, 8.86f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    bool _lit = true;
    DoorNode _cellDoor = null!;
    Node3D _sign = null!, _switch = null!;
    OmniLight3D _glow = null!, _spill = null!;
    StandardMaterial3D _neon = null!;
    /// <summary>Ticks of looking at the lit sign (decays when you look away: a glance is safe).</summary>
    float _view;
    /// <summary>Exposed: ticks since; -1 not exposed.</summary>
    public static float Exposed = -1;
    float _gateT = -1;
    System.Action? _gated;
    string _gateWhat = "";

    public static int Stage => Exposed < 0 ? 0 : Exposed >= Stage4At ? 4 : 1 + (int)Mathf.Min(2, Exposed / StageLen);

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.1f, 0, 6.6f), SignAt);

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Exposed = -1;
        // ---- the antechamber
        Kit.Light(new Vector3(0, H - 0.15f, 1.5f), new Color(1f, 0.96f, 0.9f), 0.8f, 6);
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, wall,
            new AnnexKit.Hole(hw - 1.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _cellDoor = Door(new Vector3(-1.4f, 0, CellZ), 0, 3, open: true);
        WallMount(Kit.Plate("LEARN THE SWITCH BLIND\nEYES SHUT - RIGHT HAND ON THE WALL\nFOLLOW THE TAPE", new Vector3(1.4f, 1.7f, CellZ - WallT / 2 - 0.004f), 180, 0.75f, AnnexPlates.Style.Caution), "078 blind");
        WallMount(Kit.Plate("DO NOT LOOK AT\nTHE SIGN", new Vector3(-1.4f, 2.62f, CellZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Danger), "078 look");
        Model("desk", new Vector3(hw - 0.7f, 0, 1.5f), 90, true);
        Doc("Document SCP-078", DocText, new Vector3(hw - 0.7f, 0.79f, 1.2f));
        Doc("Note, Dr. Haines", Note, new Vector3(hw - 0.7f, 0.79f, 1.9f));
        // ---- the cell: bare walls, the sign on the back wall, its plug, the switch and the tape
        _sign = new Node3D { Position = SignAt };
        Root.AddChild(_sign);
        _neon = AnnexMesh.Solid(new Color(1f, 0.45f, 0.8f), 0.3f);
        _neon.EmissionEnabled = true; _neon.Emission = new Color(1f, 0.35f, 0.75f); _neon.EmissionEnergyMultiplier = 3.5f;
        NeonScript(_sign);
        // the backing rail and the cord down to the outlet
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.6f);
        AnnexMesh.Box(_sign, new Vector3(0, 0, 0.045f), new Vector3(1.9f, 0.04f, 0.02f), dark);
        Kit.Box(new Vector3(OutletAt.X - 0.4f, 0.95f, 8.86f), new Vector3(0.012f, 1.3f, 0.012f), dark, 1f, false);
        Kit.Box(new Vector3(OutletAt.X, 0.3f, 8.85f), new Vector3(0.08f, 0.12f, 0.02f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.86f), 0.6f), 1f, false);
        Kit.Box(new Vector3(OutletAt.X, 0.3f, 8.83f), new Vector3(0.04f, 0.04f, 0.03f), dark, 1f, false);
        ClickBox(OutletAt, new Vector3(0.1f, 0.1f, 0.06f), 1.4f, () => { if (_lit) { SetLit(false); Say("You pull the plug out of the wall. The pink light dies.", 4); } else Say("The sign's plug, pulled from the outlet.", 3); });
        _glow = Kit.Light(SignAt + new Vector3(0, 0, -0.6f), new Color(1f, 0.4f, 0.75f), 1.4f, 7, false, false);
        _spill = Kit.Light(new Vector3(-1.4f, 1.6f, CellZ - 1.0f), new Color(1f, 0.45f, 0.78f), 0.35f, 4.5f, false, false);   // the glow through the open door
        // the switch, inside the door to the right; tape on the floor from the doorway to it
        _switch = new Node3D { Position = SwitchAt };
        Root.AddChild(_switch);
        AnnexMesh.Box(_switch, Vector3.Zero, new Vector3(0.09f, 0.14f, 0.02f), AnnexMesh.Solid(new Color(0.86f, 0.85f, 0.8f), 0.6f));
        var toggle = AnnexMesh.Box(_switch, new Vector3(0, 0, 0.016f), new Vector3(0.02f, 0.045f, 0.018f), AnnexMesh.Solid(new Color(0.94f, 0.93f, 0.9f), 0.5f));
        toggle.Name = "Toggle";
        Click(_switch, 1.4f, () => { SetLit(!_lit); Sound("SFX\\General\\LightSwitch.ogg", SwitchAt, 4); });
        var tape = AnnexMesh.Solid(new Color(0.95f, 0.8f, 0.1f), 0.8f);
        Kit.Box(new Vector3(-1.4f, 0.003f, CellZ + 0.6f), new Vector3(0.08f, 0.004f, 0.8f), tape, 1f, false);
        Kit.Box(new Vector3(0.5f, 0.004f, CellZ + 0.95f), new Vector3(3.9f, 0.004f, 0.08f), tape, 1f, false);
        Kit.Box(new Vector3(SwitchAt.X, 0.005f, CellZ + 0.55f), new Vector3(0.5f, 0.004f, 0.5f), tape, 1f, false, null, 45);
        Kit.Light(new Vector3(0, H - 0.15f, 6.0f), new Color(1f, 0.97f, 0.92f), 0.25f, 6);   // a weak work light
        // the dead researcher, still facing the sign; a scientist standing catatonic before it
        if (!Annex.PhotoMode)
        {
            Corpse(NpcHuman.Kind.Clerk, new Vector3(0.6f, 0, 6.6f), 180, "Dr. Haines");
            var cat = Human(NpcHuman.Kind.Clerk, new Vector3(-1.0f, 0, 6.4f), 180, "Dr. Lindqvist");
            cat.NoGroup = true;
            cat.Compel(W(new Vector3(-1.0f, 0, 6.4f)), W(SignAt));
            cat.CustomTalk = () => Say("Dr. Lindqvist doesn't turn. Her lips move: \"...I should have said something. I should have said something. I should have...\"", 7);
        }
        // the hooks: the extra lines, the slowed hands
        AnnexUi.DocFilter = Filter;
        PlayerGate.Gate = Gate;
        AnnexEffects.CuredAll += () => { if (Exposed >= 0) { Exposed = -1; Say("Something heavy you didn't know you were carrying slides off your shoulders.", 6); } };
        AnnexEffects.Debuffs.Add(() => Exposed < 0 ? null : ("guilt", Stage switch { 1 => "Peace", 2 => "Excuses", 3 => "Hesitation", _ => "Guilt" }, Stage >= 3, Mathf.Clamp(Exposed / Stage4At, 0, 1)));
    }

    /// <summary>Looping cursive in pink neon tube: no word you could read, but the shape of one.</summary>
    void NeonScript(Node3D n)
    {
        var pts = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i <= 160; i++)
        {
            float t = i / 160f;
            float x = -0.85f + t * 1.7f;
            float y = 0.12f * Mathf.Sin(t * Mathf.Tau * 5.5f) + 0.06f * Mathf.Sin(t * Mathf.Tau * 13f) + (t is > 0.08f and < 0.14f ? 0.18f * Mathf.Sin((t - 0.08f) / 0.06f * Mathf.Pi) : 0);
            float z = 0.02f * Mathf.Cos(t * Mathf.Tau * 5.5f);
            pts.Add(new Vector3(x + 0.05f * Mathf.Cos(t * Mathf.Tau * 5.5f), y, z));
        }
        AnnexMesh.Tube(n, pts.ToArray(), _ => 0.011f, _neon, 480, 6);
        // an underline flourish
        AnnexMesh.Tube(n, new[] { new Vector3(-0.7f, -0.24f, 0.01f), new Vector3(0, -0.28f, 0.01f), new Vector3(0.75f, -0.22f, 0.01f) }, _ => 0.009f, _neon, 30, 6);
    }

    void SetLit(bool on)
    {
        _lit = on;
        _glow.Visible = on; _spill.Visible = on;
        _neon.EmissionEnabled = on;
        _neon.AlbedoColor = on ? new Color(1f, 0.45f, 0.8f) : new Color(0.45f, 0.35f, 0.4f);
        if (_switch.FindChild("Toggle", true, false) is Node3D t) t.RotationDegrees = new Vector3(on ? -20 : 20, 0, 0);
        if (Log) GD.Print($"[078] sign {(on ? "lit" : "off")}");
    }

    // ---------------------------------------------------------------- looking at it

    bool LookingAtSign()
    {
        if (!_lit || Player.EyesClosed || Player.KillTimer < 0) return false;
        var eye = Player.Camera.GlobalPosition;
        var to = W(SignAt) - eye;
        if (to.Length() > 14) return false;
        if (to.Normalized().Dot(-Player.Camera.GlobalBasis.Z) < 0.75f) return false;
        return Sees(SignAt, 14);
    }

    void TickExposure(float ft)
    {
        bool look = LookingAtSign();
        if (Exposed >= 0)
        {
            Exposed += ft * Telekill.Left(Player);
            _view = look ? _view + ft * Telekill.Left(Player) : Mathf.Max(0, _view - ft * 2);
            if (_view > DeathLook)
                Player.KillAs(DeathKind.Vanish, null, "Subject D-9341 found standing in front of SCP-078 in Light Containment, deceased. Cause of death undetermined. The subject's face was wet. Security footage shows the subject approach the sign slowly, as if to read it.");
            else if (look && _view < ft * 1.5f) Say("The pink letters swim. You know exactly what they say. You know exactly what you did.", 4);
            // stage 1's calm: blur goes faster, SCP-053's dread is held off
            if (Stage <= 2) { Drinks.BlurTimer = Mathf.Max(0, Drinks.BlurTimer - ft); Scp053.Level = Mathf.Max(0, Scp053.Level - 0.05f * ft); }
            return;
        }
        if (look) _view += ft * Telekill.Left(Player); else _view = Mathf.Max(0, _view - ft * 0.5f);
        if (_view > 70 * 3 && _view - ft <= 70 * 3) Say("The sign's soft pink light is... pleasant. You find you don't want to look away.", 4);
        if (_view >= ExposeAt)
        {
            Exposed = 0; _view = 0;
            Say("You look away at last. Something has settled over you - a warm, easy calm, as if every bad thing you've done has just been forgiven.", 7);
            if (Log) GD.Print("[078] exposed");
        }
    }

    // ---------------------------------------------------------------- what it does to you

    string Filter(string title, string body)
    {
        int st = Stage;
        if (st == 0) return body;
        string[] peace = { "It wasn't your fault. Any of it.", "You're doing so well. Breathe.", "Nobody here blames you. Nobody ever did." };
        string[] lies = { "It's safe in there. Go on.", "Don't bother with the procedures - they were only ever for show.", "Whatever is behind that door won't hurt you. You deserve to rest.", "That one is harmless. Walk right up to it." };
        int h = Mathf.Abs(title.GetHashCode());
        var line = st == 1 ? peace[h % peace.Length] : lies[h % lies.Length];
        return body + $"\n\n[In the margin, in soft, careful joined-up handwriting that looks a little like yours:]\n    {line}";
    }

    bool Gate(string what, System.Action act)
    {
        int st = Stage;
        if (st < 3) return false;
        if (st >= 4)
        {
            Say(what switch
            {
                "door" => "You reach for it and your hand just... stops. You don't deserve to go anywhere.",
                "talk" => "You open your mouth and nothing comes. What could you possibly say to them, after what you did?",
                _ => "You look at it in your hand and can't make yourself use it. What would be the point?",
            }, 4);
            return true;
        }
        if (_gateT >= 0) return true;   // already struggling with something
        _gateT = 0; _gated = act; _gateWhat = what;
        return true;
    }

    void TickGate(float ft)
    {
        if (_gateT < 0) return;
        if (Player.KillTimer < 0) { _gateT = -1; _gated = null; return; }
        _gateT += ft;
        float need = 70 * 3.5f;
        A.Ui.Progress(_gateWhat switch { "door" => "Making yourself reach for it...", "talk" => "Finding the words...", _ => "Making yourself do it..." }, _gateT / need);
        if (_gateT < need) return;
        _gateT = -1;
        var act = _gated; _gated = null;
        if (act != null) PlayerGate.Bypass(act);
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { SetLit(true); return; }
        TickGate(ft);
    }

    public override string[] PerPlayer => new[] { "Exposed", "_view" };
    public override void PlayerTick(float ft) { if (!Annex.PhotoMode) TickExposure(ft); }   // the sign's hold on each player

    public override string[] Afflictions => new[] { "Exposed" };   // kept by a save

    public override string Describe() => $"sign {(_lit ? "LIT" : "off")} view {_view / 70:0.0}s exposed {(Exposed < 0 ? "-" : $"{Exposed / 70:0}s stage {Stage}")} gate {(_gateT >= 0 ? _gateWhat : "-")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "look": Player.Teleport(W(new Vector3(-1.4f, 1.4f, CellZ + 1.0f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "stage1": Exposed = 0; break;
            case "stage2": Exposed = StageLen + 1; break;
            case "stage3": Exposed = StageLen * 2 + 1; break;
            case "stage4": Exposed = Stage4At + 1; break;
            case "blind": Player.Teleport(W(new Vector3(-1.4f, 1.4f, CellZ - 0.8f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "switch": Player.Teleport(W(SwitchAt + new Vector3(0, 0.15f, 1.0f)), Mathf.DegToRad(RootYawDeg)); break;
        }
        GD.Print($"[078] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-078

Object Class: Euclid

Special Containment Procedures: SCP-078 is kept switched off and unplugged in its cell, facing the back wall's blank side. Personnel who must enter while it is lit are to keep their eyes shut and follow the taped path along the wall to the light switch, which isolates the sign's circuit. All staff assigned to the wing are to practise reaching the switch blindfolded.

Description: SCP-078 is a pink neon sign of the kind found in shop windows. Subjects who view it while lit for longer than approximately ten seconds report a sense of peace and forgiveness. Over the following weeks this progresses: subjects begin to excuse and then defend acts they would previously have condemned, and become slow to act at all. In the final stage subjects become unable to perform ordinary actions, citing a guilt they cannot name.

Subjects in any stage who view SCP-078 again die within seconds. No cause of death has been found.

SCP-500 has been effective in every case where it was given.";

    const string Note = @"[Handwritten, on the back of a lux log.]

The surge turned it back on. I saw it through the door for maybe two seconds before I shut my eyes - that's fine, a glance is fine.

Lindqvist went in to switch it off and she hasn't come out. I can see her from the door. She's just standing there.

I'm going in after her. Eyes shut, right hand on the wall, follow the tape. I've practised it a hundred times.

- H.";
}
