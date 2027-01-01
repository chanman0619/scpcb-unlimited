using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// First-person models for annex items held in the hand (user 2026-12-12: "scp-034 should have an fps model of
/// the player holding it"). The item's own annexgen model plus D-9341's hand (ViewHands), both drawn with the
/// view-model shader like the P90 so walls never cut them. An item shows while it's selected, the inventory is
/// shut and the player is alive. Swing() plays a quick stab/thrust.
/// </summary>
public partial class AnnexHeldView : Node
{
    public PlayerController Player = null!;
    public Inventory Inventory = null!;

    sealed class Spec
    {
        public string Model = "";
        public Vector3 Pos, Rot;        // where the item sits in camera space
        public float Turn;              // the model alone turned about its own y (degrees): one made to be read from -z, to face whoever holds it
        public float Scale = 1;         // drawn bigger than life, as view models are
        public Vector3? Blade, Back;    // instead of Rot: where the item's -z (the blade) and +x (the back of the hand) point in view space
        public ViewHands.Grip? Hand;    // in the item's own space
        public ViewHands.Grip? Hand2;   // the other hand, for something big
        public ViewHands.Grip? Aux;     // a hand that comes in for a moment (pulling SCP-109's cork)
        public bool Gloves;             // shown in insulated gloves if they're carried
    }

    static readonly Dictionary<string, Spec> Specs = new()
    {
        // SCP-034: held in the right fist, blade forward and a little in; the haft lies along z (blade toward -z)
        ["scp034"] = new Spec
        {
            // a hammer grip (user 2026-12-12: "does not look right" - the hand was mirrored, thumb toward the pommel): the haft
            // runs through the fist, index and thumb toward the blade, fingers up the right side and curled over the top
            // placed like a CS:GO knife (user 2026-12-12): low on the right, the forearm running in from the bottom-right
            // corner, the blade out ahead toward the middle of the view, nearly level, canted a little
            // the usual FPS knife pose (CS:GO, CoD; user 2026-12-12: "model the hand after that"): the right fist low on the right,
            // the forearm off the bottom-right of the view, the haft diagonal across the palm so the blade angles up and left
            // toward the middle of the screen, edge down; the thumb wrapped across the curled index on the near side
            // the usual FPS knife pose (CS:GO, CoD; user 2026-12-12): the right fist low on the right, blade out of the thumb and
            // index side angling up and left toward the middle, the back of the hand and its row of knuckles toward the camera
            // (not the fingertips: that read as holding it backwards), the wrist bent so the forearm runs off the bottom right
            Model = "knife034", Pos = new Vector3(0.17f, -0.205f, -0.38f), Scale = 1.3f,   // a little lower (user 2026-12-12)
            Blade = new Vector3(-0.31f, 0.62f, -0.72f), Back = new Vector3(-0.75f, -0.15f, 0.45f),   // the item's +x: its -x, the back of the hand, faces away right, so the palm side shows (user 2026-12-12)
            Hand = new ViewHands.Grip
            {
                // a right hand: palm on the left of the haft facing right, fingers up and wrapped round it, index and thumb at
                // the blade end; the forearm bends back at the wrist toward the camera
                Palm = new Vector3(-0.026f, -0.014f, 0.045f), Dir = Vector3.Up, Across = Vector3.Forward, Normal = Vector3.Right,
                Curl = new[] { new[] { 72f, 80f, 38f }, new[] { 76f, 82f, 40f }, new[] { 78f, 82f, 40f }, new[] { 80f, 80f, 40f } },
                ThumbDir = new Vector3(0.7f, 0.7f, -0.15f), ThumbCurl = 20, Elbow = new Vector3(-0.07f, -0.34f, 0.16f),   // a straighter wrist (user 2026-12-12)   // the thumb pressed along the haft toward the blade
            },
        },
    };

    /// <summary>SCP-198: the cup that has the local player's hand, seen whenever nothing else is held.</summary>
    public static string? Fused;
    /// <summary>...how full it is (1: to the brim), how much of it fills in a second, and the seconds since a drink from it (-1: none).</summary>
    public static float Fill, FillRate, SipFor = -1; public const float SipSecs = 1.5f;
    /// <summary>The player's game ended with it still on their hand.</summary>
    public static bool FusedToTheEnd; float _level = -1;
    static readonly Vector3 CupAt = new(0.105f, -0.2f, -0.33f);
    /// <summary>Tipped a little towards the eyes so that what's in it is always seen; up to the mouth and back for a drink.</summary>
    void Cup198(string want, float dt)
    {
        Fill = Mathf.Min(1, Fill + FillRate * dt); float up = 0, shown = Fill; if (SipFor >= 0) { SipFor = _sipHold >= 0 ? _sipHold : SipFor + dt; up = S(0, 0.4f, SipFor) * (1 - S(1.02f, SipSecs, SipFor)); shown = Mathf.Max(Fill, _sipFrom * (1 - S(0.42f, 1.0f, SipFor))); if (SipFor > SipSecs) SipFor = -1; } else _sipFrom = Fill;
        int f = System.Array.FindIndex(AnnexModels23.Forms, x => want.EndsWith(x)); if (Mathf.Abs(shown - _level) > 0.002f || shown >= 1 && _level < 1) { _level = shown; AnnexModels23.Level(_view, f, shown); }
        _raise = Mathf.MoveToward(_raise, 0, 0.08f); float ms = Time.GetTicksMsec() / 1000f, bob = Mathf.Sin(ms * 6.25f) * Player.CurrSpeed * 0.2f, full = Fill >= 1 ? 1 : 0; float gulp = up > 0.95f ? Mathf.Sin(SipFor * 21) * 0.004f : 0;
        _view.Position = CupAt.Lerp(new Vector3(0.012f, -0.135f, -0.225f), up) + new Vector3(full * 0.0006f * Mathf.Sin(ms * 41), bob - _raise * 0.25f + gulp + full * 0.0005f * Mathf.Sin(ms * 53), 0) + new Vector3(0.09f, -0.07f, 0) * Player.Kneel;   // (held out to the side while they're sick)
        _view.Basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(Mathf.Lerp(36, 74, up)), 0, Mathf.DegToRad(4 * (1 - up))));
        // what's in it leans as the hand is carried about, and takes a while to lie flat
        var cam = Player.GlobalRotation.Y; float turn = Mathf.Wrap(cam - _yawWas, -Mathf.Pi, Mathf.Pi) / Mathf.Max(dt, 0.001f); _yawWas = cam; var push = new Vector2(Mathf.Clamp(turn * 0.1f, -0.5f, 0.5f), Mathf.Cos(ms * 6.25f) * Mathf.Min(Player.CurrSpeed * 6, 0.22f)); _sloshV += (push * 60 - _slosh * 150 - _sloshV * 5) * Mathf.Min(dt, 0.03f); _slosh = (_slosh + _sloshV * Mathf.Min(dt, 0.03f)).Clamp(new Vector2(-0.4f, -0.4f), new Vector2(0.4f, 0.4f)); if (_sipHold >= 0 || FillRate == 0) _slosh = Vector2.Zero; Hand198.Pour(_view, shown > Fill + 0.01f ? _wasIn : Contents, _slosh); if (SipFor < 0) _wasIn = Contents;
    }
    Vector2 _slosh, _sloshV; float _yawWas; int _wasIn; /// <summary>...and what of (Hand198.In).</summary>
    public static int Contents;
    float _sipFrom; static float _sipHold = -1;
    /// <summary>Test: held so (screenshots).</summary>
    public static void TestCup(string cup, float fill, float sip) { Fused = cup; Fill = fill; FillRate = 0; _sipHold = SipFor = sip; if (_live != null) { _live._sipFrom = fill; _live._wasIn = Contents; } }
    static AnnexHeldView? _live;
    static readonly Dictionary<string, Spec> More = new()
    {
        // the fire extinguisher (user 2026-12-13): carried low on the right by its top handle, the hose swung forward so the
        // horn points ahead past the bottle's left; the right hand over the handle and lever, fingers wrapped forward
        ["extinguisher"] = new Spec
        {
            Model = "extinguisherview", Pos = new Vector3(0.2f, -0.66f, -0.5f), Rot = new Vector3(6, 4, 0), Scale = 1f,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.01f, 0.6f, 0.02f), Dir = Vector3.Forward, Across = Vector3.Left, Normal = Vector3.Down,
                ThumbDir = new Vector3(-0.3f, -0.2f, -1f), ThumbCurl = 15, Elbow = new Vector3(0.14f, 0.3f, 0.42f),
            },
        },
    };
    static AnnexHeldView()
    {
        foreach (var kv in More) Specs[kv.Key] = kv.Value;
        // SCP-063 (user 2026-12-14): held like the knife, low on the right, bristles forward and up toward the middle
        var k = Specs["scp034"];
        Specs["brush063"] = new Spec { Model = "brush063", Pos = new Vector3(0.22f, -0.44f, -0.36f), Scale = 1.3f, Blade = new Vector3(-0.3f, 0.45f, -0.84f), Back = k.Back, Hand = k.Hand };
        // SCP-104: on the open right palm, fingers cupped up round it (user 2026-12-22: "an fps viewmodel where you can toss it")
        float br = AnnexModels13.BallR;
        Specs["ball104"] = new Spec
        {
            Model = "ball104", Pos = new Vector3(0.13f, -0.25f, -0.42f), Rot = new Vector3(8, 0, 0), Scale = 1.1f, Gloves = true,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0, -0.012f, 0.012f), Dir = Vector3.Forward, Across = Vector3.Right, Normal = Vector3.Up,
                Curl = new[] { new[] { 28f, 34f, 22f }, new[] { 24f, 34f, 22f }, new[] { 26f, 36f, 24f }, new[] { 32f, 38f, 24f } },
                ThumbDir = new Vector3(0.75f, 0.65f, -0.25f), ThumbCurl = 22, Elbow = new Vector3(0.12f, -0.2f, 0.42f),
            },
        };
        // SCP-113: lying in the hollow of the (gloved) right hand
        Specs["stone113"] = new Spec
        {
            Model = "stone113", Pos = new Vector3(0.15f, -0.24f, -0.38f), Rot = new Vector3(14, 24, 0), Scale = 1.25f, Gloves = true,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.004f, -0.002f, 0.022f), Dir = new Vector3(-0.35f, 0, -0.94f).Normalized(), Across = new Vector3(0.94f, 0, -0.35f).Normalized(), Normal = Vector3.Up,
                Curl = new[] { new[] { 30f, 48f, 30f }, new[] { 32f, 50f, 30f }, new[] { 36f, 52f, 32f }, new[] { 42f, 54f, 32f } },
                ThumbDir = new Vector3(0.1f, 0.5f, -0.86f), ThumbCurl = 28, Elbow = new Vector3(0.2f, -0.2f, 0.4f),
            },
        };
        // SCP-123: the cage held out in front in both hands, by its lower struts
        float cr = AnnexModels13.CageR;
        ViewHands.Grip Side(int s) => new()
        {
            Palm = new Vector3(s * (cr * 0.93f), cr - 0.13f, 0.06f), Dir = new Vector3(-s * 0.3f, 0.25f, -0.92f).Normalized(), Across = Vector3.Up, Normal = new Vector3(-s * 0.93f, 0.2f, -0.3f).Normalized(),
            Curl = new[] { new[] { 52f, 58f, 36f }, new[] { 50f, 60f, 38f }, new[] { 54f, 60f, 38f }, new[] { 60f, 60f, 38f } },
            ThumbDir = new Vector3(-s * 0.25f, 0.85f, -0.45f), ThumbCurl = 34, Elbow = new Vector3(s * 0.55f, -0.3f, 0.62f), Left = s < 0,
        };
        Specs["hole123"] = new Spec { Model = "hole123", Pos = new Vector3(0, -0.6f, -0.8f), Scale = 0.8f, Hand = Side(1), Hand2 = Side(-1) };
        // the 2026-12-23 batch: small things lying forward over the right palm, fingers up round them
        // something flat by its right edge: the fingers spread out under it, the thumb over the top (x: the edge, y0 and y1: its underside and top, over: how far in the thumb reaches)
        ViewHands.Grip Edge(float x, float y0, float y1, float z, float over = 0.03f) => new()
        {
            Fit = false, Palm = new Vector3(x - 0.016f, y0 - 0.0075f, z), Dir = new Vector3(-0.72f, 0, -0.69f).Normalized(), Across = new Vector3(0.69f, 0, -0.72f).Normalized(), Normal = Vector3.Up, Curl = new[] { new[] { 1f, 4f, 4f }, new[] { 1f, 4f, 4f }, new[] { 1f, 5f, 4f }, new[] { 2f, 6f, 5f } },
            ThumbDir = new Vector3(-0.35f, 0.8f, -0.45f), ThumbCurl = 30, ThumbAt = new Vector3(x - over, y1 + 0.009f, z - 0.032f), Elbow = new Vector3(x + 0.17f, -0.26f, z + 0.36f),
        };
        ViewHands.Grip Lay(float y, float z, float curl = 1, float x = 0) => new()
        {
            Palm = new Vector3(0.004f + x, y, z), Dir = new Vector3(-0.3f, 0, -0.95f).Normalized(), Across = new Vector3(0.95f, 0, -0.3f).Normalized(), Normal = Vector3.Up,
            Curl = new[] { new[] { 34f * curl, 50f * curl, 30f }, new[] { 36f * curl, 52f * curl, 32f }, new[] { 40f * curl, 54f * curl, 32f }, new[] { 46f * curl, 56f * curl, 32f } },
            ThumbDir = new Vector3(0.1f, 0.55f, -0.83f), ThumbCurl = 26, Elbow = new Vector3(0.2f, -0.2f, 0.4f),
        };
        Specs["tool117"] = new Spec { Model = "tool117", Pos = new Vector3(0.15f, -0.22f, -0.38f), Rot = new Vector3(16, 16, 0), Scale = 1.25f, Hand = Lay(-0.002f, 0.04f) };
        // the 2026-12-23 second batch (125-135): the lamp pointed ahead, the sheet of holes held up to be used, a pyramid in the palm
        // held the way a torch is: the palm under the barrel, the fingers wrapped round it from the left, the thumb along the top by the switch
        Specs["lamp125"] = new Spec { Model = "lamp125", Pos = new Vector3(0.17f, -0.2f, -0.42f), Rot = new Vector3(5, 7, 0), Scale = 1.25f, Hand = new ViewHands.Grip
        {
            Palm = new Vector3(0.006f, 0.0115f, 0.035f), Dir = new Vector3(-0.97f, 0.2f, -0.14f).Normalized(), Across = Vector3.Forward, Normal = new Vector3(0.2f, 0.98f, 0).Normalized(),
            Curl = new[] { new[] { 88f, 78f, 44f }, new[] { 90f, 80f, 46f }, new[] { 92f, 80f, 46f }, new[] { 94f, 80f, 46f } },
            ThumbDir = new Vector3(-0.28f, 0.55f, -0.78f), ThumbCurl = 24, Elbow = new Vector3(0.2f, -0.2f, 0.34f),
        } };
        // the UV lamp: the same hold; "Glow" is its lens when it's on
        Specs[AnnexUvLamp.Temp] = new Spec { Model = "uvlamp030", Pos = new Vector3(0.17f, -0.2f, -0.42f), Rot = new Vector3(5, 7, 0), Scale = 1.25f, Hand = Specs["lamp125"].Hand };
        // held up to be read (user 2026-12-25: the fingers came through it): flat fingers behind the sheet, the thumb round its right edge onto the margin
        Specs["holes133"] = new Spec { Model = "holes133", Pos = new Vector3(0.15f, -0.14f, -0.4f), Rot = new Vector3(58, 14, 4), Scale = 0.95f, Hand = new ViewHands.Grip
        {
            Palm = new Vector3(0.017f, -0.008f, 0.121f), Dir = new Vector3(-0.3f, 0.06f, -0.95f).Normalized(), Across = new Vector3(0.95f, 0, -0.3f).Normalized(), Normal = new Vector3(0, 1, 0.06f).Normalized(),
            Curl = new[] { new[] { 2f, 4f, 3f }, new[] { 2f, 4f, 3f }, new[] { 2f, 4f, 3f }, new[] { 2f, 5f, 4f } },
            ThumbDir = new Vector3(-0.5f, 0.8f, -0.33f), ThumbCurl = -78, Elbow = new Vector3(0.2f, -0.24f, 0.42f),
        } };
        foreach (var d in new[] { "desert132a", "desert132b", "desert132c", "desert132d" }) Specs[d] = new Spec { Model = d, Pos = new Vector3(0.15f, -0.24f, -0.42f), Rot = new Vector3(8, 24, 0), Scale = 1.1f, Hand = Lay(-0.002f, 0.03f, 0.8f) };
        Specs["hack117"] = new Spec { Model = "hack117", Pos = new Vector3(0.15f, -0.23f, -0.4f), Rot = new Vector3(34, 10, 0), Scale = 1.15f, Hand = Lay(-0.002f, 0.04f, 0.8f) };
        Specs["star122"] = new Spec { Model = "star122", Pos = new Vector3(0.16f, -0.23f, -0.42f), Rot = new Vector3(-8, 172, 0), Scale = 1.3f, Hand = new ViewHands.Grip
        {
            Palm = new Vector3(0, -0.004f, -0.018f), Dir = Vector3.Back, Across = Vector3.Left, Normal = Vector3.Up, Curl = new[] { new[] { 30f, 40f, 24f }, new[] { 28f, 40f, 24f }, new[] { 30f, 42f, 26f }, new[] { 36f, 44f, 26f } },
            ThumbDir = new Vector3(-0.7f, 0.68f, 0.2f), ThumbCurl = 20, Elbow = new Vector3(-0.12f, -0.2f, -0.42f),
        } };
        // SCP-116: lying across both forearms, his head at the left elbow; the hands come up round his far side, one at the shoulder, one under the knees
        ViewHands.Grip Arm(int s) => new()
        {
            Palm = new Vector3(s > 0 ? 0.2f : -0.115f, s > 0 ? -0.015f : 0.045f, -0.115f), Dir = new Vector3(-s * 0.22f, 0.95f, 0.2f).Normalized(), Across = new Vector3(s * 0.95f, 0.22f, 0).Normalized(), Normal = new Vector3(0, -0.2f, 0.98f).Normalized(),
            Curl = new[] { new[] { 26f, 34f, 20f }, new[] { 24f, 34f, 20f }, new[] { 26f, 36f, 22f }, new[] { 30f, 38f, 22f } },
            ThumbDir = new Vector3(s * 0.75f, 0.6f, 0.2f).Normalized(), ThumbCurl = 14, Elbow = new Vector3(s * 0.46f, -0.1f, 0.34f), Left = s < 0,
        };
        Specs["boy116"] = new Spec { Model = "boycarried116", Pos = new Vector3(-0.03f, -0.37f, -0.56f), Rot = new Vector3(12, 6, 0), Scale = 0.92f, Hand = Arm(1), Hand2 = Arm(-1) };
        // SCP-115-2: the controller in both hands, thumbs on its sticks
        ViewHands.Grip Rc(int s) => new()
        {
            Palm = new Vector3(s * 0.082f, 0.02f, 0.03f), ThumbAt = new Vector3(s * 0.052f, 0.083f, 0.006f), Dir = new Vector3(-s * 0.35f, -0.3f, -0.89f).Normalized(), Across = new Vector3(0, 1, -0.3f).Normalized(), Normal = new Vector3(-s, 0, -0.3f).Normalized(),
            Curl = new[] { new[] { 40f, 50f, 30f }, new[] { 52f, 60f, 36f }, new[] { 58f, 62f, 38f }, new[] { 62f, 62f, 38f } }, ThumbDir = new Vector3(-s * 0.55f, 0.45f, -0.7f), ThumbCurl = 24, Elbow = new Vector3(s * 0.34f, -0.24f, 0.45f), Left = s < 0,
        };
        Specs["rc115"] = new Spec { Model = "rc115", Pos = new Vector3(0, -0.27f, -0.42f), Rot = new Vector3(26, 0, 0), Scale = 1.15f, Hand = Rc(1), Hand2 = Rc(-1) };
        // the 2026-12-25 batch (136-145): the sword by its grip, the bottle by its waist, the rest lying or standing on the palm
        // the sword as it is held in kendo (chudan: user 2026-12-25, "think kendo holding technique"): both hands on the grip, the right
        // under the guard and the left at the end, palms from either side, the point at the other one's throat
        ViewHands.Grip Hilt(int s, float z)
        {
            var n = new Vector3(-s * 0.86f, -0.5f, 0).Normalized(); var d = new Vector3(0, -0.62f, -0.78f); d = (d - n * d.Dot(n)).Normalized();
            return new()
            {
                Palm = -n * 0.0165f + new Vector3(0, 0.003f, z), Dir = d, Across = s > 0 ? d.Cross(n) : n.Cross(d), Normal = n, Left = s < 0,
                Curl = new[] { new[] { 70f, 84f, 48f }, new[] { 78f, 84f, 50f }, new[] { 84f, 84f, 50f }, new[] { 88f, 82f, 50f } },
                ThumbDir = new Vector3(-s * 0.42f, -0.3f, -0.86f), ThumbCurl = 48, Elbow = new Vector3(s * 0.3f, -0.3f, 0.36f),
            };
        }
        Specs["sword143"] = new Spec { Model = "sword143", Pos = KenAt, Rot = KenRot, Scale = 1f, Hand = Hilt(1, -0.078f), Hand2 = Hilt(-1, 0.092f) };
        Specs["oxygen144"] = new Spec { Model = "oxygen144", Pos = new Vector3(0.17f, -0.36f, -0.44f), Rot = new Vector3(6, 14, 4), Scale = 0.95f, Hand = new ViewHands.Grip
        {
            Palm = new Vector3(0.052f, 0.15f, 0.014f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Left,
            Curl = new[] { new[] { 48f, 50f, 30f }, new[] { 48f, 50f, 30f }, new[] { 48f, 50f, 30f }, new[] { 50f, 50f, 30f } },
            ThumbDir = new Vector3(-0.8f, 0.45f, 0.25f), ThumbCurl = 22, Elbow = new Vector3(0.2f, -0.25f, 0.42f),
        } };
        // the 2026-12-26 batch (146-155): the picture under both hands, the bottle as SCP-144's, the tin in a fist, and SCP-154 on the arm
        Specs["oxygen151"] = Specs["oxygen144"];
        // a board by its edges: palms on the sides, fingers round the back, thumbs on the front
        ViewHands.Grip Board(int s) => new()
        {
            Palm = new Vector3(s * 0.238f, 0.03f, 0.03f), Dir = new Vector3(-s * 0.1f, -0.7f, -0.7f).Normalized(), Across = new Vector3(0, 0.7f, -0.7f).Normalized(), Normal = new Vector3(-s, 0.07f, 0.07f).Normalized(),
            Curl = new[] { new[] { 34f, 62f, 36f }, new[] { 34f, 64f, 38f }, new[] { 36f, 64f, 38f }, new[] { 40f, 64f, 38f } }, ThumbDir = new Vector3(-s * 0.75f, 0.45f, -0.45f), ThumbCurl = 14, Elbow = new Vector3(s * 0.4f, 0.08f, 0.52f), Left = s < 0,
        };
        Specs["painting151"] = new Spec { Model = "held151", Pos = new Vector3(0f, -0.36f, -0.62f), Rot = new Vector3(62, 0, 0), Scale = 1f, Hand = Board(1), Hand2 = Board(-1) };
        ViewHands.Grip Fist(float r, float y) => new()
        {
            Palm = new Vector3(r, y, 0.014f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Left,
            Curl = new[] { new[] { 58f, 66f, 38f }, new[] { 60f, 66f, 40f }, new[] { 62f, 66f, 40f }, new[] { 64f, 64f, 40f } }, ThumbDir = new Vector3(-0.7f, 0.5f, -0.2f), ThumbCurl = 30, Elbow = new Vector3(0.2f, -0.25f, 0.42f)
        };
        Specs["spray149"] = new Spec { Model = "spray149", Pos = new Vector3(0.17f, -0.3f, -0.42f), Rot = new Vector3(4, 8, 3), Scale = 1f, Hand = Fist(0.034f, 0.12f) };
        // both hoops on the left arm (its room says so: not your writing arm), the bow in that fist, and the right hand (Aux) drawing it (BowMove)
        Specs["scp154"] = new Spec { Model = "hold154", Pos = BowIdle, Rot = BowIdleRot, Scale = 1f,
            Hand = new ViewHands.Grip { Left = true, Palm = new Vector3(-0.022f, 0, 0.014f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Right, Curl = new[] { new[] { 58f, 66f, 38f }, new[] { 60f, 66f, 40f }, new[] { 62f, 66f, 40f }, new[] { 64f, 64f, 40f } }, ThumbDir = new Vector3(0.7f, 0.5f, -0.2f), ThumbCurl = 30, Elbow = AnnexModels18.Elbow154 },
            Aux = new ViewHands.Grip { Palm = new Vector3(0.02f, 0, 0.012f), Dir = new Vector3(-0.35f, 0.12f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = new Vector3(-1, 0, 0.35f).Normalized(), Curl = new[] { new[] { 48f, 82f, 40f }, new[] { 50f, 84f, 42f }, new[] { 56f, 84f, 44f }, new[] { 74f, 84f, 50f } }, ThumbDir = new Vector3(-0.6f, 0.35f, -0.5f), ThumbCurl = 34, Elbow = new Vector3(0.3f, -0.2f, 0.32f) } };
        // a haft along z in the right fist, as SCP-034 is held (user 2026-12-31: "better hand modeling and posing"): what's at -z points out ahead and up
        ViewHands.Grip Haft(float r, float y, float z, Vector3? elbow = null) => new() { Palm = new Vector3(-r, y, z), Dir = Vector3.Up, Across = Vector3.Forward, Normal = Vector3.Right, Curl = Specs["scp034"].Hand!.Curl, ThumbDir = new Vector3(0.7f, 0.7f, -0.15f), ThumbCurl = 20, Elbow = (elbow ?? new Vector3(-0.07f, -0.34f, 0.115f)) + new Vector3(0, 0, z) };
        Specs["knife"] = new Spec { Model = "knife141", Pos = new Vector3(0.17f, -0.205f, -0.38f), Scale = 1.15f, Blade = new Vector3(-0.31f, 0.62f, -0.72f), Back = new Vector3(-0.75f, -0.15f, 0.45f), Hand = Haft(0.017f, -0.012f, 0.052f) };
        Specs["seeds156"] = new Spec { Model = "bag156", Pos = new Vector3(0.14f, -0.2f, -0.38f), Rot = new Vector3(28, 14, 0), Scale = 1.15f, Hand = Lay(-0.002f, 0.03f, 0.9f) };
        Specs["gloves162"] = new Spec { Model = "gloves162", Pos = new Vector3(0.02f, -0.24f, -0.47f), Rot = new Vector3(24, 10, 0), Scale = 0.85f, Hand = new ViewHands.Grip { Palm = new Vector3(0.155f, -0.03f, 0.05f), ThumbAt = new Vector3(0.138f, 0.045f, 0.03f), Dir = new Vector3(-0.8f, 0, -0.6f).Normalized(), Across = Vector3.Right, Normal = Vector3.Up, Curl = new[] { new[] { 10f, 14f, 8f }, new[] { 10f, 14f, 8f }, new[] { 10f, 14f, 8f }, new[] { 10f, 14f, 8f } }, ThumbDir = new Vector3(-0.35f, 0.8f, -0.45f), ThumbCurl = 30, Elbow = new Vector3(0.3f, -0.22f, 0.42f) } };
        Specs["hooks162"] = new Spec { Model = "hooks162", Pos = new Vector3(0.15f, -0.22f, -0.42f), Rot = new Vector3(14, 12, 0), Scale = 1f, Hand = Fist(0.045f, 0.03f) };
        Specs["filter163"] = new Spec { Model = "filter163", Pos = new Vector3(0.02f, -0.25f, -0.45f), Rot = new Vector3(8, 14, 0), Scale = 1f, Hand = Edge(0.15f, 0.002f, 0.04f, 0.03f, -0.011f) };
        Specs["dose164"] = new Spec { Model = "dose164", Pos = new Vector3(0.15f, -0.17f, -0.4f), Scale = 1.15f, Blade = new Vector3(-0.35f, 0.85f, -0.4f), Back = new Vector3(-0.42f, 0.17f, 0.72f), Hand = Haft(0.013f, -0.01f, 0.02f, new Vector3(0.03f, -0.34f, 0.165f)) };
        Specs["fuel165"] = new Spec { Model = "fuel165", Pos = new Vector3(0.16f, -0.29f, -0.45f), Rot = new Vector3(6, 20, 4), Scale = 1f, Hand = Fist(0.041f, 0.1f) };
        foreach (var m172 in new[] { "engineer", "medic", "soldier", "caretaker", "king" }) Specs["mod172" + m172] = new Spec { Model = "mod172" + m172, Pos = new Vector3(0.12f, -0.21f, -0.4f), Rot = new Vector3(14, 168, 4), Scale = 1.05f, Hand = Fist(0.045f, 0.03f) };
        Specs["twine167"] = new Spec { Model = "twine167", Pos = new Vector3(0.12f, -0.2f, -0.4f), Rot = new Vector3(10, 20, 0), Scale = 1f, Hand = Lay(0f, 0.03f, 0.9f) };
        var tin = Fist(0, 0); Specs["paint167"] = new Spec { Model = "hold167", Pos = new Vector3(0f, -0.2f, -0.42f), Rot = new Vector3(6, 0, 0), Scale = 1f, Hand = new ViewHands.Grip { Palm = new Vector3(0.172f, -0.012f, 0.026f), Dir = tin.Dir, Across = tin.Across, Normal = tin.Normal, Curl = tin.Curl, ThumbDir = tin.ThumbDir, ThumbCurl = 30, Elbow = tin.Elbow }, Hand2 = new ViewHands.Grip { Left = true, Palm = new Vector3(-0.17f - 0.05f, 0.0f, -0.006f), Dir = tin.Dir, Across = tin.Across, Normal = Vector3.Right, Curl = tin.Curl, ThumbDir = new Vector3(0.7f, 0.5f, -0.2f), ThumbCurl = 30, Elbow = new Vector3(-0.2f, -0.25f, 0.42f) } };
        Specs["idol167"] = new Spec { Model = "idol167", Pos = new Vector3(0.12f, -0.22f, -0.4f), Rot = new Vector3(10, 0, 0), Scale = 1f, Hand = Fist(0.045f, 0.02f), Turn = 180 };
        Specs["dummy174"] = new Spec { Model = "hold174", Pos = new Vector3(0.17f, -0.27f, -0.5f), Rot = new Vector3(4, -28, 4), Scale = 0.95f, Hand = Fist(0.02f, 0.06f) };
        Specs["map175"] = new Spec { Model = "map175", Pos = new Vector3(0.05f, -0.15f, -0.4f), Rot = new Vector3(54, 5, 0), Scale = 0.95f, Turn = 180, Hand = Edge(0.115f, 0.003f, 0.012f, 0.03f) };
        Specs["glue170"] = new Spec { Model = "glue170", Pos = new Vector3(0.13f, -0.2f, -0.4f), Rot = new Vector3(-28, 8, 6), Scale = 1.15f, Hand = Fist(0.02f, 0.045f) };
        Specs["calc168"] = new Spec { Model = "hold168", Pos = new Vector3(0.05f, -0.165f, -0.33f), Rot = new Vector3(52, 4, 0), Scale = 1.05f, Hand = Edge(0.0865f, 0f, 0.0335f, 0.01f, 0.02f) };
        Specs["photo168"] = new Spec { Model = "photo168", Pos = new Vector3(0.05f, -0.15f, -0.34f), Rot = new Vector3(54, 4, 0), Scale = 1f, Turn = 180, Hand = Edge(0.105f, 0f, 0.006f, 0.02f) };
        Specs["sign159"] = new Spec { Model = "hold159", Pos = new Vector3(0f, -0.3f, -0.6f), Rot = new Vector3(48, 0, 0), Scale = 1f, Hand = Board(1), Hand2 = Board(-1) };
        for (int f = 0; f < 5; f++)
        {
            Specs["cup198" + AnnexModels23.Forms[f]] = new Spec { Model = "hold198" + AnnexModels23.Forms[f], Pos = CupAt, Scale = 1.2f };   // (its hand is part of it: Hand198)
        }
        Specs["grip198"] = new Spec { Model = "grip198", Pos = new Vector3(0.17f, -0.23f, -0.62f), Rot = new Vector3(8, 9, 0), Scale = 1f, Hand = new ViewHands.Grip { Palm = new Vector3(0.022f, 0.012f, 0.362f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Left, Curl = Fist(0, 0).Curl, ThumbDir = new Vector3(-0.7f, 0.5f, -0.2f), ThumbCurl = 30, Elbow = new Vector3(0.2f, -0.25f, 0.5f) } };
        Specs["flower199"] = new Spec { Model = "flower199", Pos = new Vector3(0.14f, -0.125f, -0.4f), Scale = 1.1f, Blade = new Vector3(-0.2f, 0.88f, -0.42f), Back = new Vector3(-0.75f, -0.15f, 0.45f), Hand = Haft(0.007f, -0.018f, 0.118f) };
        Specs["jar158"] = new Spec { Model = "jar158", Pos = new Vector3(0.17f, -0.27f, -0.42f), Rot = new Vector3(4, 8, 3), Scale = 1f, Hand = Fist(0.04f, 0.08f) };
        Specs["soul158"] = new Spec { Model = "soul158", Pos = new Vector3(0.135f, -0.215f, -0.33f), Rot = new Vector3(4, -22, 3), Scale = 1f, Hand = Fist(0.04f, 0.08f) };
        Specs["bag138"] = new Spec { Model = "bag138", Pos = new Vector3(0.15f, -0.22f, -0.4f), Rot = new Vector3(24, 14, 0), Scale = 1.1f, Hand = Edge(0.0555f, 0.002f, 0.03f, 0.02f, 0.022f) };
        Specs["copy140"] = new Spec { Model = "copy140", Pos = new Vector3(0.09f, -0.22f, -0.44f), Rot = new Vector3(26, 10, 0), Scale = 0.95f, Hand = Edge(0.085f, 0f, 0.032f, 0.0f, -0.011f) };
        Specs["page140"] = Specs["blank140"] = new Spec { Model = "page140", Pos = new Vector3(0.08f, -0.2f, -0.4f), Rot = new Vector3(42, 10, 0), Scale = 0.9f, Hand = Edge(0.105f, 0f, 0.0025f, 0.03f) };
        // SCP-093's revolver and the lavender for SCP-049: both are used from the hand and could not be held at all until 2026-12-25
        Specs["revolver093"] = new Spec { Model = "revolver093", Pos = new Vector3(0.15f, -0.16f, -0.42f), Rot = new Vector3(2, 4, 0), Scale = 1.3f, Hand = new ViewHands.Grip
        {
            Palm = new Vector3(0.02f, -0.04f, 0.066f), Dir = new Vector3(0, -0.15f, -1).Normalized(), Across = new Vector3(0, 1, -0.15f).Normalized(), Normal = Vector3.Left,
            Curl = new[] { new[] { 42f, 60f, 30f }, new[] { 74f, 84f, 50f }, new[] { 78f, 84f, 50f }, new[] { 80f, 84f, 50f } },
            ThumbDir = new Vector3(-0.5f, 0.45f, -0.7f), ThumbCurl = 24, Elbow = new Vector3(0.16f, -0.24f, 0.42f),
        } };
        Specs["lavender049"] = new Spec { Model = "lavender049", Pos = new Vector3(0.145f, -0.17f, -0.39f), Scale = 1.3f, Blade = new Vector3(-0.2f, 0.86f, -0.46f), Back = new Vector3(-0.75f, -0.15f, 0.45f), Hand = Haft(0.007f, -0.012f, 0.05f) };
        foreach (var t in new[] { "toybear137", "toysoldier137", "toytrain137", "toyduck137", "toyprincess137" }) Specs[t] = new Spec { Model = t, Pos = new Vector3(0.15f, -0.27f, -0.44f), Rot = new Vector3(8, 24, 0), Scale = 0.95f, Hand = Lay(-0.002f, 0.03f, 0.8f) };
        // SCP-109: the canteen by its shoulder in the right hand; the left comes for the cork
        Specs["canteen109"] = new Spec
        {
            Model = "canteen109", Pos = CanIdle, Rot = new Vector3(4, 14, 0), Scale = 1.05f,
            Hand = new ViewHands.Grip
            {
                Palm = new Vector3(0.078f, 0.085f, 0.012f), Dir = new Vector3(0, 0.1f, -1).Normalized(), Across = new Vector3(0, 1, 0.1f).Normalized(), Normal = Vector3.Left,
                Curl = new[] { new[] { 46f, 46f, 26f }, new[] { 46f, 46f, 26f }, new[] { 46f, 46f, 26f }, new[] { 48f, 46f, 26f } },
                ThumbDir = new Vector3(-0.8f, 0.45f, 0.25f), ThumbCurl = 18, Elbow = new Vector3(0.2f, -0.25f, 0.42f),
            },
            Aux = new ViewHands.Grip
            {
                Palm = new Vector3(-0.056f, 0.302f, 0.022f), Dir = new Vector3(0.9f, -0.1f, -0.42f).Normalized(), Across = new Vector3(-0.42f, 0, -0.9f).Normalized(), Normal = Vector3.Down,
                Curl = new[] { new[] { 34f, 46f, 28f }, new[] { 40f, 50f, 30f }, new[] { 56f, 62f, 40f }, new[] { 64f, 66f, 42f } },
                ThumbDir = new Vector3(0.93f, -0.3f, -0.1f), ThumbCurl = 14, Elbow = new Vector3(-0.42f, 0.02f, 0.3f), Left = true,
            },
        };
        }
    // ---------------------------------------------------------------- carried in both arms, sitting on the shoulder (user 2026-12-23)

    string? _carried; int _carryFor;
    /// <summary>Called every tick while the player carries something in both arms: it is what their hands show.</summary>
    public static void Carry(PlayerController p, string spec) { if (_live != null && p.IsLocal) { _live._carried = spec; _live._carryFor = 3; } }

    Node3D? _perch, _perchHead; int _perchKind = -1, _perchFor; float _perchSize, _perchT, _alert; bool _perchFed; float _lastYaw, _lean;
    /// <summary>Called every tick while a dragon-snail (SCP-111) rides on the player's left shoulder.</summary>
    public static void OnShoulder(int kind, float size, bool alert, bool fed)
    {
        if (_live is not { } l) return;
        l._perchFor = 3; l._perchFed = fed; if (alert) l._alert = 1;
        if (l._perch != null && l._perchKind == kind && Mathf.Abs(l._perchSize - size) < 0.01f) return;
        l._perch?.QueueFree(); l._perchKind = kind; l._perchSize = size;
        l._perch = new Node3D { Name = "ShoulderView" }; l.Player.Camera.AddChild(l._perch);
        // the player's own shoulder and collar at the bottom left, and the snail along it with its face to the front
        var cloth = AnnexMesh.Solid(new Color(0.5f, 0.235f, 0.065f), 1f); var seam = AnnexMesh.Solid(new Color(0.36f, 0.165f, 0.045f), 1f);
        var sh = new Node3D(); l._perch.AddChild(sh);
        AnnexMesh.Inst(new SphereMesh { Radius = 0.13f, Height = 0.26f, RadialSegments = 40, Rings = 20 }, cloth, sh, new Vector3(-0.05f, -0.082f, 0.06f), new Vector3(0, 0, 9)).Scale = new Vector3(2.1f, 0.6f, 1.75f);
        // the sleeve's seam over the point of the shoulder, and folds running down from the collar
        Vector3 On(float x, float z) { float u = (x) / 0.273f, w = z / 0.2275f; return new Vector3(-0.05f, -0.082f, 0.06f) + new Basis(Vector3.Back, Mathf.DegToRad(9)) * new Vector3(x, 0.078f * Mathf.Sqrt(Mathf.Max(0, 1 - u * u - w * w)), z); }
        void Line(float x0, float z0, float x1, float z1, float r, Material m) { var pts = new Vector3[9]; for (int i = 0; i < 9; i++) { float t = i / 8f; pts[i] = On(Mathf.Lerp(x0, x1, t) + 0.012f * Mathf.Sin(t * 3.1f), Mathf.Lerp(z0, z1, t)); } AnnexMesh.Tube(sh, pts, t => r * Mathf.Sin(Mathf.Pi * Mathf.Clamp(t, 0.06f, 0.94f)), m, 24, 8); }
        Line(-0.13f, -0.17f, -0.13f, 0.17f, 0.0035f, seam); foreach (var (a, b2) in new[] { (-0.09f, -0.15f), (-0.03f, -0.18f), (0.12f, 0.16f) }) Line(a, -0.03f, b2, -0.15f, 0.007f, cloth);
        if (AnnexModels.Make($"snail111_{kind}") is { } m)
        {
            // life size is a hand's length: a hatchling fills about 17 cm, one grown in SCP-124 a good deal more
            float len = Mathf.Max(0.01f, AnnexModule.MeshBounds(m).Z), want = Mathf.Lerp(0.2f, 0.28f, Mathf.Clamp((size - 0.45f) / 0.45f, 0, 1));
            var s = new Node3D { Name = "Snail", Scale = Vector3.One * (want / len), Position = new Vector3(0, -0.012f, 0) }; l._perch.AddChild(s); s.AddChild(m);
            l._perchHead = m.FindChild("Head", true, false) as Node3D;
            if (kind == 4) s.AddChild(new OmniLight3D { Position = new Vector3(0, 0.3f, 0), LightColor = new Color(0.45f, 0.78f, 1f), LightEnergy = 0.3f, OmniRange = 1.2f });
        }
        ToViewModel(l._perch); OwnLayer(l._perch);
    }

    static readonly System.Collections.Generic.Dictionary<ulong, bool> _mineNow = new();
    public static int JoinerCarried, JoinerPerched;      // test: ticks each was shown on this joined player's machine
    /// <summary>Joined player: the boy and the hatchling arrive as the host's props; the one this player has is shown in their own
    /// arms or on their own shoulder, and everybody else's where it stands.</summary>
    public static void JoinerViews(Annex a)
    {
        if (_live == null || Players.Local is not { } me) return;
        int my = ScpcbD.Net.CoopNet.MySlot;
        // (the boy is one this machine built too, mirrored like a room; the hatchling comes as a prop)
        foreach (var n in ScpcbD.Game.Events.EventPropSync.Roots.Concat(a.GetChildren().OfType<Node3D>().Where(x => x.Name.ToString() == "Boy116")))
        {
            string nm = n.Name.ToString(); bool mine; int at;
            if (nm.Contains("Boy116")) { mine = n.GetNodeOrNull<Node3D>("By") is { } by && Mathf.RoundToInt(by.Position.X / 0.05f) == my + 1; if (mine) { Carry(me, "boy116"); JoinerCarried++; } }
            else if ((at = nm.IndexOf("Hatchling111_")) >= 0 && nm[(at + 13)..].Split('_') is { Length: >= 2 } p && int.TryParse(p[0], out int slot) && int.TryParse(p[1], out int kind)) { mine = slot == my; if (mine) { OnShoulder(kind, n.Scale.X, false, true); JoinerPerched++; } }
            else continue;
            if (_mineNow.TryGetValue(n.GetInstanceId(), out bool was) && was == mine) continue;
            _mineNow[n.GetInstanceId()] = mine; if (mine) me.Camera.CullMask &= ~AnnexMirror.ReflectionLayer;
            foreach (var v in n.FindChildren("*", "VisualInstance3D", true, false)) if (v is VisualInstance3D vi and not Light3D) vi.Layers = mine ? AnnexMirror.ReflectionLayer : 1u;
        }
    }

    void PerchTick(float dt)
    {
        if (_perch == null) return;
        bool on = --_perchFor > 0 && Player.KillTimer >= 0 && !Inventory.InvOpen && !_detached;
        if (_perch.Visible != on) _perch.Visible = on;
        if (!on) return;
        _perchT += dt; _alert = Mathf.MoveToward(_alert, 0, dt * 0.6f);
        // it sways with the steps, leans against a turn and breathes
        float yaw = Player.GlobalRotation.Y, turn = Mathf.Clamp(Mathf.AngleDifference(_lastYaw, yaw) * 6, -0.35f, 0.35f); _lastYaw = yaw; _lean = Mathf.Lerp(_lean, turn, 0.12f);
        float step = Mathf.Sin(Time.GetTicksMsec() / 160f) * Player.CurrSpeed * 0.35f, pitch = Player.Camera.Rotation.X;
        // on the body, not on the eyes: looking down brings it further into view, looking up leaves it below
        _perch.Position = new Vector3(-0.33f, -0.2f + step - Mathf.Clamp(pitch, -0.6f, 0.6f) * 0.16f, -0.4f);
        _perch.Rotation = new Vector3(0.05f - pitch * 0.25f, -0.42f, _lean * 0.4f);
        if (_perch.FindChild("Snail", false, false) is Node3D sn) sn.Rotation = new Vector3(-0.08f * _alert, _lean * 0.5f, Mathf.Sin(_perchT * 1.9f) * 0.012f);
        if (_perchHead != null)
        {
            float look = Mathf.Sin(_perchT * 0.55f) * 0.32f + Mathf.Sin(_perchT * 1.31f) * 0.12f;
            _perchHead.Rotation = new Vector3(Mathf.Sin(_perchT * 0.8f) * 0.07f - 0.22f * _alert + (_perchFed ? 0 : 0.14f), look * (1 - _alert), Mathf.Sin(_perchT * 0.43f) * 0.08f);
        }
    }

    /// <summary>Test hook: --heldmove=drink|pour|windup plays that move round and round at quarter speed (screenshots).</summary>
    static readonly string? SlowMove = System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--heldmove="))?[11..];
    float _slowT;
    static readonly Vector3 CanIdle = new(0.15f, -0.36f, -0.42f);

    // ---------------------------------------------------------------- moves with a timeline (user 2026-12-22)

    string? _move; float _moveT; int _moveFor;
    /// <summary>The SCP's own code says how far (seconds) a move of the held thing has got, every tick it lasts.</summary>
    public static void Drive(PlayerController p, string move, float t)
    {
        if (_live == null || !p.IsLocal || t < 0) return;
        _live._move = move; _live._moveT = t; _live._moveFor = 3;
    }

    // a joined player's machine doesn't run the SCPs' code: the same clocks, started by the same click
    float _own = -1; string? _ownMove; ulong _wound;
    void OwnMoves(float dt)
    {
        bool click = Player.UseHit && Time.GetTicksMsec() - Inventory.HandsBusyMs > 300 && Inventory.ClosestItem == null;
        if (click && _shown == "sword143" && _ken < 0) Slash(Player);
        if (_own < 0 && click && (_shown is "canteen109" or "ball104" or "hole123"))
        { _own = 0; _ownMove = _shown != "canteen109" ? "windup" : Player.Crouch ? "pour" : "drink"; }
        if (_own < 0) return;
        if (_ownMove == "drink") Scp109.DrinkStep(ref _own, dt, Player.UseDown);
        else { _own += dt; if (_own > (_ownMove == "pour" ? Scp109.PourEnd : AnnexWindup.Secs)) { if (_ownMove == "windup") _wound = Time.GetTicksMsec(); _own = -1; } }
        if (_own >= 0) Drive(Player, _ownMove!, _own);
    }

    static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp((t - a) / (b - a), 0, 1));

    /// <summary>The canteen: the cork out, up to the mouth, three swallows, down, the cork back in; or tipped forward and poured.</summary>
    void Canteen(string move, float t)
    {
        Vector3 pos = CanIdle; var rot = new Vector3(4, 14, 0); float off, hand = 0, tip;
        if (move == "drink")
        {
            const float E = Scp109.SipEnd;
            float ready = S(0, 0.32f, t) * (1 - S(E + 0.75f, E + 1.05f, t)), up = S(0.68f, 1.15f, t) * (1 - S(E, E + 0.45f, t));
            pos = pos.Lerp(new Vector3(0.05f, -0.33f, -0.4f), ready).Lerp(new Vector3(0.004f, -0.115f, -0.33f), up);
            rot = rot.Lerp(new Vector3(0, 8, 0), ready).Lerp(new Vector3(101, 0, 0), up);
            if (t > Scp109.SipAt && t < E) { float g = Mathf.Sin((t - Scp109.SipAt) / 0.3f * Mathf.Pi); g *= g; rot.X += g * 6 * up; pos.Y += g * 0.007f; }
            off = S(0.4f, 0.55f, t) * (1 - S(E + 0.62f, E + 0.74f, t));
            hand = S(0.05f, 0.34f, t) * (1 - S(0.5f, 0.72f, t)) + S(E + 0.38f, E + 0.6f, t) * (1 - S(E + 0.76f, E + 0.95f, t));
            tip = up;
        }
        else
        {
            tip = S(0.1f, 0.42f, t) * (1 - S(1.25f, 1.65f, t)); off = S(0.05f, 0.15f, t) * (1 - S(1.55f, 1.68f, t));
            pos = pos.Lerp(new Vector3(0.12f, -0.13f, -0.5f), tip); rot = rot.Lerp(new Vector3(-112, 10, 0), tip);
            if (t > 0.4f && !_poured) { _poured = true; Stream(); }
            if (t < 0.3f) _poured = false;
        }
        _view.Position = pos; _view.RotationDegrees = rot;
        if (_view.FindChild("Cork", true, false) is Node3D ck)
        {
            _corkAt ??= ck.Position;
            ck.Position = _corkAt.Value + new Vector3(0.027f * off, Mathf.Sin(off * Mathf.Pi) * 0.03f - 0.045f * off, -0.004f * off); ck.RotationDegrees = new Vector3(0, 0, -158 * off);
        }
        if (_aux != null) { _aux.Visible = hand > 0.02f; _aux.Position = new Vector3(-0.3f, -0.22f, 0.12f) * (1 - hand); }
        // the forearm runs off the bottom of the screen however the canteen is turned
        Lean(_arm, move == "drink" ? new Vector3(0.3f, -0.62f, -0.12f) : new Vector3(0.42f, -0.4f, 0.02f), tip);
    }
    bool _poured; Vector3? _corkAt; Node3D? _aux, _arm;

    void Lean(Node3D? arm, Vector3 elbow, float k)
    {
        if (arm == null) return;
        var rest = (Vector3)arm.GetMeta(Sn.Of("rest"));
        if (k < 0.001f) { arm.Basis = Basis.Identity; return; }
        var holder = _view.GetChild<Node3D>(0); var wrist = _view.Transform * (holder.Transform * arm.Position);
        var want = ((_view.Basis * holder.Basis).Inverse() * (elbow - wrist)).Normalized();
        arm.Basis = new Basis(Quaternion.Identity.Slerp(new Quaternion(rest, want), k));
    }

    /// <summary>Water out of the spout, for as long as the pour lasts.</summary>
    void Stream()
    {
        if (_view.FindChild("Spout", true, false) is not Node3D sp) return;
        var m = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.72f, 0.78f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f };
        var p = new CpuParticles3D
        {
            Amount = 130, Lifetime = 0.75f, LocalCoords = false, Direction = Vector3.Up, Spread = 2.5f, InitialVelocityMin = 0.7f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, -9.8f, 0),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.004f, Mesh = new CapsuleMesh { Radius = 0.0085f, Height = 0.05f, RadialSegments = 6, Rings = 2, Material = m }, ParticleFlagAlignY = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        sp.AddChild(p); p.Emitting = true;
        p.GetTree().CreateTimer(0.85).Timeout += () => { if (IsInstanceValid(p)) p.Emitting = false; };
        p.GetTree().CreateTimer(1.8).Timeout += () => { if (IsInstanceValid(p)) p.QueueFree(); };
    }

    float _spray;

    /// <summary>The hand's throw: the arm goes out empty for a moment (the item has just left it).</summary>
    public static void Toss(PlayerController p)
    {
        if (_live == null || _live._shown == null || !p.IsLocal || _live.Inventory.InvOpen) return;
        _live._toss = 1;
    }
    float _toss;

    /// <summary>The extinguisher's burst: a cone of white powder out of the horn, and a kick.</summary>
    public static void Spray()
    {
        if (_live == null || _live._shown == null) return;
        _live._spray = 1;
        var muzzle = _live._view.FindChild("Muzzle", true, false) as Node3D;
        var cam = _live.Player.Camera;
        var from = muzzle?.GlobalPosition ?? cam.GlobalPosition + -cam.GlobalBasis.Z * 0.5f;
        var dir = -cam.GlobalBasis.Z;
        var p = new CpuParticles3D
        {
            OneShot = true, Explosiveness = 0.15f, Amount = 70, Lifetime = 1.1f, LocalCoords = false,
            Direction = Vector3.Forward, Spread = 9, InitialVelocityMin = 5.5f, InitialVelocityMax = 8f, Gravity = new Vector3(0, -0.6f, 0),
            DampingMin = 6, DampingMax = 9, ScaleAmountMin = 0.6f, ScaleAmountMax = 1.1f,
            ScaleAmountCurve = new Curve(),
            // CB's soft cloud sprite (the missing res://assets/fx/smoke.png drew plain squares, user 2026-12-14)
            Mesh = new QuadMesh { Size = new Vector2(0.35f, 0.35f), Material = AnnexFx.Sprite("GFX\\smoke2.png", false) },
            ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, 0.8f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0f, 1f } },
        };
        p.ScaleAmountCurve.AddPoint(new Vector2(0, 0.3f)); p.ScaleAmountCurve.AddPoint(new Vector2(1, 3.5f));
        _live.Player.GetParent().AddChild(p);
        p.GlobalPosition = from;
        p.GlobalBasis = Basis.LookingAt(dir, Vector3.Up);
        p.Emitting = true;
        p.GetTree().CreateTimer(2).Timeout += p.QueueFree;
    }
    Node3D _view = null!;
    string? _shown;
    float _swing, _raise, _scrub;

    /// <summary>Test hook: freeze the view model where it is in the world (its camera-space pose kept) so it can be looked at
    /// from outside, the way a modeller turns it round.</summary>
    public static void Detach()
    {
        if (_live == null) return;
        var v = _live._view;
        var anchor = new Node3D();
        _live.Player.GetParent().AddChild(anchor);
        anchor.GlobalTransform = _live.Player.Camera.GlobalTransform;
        v.Reparent(anchor, false);
        _live._detached = true;
    }
    bool _detached;

    /// <summary>Play the held item's thrust (SCP-034's cut).</summary>
    /// <summary>Whether this is seen in the hand when it is used.</summary>
    public static bool Shows(string temp) => Specs.ContainsKey(temp);
    // ---- the sword: a raise, the cut, a held finish, and back to the guard

    static readonly Vector3 KenAt = new(0.12f, -0.265f, -0.44f), KenRot = new(26, 10, -13);   // (a little to the right, turned in: dead ahead the blade was a line)
    /// <summary>Seconds into a cut when the blade starts down, and when it lands.</summary>
    public const float Raised = 0.18f, Lands = 0.27f; const float KenHeld = 0.37f, KenEnd = 0.64f;
    float _ken = -1; int _kenKind, _kenN; Node3D? _arm2;
    /// <summary>A cut with the sword, by turns straight down, from the right shoulder and from the left; or a parry.</summary>
    public static void Slash(PlayerController p, bool parry = false) { if (_live is not { } l || !p.IsLocal) return; l._ken = 0; l._kenKind = parry ? 3 : l._kenN++ % 3; }
    static readonly (Vector3 up, Vector3 upRot, Vector3 cut, Vector3 cutRot)[] Cuts =
    {
        (new(0.0f, 0.03f, -0.4f), new(84, 0, 0), new(0.0f, -0.25f, -0.58f), new(-9, 0, 0)),          // men: straight down
        (new(0.13f, 0.0f, -0.4f), new(80, -14, -32), new(-0.11f, -0.27f, -0.54f), new(-10, 30, -40)),   // kesa: from the right shoulder down to the left
        (new(-0.13f, 0.0f, -0.4f), new(80, 14, 32), new(0.12f, -0.27f, -0.54f), new(-10, -30, 40)),    // and the other way
        (new(0.02f, -0.24f, -0.42f), new(40, -8, 0), new(0.05f, -0.13f, -0.46f), new(58, 24, 22)),    // a parry: up and across
    };
    // ---- SCP-154: raised, the bow comes, the draw; the shot and the arm that hangs; and the arm coming back, on the same side

    static readonly Vector3 BowIdle = new(-0.2f, -0.25f, -0.47f), BowIdleRot = new(6, -8, -6), BowAim = new(-0.05f, -0.142f, -0.58f), BowAimRot = new(0.4f, -0.2f, 13);   // (aimed: its shaft runs at the middle of the screen, the limb leans clear of it)
    /// <summary>Seconds after the shot that the arm is still in view, and that it takes to come back into it (after Scp154.Numb).</summary>
    static readonly Vector3 BowAnchor = new(0.066f, -0.012f, 0.235f);
    const float ShotSecs = 1.25f, BackSecs = 2.1f;
    float _shot = -1, _ownDraw, _bowMs;
    /// <summary>SCP-154's arm is on the screen with nothing selected (the shot, or the arm coming back): no other arm is drawn there.</summary>
    /// <summary>Something is held (or carried in both arms) and has its own hands.</summary>
    public static bool HandsShown => _live is { _shown: not null };
    public static bool BowArmShown => _live is { _shown: "scp154" };
    public static void BowShot(PlayerController p) { if (_live != null && p.IsLocal) _live._shot = 0; }
    static readonly (float q, float shot)[] BowSteps = { (0, -1), (0.25f, -1), (0.5f, -1), (1, -1), (1, 0.03f), (1, 0.09f), (1, 0.2f), (1, 0.45f), (1, 0.7f), (0, 10.3f), (0, 10.8f), (0, 11.4f) };   // one to a screenshot (--heldcut=bow)

    /// <summary>The clocks: how far it's drawn, how long since it was shot. True while the arm is to be seen with nothing selected.</summary>
    bool BowClock(float dt, bool held)
    {
        if (ScpcbD.Game.GameRoot.NetPuppet)   // (a joined player's machine: its own clock, from the same button)
        {
            if (held && Player.UseDown && _shot < 0 && Player.Injuries < 4 - Scp154.Cost) _ownDraw += dt;
            else { if (held && _ownDraw >= Scp154.DrawTime) _shot = 0; _ownDraw = 0; }
        }
        if (_shot < 0) return false; if (Player.KillTimer < 0) { _shot = -1; return false; }
        _shot += dt; if (!ScpcbD.Game.GameRoot.NetPuppet) { if (Scp154.ArmOut) _shot = Mathf.Min(_shot, Scp154.Numb); else if (_shot > ShotSecs && _shot < Scp154.Numb) _shot = Scp154.Numb; }   // (cured early: back early)
        if (_shot > Scp154.Numb + BackSecs) _shot = -1; return _shot is >= 0 and < ShotSecs || _shot > Scp154.Numb;
    }

    void BowMove(float dt, bool held)
    {
        float q = ScpcbD.Game.GameRoot.NetPuppet ? Mathf.Clamp(_ownDraw / Scp154.DrawTime, 0, 1) : Scp154.Drawn, t = held ? -1 : _shot;
        if (KenTest == "bow") (q, t) = BowSteps[Annex.ShotsTaken % BowSteps.Length];
        static Quaternion Q(Vector3 d) => Basis.FromEuler(d * (Mathf.Pi / 180)).GetRotationQuaternion();
        _bowMs += dt; float ms = _bowMs, bob = Mathf.Sin(ms * 6.25f) * Player.CurrSpeed * 0.2f; _raise = Mathf.MoveToward(_raise, 0, 0.06f);
        Vector3 at, hand; Quaternion rot; float grow, bend, power, rings, side, shaft = -1; bool aux;
        if (t < 0)
        {
            // raised in the first third, the bow growing out of the fist as it goes; then the pull, slower the further it is; at the end of it the arm shakes
            float up = S(0, 0.36f, q), pull = S(0.3f, 1, q); float tr = pull * pull * 0.0016f; at = BowIdle.Lerp(BowAim, up) + new Vector3(Mathf.Sin(ms * 41) * tr, Mathf.Sin(ms * 53) * tr + bob * (1 - 0.6f * up) - _raise * _raise * 0.3f + Mathf.Sin(ms * 1.5f) * 0.003f, 0.02f * pull);
            rot = Q(BowIdleRot).Slerp(Q(BowAimRot), up); grow = S(0.08f, 0.46f, q); bend = pull; power = grow * (0.75f + 0.75f * pull); rings = 0.25f * up + 1.5f * pull;
            aux = q > 0.02f; hand = new Vector3(0.3f, -0.26f, 0.2f).Lerp(new Vector3(0.036f, 0.004f, 0.075f), S(0.02f, 0.34f, q)).Lerp(BowAnchor, pull); side = 0;
            shaft = pull; if (held) { Annex.Current?.Ui.Reticle(q, Scp154.Mutation >= 2 ? 1 : 0); Player.CameraZoom = Mathf.Max(Player.CameraZoom, 40 * pull); }
        }
        else if (t < ShotSecs)
        {
            // gone: the limbs snap past straight and ring, everything flares and goes out; the arm is thrown up and back, and then there's nothing in it to hold it up
            float kick = S(0, 0.035f, t) * Mathf.Exp(-Mathf.Max(0, t - 0.035f) * 9), limp = S(0.22f, 0.8f, t); limp *= limp; float sway = Mathf.Sin(t * 13) * Mathf.Exp(-t * 3) * limp;
            at = BowAim.Lerp(new Vector3(-0.23f, -0.62f, -0.4f), limp) + new Vector3(-0.015f * kick + sway * 0.03f, 0.045f * kick, 0.13f * kick);
            rot = Q(BowAimRot + new Vector3(17 * kick, 5 * kick, 5 * kick)).Slerp(Q(new Vector3(-78, -6, 14)), limp); grow = 1 + 0.35f * S(0, 0.2f, t); bend = Mathf.Exp(-t * 13) * Mathf.Cos(t * 62); power = 1.5f + 3.2f * Mathf.Exp(-t * 26); power *= 1 - S(0.05f, 0.24f, t); rings = 1.75f + 2.5f * Mathf.Exp(-t * 14); rings *= 1 - S(0.1f, 0.6f, t);
            aux = t < 0.7f; float fly = S(0, 0.1f, t); hand = BowAnchor.Lerp(new Vector3(0.23f, 0.03f, 0.27f), fly).Lerp(new Vector3(0.36f, -0.4f, 0.3f), S(0.22f, 0.6f, t)); side = sway * 12;
        }
        else
        {
            // back: up from the same side it went down on, the hand turned over and looked at, a shiver running out of it, and down
            float b = t - Scp154.Numb, up = S(0, 0.55f, b), dn = S(1.5f, BackSecs, b), sh = Mathf.Exp(-b * 2.4f) * up; at = new Vector3(-0.24f, -0.62f, -0.38f).Lerp(new Vector3(-0.14f, -0.17f, -0.47f), up).Lerp(new Vector3(-0.22f, -0.62f, -0.42f), dn) + new Vector3(Mathf.Sin(ms * 47), Mathf.Sin(ms * 59), 0) * sh * 0.005f;
            rot = Q(new Vector3(-70, -6, 10)).Slerp(Q(new Vector3(20, 12, 4)), up).Slerp(Q(new Vector3(-50, -6, 0)), dn); side = 34 * Mathf.Sin(S(0.45f, 1.5f, b) * Mathf.Pi * 2) * (1 - dn); grow = bend = power = 0; rings = 1.4f * S(0, 0.3f, b) * (1 - S(0.5f, 1.4f, b)); aux = false; hand = Vector3.Zero;
        }
        _view.Position = at; _view.Quaternion = rot * new Quaternion(Vector3.Forward, Mathf.DegToRad(side));
        if (_aux != null) { _aux.Visible = aux; _aux.Position = hand; }
        if (_view.FindChild("Bow", true, false) is Node3D bow)
        {
            bow.Visible = power > 0.01f; if (bow.Visible) { bow.Scale = new Vector3(1, Mathf.Max(0.05f, grow), Mathf.Max(0.05f, grow)); foreach (int s in new[] { -1, 1 }) if (bow.FindChild(s > 0 ? "Up" : "Down", false, false) is Node3D l) { l.RotationDegrees = new Vector3(s * 13 * bend, 0, 0); l.Scale = new Vector3(1, 1 - 0.07f * bend, 1 + 0.45f * bend); } Power(bow, power); if (bow.FindChild("Shaft", false, false) is Node3D sf) { sf.Visible = shaft > 0.01f; sf.Position = new Vector3(0.02f, 0.066f, Mathf.Lerp(0.05f, 0.215f, shaft)) / new Vector3(1, bow.Scale.Y, bow.Scale.Z); sf.Scale = new Vector3(1, 1, Mathf.Min(1, 0.3f + shaft * 1.4f)); } }
        }
        if (_view.FindChild("Rings", true, false) is Node3D rg) foreach (var m in rg.FindChildren("*", "MeshInstance3D", true, false)) if (((MeshInstance3D)m).MaterialOverride is ShaderMaterial sm) sm.SetShaderParameter(Sn.Of("fill"), 0.3f + rings);
    }
    static void Power(Node n, float k) { foreach (var m in n.FindChildren("*", "MeshInstance3D", true, false)) if (((MeshInstance3D)m).MaterialOverride is ShaderMaterial sm) sm.SetShaderParameter(Sn.Of("power"), (float)sm.GetShaderParameter(Sn.Of("base")) * k); }

    static readonly string? KenTest = System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--heldcut="))?[10..];   // kind,seconds: held there (screenshots)

    static readonly (int, float)[] KenSteps = { (0, 0), (0, 0.1f), (0, 0.18f), (0, 0.23f), (0, 0.3f), (1, 0.18f), (1, 0.23f), (1, 0.3f), (2, 0.18f), (2, 0.3f), (3, 0.3f) };   // one to a screenshot

    void Kendo(float dt)
    {
        if (KenTest == "step") { var (sk, st) = KenSteps[Annex.ShotsTaken % KenSteps.Length]; _kenKind = sk; _ken = st; dt = 0; }
        else if (KenTest?.Split(',') is { Length: 2 } kt) { _kenKind = int.Parse(kt[0]); _ken = float.Parse(kt[1], System.Globalization.CultureInfo.InvariantCulture); dt = 0; }
        static Quaternion Q(Vector3 d) => Basis.FromEuler(d * (Mathf.Pi / 180)).GetRotationQuaternion();
        float ms = Time.GetTicksMsec() / 1000f; var at = KenAt + new Vector3(0, Mathf.Sin(ms * 1.5f) * 0.003f + Mathf.Sin(ms * 6.25f) * Player.CurrSpeed * 0.2f, 0); var q = Q(KenRot);
        _raise = Mathf.MoveToward(_raise, 0, 0.06f); at.Y -= _raise * _raise * 0.3f;
        if (_ken >= 0)
        {
            var c = Cuts[_kenKind]; float up = S(0, Raised, _ken), dn = Mathf.Clamp((_ken - Raised) / (Lands - Raised), 0, 1), back = S(KenHeld, KenEnd, _ken); dn = dn * dn * (3 - 2 * dn);
            var p = at.Lerp(c.up, up).Lerp(c.cut, dn); var w = q.Slerp(Q(c.upRot), up).Slerp(Q(c.cutRot), dn); at = p.Lerp(at, back); q = w.Slerp(q, back);
            _ken += dt; if (_ken > KenEnd) _ken = -1;
        }
        _view.Position = at; _view.Quaternion = q;
        // the forearms come from the body whatever the blade does
        Lean(_arm, new Vector3(0.36f, -0.62f, -0.06f), 1); Lean(_arm2, new Vector3(-0.2f, -0.64f, -0.04f), 1);
    }

    public static void Swing() { if (_live != null) _live._swing = 1; }
    /// <summary>Set each tick while something is being scrubbed (SCP-063): the hand works back and forth.</summary>
    public static float Scrubbing;
    float _scrubPh;

    /// <summary>Pictures: this one is held, whatever is carried ("spec:name" in a shots file; --heldkeys lists them).</summary>
    public static string? TestWant;
    public override void _Ready()
    {
        _live = this; ViewHands.Preload(); if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--heldkeys") >= 0) GD.Print("heldkeys " + string.Join(" ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(Specs, k => k.Value.Hand != null), k => k.Key)));
        _view = new Node3D { Name = "AnnexHeld", Visible = false };
        Player.Camera.AddChild(_view);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.AnnexHeldView");
        var sel = Inventory.SelectedItem;
        string? want = sel != null && !Inventory.InvOpen && Player.KillTimer >= 0 && Specs.ContainsKey(sel.Data.TempName) ? sel.Data.TempName : null;
        if (want == null && sel == null && Fused != null && !Inventory.InvOpen && Player.KillTimer >= 0) want = Fused;
        if (Fused != null && want != Fused) Fill = Mathf.Min(1, Fill + FillRate * (float)delta); if (ScpcbD.Game.GameRoot.NetPuppet) Player.StaminaUse = Fused != null && Fill >= 1 ? 3 : 1;   // (out of sight it fills all the same)
        PerchTick((float)delta); if (TestWant != null) want = Specs.ContainsKey(TestWant) ? TestWant : null;
        if (--_carryFor > 0 && _carried != null && Player.KillTimer >= 0 && !Inventory.InvOpen) want = _carried;
        if (_detached) return;
        bool held154 = want == "scp154"; if (BowClock((float)delta, held154) && want == null && !Inventory.InvOpen) want = "scp154";
        if (ScpcbD.Game.GameRoot.NetPuppet)
        {
            OwnMoves((float)delta);
            if (_shown is "ball104" or "hole123" && want == null && Time.GetTicksMsec() - _wound < 1200) { _wound = 0; _toss = 1; }
        }
        if (--_moveFor < 0) _move = null;
        if (SlowMove != null && want != null) { _slowT += (float)delta * 0.25f; if (_slowT > 3.1f) _slowT = 0; _move = SlowMove; _moveT = _slowT; }
        if (_toss > 0 && _shown != null && want != _shown)
        {
            // the follow-through: out and up, the thing itself already gone from the fingers, then down out of view
            if (_view.GetChildCount() > 0 && _view.GetChild(0) is { } held)
                foreach (var c in held.GetChildren()) if (c is Node3D m && !m.Name.ToString().StartsWith("ViewHand") && m.HasMeta(Sn.Of("held_item"))) m.Visible = false;
            float q = 1 - _toss; _toss = Mathf.MoveToward(_toss, 0, 0.06f);
            _view.Position = Specs[_shown].Pos + Back(_shown) * Mathf.Max(0, 1 - q * 3.5f) + new Vector3(-q * 0.06f, Mathf.Sin(q * Mathf.Pi) * 0.12f - q * q * 0.35f, -Mathf.Sin(Mathf.Min(1, q * 1.6f) * Mathf.Pi / 2) * 0.28f);
            return;
        }
        _toss = 0;
        if (want != _shown) Show(want);
        if (want == null) return;
        if (TestWant != null) { var ts = Specs[want]; _view.Position = ts.Pos; if (ts.Blade is { } tb && ts.Back is { } tk) { var tz = -tb.Normalized(); var tx = (tk - tz * tk.Dot(tz)).Normalized(); _view.Basis = new Basis(tx, tz.Cross(tx), tz); } else _view.RotationDegrees = ts.Rot; return; }
        if (want == Scp133.Temp) AnnexModels15.ShowDots(_view, sel!.Data.State);   // the dots left on the sheet
        if (want == Scp168.Temp) Scp168.Write(_view);
        if (want == Scp174.Temp) Scp174.Move(_view);
        if (want == Scp167.IdolT) Scp167.Turned(_view, Player); else if (want == Scp167.TwineT) Scp167.Wound(_view, sel!.Data.State);
        if (want == Scp175.Temp) Scp175.Paint(_view);
        if (want == Scp158.SoulTemp) Scp158.WriteLabel(_view, sel!.Data.State2, true);
        var s = Specs[want];
        if (_move is "drink" or "pour" && want == "canteen109") { _raise = 0; Canteen(_move, _moveT); return; }
        if (want == "canteen109") Canteen("drink", 0);
        if (want == Fused) { Cup198(want, (float)delta); return; }
        if (want == "scp154") { BowMove((float)delta, held154); return; }
        if (want == AnnexUvLamp.Temp && _view.FindChild("Glow", true, false) is Node3D uv) uv.Visible = sel!.Data.State == 0;
        if (want == "sword143") { Kendo((float)delta); return; } _ken = -1;
        float wind = _move == "windup" ? Mathf.Sin(Mathf.Clamp(_moveT / AnnexWindup.Secs, 0, 1) * Mathf.Pi / 2) : 0;
        _raise = Mathf.MoveToward(_raise, 0, 0.08f);
        float k = _swing > 0.5f ? (1 - _swing) * 2 : _swing * 2;   // out and back
        _swing = Mathf.MoveToward(_swing, 0, 0.09f);
        float kick = _spray; _spray = Mathf.MoveToward(_spray, 0, 0.12f);
        float bob = Mathf.Sin(Time.GetTicksMsec() / 160f) * Player.CurrSpeed * 0.5f;
        // scrubbing: pushed up and out toward the surface, then short hard strokes side to side and in and out
        float sc = Mathf.Clamp(Scrubbing, 0, 1); Scrubbing = Mathf.Max(0, Scrubbing - 1);
        _scrub = Mathf.MoveToward(_scrub, sc, 0.08f);
        _scrubPh += 0.33f;
        var scrub = new Vector3(Mathf.Sin(_scrubPh) * 0.045f - 0.06f, 0.17f + Mathf.Sin(_scrubPh * 2) * 0.008f, -0.1f + Mathf.Cos(_scrubPh) * 0.02f) * _scrub;
        _view.Position = s.Pos + scrub + new Vector3(-k * 0.05f, -_raise * 0.25f + bob * 0.4f + k * 0.03f + kick * 0.012f, -k * 0.16f + kick * 0.03f) + Back(want) * wind;
        if (want == "hole123")
        {
            // it isn't still: a slow drag to and fro, and a faint tremor
            float ms = Time.GetTicksMsec() / 1000f;
            _view.Position += new Vector3(Mathf.Sin(ms * 1.3f) * 0.006f + Mathf.Sin(ms * 47) * 0.0004f, Mathf.Sin(ms * 0.9f + 1) * 0.005f + Mathf.Sin(ms * 53) * 0.0004f, 0);
        }
        if (want == Scp168.Temp) { float up = Scp168.Raised((float)delta); _view.Position = _view.Position.Lerp(new Vector3(0.044f, -0.028f, -0.155f), up); _view.RotationDegrees = s.Rot.Lerp(new Vector3(74, 0, 0), up) + new Vector3(-k * 18, k * 10, 0); return; }
        var swing = Basis.FromEuler(new Vector3(Mathf.DegToRad(-k * 18), Mathf.DegToRad(k * 10), 0));
        if (s.Blade is { } bl && s.Back is { } bk)
        {
            var z = -bl.Normalized();
            var x = (bk - z * bk.Dot(z)).Normalized();
            _view.Basis = swing * new Basis(x, z.Cross(x), z);
        }
        else _view.RotationDegrees = s.Rot + new Vector3(-k * 18 + wind * 14, k * 10, 0);
    }

    /// <summary>How far the arm goes back before a throw.</summary>
    static Vector3 Back(string name) => name == "hole123" ? new Vector3(0, 0.07f, 0.17f) : new Vector3(0.05f, 0.06f, 0.15f);

    void Show(string? name)
    {
        foreach (var c in _view.GetChildren()) { _view.RemoveChild(c); c.QueueFree(); }
        _shown = name; _level = -1;
        _view.Visible = name != null;
        if (name == null) return;
        var s = Specs[name];
        var holder = new Node3D { Scale = Vector3.One * s.Scale };
        _view.AddChild(holder);
        if (AnnexModels.Make(s.Model) is { } model) { model.SetMeta(Sn.Of("held_item"), true); holder.AddChild(model); if (s.Turn != 0) model.RotationDegrees = new Vector3(0, s.Turn, 0); }
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--handfit") >= 0) foreach (var pt in new[] { HandSculpt.Points((Node3D)holder.GetChild(0), Transform3D.Identity, 0.6f) }) if (pt.Length > 0) { Vector3 lo = pt[0], hi = pt[0]; foreach (var q in pt) { lo = lo.Min(q); hi = hi.Max(q); } GD.Print($"[box] {name} {lo:0.000} {hi:0.000}"); foreach (int ax in new[] { 0, 1, 2 }) { var o = ""; for (int k = 0; k < 8; k++) { float s0 = lo[ax] + (hi[ax] - lo[ax]) * k / 8, s1 = lo[ax] + (hi[ax] - lo[ax]) * (k + 1) / 8; var l2 = Vector3.One * 9; var h2 = -l2; foreach (var q in pt) if (q[ax] >= s0 && q[ax] <= s1) { l2 = l2.Min(q); h2 = h2.Max(q); } o += $" [{h2.X - l2.X:0.000} {h2.Y - l2.Y:0.000} {h2.Z - l2.Z:0.000}]"; } GD.Print($"[box]   along {"xyz"[ax]}{o}"); } }
        ToViewModel(holder);
        _aux = _arm = _arm2 = null; _ken = -1; _corkAt = null; _poured = false;
        bool glove = s.Gloves && AnnexGloves.On(Player, Inventory);
        if (s.Hand != null) { s.Hand.Glove = glove; _arm = ViewHands.Build(holder, TestGrip(s.Hand)); }
        if (s.Hand2 != null) _arm2 = ViewHands.Build(holder, s.Hand2);
        if (s.Aux != null) { _aux = new Node3D { Visible = false }; holder.AddChild(_aux); ViewHands.Build(_aux, s.Aux); }
        _raise = 1;
        OwnLayer(_view);
    }

    /// <summary>View models are drawn in front of everything, so only the player's own eyes may draw them: another camera's
    /// picture (SCP-115's) showed them through the walls (user 2026-12-23). Cameras of that kind leave this layer out.</summary>
    public const uint ViewLayer = 1u << 19;
    static void OwnLayer(Node n) { if (n is GeometryInstance3D g) g.Layers = ViewLayer; foreach (var c in n.GetChildren()) OwnLayer(c); }

    /// <summary>Test hook: --heldgrip=px,py,pz,dx,dy,dz,nx,ny,nz overrides the hand's palm, wrist-to-knuckle and palm-normal.</summary>
    static ViewHands.Grip TestGrip(ViewHands.Grip g)
    {
        var a = System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--heldgrip="));
        if (a == null) return g;
        var v = System.Array.ConvertAll(a[11..].Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        g.Palm = new Vector3(v[0], v[1], v[2]); g.Dir = new Vector3(v[3], v[4], v[5]).Normalized(); g.Normal = new Vector3(v[6], v[7], v[8]).Normalized();
        g.Across = g.Normal.Cross(g.Dir).Normalized();
        if (v.Length > 9) g.Across *= v[9];
        return g;
    }

    /// <summary>Swap the model's materials for the view-model shader (same colour, texture, roughness, metal).</summary>
    internal static void ToViewModel(Node n)
    {
        if (n is MeshInstance3D own && own.HasMeta(Sn.Of("own_mat")))
        {
            if (own.MaterialOverride is ShaderMaterial sm) { var mine = (ShaderMaterial)sm.Duplicate(); mine.SetShaderParameter(Sn.Of("depth_squash"), 0.97f); own.MaterialOverride = mine; }
            own.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            return;
        }
        if (n is MeshInstance3D mi)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            var src = mi.MaterialOverride as BaseMaterial3D ?? mi.GetActiveMaterial(0) as BaseMaterial3D;
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader") };
            if (src != null)
            {
                m.SetShaderParameter(Sn.Of("tint"), src.AlbedoColor);
                if (src.AlbedoTexture != null) m.SetShaderParameter(Sn.Of("albedo_tex"), src.AlbedoTexture);
                m.SetShaderParameter(Sn.Of("rough"), src.Roughness);
                m.SetShaderParameter(Sn.Of("metal"), src.Metallic);
                m.SetShaderParameter(Sn.Of("fill"), mi.HasMeta(Sn.Of("lit_own")) ? 1.6f : 0.3f);   // (a light of its own)
                if (mi.HasMeta(Sn.Of("see_thru"))) { m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel_glass.gdshader") }; m.SetShaderParameter(Sn.Of("tint"), src.AlbedoColor); }
            }
            mi.MaterialOverride = m;
        }
        foreach (var c in n.GetChildren()) ToViewModel(c);
    }
}
