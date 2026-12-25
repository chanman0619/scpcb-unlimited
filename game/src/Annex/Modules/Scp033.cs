using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-033 "The Missing Number" (Mulciber). An LCZ conference room gone irregular - the whiteboard's
/// sums run into a symbol that isn't a number - beside a vault holding the sheet it's written on;
/// "NO ELECTRONIC DEVICES WITHIN 30 m".
/// The sheet is a carryable item. Carried, it degrades your electronics (S-NAV garbage, radio static,
/// batteries drain) and pulps paper documents; near it, keypads scramble and card readers fail. It
/// decays after long enough in your pocket. Carried into SCP-079's chamber it crashes 079 (no more
/// remote door control). The breach let a copy loose: the room's photocopier corner is crawling with
/// the symbol, spreading over the walls, and the room's own doors are unreliable.
/// </summary>
public sealed class Scp033 : AnnexModule
{
    public override string Number => "033";
    public override string Title => "The Missing Number";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 2; // a conference room and a document vault: Level 2 (the vault inside is Level 3)

    const float H = 3.0f;
    const float Wall = 6.6f;           // conference room z 0..6.6, vault beyond
    const float Field = 6f;            // readers/keypads this close to the sheet are scrambled
    const float DecayTicks = 70 * 60 * 15; // 15 minutes carried and it falls apart

    ItemNode? _sheet;
    DoorNode _vault = null!;
    Label3D _screen = null!;
    readonly List<Node3D> _marks = new();
    float _markT = 70 * 20, _pulpT = 70 * 50, _carried, _screenT;
    bool _warned079, _warnedCarry;
    static Scp033? _live;
    static readonly Vector3 Copier = new(-4.2f, 0, 1.2f);

    public override float? PhotoFov => 62;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.8f, 0, 1.0f), new Vector3(-2.0f, 1.3f, 4.5f));

    public override void Build()
    {
        _live = this;
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, AnnexKit.Mat("concretewall.jpg"),
            new AnnexKit.Hole(hw + 2.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _vault = Door(new Vector3(2.5f, 0, Wall), 0, keycard: 3);
        Kit.Light(new Vector3(0, H - 0.15f, 3.3f), new Color(1f, 0.97f, 0.9f), 1.1f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 8.3f), new Color(0.95f, 0.97f, 1f), 0.8f, 6);
        Kit.Plate("NO ELECTRONIC DEVICES\nWITHIN 30 m", new Vector3(-1.3f, 1.75f, WallT + 0.004f), 0, 0.65f, AnnexPlates.Style.Danger);
        Kit.Plate("SCP-033\nDOCUMENT VAULT", new Vector3(0.6f, 1.8f, Wall - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Steel);

        // the conference table and its chairs
        var wood = AnnexKit.Mat("wood.jpg");
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.6f);
        Kit.Box(new Vector3(0.6f, 0.74f, 3.4f), new Vector3(1.3f, 0.05f, 3.6f), wood, 1f, false);
        foreach (var (dx, dz) in new[] { (-0.55f, -1.65f), (0.55f, -1.65f), (-0.55f, 1.65f), (0.55f, 1.65f) })
            Kit.Box(new Vector3(0.6f + dx, 0.36f, 3.4f + dz), new Vector3(0.06f, 0.72f, 0.06f), steel, 1f, false);
        Kit.Collider(new Vector3(0.6f, 0.38f, 3.4f), new Vector3(1.3f, 0.76f, 3.6f));
        var seat = AnnexMesh.Solid(new Color(0.18f, 0.2f, 0.28f), 0.85f);
        for (int i = 0; i < 4; i++)
            foreach (int s in new[] { -1, 1 })
            {
                var c = new Vector3(0.6f + s * 1.0f, 0, 2.1f + i * 0.85f);
                Kit.Box(c + new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.06f, 0.45f), seat, 1f, false);
                Kit.Box(c + new Vector3(s * 0.21f, 0.75f, 0), new Vector3(0.05f, 0.55f, 0.42f), seat, 1f, false);
                Kit.Box(c + new Vector3(0, 0.21f, 0), new Vector3(0.05f, 0.42f, 0.05f), steel, 1f, false);
            }
        // the whiteboard on the right wall, and the screen beside it
        Kit.Box(new Vector3(hw - 0.03f, 1.55f, 3.4f), new Vector3(0.04f, 1.2f, 2.4f), AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.4f, 0.5f), 1f, false);
        var board = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2.3f, 1.12f) }, MaterialOverride = AnnexMesh.Tex("board033.png", 1f, 0.5f), Position = new Vector3(hw - 0.062f, 1.55f, 3.4f), RotationDegrees = new Vector3(0, -90, 0) };
        Root.AddChild(board);
        Kit.Box(new Vector3(-hw + 0.04f, 1.6f, 3.6f), new Vector3(0.06f, 0.75f, 1.3f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.06f), 0.4f), 1f, false);
        _screen = Kit.Readout(new Vector3(-hw + 0.075f, 1.6f, 3.6f), 90, 1.2f, 0.66f, new Color(0.7f, 0.85f, 1f), 23);   // 6 lines of 18 glyphs fit (user 2026-12-12: text ran off the screen)
        _screen.Text = "QUARTERLY REVIEW\n\nITEMS IN STORAGE: 1";
        Doc("Document SCP-033", DocText, new Vector3(0.4f, 0.775f, 2.4f));
        Doc("033 Meeting Minutes", Minutes, new Vector3(0.8f, 0.775f, 4.4f));

        // the photocopier in the corner, where the copy got out
        AnnexPanel.Box(Root, Copier + new Vector3(0, 0.5f, 0), new Vector3(0.8f, 1.0f, 0.65f), new AnnexPanel.Face(AnnexPanel.Cb("metalpanels.jpg", new Color(0.8f, 0.8f, 0.78f)), 1f));
        Kit.Collider(Copier + new Vector3(0, 0.5f, 0), new Vector3(0.8f, 1.0f, 0.65f));
        Kit.Box(Copier + new Vector3(0, 1.03f, 0), new Vector3(0.7f, 0.05f, 0.55f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.5f), 1f, false);
        Kit.Box(Copier + new Vector3(0.48f, 0.82f, 0), new Vector3(0.18f, 0.02f, 0.3f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.6f), 1f, false); // output tray
        for (int i = 0; i < 6; i++) Mark(new Vector3(-hw + 0.012f + i * 0.0015f, Rnd(0.6f, 2.4f), Copier.Z + Rnd(-0.8f, 1.2f)), 90);

        // the vault: a steel lectern, the sheet on it under a glass cover
        Kit.Box(new Vector3(0, 0.5f, 8.6f), new Vector3(0.6f, 1.0f, 0.5f), steel, 1f, true);
        Kit.Box(new Vector3(0, 1.02f, 8.6f), new Vector3(0.7f, 0.04f, 0.6f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f), 1f, false);
        _sheet = Item("SCP-033", "scp033", new Vector3(0, 1.05f, 8.6f));
        Kit.Plate("SCP-033\nHANDLE WITH TONGS\nNO PENS, NO CAMERAS", new Vector3(0, 1.6f, Depth - WallT - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution);
        Item("9V Battery", "bat", new Vector3(3.6f, 0.02f, 1.0f));

        Electronics.Jams.Add(JamsDoor);
    }

    /// <summary>The symbol, drawn on a wall: a quad of the sheet's glyph.</summary>
    void Mark(Vector3 at, float yaw)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = Glyph, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.08f, 0.08f, 0.1f, 0.9f),
            Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        float s = Rnd(0.18f, 0.45f);
        var q = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(s, s) }, MaterialOverride = mat, Position = at, RotationDegrees = new Vector3(0, yaw, Rnd(-30, 30)) };
        Root.AddChild(q); Sent(q);   // (joined players: they were never told of it; 2026-12-24)
        _marks.Add(q);
    }

    static ImageTexture? _glyph;
    /// <summary>SCP-033's glyph, cut from the sheet texture's style: drawn once in code (a loop crossed by a hooked stroke).</summary>
    static ImageTexture Glyph
    {
        get
        {
            if (_glyph != null) return _glyph;
            const int N = 64;
            var img = Image.CreateEmpty(N, N, false, Image.Format.Rgba8);
            void Dot(float x, float y) { for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int px = (int)x + dx, py = (int)y + dy; if (px >= 0 && py >= 0 && px < N && py < N && dx * dx + dy * dy <= 5) img.SetPixel(px, py, Colors.White); } }
            void Line(Vector2 a, Vector2 b) { int n = (int)(a.DistanceTo(b) * 2); for (int i = 0; i <= n; i++) { var p = a.Lerp(b, i / (float)n); Dot(p.X, p.Y); } }
            for (int i = 0; i < 80; i++) { float t = Mathf.DegToRad(200 + i * 4); Dot(30 + Mathf.Cos(t) * 13, 22 + Mathf.Sin(t) * 13); }
            Line(new Vector2(42, 26), new Vector2(26, 54));
            Line(new Vector2(26, 54), new Vector2(48, 50));
            Line(new Vector2(14, 34), new Vector2(36, 30));
            Line(new Vector2(48, 50), new Vector2(54, 38));                       // the hook doubles back
            for (int i = 0; i < 30; i++) { float t = i * Mathf.Tau / 30; Dot(52 + Mathf.Cos(t) * 5, 14 + Mathf.Sin(t) * 5); } // and a ring above, where no numeral has one
            return _glyph = ImageTexture.CreateFromImage(img);
        }
    }

    // ---------------------------------------------------------------- the field

    bool Carried => _sheet != null && GodotObject.IsInstanceValid(_sheet) && Inv.Slots.Contains(_sheet);

    /// <summary>Where the sheet is (null = gone).</summary>
    Vector3? SheetAt => _sheet == null || !GodotObject.IsInstanceValid(_sheet) ? null : Carried ? Player.GlobalPosition : _sheet.Visible ? _sheet.GlobalPosition : null;

    /// <summary>Only its own chamber's readers and keypads (user 2026-12-12: "still able to affect readers outside of its
    /// cc"): the entrance and any door inside, and only while the sheet is in there with them - carried or lying loose.
    /// Carried out of the chamber it scrambles nothing (the radio static it causes is separate).</summary>
    bool JamsDoor(DoorNode d)
    {
        if (SheetAt is not { } at || !InsideLocal(L(at), 0)) return false;
        bool ours = d == Entrance || InsideLocal(L(d.GlobalPosition), -0.1f);
        if (!ours) return false;
        // carried in here it scrambles them every time; lying loose, half the time
        return Carried || Rand(0, 1) == 0;
    }

    public override void Tick(float ft)
    {
        // the copy's symbols creep over the walls, a few a minute
        if (_marks.Count < 60 && (_markT -= ft) <= 0)
        {
            _markT = 70 * Rnd(12, 30);
            int side = Rand(0, 2);
            float hw = Width / 2;
            if (side == 0) Mark(new Vector3(-hw + 0.012f + (0.002f + (_marks.Count % 25) * 0.0012f), Rnd(0.3f, H - 0.3f), Rnd(0.4f, Wall - 0.4f)), 90);
            else if (side == 1) Mark(new Vector3(Rnd(-hw + 0.4f, -1.2f), Rnd(0.3f, H - 0.3f), WallT + 0.012f + (0.002f + (_marks.Count % 25) * 0.0012f)), 0);
            else Mark(new Vector3(Rnd(-hw + 0.4f, hw - 0.4f), H - 0.012f - (0.002f + (_marks.Count % 25) * 0.0012f), Rnd(0.4f, Wall - 0.4f)), 0);
            if (side == 2) _marks[^1].RotationDegrees = new Vector3(90, 0, Rnd(0, 360));
        }
        // the screen fills with it while the sheet is near
        if ((_screenT -= ft) <= 0)
        {
            _screenT = 9;
            bool near = SheetAt is { } s && s.DistanceTo(W(new Vector3(-Width / 2, 1.6f, 3.6f))) < 12;
            _screen.Text = near ? Garbage(Rng, 6, 18) : "QUARTERLY REVIEW\n\nITEMS IN STORAGE: 1";
        }
        if (!Carried) { if (SheetAt is { } s2 && s2.DistanceTo(Player.GlobalPosition) < Field) Electronics.Set(0.6f); return; }
        // carried: electronics die, paper pulps, the sheet itself wears away
        Electronics.Set(1f);
        if (!_warnedCarry) { _warnedCarry = true; Say("The S-NAV's screen dissolves into noise the moment you pocket the sheet.", 5); }
        foreach (var it in Inv.Slots)
            if (it != null && (it.Data.TempName is "nav" or "radio" or "fineradio" or "veryfineradio" or "18vradio") && it.Data.State > 0 && it.Data.State <= 100 && it.Data.Template.Name != "S-NAV Navigator Ultimate")
                it.Data.State = Mathf.Max(0, it.Data.State - ft * 0.02f);
        if ((_pulpT -= ft) <= 0)
        {
            _pulpT = 70 * Rnd(40, 70);
            var doc = Inv.Slots.FirstOrDefault(i => i != null && i != _sheet && (i.Data.TempName is "paper" or "adoc"));
            if (doc != null)
            {
                Say($"The {doc.Data.Name} has gone soft and grey in your pocket, the ink run to nothing.", 5);
                Inv.RemoveItem(doc);
                var pulp = Item("Pulped Paper", "misc", PlayerLocal + Vector3.Up);
                Inv.PickItem(pulp);
            }
        }
        _carried += ft;
        if (_carried > DecayTicks && _sheet != null)
        {
            Say("SCP-033 crumbles to grey flakes in your hand. The symbol is the last thing to go.", 6);
            Inv.RemoveItem(_sheet);
            _sheet = null;
            return;
        }
        // into SCP-079's chamber: the AI chokes on it
        if (!Electronics.Crashed079 && Facility.PlayerRoom?.Template.Name == "room079")
        {
            Electronics.Crashed079 = true;
            DoorNode.RemoteDoorOn = false;
            if (!_warned079) { _warned079 = true; Say("Every screen in the chamber fills with the symbol at once. The fans scream, then stop. SCP-079 has gone silent.", 7); }
            GD.Print("[033] SCP-079 crashed");
        }
    }

    static string Garbage(System.Random r, int rows, int cols)
    {
        const string g = "#%&@?7$0/|=+<>~";
        var sb = new System.Text.StringBuilder();
        for (int y = 0; y < rows; y++) { for (int x = 0; x < cols; x++) sb.Append(r.Next(5) == 0 ? ' ' : g[r.Next(g.Length)]); sb.Append('\n'); }
        return sb.ToString();
    }

    public override bool UseItem(ItemNode item)
    {
        if (item != _sheet) return false;
        Say("You look at the sheet. You can count to the symbol, and past it, and then you can't count at all. You put it away before you lose your place.", 6);
        Player.Sanity = Mathf.Min(Player.Sanity, -250);
        return true;
    }

    public override string Describe() => $"sheet {(SheetAt == null ? "gone" : Carried ? $"carried {_carried / 70:0}s" : "loose")} marks {_marks.Count} em {Electronics.Now:0.0} 079 {(Electronics.Crashed079 ? "crashed" : "up")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "take": if (_sheet != null) Inv.PickItem(_sheet); break;
            case "jamcount":
            {
                // how many doors anywhere read as scrambled (each checked 20 times: loose is a coin toss)
                string Count() { int n = 0; foreach (var d in Facility.Doors) for (int k = 0; k < 20; k++) if (JamsDoor(d)) { n++; break; } return $"{n} (ours: entrance {(Entrance != null && Enumerable.Range(0, 20).Any(_ => JamsDoor(Entrance)))})"; }
                GD.Print($"[033] loose on its desk: {Count()}");
                if (_sheet != null) Inv.PickItem(_sheet);
                Player.Teleport(W(new Vector3(0, 0, 3)));
                GD.Print($"[033] carried, inside: {Count()}");
                Player.Teleport(W(new Vector3(0, 0, -3)));
                GD.Print($"[033] carried, out in the corridor: {Count()}");
                break;
            }
            case "marks": for (int i = 0; i < 20; i++) { _markT = 0; Tick(1); } break;
            case "079": Electronics.Crashed079 = true; DoorNode.RemoteDoorOn = false; break;
            case "decay": _carried = DecayTicks; break;
        }
    }

    const string DocText = @"Item #: SCP-033

Object Class: Euclid

Special Containment Procedures: SCP-033 is to be kept in the document vault adjoining Conference Room 4. No electronic devices are permitted within 30 m of SCP-033. No writing materials are to be brought into the vault. Personnel handling SCP-033 are to use tongs, and are not to read it.

Description: SCP-033 is a sheet of A4 paper bearing a handwritten integer between 3 and 4. Persons who view it become aware of, and able to use, this additional number. The awareness is contagious: counting, arithmetic and data stored in the vicinity of SCP-033 begin to incorporate it. Electronic devices within approximately 30 m fail, display garbage, or lose charge. Paper decays.

SCP-033 itself is degrading. Projected lifespan under current procedures: unknown, but finite.

Addendum: A copy of SCP-033 was made on the Conference Room 4 photocopier during Incident 033-2. The copy has not been recovered. See Meeting Minutes.";

    const string Minutes = @"MEETING MINUTES - CONFERENCE ROOM 4

Attendees: Dr. Aldous, Dr. Pierce, J. Moon (admin)

1. Agenda items 1 through [SYMBOL]. Dr. Pierce objected to the numbering. The objection was noted.
2. The photocopier is to be removed. Nobody remembers making a copy. The counter says we made one.
3. The door readers in this wing keep rejecting cards. Facilities says nothing is wrong with them.
4. Dr. Aldous asked how many chairs there are. Everyone counted. Everyone got a different answer.
5. Meeting adjourned at [SYMBOL] o'clock.

ACTION: wipe the whiteboard. It keeps coming back.";
}
