using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-193 "The Tissue Snail" (Lumancer). User-approved card 2026-12-22, IN ITS LAB ONLY: a snail that lives in what looks like a box of tissues, and sheds things that look like tissues.
/// Blow your nose on one and you sneeze for minutes: loudly, and with your eyes shut. Another one helps for half a minute, and then it's worse. Used ones creep home when nobody's looking.
/// It wears off, or a first aid kit stops it. The box never leaves the lab and there are no others. The burner takes whatever has been left on the floor.
/// </summary>
public sealed class Scp193 : AnnexModule
{
    public override string Number => "193";
    public override string Title => "The Tissue Snail";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 6.8f;
    public override float Depth => 7.8f;
    public override int EntranceKey => 2;   // Safe, no level named: level 2 bio-hazard gear

    const float H = 3.0f, Lasts = 240, Eases = 30; static readonly Vector3 Desk = new(-1.3f, 0, 5.3f), Burner = new(2.75f, 0, 6.9f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Desk + new Vector3(-0.17f, -0.4f, -0.5f), Desk + new Vector3(0, 0.84f, 0)); public override float? PhotoFov => 23;

    // ---------------------------------------------------------------- you

    float _cold, _ease, _next; int _used; public override string[] Afflictions => new[] { "_cold", "_used" }; public override string[] PerPlayer => new[] { "_cold", "_ease", "_next", "_used" };
    static bool Masked(PlayerController p) => p.WearingHazmat > 0 || p.WearingGasMask > 0 || p.Isolation;
    void Use()
    {
        if (Masked(Player)) { Say("You hold it up to your mask. It presses itself flat against the glass, and you put it down again.", 5); Drop(); return; }
        Fx("blow", Player.GlobalPosition.X, Player.GlobalPosition.Y, Player.GlobalPosition.Z); _used++; if (_cold > 0) { _ease = Eases; _cold = Mathf.Min(Lasts * 2, _cold + 100); Say("That's better. That's much better. You can breathe.", 5); } else { _cold = Lasts; _ease = 0; _next = 5; Say("It's very soft. It's a little bit warm. Something at the back of your nose goes: oh.", 6); } Drop(); if (Log) GD.Print($"[193] player {Player.Slot} used one: {_used}, cold {_cold:0}");
    }
    void Cure(string s) { if (_cold <= 0) return; _cold = _ease = 0; _used = 0; Say(s, 6); }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (_cold <= 0 || Player.KillTimer < 0) return; _cold -= dt; if (_cold <= 0) { _used = 0; Say("You breathe in, and nothing happens. It's over.", 5); return; }
        if (_ease > 0) { if ((_ease -= dt) <= 0) { _next = 1.5f; Say("Oh no.", 2); } return; } if ((_next -= dt) > 0) return; _next = Rnd(9, 17) / (1 + 0.45f * Mathf.Min(_used - 1, 4)); Sneeze();
    }
    void Sneeze()
    {
        var p = Player.GlobalPosition; Fx("sneeze", p.X, p.Y, p.Z, Rand(0, 2)); Player.BlinkTimer = Mathf.Min(Player.BlinkTimer, -1); Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 6.5f); Player.CameraShake = Mathf.Max(Player.CameraShake, 3.5f); Player.Stamina = Mathf.Max(0, Player.Stamina - 6); if (Rand(0, 4) == 0) SayNear(p, Of("You sneeze. Somewhere down the corridor, something stops and listens.", "You sneeze so hard that you see stars.", "That's a lot more than there should be room for."), 4); if (Log) GD.Print($"[193] player {Player.Slot} sneezes, {_cold:0} left");
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];

    // ---------------------------------------------------------------- them

    sealed class Sick { public NpcHuman H = null!; public float T, Next; } readonly List<Sick> _sick = new();
    void Infect(NpcHuman h) { if (_sick.Any(s => s.H == h)) return; _sick.Add(new Sick { H = h, T = 180, Next = 4 }); Fx("blow", h.GlobalPosition.X, h.GlobalPosition.Y, h.GlobalPosition.Z); Loose(h.GlobalPosition + h.Forward3() * 0.4f); if (Log) GD.Print($"[193] {h.DisplayName} used one"); }
    void Sneezing(float dt)
    {
        for (int i = _sick.Count - 1; i >= 0; i--) { var s = _sick[i]; var h = s.H; if (!Live.Here(h) || h.IsDead || (s.T -= dt) <= 0) { _sick.RemoveAt(i); continue; } if ((s.Next -= dt) > 0) continue; s.Next = Rnd(8, 16); var p = h.GlobalPosition; Fx("sneeze", p.X, p.Y, p.Z, Rand(0, 2)); h.Flinch(p + h.Forward3(), false); if (h.State != 99) h.StandDown(); if (Rand(0, 3) == 0) SayNear(h, Of($"{h.DisplayName}: \"Has anybody got a...\" They look at the box. \"No.\"", $"{h.DisplayName}: \"Don't say bless you. Don't. It's been forty times.\""), 4); }
    }
    /// <summary>Somebody who's here on business, near the desk, sees a box of tissues.</summary>
    void Tempt() { var h = NpcHuman.All.FirstOrDefault(n => Live.Here(n) && !n.IsDead && n.Autonomous && !n.Kind193() && !_sick.Any(s => s.H == n) && InsideLocal(L(n.GlobalPosition)) && n.GlobalPosition.DistanceTo(W(Desk)) < 2.4f); if (h != null && Rand(0, 2) == 0) Infect(h); }

    // ---------------------------------------------------------------- what's left lying about

    sealed class Used { public Node3D N = null!; public float Yaw; } readonly List<Used> _used2 = new(); int _next2; readonly List<Vector3> _way = new();
    void Drop() => Loose(Player.GlobalPosition + Player.GlobalBasis.X * 0.35f);
    void Loose(Vector3 at) { var l = L(at); l.X = Mathf.Clamp(l.X, -Width / 2 + 0.3f, Width / 2 - 0.3f); l.Z = Mathf.Clamp(l.Z, WallT + 0.3f, Depth - 0.3f); if (!InsideLocal(L(at))) l = new Vector3(0, 0, 1); if (_used2.Count < 12) Fx("drop", l.X, l.Z, Rnd(0, 360)); }
    void Creep(float dt, bool host)
    {
        for (int i = _used2.Count - 1; i >= 0; i--)
        {
            var u = _used2[i]; var p = u.N.Position; if (host && !Players.All.Any(q => q.KillTimer >= 0 && Watching(q, W(p)))) { var to = Desk + new Vector3(0, 0, -0.42f) - p; to.Y = 0; if (to.Length() < 0.3f) { Fx("home", i); if (PlayerInside && LookAt(Desk + new Vector3(0, 0.8f, 0)) > 0.3f) Say("There's one more tissue in the box than there was.", 4); continue; } p += to.Normalized() * Mathf.Min(to.Length(), dt * 0.4f); u.N.Position = p; }
        }
        if (host && _used2.Count > 0 && (_sync += dt) > 0.5f) { _sync = 0; foreach (var (u, i) in _used2.Select((u, i) => (u, i))) FxRelayMove(i, u.N.Position); }
    }
    float _sync; void FxRelayMove(int i, Vector3 p) { if (Players.All.Skip(1).Any()) Fx("at", i, p.X, p.Z); }
    bool Watching(PlayerController q, Vector3 at) { if (!InsideLocal(L(q.GlobalPosition)) || q.BlinkTimer < 0) return false; var d = at - q.Camera.GlobalPosition; return d.Normalized().Dot(-q.Camera.GlobalBasis.Z) > 0.55f; }
    void Burn()
    {
        int n = _used2.Count; Fx("burn"); Say(n == 0 ? "The burner lights, and roars, and goes out. The box on the desk has moved a little further from it." : n == 1 ? "You pick it up by one corner, and it curls round your finger. Then it's in, and the burner roars." : $"All {n} of them go in. It smells like a hospital, and then like cooking.", 6); if (Log) GD.Print($"[193] burnt {n}");
    }
    float _fire; Node3D _flame = null!, _eyes = null!, _box = null!; float _shy, _eyeT, _far;

    // ---------------------------------------------------------------- the box

    void Box()
    {
        var near = NpcHuman.All.FirstOrDefault(h => Live.Here(h) && !h.IsDead && !_sick.Any(s => s.H == h) && h.GlobalPosition.DistanceTo(W(Desk)) < 3.2f); var o = new List<(string, Action)> { ("Take a tissue", Use) }; if (near != null) o.Add(($"Offer one to {near.DisplayName}", () => { if (near.Kind193()) { SayNear(near, $"{near.DisplayName}: \"Very funny.\"", 4); return; } Infect(near); SayNear(near, $"{near.DisplayName}: \"Oh, cheers. That's... that's really soft.\"", 5); })); o.Add(("Leave it", () => { }));
        A.Ui.ShowDialog("", _cold > 0 ? "A box of tissues. You've never wanted anything so much." : "A box of tissues, the flowered sort. It isn't quite square on the desk. There's a wet line behind it.", o.Select(x => x.Item1).ToArray(), k => { if (k >= 0 && k < o.Count) o[k].Item2(); });
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; Show(dt); if (Annex.PhotoMode) return; Sneezing(dt); Creep(dt, true); if ((long)Core.Tick.Frame % 700 == 0) Tempt();
    }
    public override void JoinerTick(float dt) => Show(dt);
    void Show(float dt)
    {
        if (_fire > 0 && (_fire -= dt) <= 0) _flame.Visible = false; if (!PlayerInside) return; var b = Desk + new Vector3(_far, 0.757f, 0); _box.Position = _box.Position.MoveToward(b, dt * 0.01f);
        // it puts its eyes out when it thinks nobody's looking straight at it, and has them in again before you're sure
        bool look = LookAt(b) > 0.965f; if (look) _shy += dt; else _shy = Mathf.Max(0, _shy - dt * 0.5f); _eyeT = Mathf.MoveToward(_eyeT, look && _shy > 0.35f ? 0 : 1, dt * (look ? 3.5f : 0.35f)); _eyes.Visible = _eyeT > 0.02f || Annex.PhotoMode; _eyes.Position = new Vector3(0, -0.012f * (1 - _eyeT), 0.05f * (1 - _eyeT));
    }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "sneeze": Sound(AnnexMesh.AssetPath($"sneeze092_{(int)a[3]}.wav"), L(new Vector3(a[0], a[1] + 0.5f, a[2])), 15); break;
            case "blow": Sound(AnnexMesh.AssetPath("blow193.wav"), L(new Vector3(a[0], a[1] + 0.5f, a[2])), 6); break;
            case "drop": { var n = Model("tissue193", new Vector3(a[0], 0.004f, a[1]), a[2]); _used2.Add(new Used { N = n, Yaw = a[2] }); break; }
            case "at": if ((int)a[0] < _used2.Count) _used2[(int)a[0]].N.Position = new Vector3(a[1], 0.004f, a[2]); break;
            case "home": if ((int)a[0] < _used2.Count) { _used2[(int)a[0]].N.QueueFree(); _used2.RemoveAt((int)a[0]); } break;
            case "burn": foreach (var u in _used2) u.N.QueueFree(); _used2.Clear(); _flame.Visible = true; _fire = 5; _far = Mathf.Max(-0.3f, _far - 0.06f); Sound(AnnexMesh.AssetPath("burner193.wav"), Burner + new Vector3(0, 0.6f, 0), 8); break;
        }
    }

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.74f, 0.8f, 0.78f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.7f, 0.74f, 0.72f)), w, AnnexKit.Mat("ceiling.jpg"), H); Kit.Light(new Vector3(-1.2f, H - 0.12f, 4.6f), new Color(0.95f, 0.98f, 1f), 4.0f, 7.5f); Kit.Light(new Vector3(1.8f, H - 0.12f, 2.2f), new Color(0.95f, 0.98f, 1f), 3.0f, 6.5f);
        Model("table190", Desk, 0); Kit.Collider(Desk + new Vector3(0, 0.3775f, 0), new Vector3(1.5f, 0.755f, 0.85f)); _box = Model("box193", Desk + new Vector3(0, 0.757f, 0), 0); _eyes = (Node3D)_box.FindChild("Eyes", true, false); ClickBox(Desk + new Vector3(0, 0.84f, 0), new Vector3(0.12f, 0.1f, 0.12f), 2.2f, Box); Turn(Doc("Document SCP-193", DocText, Desk + new Vector3(0.5f, 0.76f, -0.1f)), 11);
        Model("sink103", new Vector3(hw - 0.004f, 0, 1.7f), 90); Model("tissues193", Desk + new Vector3(-0.5f, 0.757f, 0.1f), 10); WallMount(Kit.Plate("THESE ARE NOT TISSUES.", new Vector3(-1.3f, 1.65f, Depth - 0.014f), 180, 1.0f, AnnexPlates.Style.Danger), "193 not tissues"); Model("stool121", Desk + new Vector3(0.35f, 0, -0.85f), 0, true);
        Model("lab193", new Vector3(-hw + 0.35f, 0, 2.6f), -90); Kit.Collider(new Vector3(-hw + 0.35f, 0.445f, 2.6f), new Vector3(0.66f, 0.89f, 2.0f)); Model("gloves193", new Vector3(-hw + 0.3f, 0.89f, 2.2f), -90); Turn(Doc("Bio Site 42 Handover", Notes, new Vector3(-hw + 0.38f, 0.895f, 3.2f)), -80); WallMount(Kit.Plate("MASK. GLOVES. THEN THE DESK.", new Vector3(-hw + 0.014f, 1.62f, 2.6f), 90, 1.1f, AnnexPlates.Style.Caution), "193 mask");
        Model("locker190", new Vector3(hw - 0.31f, 0, 4.0f), 90, true); WallMount(Kit.Plate("532-F", new Vector3(hw - 0.014f, 2.3f, 4.0f), -90, 0.5f, AnnexPlates.Style.White), "193 locker"); Turn(Item("Gas Mask", "gasmask", new Vector3(-hw + 0.36f, 0.9f, 1.85f)), 90);
        var bu = Model("burner193", Burner, 0); _flame = (Node3D)bu.FindChild("Fire", true, false); _flame.Visible = false; Kit.Collider(Burner + new Vector3(0, 0.55f, 0), new Vector3(0.6f, 1.1f, 0.6f)); ClickBox(Burner + new Vector3(0, 0.65f, -0.2f), new Vector3(0.24f, 0.4f, 0.2f), 2.2f, Burn); WallMount(Kit.Plate("EVERY 24 HOURS. COUNT THEM IN.", new Vector3(1.75f, 1.75f, Depth - 0.014f), 180, 0.9f, AnnexPlates.Style.Caution), "193 burn");
        var t = Human(NpcHuman.Kind.Clerk, new Vector3(0.7f, 0, 3.4f), 160, "Dr. Lindqvist"); t.PostIn(this, 160); t.CustomTalk = () => A.Ui.ShowDialog("Dr. Lindqvist", "\"It's a snail. I'll save you some time. It's a snail, and that's its foot, and those are what it breeds with. Please don't blow your nose.\"", new[] { "What if I already have?", "Where does it want to go?", "What does it eat?", "Right." }, k => { if (k is >= 0 and < 3) Say(new[] { "\"Four minutes. Don't take another one. You'll want to. A first aid kit has something in it that will dry you up.\"", "\"The loose ones? Home. They wait until you've turned round. That's what the burner's for.\"", "\"Thirty cc a week, of what you'd think. We have a volunteer. We buy them lunch.\"" }[k], 8); });
        WallMount(Kit.Plate("LCZ BIOLOGY 193\nNOTHING LEAVES IN YOUR POCKET.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.White), "193 pocket");
        AnnexEffects.CuredAll += () => Cure("Your nose clears, all at once, like a room when somebody opens a window."); AnnexEffects.Bandaged += () => Cure("There's a sachet in the kit for hay fever. Your nose shuts like a tap."); AnnexEffects.Debuffs.Add(() => _cold > 0 ? ("nauseous", _ease > 0 ? "Clear, for now" : "Sneezing", _used > 2, Mathf.Clamp(_cold / Lasts, 0, 1)) : null);
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("193")] = Live.Of(string.Join('+', _used2.Select(u => FormattableString.Invariant($"{u.N.Position.X:0.00}/{u.N.Position.Z:0.00}"))));
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "193", 1, out var s)) return; while (_used2.Count > 0) Fx("home", _used2.Count - 1); _sick.Clear(); foreach (string q in s.S(0).Split('+', StringSplitOptions.RemoveEmptyEntries)) { var c = q.Split('/'); if (c.Length == 2) Fx("drop", float.Parse(c[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture), Rnd(0, 360)); } }
    public override string Describe() => $"cold {_cold:0} ease {_ease:0} next {_next:0.0} used {_used} loose {string.Join(" ", _used2.Select(u => $"{u.N.Position.X:0.0},{u.N.Position.Z:0.0}"))} sick {string.Join(",", _sick.Where(s => Live.Here(s.H)).Select(s => $"{s.H.DisplayName} {s.T:0}"))} eyes {_eyeT:0.0} blink {Player.BlinkTimer:0} noise {Player.PlayerSoundVolume:0.0}";
    int _tst; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 193 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Desk + new Vector3(0, 0.7f, -1.3f)), Root.GlobalRotation.Y + (arg == "creep" ? 0 : Mathf.Pi));
        switch (arg)
        {
            case "sneeze": if (_tst == 2) { Use(); _next = 1; } if (_tst == 30) Use(); if (_tst == 32) _ease = 1; if (_tst == 60) AnnexEffects.Bandage(); break;
            case "creep": if (_tst == 2) { Loose(W(new Vector3(1.5f, 0, 2))); Loose(W(new Vector3(-0.2f, 0, 1))); } if (_tst == 60) Burn(); break;
            case "npc": if (_tst == 2) Infect(NpcHuman.All.First(h => Live.Here(h) && h.DisplayName == "Dr. Lindqvist")); break;
            case "mask": if (_tst == 2) { Player.WearingGasMask = 1; Use(); } break;
            case "burn": if (_tst == 2) { Loose(W(new Vector3(1.5f, 0, 5))); Loose(W(new Vector3(1.2f, 0, 5.6f))); } if (_tst == 4) Burn(); break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-193\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-193 is kept in Storage Locker 532-F when it's not on the desk. Anybody handling it wears gloves and a mask. It's fed 30 cc of human mucus once a week. Everything it sheds is counted, and burnt within 24 hours.\n\nDescription: SCP-193 is a snail. Its shell looks like a cubic box of paper tissues, to the extent of having a bar code, which scans as nothing. What comes out of the top is not paper. It's a living part of the animal, and it sheds between one and five of them a day.\n\nIf one is used in the ordinary way it leaves something behind in the lining of the nose. Over the next few minutes the sinuses produce between five and eight times what they should. The person will want another tissue. That's the idea.\n\nThe used ones find their way back to the parent by body heat, and are taken in again with what they've collected. They don't do it while they are being watched.\n\nSubjects recover without treatment. They're usually quite cross.";
    const string Notes = "HANDED OVER FROM BIO SITE 42\n\n1 x snail (box).\n1 x burner, gas.\n4 x tissues, loose. (3. Count again when you get there.)\n\nYou'll have been told that it's harmless. It is. Here is what \"harmless\" cost us:\n\n- One box of real tissues, same pattern, put next to it by somebody who thought it was funny. We had to burn both lots, and then we had to work out which was which, and that was the wrong order to do it in.\n- One Class-D who'd been told to be quiet in a room with something that hunts by ear.\n\nIt doesn't like the burner. If you light it with the box on the desk, look at where the box is afterwards.\n\n(2.)";
}
static class Scp193Ext { /// <summary>They work here: they know what it is.</summary>
    public static bool Kind193(this NpcHuman h) => h.DisplayName == "Dr. Lindqvist"; }
