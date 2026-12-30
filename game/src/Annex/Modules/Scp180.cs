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
/// SCP-180 Identity Thieving Hat (FritzWillie). User-approved card 2026-12-22, as written. A worn piece of cloth that looks like some hat
/// or other, a different one for each owner. Whoever it's put on loses who they are to it, and is taken for whoever had it before; that
/// lasts until somebody else has it on, in the hand or out of it. It works on people, bodies and furniture.
/// So: worn first by you, you're a coffee table as far as anybody can say. Guards don't know a Class-D when they see one, your friends
/// don't know you either, and a reader with a camera won't open. Put on somebody else, they're you: the guards take them in, and what
/// hunts by sight goes to them. Put on a dead guard and then on yourself, you're that guard. SCP-173 and SCP-106 aren't fooled.
/// </summary>
public sealed class Scp180 : AnnexModule
{
    public override string Number => "180";
    public override string Title => "Identity Thieving Hat";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.6f;
    public override float Depth => 8.2f;
    public override int EntranceKey => 3;   // the article gives no level: Euclid default, Level 3

    public const string Temp = "scp180"; const float H = 3.1f; static readonly Vector3 Stand = new(1.3f, 0, 6.6f), Table = new(-1.55f, 0, 4.7f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Stand + new Vector3(-0.35f, -0.12f, -0.95f), Stand + new Vector3(0, 1.3f, 0)); public override float? PhotoFov => 40;

    /// <summary>What it has looked like: one for each kind of owner.</summary>
    static readonly string[] Look = { "tea cosy", "baseball cap", "knitted hat", "bowler hat", "beret", "peaked cap", "bandanna" };
    static string Named(int k) => k == 0 ? "SCP-180" : $"SCP-180 ({Look[k]})";
    public static void RegisterItems() { for (int k = 0; k < Look.Length; k++) ItemTemplates.Register(Named(k), Temp, "annexgen:hat180_" + k, "annexgen:icon:hat180_" + k, "", 1f / Units.BlitzToMeters).Snd(0); }

    // ---------------------------------------------------------------- whose it is

    /// <summary>Somebody's identity: a name, what kind of person, which player (-1: none).</summary>
    readonly record struct Who(string Name, HumanRole Role, bool Thing, int Slot = -1);
    enum On { Thing, Player, Npc }
    On _on = On.Thing; int _slot = -1; NpcHuman? _npc; Vector3 _at; float _wearT = -1;
    /// <summary>Whoever has it now: what they really are (that's what it holds, for the next one), and what they're taken for.</summary>
    Who _own = new("the coffee table", HumanRole.None, true), _as = new("Dr. Hale", HumanRole.Scientist, false);
    Node3D? _hatOn; Node3D _grip = null!; NpcHuman _aide = null!; float _t, _greet = 9; int _look;

    void Give(On on, Who own, int slot, NpcHuman? npc, Vector3 at)
    {
        if (_npc != null && GodotObject.IsInstanceValid(_npc)) _npc.Face180 = null; _as = _own; _own = own; _on = on; _slot = slot; _npc = npc; _at = at; _greet = Rnd(4, 9);
        if (npc != null) { npc.Face180 = _as.Thing ? HumanRole.None : _as.Role; if (_as.Slot >= 0) npc.StandDown(); } Flags(); if (Log) GD.Print($"[180] on {own.Name}, who is taken for {_as.Name}");
    }
    static Who Of(PlayerController p) => new("D-9341", HumanRole.ClassD, false, p.Slot);
    static Who Of(NpcHuman h) => new(h.DisplayName, h.Role != HumanRole.None ? h.Role : h.Type switch { NpcHuman.Kind.Guard => HumanRole.Guard, NpcHuman.Kind.Clerk => HumanRole.Scientist, NpcHuman.Kind.ClassD => HumanRole.ClassD, _ => HumanRole.None }, false);   // (a body has no part in anything any more)
    static int LookOf(Who w) => w.Thing ? 0 : w.Slot >= 0 ? 1 : w.Role switch { HumanRole.ClassD => 2, HumanRole.Scientist => 3 + Math.Abs(w.Name.GetHashCode()) % 2, HumanRole.Guard => 5, _ => 6 };

    /// <summary>What everybody else goes by (NpcHuman.PlayerDisguised, the readers, the monsters' eyes).</summary>
    void Flags()
    {
        foreach (var p in Players.All)
        {
            bool has = _on == On.Player && _slot == p.Slot; if (p.Hat180 != has || has && !p.IsLocal && (long)Core.Tick.Frame % 700 < 5) { p.Hat180 = has; Fx("hat", p.Slot, has ? 1 : 0); } bool mine = has && _as.Slot != p.Slot; p.Strange180 = mine; p.Face180 = mine && _as.Role is HumanRole.Guard or HumanRole.Scientist && !_as.Thing ? _as.Role : null;
            p.Decoyed = _as.Slot == p.Slot && !(_on == On.Player && _slot == p.Slot) && Where() is var w && w.DistanceTo(p.GlobalPosition) is > 1.2f and < 28;
        }
    }
    Vector3 Where() => _on == On.Npc && _npc != null && GodotObject.IsInstanceValid(_npc) ? _npc.GlobalPosition : _on == On.Player ? Players.All.FirstOrDefault(p => p.Slot == _slot)?.GlobalPosition ?? _at : _at;
    /// <summary>A reader with a camera over it (Level 4 and up) looks at faces.</summary>
    public static bool Refuses(PlayerController p, DoorNode d) => p.Strange180 && p.Face180 == null && d.Data.KeyCard >= 4;

    // ---------------------------------------------------------------- the lab

    public override void Build()
    {
        float hw = Width / 2; Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.8f, 0.79f, 0.74f)), AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.79f, 0.73f)), AnnexKit.Mat("ceiling.jpg"), H);
        foreach (var (x, z, e) in new[] { (0f, 1.9f, 2.8f), (-1.6f, 5.2f, 3.0f), (1.7f, 5.9f, 3.0f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.96f, 0.86f), e, 7f);
        Model("head180", Stand, 0); Kit.Collider(Stand + new Vector3(0, 0.465f, 0), new Vector3(0.44f, 0.93f, 0.44f)); Kit.Collider(Stand + new Vector3(0, 1.12f, 0), new Vector3(0.14f, 0.38f, 0.14f)); Turn(Item(Named(0), Temp, Stand + new Vector3(0, 1.318f, 0)), 12); WallMount(Kit.Plate("NO HATS BEYOND THIS POINT\nTHIS INCLUDES CLIPS, BOWS AND HOODS", new Vector3(-1.9f, 1.75f, WallT + 0.014f), 0, 1.1f, AnnexPlates.Style.Danger), "180 no hats");
        // everybody's favourite colleague
        Model("table180", Table, 0, true); foreach (var (at, yaw) in new[] { (Table + new Vector3(0, 0, 1.0f), 0f), (Table + new Vector3(-1.2f, 0, -0.1f), 95f) }) Model("chair177", at, yaw, true); ClickBox(Table + new Vector3(0, 0.36f, 0), new Vector3(0.55f, 0.14f, 0.32f), 2.2f, () => Say(_on == On.Thing && _as.Name == "Dr. Hale" ? "You'd know him anywhere. It's Dr. Hale. You couldn't say how you know that, or why he has a coaster on him." : "A coffee table. You had the oddest idea about it a moment ago.", 6));
        Model("desk", new Vector3(hw - 0.55f, 0, 3.2f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 3.2f), -88, 1f, true); Turn(Doc("Document SCP-180", DocText, new Vector3(hw - 0.62f, 0.79f, 3.5f)), -86); Turn(Doc("Daily Appearance Sheet 180", Sheet, new Vector3(hw - 0.6f, 0.79f, 2.95f)), -97);
        WallMount(Model("board180", new Vector3(-hw + 0.004f, 1.6f, 3.4f), -90), "180 board"); WallMount(Model("scan180", new Vector3(1.3f, 1.75f, Depth - 0.004f), 0), "180 scan"); ClickBox(new Vector3(1.3f, 1.75f, Depth - 0.05f), new Vector3(0.5f, 0.38f, 0.05f), 2.3f, () => Say("Three scans of a top hat. In every one of them it's a piece of old cloth, about the size of a face.", 6));
        Model("hats180", new Vector3(-hw + 0.3f, 0, 1.2f), -90, true); Model("locker", new Vector3(hw - 0.3f, 0, 1.0f), 90, true); Model("cart101", new Vector3(hw - 0.6f, 0, 7.1f), 90, true);
        _aide = Human(NpcHuman.Kind.Clerk, new Vector3(-0.35f, 0, 3.4f), 160, "Dr. Amari"); if (Annex.PhotoMode) _aide.Visible = false; _aide.State = 99; _aide.SetFrame(210); _aide.CustomTalk = Talk;
        _grip = new Node3D { Name = "Grip180", Position = new Vector3(0, -5, 0) }; Root.AddChild(_grip); Click(_grip, 2.3f, TakeBack, () => _on == On.Npc && _hatOn != null).Roams = true; _look = 0;
    }
    void Talk()
    {
        bool table = _on == On.Thing && _as.Name == "Dr. Hale"; A.Ui.ShowDialog("Dr. Amari", table ? "Keep your voice down, would you? Dr. Hale's trying to think." : Player.Strange180 ? _as.Thing ? "I'm sorry, have we... no. No, I'm sure I've put a cup on you." : $"Oh, {_as.Name}! I thought you'd gone home." : "Has anybody seen Dr. Hale? He was here a minute ago. He's always here.",
            new[] { "What does it do?", "That's a table.", "Never mind." }, k => { if (k == 0) Say("Dr. Amari: \"It takes who you are, and it keeps it until it gets a better one. The next head it's on gets the last one's. Don't ask me which of us tried it.\"", 9); else if (k == 1) Say(table ? "Dr. Amari laughs. \"He'll like that. He's got such a dry sense of humour.\"" : "Dr. Amari looks at it for a long time. \"So it is,\" she says.", 7); });
    }

    // ---------------------------------------------------------------- putting it on somebody

    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Temp) return false; bool you = _on == On.Player && _slot == Player.Slot;
        A.Ui.ShowDialog("SCP-180", you ? $"Nobody knows you. You've had it on already, and they take you for {_as.Name}, whether you're wearing it or not." : $"It's a {(Look.ElementAtOrDefault(LookIx(it)) ?? "hat")}, and it feels like an old cloth. The last one to have it on was {_own.Name}.",
            new[] { you ? "Wear it a little longer." : "Put it on.", "Hold it, to put on somebody or something.", "Leave it." }, k =>
            {
                if (k == 0 && you) { Say("It's only a hat, now. It's done with you until it gets somebody else.", 5); } else if (k == 0) Wear(it); else if (k == 1 && Inv.Slots.Contains(it)) Inv.SelectedItem = it;
            }); return true;
    }
    static int LookIx(ItemNode it) => Math.Max(0, Array.FindIndex(Enumerable.Range(0, Look.Length).ToArray(), k => Named(k) == it.Data.Template.Name));
    void Wear(ItemNode it)
    {
        if (_npc != null) DropHat(false); Give(On.Player, Of(Player), Player.Slot, null, default); it = Change(it); NpcHuman.PlayerHostile = 0; Sfx.Play2D(Player, "SFX\\Interact\\PickItem0.ogg", 0.7f);
        Say(_as.Slot == Player.Slot ? "You put it on. For the first time in a while, you feel like yourself." : _as.Thing ? "You put it on. Nothing happens, except that you're quite sure nobody would know you now. You feel like something to put a cup on." : $"You put it on. You're {_as.Name}. Not to look at. They just know.", 7);
        if (_as.Slot != Player.Slot) foreach (var h in NpcHuman.Party.ToList()) if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 45) { h.LeaveParty(h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 8 ? $"{h.DisplayName}: \"Who's this? Where did he go?\"" : null); h.PartyRefusedT = Mathf.Max(h.PartyRefusedT, 70 * 60); }
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.FightsPlayer && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 40 && h.Role != HumanRole.None) { h.StandDown(); if (h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 7) SayNear(h, $"{h.DisplayName} slows down, looking at you. \"Sorry. Thought you were somebody.\"", 5, 8); }
    }
    /// <summary>It becomes the hat its new owner would have.</summary>
    ItemNode Change(ItemNode it)
    {
        int k = LookOf(_own); _look = k; if (LookIx(it) == k) return it; bool held = Inv.Slots.Contains(it); var at = held ? PlayerLocal + Vector3.Up * 0.4f : L(it.GlobalPosition); AnnexVoid.RemoveItem(A, it); var n = Sent(Item(Named(k), Temp, at)); if (held) Inv.PickItem(n); return n;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp) return false; if (Player.KillTimer < 0) return true; var eye = Player.Camera.GlobalPosition; var look = -Player.Camera.GlobalBasis.Z; NpcHuman? best = null; float bd = 2.5f;
        foreach (var h in NpcHuman.All) { if (!GodotObject.IsInstanceValid(h) || h.Vanished || !h.IsVisibleInTree() || ScpAttack.NumberOf(h) != null) continue; for (int i = 0; i < 3; i++) { var d = h.GlobalPosition + Vector3.Up * (h.IsDead || h.KnockedOut > 0 ? -0.5f : i * 0.4f - 0.1f) - eye; float l = d.Length(); if (l < bd && look.Dot(d / l) > (h.IsDead ? 0.86f : 0.93f)) { bd = l; best = h; } } }
        if (best != null) { if (best == _npc) { Say("It's on their head already.", 3); return true; } Put(held, best); return true; }
        if (A.GetWorld3D().DirectSpaceState.Cast(Ray.Q(eye, eye + look * 2.3f, 1)) is not { Count: > 0 } hit) { Say("There's nothing there to put it on.", 3); return true; }
        if (hit.Normal.Y < 0.6f || hit.Position.Y < Player.GlobalPosition.Y - 0.5f) { Say("It wants something to sit on: a head, a chair, the top of a cabinet.", 4); return true; }
        // furniture: anything with a top to it
        AnnexVoid.RemoveItem(A, held); Give(On.Thing, new Who("the furniture", HumanRole.None, true), -1, null, hit.Position); _look = 0; Sent(Item(Named(0), Temp, L(hit.Position + Vector3.Up * 0.03f))); Sound("SFX\\Interact\\PickItem0.ogg", L(hit.Position), 5);
        Say(_as.Slot == Player.Slot ? "You put it down, and look at it, and see yourself. It's you to the life. It has four legs." : $"You put it down. It's {_as.Name}. You nearly say good morning.", 6); return true;
    }
    void Put(ItemNode held, NpcHuman h)
    {
        AnnexVoid.RemoveItem(A, held); if (_npc != null) DropHat(false); Give(On.Npc, Of(h), -1, h, h.GlobalPosition); _look = LookOf(_own); _wearT = h.IsDead ? -1 : Rnd(55, 80); Dress(h); Sfx.Play3D(h, "SFX\\Interact\\PickItem0.ogg", 5);
        bool you = _as.Slot >= 0; if (h.IsDead) { Say(you ? "You fit it on. The body is yours now: D-9341, dead on the floor. They'll stop looking." : $"You fit it on. It's {_as.Name} lying there.", 6); if (you) { foreach (var p in Players.All) if (p.Slot == _as.Slot) p.GuardHostile = 0; } return; }
        if (h.InParty) h.LeaveParty(); SayNear(h, you ? $"{h.DisplayName}: \"What's that? What did you put on me? Why are you all looking at me?\"" : $"{h.DisplayName}: \"Hey. Get that off me.\"", 6, 8);
    }
    void Dress(NpcHuman h) => _hatOn = h.WearHat((o, f) => Fitted(o, f, _look));

    /// <summary>The inside of each hat, from the rim up: height and half width (it's 0.9 of that across and 1.12 from front to back; the cosy 0.95 and 1.05).</summary>
    static readonly float[][] Inside = { new[] { 0f, 0.1f, 0.05f, 0.102f, 0.09f, 0.095f, 0.125f, 0.07f, 0.145f, 0.02f }, new[] { 0f, 0.098f, 0.02f, 0.099f, 0.06f, 0.095f, 0.095f, 0.075f, 0.115f, 0.03f }, new[] { 0f, 0.097f, 0.06f, 0.096f, 0.105f, 0.077f, 0.13f, 0.03f }, new[] { 0f, 0.098f, 0.03f, 0.1f, 0.07f, 0.097f, 0.105f, 0.075f, 0.12f, 0.03f }, new[] { 0f, 0.095f, 0.022f, 0.115f, 0.035f, 0.12f, 0.045f, 0.1f, 0.054f, 0.05f }, new[] { 0f, 0.097f, 0.035f, 0.098f, 0.06f, 0.11f, 0.071f, 0.09f, 0.076f, 0.04f }, new[] { 0f, 0.097f, 0.05f, 0.096f, 0.09f, 0.075f, 0.108f, 0.03f } };
    /// <summary>How far up from the eyes to the crown each one's rim sits.</summary>
    static readonly float[] Rim = { 0.36f, 0.36f, 0.32f, 0.44f, 0.5f, 0.44f, 0.36f };
    static float At(float[] q, float y) { if (y <= q[0]) return q[1]; for (int i = 2; i < q.Length; i += 2) if (y <= q[i]) return Mathf.Lerp(q[i - 1], q[i + 1], (y - q[i - 2]) / (q[i] - q[i - 2])); return -1; }
    public static string Fit = "";
    /// <summary>One of its looks on this body's head, made to that head's measure (user 2026-12-29: "make sure scp-180 fits every npc head and a players head"):
    /// as wide and as long as the head is at the rim, and as deep as it takes for the crown to be inside. 'over': something thick is on the head already.</summary>
    public static Node3D? Fitted(Node3D body, Vector3 forward, int look, float over = 1) => LeaderMarks.AttachHat(body, forward, (head, tall) =>
    {
        float wx = look == 0 ? 0.95f : 0.9f, wz = look == 0 ? 1.05f : 1.12f, top = head.Max(p => p.Y), pad = 0.003f * tall / 1.72f, rim = Rim[look], x0, x1, z0, z1, y0; var q = Inside[look]; List<Vector3> up;
        void Cut(float k) { y0 = top * k; float lo = y0 - 0.01f * tall / 1.72f; up = head.Where(p => p.Y > lo).ToList(); x0 = up.Min(p => p.X); x1 = up.Max(p => p.X); z0 = up.Min(p => p.Z); z1 = up.Max(p => p.Z); } (x0, x1, z0, z1, y0, up) = (0, 0, 0, 0, 0, head);
        // (over a knot of hair, not round it: the rim goes up until the head's no longer than it is higher up)
        Cut(0.54f); float len = z1 - z0; for (Cut(rim); z1 - z0 > len * 1.1f && rim < 0.54f;) Cut(rim += 0.03f);
        var c = new Vector3((x0 + x1) / 2, y0, (z0 + z1) / 2); for (int i = 0; over != 1 && i < up.Count; i++) up[i] = c + (up[i] - c) * over;
        float sx = ((x1 - x0) / 2 * over + pad) / (q[1] * wx), sz = ((z1 - z0) / 2 * over + pad) / (q[1] * wz), s0 = (sx + sz) / 2, sy = s0, wide = 1, best = 99;
        // how much wider it has to be for each depth it could have, so that all of the head's inside; the least change of all
        for (float d = 0.8f; d < 1.4f; d += 0.02f) { float k = 1; foreach (var p in up) { float r = At(q, Mathf.Max(0, (p.Y - y0 + pad) / (s0 * d))), a = (p.X - c.X) / (sx * wx), b = (p.Z - c.Z) / (sz * wz); if (r < 0) { k = 99; break; } k = Mathf.Max(k, Mathf.Sqrt(a * a + b * b) / r); } float cost = 1.4f * (k - 1) + (d > 1 ? d - 1 : 0.3f * (1 - d)); if (cost < best) (best, sy, wide) = (cost, s0 * d, k); }
        sx *= wide; sz *= wide; bool Out() => best > 9;
        Fit = $"head {(x1 - x0) * 100:0.0} x {(z1 - z0) * 100:0.0} cm, {(top - y0) * 100:0.0} over the rim at {rim:0.00}: hat {sx:0.00} {sy:0.00} {sz:0.00}, {(Out() ? "OUTSIDE" : "inside")}"; var m = AnnexModels.Make("hat180_" + look)!; m.Scale = new Vector3(sx, sy, sz); m.Position = c; var r0 = new Node3D(); r0.AddChild(m); return r0;
    });
    /// <summary>The look of the one they have with them (0: none, else one more than the look), for PlayerGear.</summary>
    public static int Carried(Inventory inv) => inv.Slots.FirstOrDefault(i => i?.Data.TempName == Temp) is { } it ? LookIx(it) + 1 : 0;
    public override void PlayFx(string fx, float[] a) { if (fx == "hat" && Players.IsMe(a[0]) && Players.Local is { } me) me.Hat180 = a[1] > 0; }
    /// <summary>Off again. It makes no difference to who they are.</summary>
    void DropHat(bool item) { if (_hatOn != null && GodotObject.IsInstanceValid(_hatOn)) _hatOn.QueueFree(); _hatOn = null; _wearT = -1; if (item && _npc != null && GodotObject.IsInstanceValid(_npc)) Sent(Item(Named(_look), Temp, L(_npc.GlobalPosition + new Vector3(0.3f, 0.1f, 0.1f)))); }
    void TakeBack()
    {
        if (_hatOn == null || _npc == null) return; if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }
        DropHat(false); Inv.PickItem(Sent(Item(Named(_look), Temp, PlayerLocal + Vector3.Up * 0.4f))); Say($"You take it back. It doesn't change anything: that's still {_as.Name} as far as anybody can tell.", 5);
    }

    // ---------------------------------------------------------------- ticks and saves

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if ((long)Core.Tick.Frame % 5 == 0) Flags();
        if (_on == On.Npc && (_npc == null || !GodotObject.IsInstanceValid(_npc) || _npc.Vanished)) { if (_hatOn != null) { DropHat(false); Sent(Item(Named(_look), Temp, L(_at + Vector3.Up * 0.1f))); } _npc = null; _on = On.Thing; }
        if (_npc != null) { _at = _npc.GlobalPosition; if (_hatOn != null && GodotObject.IsInstanceValid(_hatOn)) { _grip.GlobalPosition = _hatOn.GlobalPosition; if (_wearT > 0 && !_npc.IsDead && (_wearT -= dt) <= 0) { SayNear(_npc, $"{_npc.DisplayName} pulls the hat off and throws it down. Nobody seems to know them any better.", 6, 8); DropHat(true); } } }
        if ((_greet -= dt) > 0) return; _greet = Rnd(24, 48); if (Annex.PhotoMode) return;
        if (_on == On.Thing && Live.Here(_aide) && !_aide.IsDead && _aide.GlobalPosition.DistanceTo(_at == default ? W(Table) : _at) < 5) { string[] g = { "Dr. Amari, to the coffee table: \"Morning, Dr. Hale. Can I get you anything?\"", "Dr. Amari: \"Dr. Hale agrees with me.\" The table doesn't say anything.", "Dr. Amari puts a pen down on Dr. Hale. \"Sorry,\" she says. \"Don't get up.\"" }; if (_as.Name == "Dr. Hale") SayNear(_aide, g[Rng.Next(3)], 6, 7); return; }
        // people who meet somebody they ought to know
        if (_on == On.Player && _as.Slot != _slot && Players.All.FirstOrDefault(p => p.Slot == _slot && p.KillTimer >= 0) is { } me && NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Autonomous && h.KnockedOut <= 0 && h.Role != HumanRole.None && h.GlobalPosition.DistanceTo(me.GlobalPosition) < 5 && h.CanSee(me.GlobalPosition)) is { } near)
            SayNear(near, _as.Thing ? $"{near.DisplayName} looks at you, and looks again. \"Do I... no.\"" : near.Role == _as.Role ? $"{near.DisplayName}: \"All right, {_as.Name}?\"" : $"{near.DisplayName}: \"That's {_as.Name}. Isn't it?\"", 5, 7);
    }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("180")] = Live.Of((int)_on, _slot, _own.Name.Replace(';', ' ').Replace('|', ' '), (int)_own.Role, _own.Thing ? 1 : 0, _own.Slot, _as.Name.Replace(';', ' ').Replace('|', ' '), (int)_as.Role, _as.Thing ? 1 : 0, _as.Slot, _look, _hatOn != null ? 1 : 0, _at.X, _at.Y, _at.Z);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "180", 15, out var s)) return; _on = (On)s.I(0); _slot = s.I(1); _own = new(s.S(2), (HumanRole)s.I(3), s.I(4) != 0, s.I(5)); _as = new(s.S(6), (HumanRole)s.I(7), s.I(8) != 0, s.I(9)); _look = s.I(10); _at = new Vector3(s.F(12), s.F(13), s.F(14));
        if (_on == On.Npc) { _npc = null; _on = On.Thing; if (s.I(11) != 0) Item(Named(_look), Temp, L(_at + Vector3.Up * 0.1f)); } Flags();   // (whoever had it on has put it down)
    }
    public override string Describe() => $"on {_own.Name} ({_on}) taken for {_as.Name}, look {Look[_look]}, you strange {Player.Strange180} face {Player.Face180?.ToString() ?? "-"} decoyed {Player.Decoyed} hat worn {_hatOn != null} {_wearT:0}";

    // ---------------------------------------------------------------- tests

    int _tst; NpcHuman? _g, _d; readonly List<NpcHuman> _row = new(); readonly List<PlayerAvatar> _me = new(); public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 180 {arg}: {s}"); _tst++; ItemNode Hat() => Inv.Slots.FirstOrDefault(i => i?.Data.TempName == Temp) ?? Got(); ItemNode Got() { var i = Item(Named(0), Temp, PlayerLocal + Vector3.Up); Inv.PickItem(i); return i; }
        void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.SetPitch(0); } NpcHuman Man(NpcHuman.Kind k, HumanRole r, Vector3 l, string n) { var h = Human(k, l, 180, n); h.MakeAutonomous(r, h.GlobalPosition, 3); return h; }
        switch (arg)
        {
            // a guard who sees you, with it on or without it
            case "guard": case "bare": if (_tst == 1) { Go(new Vector3(0.3f, 0, 5.6f), 0); if (arg == "guard") Wear(Hat()); _g = Man(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(0.3f, 0, 1.6f), "Guard 180"); } _g!.Yaw = YawToward(_g.GlobalPosition, Player.GlobalPosition); P($"{Describe()} guard {_g!.WatchState} hp {_g.Health:0} at {L(_g.GlobalPosition):0.0} sees {_g.SeesPlayerNow} fights {_g.FightsPlayer} me {PlayerLocal:0.0} injuries {Player.Injuries:0.0} refuses {Refuses(Player, A.Facility.Doors.First(d => d.Data.KeyCard >= 4))}"); break;
            // on somebody else, and then the guard comes in
            case "scapegoat": if (_tst == 1) { Go(new Vector3(1.6f, 0, 7.4f), 0); Wear(Hat()); _d = Human(NpcHuman.Kind.Clerk, new Vector3(1.6f, 0, 6.2f), 0, "Clerk 180"); _d.MakeAutonomous(HumanRole.Scientist, _d.GlobalPosition, 3); } if (_tst == 3) Put(Hat(), _d!); if (_tst == 5) _g = Man(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(0.3f, 0, 1.6f), "Guard 180"); if (_tst > 2) P($"{Describe()} clerk seen as {_d!.Seen} health {_d.Health:0} state {_d.WatchState} | guard {_g?.WatchState}"); break;
            case "dead": if (_tst == 1) { Go(new Vector3(0, 0, 6.8f)); _d = Corpse(NpcHuman.Kind.Guard, new Vector3(0, 0, 5.6f), 40, "Agent Pryce"); Put(Hat(), _d); P(Describe()); } if (_tst == 3) { TakeBack(); Wear(Hat()); P($"{Describe()} item {Hat().Data.Template.Name} | {Messages.Text}"); _g = Man(NpcHuman.Kind.Guard, HumanRole.Guard, new Vector3(0.3f, 0, 1.6f), "Guard 180"); } if (_tst > 4) P($"{Describe()} fights {_g!.FightsPlayer} | {Messages.Text}"); break;
            case "chair": if (_tst == 1) { Go(Table + new Vector3(0, 0, -1.0f)); Wear(Hat()); Player.SetPitch(-0.86f); } if (_tst == 3) { Inv.SelectedItem = Hat(); HeldClick(Hat()); } if (_tst > 1 && _tst < 6) P($"{Describe()} | {Messages.Text}"); break;
            case "show": if (_tst == 1) for (int k = 0; k < Look.Length; k++) { var h = Human(k == 5 ? NpcHuman.Kind.Guard : k % 2 == 0 ? NpcHuman.Kind.ClassD : NpcHuman.Kind.Clerk, new Vector3(-2.6f + k * 0.85f, 0, 6.9f), 0, "Look" + k); h.State = 99; _row.Add(h); } if (_tst == 3) for (int k = 0; k < Look.Length; k++) { _look = k; Dress(_row[k]); } break;
            // every look on every kind of body, with the measurements ("fit": people; "fitme": a player's, both of them)
            case "fit": case "fitdead": if (_tst == 1) { for (int b = 0; b < 3; b++) for (int k = 0; k < Look.Length; k++) { var h = arg == "fit" ? Human((NpcHuman.Kind)b, new Vector3(-2.7f + k * 0.8f, 0, 7.4f - b * 1.5f), 0, "Look" + k) : Corpse((NpcHuman.Kind)b, new Vector3(-2.7f + k * 0.8f, 0, 7.4f - b * 1.9f), 0, "Look" + k); if (arg == "fit") h.State = 99; _row.Add(h); } _aide.Vanish(); }
                if (_tst == 3) for (int i = 0; i < _row.Count; i++) { _look = i % Look.Length; Fit = "no head"; Dress(_row[i]); P($"{_row[i].Type} {Look[_look]}: {Fit}"); } if (_tst == 4) { _row[14].ShowLeader(true, 3); _row[19].ShowLeader(true, 5); } break;
            case "fitme": if (_tst == 1) for (int b = 0; b < 2; b++) for (int k = 0; k < Look.Length; k++) { var q = PlayerAvatar.Preview(Root, $"Me{b}{k}", new CoopLook(b == 1, k % 3, 0)); q.Position = new Vector3(-2.7f + k * 0.8f, 0.75f, 7.4f - b * 1.6f); Fit = "no head"; q.PreviewGear = (GearBits)((k + 1) * (int)GearBits.HatA) | (k == 3 ? GearBits.Hazmat : k == 5 ? GearBits.GasMask : k == 6 ? GearBits.NightVision : 0); _me.Add(q); } if (_tst == 3) foreach (var q in _me) P($"{q.Name}: {q.PreviewGear}"); break;
            default: if (_tst == 1) UseItem(Hat()); P(Describe()); break;
        }
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-180\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-180 does not leave its laboratory. What it looks like is reported to Security every day. No headwear of any kind is allowed on this site, and that includes hair clips and bows; anybody found with some on is searched, the record of where they have been is checked, and they are identified by a blood test, however well you know them. Tell Security at once about anybody in your department you don't recognise, or anybody dressed as if they belong there.\n\nDescription: SCP-180 appears to be a hat, or some other thing worn on the head. It has been a top hat, a skull cap, a headscarf, a hair clip and a motorcycle helmet. That is only how it looks. Every scan shows the same worn length of linen, a shroud or a veil, which would cover the face if it were put on the way it was meant to be.\n\nPut on a head, SCP-180 takes that person's identity. People who have known them all their lives can give the colour of their hair and what they've got on, and can't say who they are. Nothing the person tells them helps. It lasts until SCP-180 has somebody new, and the new one is given the identity of the last.\n\nIt works on people, on animals, and on objects. For most of March our security chief was a small dog.";
    const string Sheet = "SCP-180: DAILY APPEARANCE\n(to Security by 08:00)\n\nMon   Top hat, black. On: nobody.\nTue   Top hat, black.\nWed   Hair clip, green. WHO?\nThu   Hair clip. Found her. She's fine. She'd like her name back.\nFri   Bowler. Dr. Hale tried it on for a joke.\nSat   Bowler. On: the stand. We can't find Dr. Hale.\n      Found him. He was here all the time, he kept telling us. We'd had him arrested.\nSun   Somebody put it on the coffee table to be on the safe side.\nMon   Tea cosy. Dr. Hale in early.\nTue   Tea cosy. Dr. Hale in early.\nWed   Tea cosy. Dr. Hale working too hard. Hasn't moved.\nThu   Tea cosy. Some man keeps ringing up and saying that he's Dr. Hale. Security informed.";
}
