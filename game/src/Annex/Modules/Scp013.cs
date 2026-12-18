using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-013 "Blue Lady cigarettes" (Dexanote; image Amonost, base photo Tomasz Sienicki). EZ Safe-class
/// storage office: a records desk with the sign-out log, a washbasin with a mirror, a camera whose
/// feed shows on the desk monitor, and the Secure Storage Vault (Level 2) with the carton and a
/// cordoned evidence shelf of Dr. Rivers' sketches and his note.
/// A cigarette (lit with the book of matches beside the carton) makes you cough and see blue for a
/// while; from then on every reflection and every camera feed shows the Blue Lady where you stand
/// (<see cref="Reflection"/>), you notice her hair now and then, and death reports describe her.
/// Permanent.
/// </summary>
public sealed class Scp013 : AnnexModule
{
    public override string Number => "013";
    public override string ObjectClass => "Safe";
    public override string Title => "Blue Lady Cigarettes";
    public override string Zone => "EZ";
    public override float Width => 10f;
    public override float Depth => 11f;
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2

    const float H = 3.4f;
    public static int CartonLeft = 242; // the article's count of cigarettes remaining
    static Reflection? _reflection;
    public static bool Smoked => _reflection?.BlueLady == true;

    AnnexMirror _mirror = null!;
    Node3D _feed = null!;
    float _tint, _hairTimer = 70 * 90, _pending = -1;
    bool _sawMirror, _sawFeed;

    public override float? PhotoFov => 22;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2, 0, 8.4f), new Vector3(-2, 0.95f, 9.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var floor = AnnexKit.Mat("tilefloor.jpg", new Color(0.85f, 0.85f, 0.8f));
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(floor, wall, AnnexKit.Mat("ceiling.jpg"), H);
        // the vault across the back (z 6.5..11), its Level 2 door on the left
        Partition(new Vector3(-hw, 0, 6.5f), new Vector3(hw, 0, 6.5f), H, wall, new AnnexKit.Hole(3f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-2, 0, 6.5f), 0, keycard: 2);
        Kit.Plate("SECURE STORAGE VAULT\nLEVEL 2", new Vector3(-2, 2.92f, 6.366f), 180, 0.8f, AnnexPlates.Style.Black);
        Kit.LabelPlate("013", new Vector3(1.6f, 1.75f, 6.366f), 180, 0.75f);
        Kit.Light(new Vector3(0, H - 0.15f, 3.2f), new Color(1f, 0.97f, 0.9f), 1.1f, 10);
        Kit.Light(new Vector3(0, H - 0.15f, 8.75f), new Color(0.95f, 0.97f, 1f), 0.9f, 9);

        // office: the records desk, facing the door
        Model("desk", new Vector3(-3.2f, 0, 4.2f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-3.2f, 0, 5.1f), 0, 1f, false);
        Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(-3.2f, 0.78f, 4.35f), 0, 1f, false);
        Doc("SCP-013 Sign-Out Log", SignOut, new Vector3(-3.9f, 0.85f, 4.15f));
        Doc("Document SCP-013", DocText, new Vector3(-2.5f, 0.85f, 4.3f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.4f, 0, 2.2f), -90, 1f, true); // drawers to the room

        // the washbasin and its mirror on the right wall
        Model("sink", new Vector3(hw, 0, 3), -90, true);
        var frame = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.35f, 0.8f);
        Kit.Box(new Vector3(hw - 0.008f, 1.6f, 3), new Vector3(0.016f, 1.0f, 0.8f), frame, 2f, false);
        _mirror = new AnnexMirror { Size = new Vector2(0.72f, 0.92f), Player = Player, Position = new Vector3(hw - 0.021f, 1.6f, 3), RotationDegrees = new Vector3(0, -90, 0) };
        Root.AddChild(_mirror);
        Click(new Vector3(hw - 0.25f, 0.95f, 3), 1.4f, () => Say(Smoked ? "You splash water on her face. On your face." : "You splash cold water on your face."));

        // the camera in the front-left corner sweeping the office, its feed on the desk monitor
        var cam = SecurityCam.Create(Vector3.Zero, 225, 15, 25); // module terms: diagonally into the office
        Root.AddChild(cam);
        cam.Position = new Vector3(-hw + 0.35f, H - 0.02f, WallT + 0.35f);
        cam.Player = Player;
        cam.Close = () => PlayerInside;
        cam.RenderInterval = 6;
        _feed = new Node3D { Position = new Vector3(-2.7f, 0.915f, 4.05f), RotationDegrees = new Vector3(0, 0, 0) };   // screen toward the clerk's chair (+z)
        Root.AddChild(_feed);
        const float RS = ScpcbD.Formats.RMesh.RoomScale;
        float scale = RS * 4.5f * 0.4f * 0.7f;
        var probe = ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve(@"GFX\map\monitor.b3d"));
        var mb = probe != null ? Bounds(probe) : Vector3.One;
        probe?.Free();
        cam.AddScreen(_feed, new Vector3(0, mb.Y * scale * 0.5f / K + 0.001f, 0), 0, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
        // the feed (and its overlay) 1.2 cm proud of the monitor's face, not on it
        foreach (var q in _feed.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh is QuadMesh))
            q.Position += new Vector3(0, 0, 0.012f);

        // the vault: storage shelving on the left, the carton on a steel table, the evidence shelf
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.45f, 0.7f);
        var card = AnnexMesh.Solid(new Color(0.62f, 0.52f, 0.38f), 0.9f);
        Shelf(new Vector3(-3.65f, 0, 10.45f), 2.4f, steel, (x, y) => { if (Rng.Next(3) > 0) Kit.Box(new Vector3(x, y + 0.14f, 10.45f), new Vector3(0.4f, 0.28f, 0.36f), card, 2f, false); });
        Kit.Box(new Vector3(-1.6f, 0.45f, 9.4f), new Vector3(1.2f, 0.9f, 0.6f), steel, 2f, true);
        Model("cartonopen013", new Vector3(-1.7f, 0.9f, 9.4f), 188); // label toward the vault door, lid behind
        Model("cig013", new Vector3(-1.42f, 0.9f, 9.3f), 64);         // one left out on the table
        Click(new Vector3(-1.7f, 1.0f, 9.4f), 1.6f, TakeCigarette, () => CartonLeft > 0);
        Item("Book of Matches", "matches", new Vector3(-1.2f, 0.92f, 9.25f));
        Kit.Plate("SCP-013\nDO NOT REMOVE\nWITHOUT SIGN-OUT", new Vector3(-1.6f, 0.62f, 9.095f), 180, 0.4f, AnnexPlates.Style.Steel);

        // the evidence shelf behind a cordon: Rivers' sketches and his note
        Shelf(new Vector3(3.4f, 0, 10.45f), 2.4f, steel, null);
        for (int i = 0; i < 3; i++)
        {
            var sk = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.3f, 0.38f) }, MaterialOverride = SketchMat(i) };
            Root.AddChild(sk);
            sk.Position = new Vector3(2.65f + i * 0.72f, 0.95f + 0.19f, 10.55f);
            sk.RotationDegrees = new Vector3(-12, 180 + (i - 1) * 6, 0);
        }
        var pinned = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.36f, 0.46f) }, MaterialOverride = SketchMat(3), Position = new Vector3(3.4f, 2.15f, Depth - 0.012f), RotationDegrees = new Vector3(0, 180, 0) };
        Root.AddChild(pinned);
        Doc("Note (Dr. Rivers)", RiversNote, new Vector3(3.4f, 0.47f, 10.35f));
        var tape = AnnexMesh.Solid(new Color(0.95f, 0.8f, 0.1f), 0.7f);
        foreach (float x in new[] { 1.9f, 4.7f }) Kit.Cylinder(new Vector3(x, 0.5f, 9.4f), 0.03f, 1.0f, steel, false);
        Kit.Box(new Vector3(3.3f, 0.92f, 9.4f), new Vector3(2.8f, 0.06f, 0.008f), tape, 2f, false);
        Kit.Plate("EVIDENCE\nDO NOT CROSS", new Vector3(3.3f, 0.75f, 9.39f), 180, 0.42f, AnnexPlates.Style.Caution);

        if (_reflection == null || !GodotObject.IsInstanceValid(_reflection))
        {
            _reflection = new Reflection { Name = "Reflection", Player = Player };
            A.AddChild(_reflection);
        }
        PlayerController.DeathFilter = DeathText;
    }

    /// <summary>A steel shelf unit against the back wall: uprights and three boards; fill puts things on each board.</summary>
    void Shelf(Vector3 at, float w, Material steel, System.Action<float, float>? fill)
    {
        foreach (float dx in new[] { -w / 2 + 0.03f, w / 2 - 0.03f }) // inset: not flush with the boards' ends
            foreach (float dz in new[] { -0.22f, 0.22f })
                Kit.Box(new Vector3(at.X + dx, 0.9f, at.Z + dz), new Vector3(0.04f, 1.8f, 0.04f), steel, 2f, false);
        foreach (float y in new[] { 0.4f, 0.95f, 1.5f })
        {
            Kit.Box(new Vector3(at.X, y, at.Z), new Vector3(w, 0.03f, 0.5f), steel, 2f, true);
            if (fill != null) for (float x = at.X - w / 2 + 0.35f; x < at.X + w / 2 - 0.2f; x += 0.55f) fill(x, y + 0.015f);
        }
    }

    // ---------------------------------------------------------------- the cigarettes

    void TakeCigarette()
    {
        if (Inv.Slots.All(s => s != null)) { Say("You can't carry any more."); return; }
        CartonLeft--;
        var it = Item("Blue Lady Cigarette", "scp013", new Vector3(-1.7f, 1.0f, 9.4f));
        Inv.PickItem(it);
        Say($"You take a cigarette from the carton. The sign-out log will be short one. ({CartonLeft} left)", 5);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "matches")
        {
            Say("A book of matches. Most of them are left.", 4);
            Inv.SelectedItem = null;
            return true;
        }
        if (item.Data.TempName != "scp013") return false;
        if (!Inv.Slots.Any(s => s?.Data.TempName == "matches"))
        {
            Say("A cigarette with a pale blue filter. You have nothing to light it with.", 5);
            Inv.SelectedItem = null;
            return true;
        }
        Inv.RemoveItem(item);
        Sfx.Play2D(Root, AnnexMesh.AssetPath("matchstrike.wav"), 0.8f);
        Say("You strike a match and light the cigarette. The smoke is sweet, almost floral.", 6);
        _pending = 70 * 2.5f;
        return true;
    }

    void Smoke()
    {
        Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg");
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 9);
        _tint = 70 * 20;
        if (Smoked) { Say("You finish it slowly. Your hands have stopped shaking.", 6); return; }
        _reflection?.BecomeBlueLady();
        Say("You cough, and keep coughing. When it passes your clothes sit wrong on you, as if they belonged to someone broader.", 8);
        _hairTimer = 70 * Rnd(40, 70);
    }

    static readonly string[] HairLines =
    {
        "You reach up to push your hair out of your eyes. There's nothing there.",
        "Your hair feels far too short.",
        "You catch yourself tucking hair behind an ear.",
        "Something is wrong with your voice. It's too low.",
        "You can't remember the last time your hair was this short.",
        "Your hands look large and coarse to you.",
    };

    public override void Tick(float ft)
    {
        if (_pending > 0 && (_pending -= ft) <= 0)
        {
            Smoke();
            Sfx.Play2D(Root, AnnexMesh.AssetPath("exhale.wav"), 0.6f);
        }
        if (_tint > 0)
        {
            _tint -= ft;
            A.Ui.Tint(new Color(0.25f, 0.45f, 1f, Mathf.Clamp(_tint / (70 * 20f), 0, 1) * 0.32f));
        }
        if (!Smoked) return;
        if ((_hairTimer -= ft) <= 0)
        {
            _hairTimer = 70 * Rnd(90, 200);
            if (Player.KillTimer >= 0) Say(HairLines[Rand(0, HairLines.Length - 1)], 6);
        }
        if (!PlayerInside) return;
        // the first time you see her looking back at you
        if (!_sawMirror && LookingAt(_mirror.GlobalPosition, 3f))
        {
            _sawMirror = true;
            Say("The woman in the mirror lifts her hand when you lift yours. Of course she does. It's you.", 8);
        }
        if (!_sawFeed && LookingAt(_feed.GlobalPosition + Vector3.Up * 0.25f, 2.5f))
        {
            _sawFeed = true;
            Say("The monitor shows a woman in blue standing exactly where you stand.", 7);
        }
    }

    bool LookingAt(Vector3 world, float range)
    {
        var cam = Player.Camera;
        var to = world - cam.GlobalPosition;
        return to.Length() < range && to.Normalized().Dot(-cam.GlobalBasis.Z) > 0.94f;
    }

    /// <summary>Death reports after smoking: the attending staff describe her.</summary>
    static string DeathText(string msg)
    {
        if (!Smoked || msg.Contains("[013]")) return msg;
        string Swap(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"\b(he|He|him|his|His|himself)\b", m => m.Value switch
        {
            "he" => "she", "He" => "She", "him" => "her", "his" => "her", "His" => "Her", _ => "herself",
        });
        return Swap(msg) + "\n\n[013] Note: the subject had been exposed to SCP-013. Attending staff report that the subject was a woman in her twenties with long black hair, matching no personnel file. Records list D-9341 as male.";
    }

    // ---------------------------------------------------------------- Rivers' sketches

    /// <summary>A pencil sketch of her, drawn on paper (variant: 0-2 the shelf, 3 the one pinned up).</summary>
    static StandardMaterial3D SketchMat(int variant)
    {
        const int W = 240, Hh = 304;
        var img = Image.CreateEmpty(W, Hh, false, Image.Format.Rgb8);
        var rng = new System.Random(130 + variant);
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                float n = (float)rng.NextDouble() * 0.04f;
                img.SetPixel(x, y, new Color(0.9f - n, 0.88f - n, 0.82f - n));
            }
        void Dot(float x, float y, float a)
        {
            int ix = (int)x, iy = (int)y;
            if (ix < 0 || iy < 0 || ix >= W || iy >= Hh) return;
            var c = img.GetPixel(ix, iy);
            img.SetPixel(ix, iy, c.Lerp(new Color(0.18f, 0.18f, 0.2f), a));
        }
        void Line(float x0, float y0, float x1, float y1, float a = 0.55f)
        {
            int steps = (int)(new Vector2(x1 - x0, y1 - y0).Length() * 1.5f) + 1;
            float jx = 0, jy = 0;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                jx += ((float)rng.NextDouble() - 0.5f) * 0.6f; jy += ((float)rng.NextDouble() - 0.5f) * 0.6f;
                jx *= 0.9f; jy *= 0.9f;
                Dot(Mathf.Lerp(x0, x1, t) + jx, Mathf.Lerp(y0, y1, t) + jy, a);
            }
        }
        void Oval(float cx, float cy, float rx, float ry, float a = 0.55f, float from = 0, float to = Mathf.Tau)
        {
            int n = 60;
            for (int i = 0; i < n; i++)
            {
                float t0 = from + (to - from) * i / n, t1 = from + (to - from) * (i + 1) / n;
                Line(cx + Mathf.Cos(t0) * rx, cy + Mathf.Sin(t0) * ry, cx + Mathf.Cos(t1) * rx, cy + Mathf.Sin(t1) * ry, a);
            }
        }
        bool close = variant == 1 || variant == 3;
        float s = close ? 1.8f : 1f, cx = W / 2f, cy = close ? 120 : 82;
        // the face, eyes, mouth
        for (int pass = 0; pass < 2; pass++) Oval(cx, cy, 26 * s, 34 * s, 0.5f);
        Line(cx - 13 * s, cy - 4 * s, cx - 5 * s, cy - 5 * s, 0.7f); Line(cx + 5 * s, cy - 5 * s, cx + 13 * s, cy - 4 * s, 0.7f);
        Oval(cx - 9 * s, cy - 2 * s, 3 * s, 2 * s, 0.75f); Oval(cx + 9 * s, cy - 2 * s, 3 * s, 2 * s, 0.75f);
        Line(cx, cy + 2 * s, cx - 2 * s, cy + 11 * s, 0.4f);
        Line(cx - 7 * s, cy + 19 * s, cx + 7 * s, cy + 19 * s, 0.5f);
        // long hair, many strokes falling past the shoulders
        for (int k = 0; k < 26; k++)
        {
            float side = k % 2 == 0 ? -1 : 1, off = (float)rng.NextDouble();
            float sx = cx + side * (6 + off * 22) * s, sy = cy - (30 + off * 8) * s;
            float ex = cx + side * (30 + off * 16) * s, ey = cy + (60 + off * 70) * (close ? 1.1f : 1f);
            Line(sx, sy, cx + side * (32 + off * 6) * s, cy, 0.45f);
            Line(cx + side * (32 + off * 6) * s, cy, ex, Mathf.Min(ey, Hh - 6), 0.4f);
        }
        if (!close)
        {
            // shoulders and the dress
            Line(cx - 30, cy + 48, cx - 62, cy + 70); Line(cx + 30, cy + 48, cx + 62, cy + 70);
            Line(cx - 62, cy + 70, cx - 70, Hh - 20); Line(cx + 62, cy + 70, cx + 70, Hh - 20);
            for (int k = 0; k < 40; k++) { float y = cy + 80 + k * 4; Line(cx - 55, y, cx + 55, y + 6, 0.12f); } // shading
        }
        if (variant == 3) for (int k = 0; k < 6; k++) Line(20, Hh - 30 + k * 3, 20 + 30 + (float)rng.NextDouble() * 160, Hh - 30 + k * 3, 0.35f); // scrawl underneath
        return new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Back };
    }

    static Vector3 Bounds(Node3D model)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(model, Transform3D.Identity);
        return any ? box.Size : Vector3.One;
    }

    public override void Test(string arg)
    {
        float hw = Width / 2;
        if (arg is "smoke" or "mirror" or "feed")
        {
            if (arg != "feed") { Inv.PickItem(Item("Book of Matches", "matches", PlayerLocal)); var c = Item("Blue Lady Cigarette", "scp013", PlayerLocal); Inv.PickItem(c); UseItem(c); }
            var at = arg == "feed" ? new Vector3(-2.7f, 0, 2.2f) : new Vector3(hw - 1.3f, 0, 3);
            var look = arg == "feed" ? new Vector3(-2.7f, 0.95f, 4.3f) : new Vector3(hw, 1.5f, 3);
            var d = W(look) - W(at); d.Y = 0;
            Player.Teleport(W(at), Mathf.Atan2(-d.X, -d.Z));
        }
    }

    public override string Describe() => $"carton {CartonLeft}" + (Smoked ? ", smoked" : "");

    const string DocText =
        "Item #: SCP-013\nObject Class: Safe\n\n" +
        "Special Containment Procedures: SCP-013 is kept in a Secure Storage Vault on site. Removal of any instance requires an entry in the sign-out log. " +
        "Staff are not to smoke, open or handle SCP-013 outside approved testing. Any instance found outside containment is to be returned at once.\n\n" +
        "Description: SCP-013 is a carton of cigarettes of the \"Blue Lady\" brand, which has never been manufactured. " +
        "**Subjects who smoke an instance come to believe that they are a particular woman: they see her in mirrors, in photographs and on camera feeds where they should see themselves, and refer to her body as their own.** " +
        "Others perceive no change. The effect does not wear off. Its onset is marked by coughing and a brief blue cast to the vision.\n\n" +
        "Remaining instances: 242.\n\n" +
        "— original article: Dexanote; image: Amonost, base photo Tomasz Sienicki (CC BY-SA 3.0)";

    const string SignOut =
        "SCP-013 — SIGN-OUT LOG\n\n" +
        "D-1301 / test 013-1 — 1 instance — smoked\n" +
        "D-1307 / test 013-2 — 1 instance — smoked\n" +
        "Dr. Rivers — 1 instance — \"for analysis\" — NOT RETURNED\n" +
        "Dr. Rivers — 1 instance — NOT RETURNED\n" +
        "Dr. Rivers — 2 instances — NOT RETURNED. Clearance suspended.\n" +
        "Security — count verified: 242. Carton moved to the vault.\n";

    const string RiversNote =
        "(found in Dr. Rivers' desk after his removal from the project, folded inside the sketchbook)\n\n" +
        "Every morning I look in the mirror to shave and she is there instead, and every morning I forget for a second and I'm glad to see her.\n\n" +
        "They say she isn't real. They say there's no record of her anywhere. I drew her so I'd know her face if the mirror ever stops.\n\n" +
        "i miss you";
}
