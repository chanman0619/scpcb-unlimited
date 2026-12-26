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
/// SCP-138 "The Ever-Living Man" (author unknown). User-approved card 2026-12-22. LCZ Level 2: a dim medical room, a man four thousand years
/// old asleep under a sheet, kept asleep by a drip. The bag runs dry: he wakes and calls out, and what roams the halls hears it. A fresh bag
/// puts him under again. SCP-006 or SCP-500 ends it for good: he sits up and thanks you. No reward but that. His injuries stay covered, and
/// there's no way to hurt him.
/// </summary>
public sealed class Scp138 : AnnexModule
{
    public override string Number => "138";
    public override string Title => "The Ever-Living Man";
    public override string ObjectClass => "Safe";
    public override float Width => 9.6f;
    public override float Depth => 11f;
    public override int EntranceKey => 2;   // no clearance given: Safe default, Level 2

    const float H = 3f, Lasts = 720; const string Bag = "bag138";
    static readonly Vector3 Bed = new(-1.6f, 0, 8.6f), Drip = new(-2.75f, 0, 9.2f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _left = Lasts * 0.55f, _t, _call, _swap = -1; bool _healed; int _stock = 2; Node3D _man = null!, _lie = null!, _sit = null!, _head = null!, _chest = null!, _level = null!; Label3D _mon = null!; ScpBody _body = null!; PlayerController? _by; ItemNode? _used;
    bool Awake => !_healed && _left <= 0;

    public override (Vector3 eye, Vector3 at) Photo => (Bed + new Vector3(1.5f, 0.05f, -0.9f), Bed + new Vector3(0, 0.72f, 0.45f));
    public override float? PhotoFov => 44;
    public static void RegisterItems() => ItemTemplates.Register("Sedative Drip Bag", Bag, "annexgen:bag138", "annexgen:icon:bag138", "", 1f / Units.BlitzToMeters).Snd(0);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.83f, 0.82f, 0.76f)); Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(1f, 0.93f, 0.78f), 1.12f, 6.6f); Kit.Light(new Vector3(-1.8f, H - 0.2f, 7.9f), new Color(1f, 0.84f, 0.6f), 1.05f, 6.1f); Kit.Light(new Vector3(3f, H - 0.2f, 7.4f), new Color(1f, 0.86f, 0.62f), 0.90f, 5.5f);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(hw - 0.385f, 0, 2.2f), 90, 1f, true);
        Model("bed", Bed, 180, true); _man = Model("oldman138", Bed + new Vector3(0, 0.6f, 0), 0); _lie = (Node3D)_man.FindChild("Lie", true, false)!; _sit = (Node3D)_man.FindChild("Sit", true, false)!; _head = (Node3D)_lie.FindChild("Head", true, false)!; _chest = (Node3D)_lie.FindChild("Chest", true, false)!;
        var st = Model("stand138", Drip, 0, true); _level = (Node3D)st.FindChild("Level", true, false)!;
        // the line, from the bag across to his arm and under the edge of the sheet
        AnnexMesh.Tube(Root, new[] { Drip + new Vector3(0.12f, 1.49f, 0), Drip + new Vector3(0.15f, 1.12f, -0.04f), Drip + new Vector3(0.42f, 0.86f, -0.2f), Drip + new Vector3(0.78f, 0.86f, -0.36f), Drip + new Vector3(0.98f, 0.7f, -0.42f) }, _ => 0.004f, AnnexMesh.Solid(new Color(0.78f, 0.77f, 0.7f), 0.6f), 36, 7);
        Model("monitor041", Bed + new Vector3(1.05f, 0, 0.9f), 0, true); _mon = Kit.Readout(Bed + new Vector3(0, 1.75f, 2.4f - 0.055f), 180, 0.95f, 0.3f, new Color(0.45f, 1f, 0.6f), 56);
        Model("sarcophagus138", new Vector3(2.7f, 0, 8.4f), 0, true); WallMount(Model("photos138", new Vector3(hw - 0.004f, 1.55f, 5.0f), 90), "138 photos");
        WallMount(Kit.Plate("PLEASE KEEP YOUR VOICE DOWN.\nHE HAS EARNED IT.", new Vector3(-1.8f, 1.75f, WallT + 0.004f), 0, 0.75f, AnnexPlates.Style.White), "138 quiet"); WallMount(Kit.Plate("BAG LASTS 12 MINUTES.\nSPARES IN THE CABINET.\nDO NOT LET IT RUN DRY.", new Vector3(-hw + 0.004f, 1.6f, 8.7f), 90, 0.7f, AnnexPlates.Style.Caution), "138 bag");
        var cab = Model("cabinet129", new Vector3(-hw + 0.005f, 1.45f, 5.4f), -90); ClickBox(new Vector3(-hw + 0.15f, 1.45f, 5.4f), new Vector3(0.2f, 0.4f, 0.45f), 2f, () => { if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } if (_stock <= 0) { Say("Empty. Somebody has signed for the last one.", 4); return; } _stock--; Inv.PickItem(Item("Sedative Drip Bag", Bag, PlayerLocal + Vector3.Up * 0.3f)); }); Item("Sedative Drip Bag", Bag, new Vector3(-hw + 0.6f, 0.82f, 3.2f));
        Model("desk", new Vector3(-hw + 0.5f, 0, 2.8f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.35f, 0, 2.8f), 90, 1f, true); Turn(Doc("Document SCP-138", DocText, new Vector3(-hw + 0.5f, 0.79f, 2.4f)), 93); Doc("Translator's Notebook", Notebook, new Vector3(hw - 1.4f, 1.0f, 8.0f) with { X = 1.0f, Y = 0.02f });
        var bed = ClickBox(Bed + new Vector3(0, 0.8f, 0.4f), new Vector3(0.45f, 0.3f, 0.6f), 2.2f, Man); bed.Takes(i => { if (i.Data.TempName is not ("scp500" or "scp006" or "cup006" or "bottle006")) return false; Heal(i); return true; });
        var dr = ClickBox(Drip + new Vector3(0.12f, 1.6f, 0), new Vector3(0.18f, 0.25f, 0.15f), 2.3f, () => Hang(null)); dr.Takes(i => { if (i.Data.TempName != Bag) return false; Hang(i); return true; });
        _body = ScpBody.Make(Root, "138", 0.4f, 0.2f); _body.Position = Bed + new Vector3(0, 0.62f, 0.5f); _body.OnShot = _ => Say("You lower the gun. Whatever could be done to him was done long ago, and it didn't help.", 5); _body.OnPunched = (_, _) => Say("You can't. Look at him.", 4); Loop(AnnexMesh.AssetPath("beep138.wav"), Bed + new Vector3(1.05f, 1.2f, 0.9f), 6, 0.35f);
    }

    void Man()
    {
        if (_healed) { Say(new[] { "He pats the blanket beside him, in the way one offers a chair.", "He says one word, several times. You're fairly sure it's thank you.", "He is looking at the lamp, and smiling at it." }[Rng.Next(3)], 5); return; }
        Say(Awake ? "His eyes are open and wet. He says something, over and over. You don't need the notebook for it." : "An old man, small as a boy, asleep. The sheet goes up and down. It has done that for four thousand years.", 6);
    }
    void Hang(ItemNode? it)
    {
        if (_healed) { Say("He won't be needing that any more.", 4); return; } if (_swap >= 0) return; it ??= Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Bag); if (it == null) { Say($"The drip. About {Mathf.Max(0, _left / 60):0} minutes left in the bag.", 4); return; }
        if (_left > Lasts * 0.85f) { Say("This one is nearly full.", 3); return; } _swap = 0; _by = Player; _used = it; Say("You clamp the line and unhook the old bag.", 3);
    }
    void Heal(ItemNode it)
    {
        if (_healed) { Man(); return; } _healed = true; AnnexVoid.RemoveItem(A, it); _lie.Visible = false; _sit.Visible = true; Sound(AnnexMesh.AssetPath("breath138.wav"), Bed + Vector3.Up, 8); if (Log) GD.Print("[138] healed");
        Say("He swallows. For a moment nothing. Then he breathes in, all the way, and sits up. He holds your hand in both of his and says one word. Then he looks at his own hands, and laughs.", 11); AnnexVoid_Stop();
    }
    void AnnexVoid_Stop() { _left = Lasts; }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return;
        if (Array.IndexOf(CmdArgs.All, "--annexshow") >= 0 && !_healed) { _healed = true; _lie.Visible = false; _sit.Visible = true; }   // (screenshots)
        if (_swap >= 0 && _by is { } p)
        {
            using var __f = Players.FocusOn(p); _swap += dt; A.Ui.Progress("CHANGING THE BAG", Mathf.Clamp(_swap / 3, 0, 1)); if (p.KillTimer < 0 || L(p.GlobalPosition).DistanceTo(Drip) > 2.6f || !GodotObject.IsInstanceValid(_used)) _swap = -1;
            else if (_swap >= 3) { _swap = -1; bool was = Awake; AnnexVoid.RemoveItem(A, _used!); _used = null; _left = Lasts; Sound("SFX\\Interact\\PickItem0.ogg", Drip + Vector3.Up * 1.5f, 6); Say(was ? "The line runs clear. His hand opens. After a while so does his face. He sleeps." : "The new bag drips. Twelve minutes.", 5); if (Log) GD.Print("[138] bag changed"); }
        }
        if (!_healed) { bool was = _left > 0; _left -= dt; if (was && _left <= 0) { _call = 0; SayNear(W(Bed), "The bag is empty. On the bed, a very old man opens his eyes.", 6, 9); if (Log) GD.Print("[138] awake"); } }
        _level.Scale = new Vector3(1, Mathf.Clamp(_healed ? 1 : _left / Lasts, 0.02f, 1), 1); if ((int)(_t * 3) % 2 == 0) _mon.Text = _healed ? "PULSE 61\nPAIN NONE" : Awake ? "PULSE 140\nBAG EMPTY" : $"PULSE 9\nBAG {(int)(_left / 60)}:{(int)_left % 60:00}";
        if (_healed) { if (_sit.FindChild("Up", true, false) is Node3D u) u.RotationDegrees = new Vector3(-90 + Mathf.Sin(_t * 0.5f) * 3, Mathf.Sin(_t * 0.31f) * 16, 0); return; }
        _chest.Scale = new Vector3(1, 1 + (Awake ? 0.09f : 0.045f) * Mathf.Sin(_t * (Awake ? 4.2f : 1.1f)), 1); _head.Rotation = new Vector3(0, 0, Awake ? Mathf.Sin(_t * 0.9f) * 0.42f : 0.05f * Mathf.Sin(_t * 0.2f)); if (!Awake || (_call -= dt) > 0) return;
        // he calls, and it carries
        _call = Rnd(9, 15); var at = W(Bed + Vector3.Up); Sound(AnnexMesh.AssetPath($"call138_{Rng.Next(3)}.wav"), Bed + Vector3.Up, 30, 0.9f); NpcHuman.Noise(at, 26); Draw(at);
    }

    /// <summary>What roams and has ears comes to see. SCP-173, SCP-106 and the annex's own hunters each by their own way of hearing.</summary>
    void Draw(Vector3 at) { int n = AnnexNoise.Draw(A, at, 45); if (Log) GD.Print($"[138] calls: {n} heard"); }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex138.s"] = FormattableString.Invariant($"{_left:0};{(_healed ? 1 : 0)};{_stock}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex138.s", out var s) || s.Split(';') is not { Length: 3 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); _left = N(0); _healed = N(1) > 0; _stock = (int)N(2); _lie.Visible = !_healed; _sit.Visible = _healed; }
    public override string Describe() => $"left {_left:0} awake {Awake} healed {_healed} stock {_stock}";

    int _tst;
    public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 138 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Bed + new Vector3(0.95f, 0.7f, -0.9f)), Mathf.DegToRad(RootYawDeg + 150));
        switch (arg)
        {
            case "wake": if (_tst == 1) _left = 2; if (_tst is 5 or 20) P(Describe()); break;
            case "bag": if (_tst == 1) { _left = 1; Inv.PickItem(Item("Sedative Drip Bag", Bag, PlayerLocal + Vector3.Up)); Player.Teleport(W(Drip + new Vector3(0.9f, 0.7f, -1.3f)), 0); } if (_tst == 4) { P(Describe()); P(A.PressAt(W(Drip + new Vector3(0.12f, 1.6f, 0)))); } if (_tst == 10) P(Describe() + $" bags {Inv.Slots.Count(s => s?.Data.TempName == Bag)}"); break;
            case "heal": if (_tst == 1) Inv.PickItem(Item("SCP-500-01", "scp500", PlayerLocal + Vector3.Up)); if (_tst == 3) { Inv.SelectedItem = Inv.Slots.First(s => s?.Data.TempName == "scp500"); Heal(Inv.SelectedItem); } if (_tst == 6) P(Describe() + $" pills {Inv.Slots.Count(s => s?.Data.TempName == "scp500")}"); break;
            case "shoot": if (_tst == 2) _body.Shot(100); if (_tst == 4) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-138

Object Class: Safe

Special Containment Procedures: SCP-138 needs very little containing. For reasons of humanity he is kept in a drug-induced sleep. The bag is to be changed before it runs dry.

Description: SCP-138 is a man, believed to be more than four thousand years old. He is about 1.5 metres tall. He was found in 2006 in a tomb in Egypt, not far from Tutankhamun's, in a sealed sarcophagus. He was awake.

By every measure he should be dead. He doesn't heal; he only goes on. Whatever has been done to his body in all that time is still there.

There is no known explanation.

He speaks an old form of Egyptian and nothing else. Through a translator he has said very little about his past, except that he was put in the tomb for a religious purpose, and that he did not agree to it.

He is always in pain. He has asked us, politely and many times, to put an end to it. We have not found a way.

The list of his injuries (Document 138-27) has been withdrawn from this room. You do not need it to look after him.";

    const string Notebook = @"(a small notebook, in a careful hand; the translator is a civilian)

Day 1. He asks what year it is. I don't know how to say it.

Day 2. He counts in floods of the river. I told him about four thousand. He thought I had the word wrong.

Day 4. He asks everyone who comes in for the same thing. They think he is asking for water.

Day 5. There is a word he uses for the sleep the bag gives him. It is the word for an island.

Day 9. When the bag runs out he calls. It isn't a word. It carries a long way, and I have seen the guards look down the hall, not at him.

Day 12. I asked him what he would do if it stopped hurting. He said he would sit up.

Day 13. I asked the doctor about the spring, and about the red pills. The doctor said those are for staff. I have asked again, in writing.

(The rest of the pages are empty.)";
}
