using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// DrawEnding (Main.bb) and the nuke's LightFlash. After an ending's death (KillTimer below -360)
/// EndingTimer counts down: a white fade for B2/A1 (black otherwise), the ending image flickering
/// in from -200, the ending's narration at -450, the image held from -700, and THE END with the
/// run's statistics from -1000. Enter rolls the credits (CreditsScreen, then the main menu); R restarts as on the death screen.
/// </summary>
public partial class EndingScreen : Control
{
    public PlayerController Player = null!;
    public Facility Facility = null!;
    /// <summary>The game's total play time (loaded saves' time included); read once, as the ending starts.</summary>
    public System.Func<double>? PlayTime;
    double _finalTime = -1;
    bool _credits, _beatenFired;
    /// <summary>GameRoot.MarkBeaten: the run is saved as cleared, for NEW GAME+.</summary>
    public static System.Action? OnBeaten;
    Texture2D? _image;
    Font? _font;
    static readonly System.Random Rng = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--credits") >= 0) CallDeferred(Node.MethodName.AddChild, new CreditsScreen());   // a test: straight to the credits
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.EndingScreen");
        if (!GetTree().Paused) WorldState.LightFlash = Mathf.Max(WorldState.LightFlash - 1f / 70f, 0); // main loop decay
        if (WorldState.SelectedEnding == "" || Player.KillTimer >= -360) { QueueRedraw(); return; }
        if (WorldState.EndingTimer < -1000 && !_credits && (Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.KpEnter)))
        {
            _credits = true;
            AddChild(new CreditsScreen());
        }
        if (_credits) return;
        float before = WorldState.EndingTimer;
        // DrawEnding: recontaining SCP-055, never using the console, and Keter
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A055); ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Console);
        // beating the game on each difficulty (user 2026-12-18; Keter is CB's own)
        switch (ScpcbD.Core.Difficulty.Level)
        {
            case 0: ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.BeatSafe); break;
            case 1: ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.BeatEuclid); break;
            case 2: ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Keter); break;
            case 3: ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.BeatChaos); break;
        }
        if (WorldState.EscapeGate != "" && ScpcbD.Annex.AnnexHeldView.FusedToTheEnd) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Road198);
        if (!_beatenFired) { _beatenFired = true; OnBeaten?.Invoke(); }
        if (WorldState.EndingTimer == 0) WorldState.EndingTimer = -0.1f;
        if (_finalTime < 0) _finalTime = PlayTime?.Invoke() ?? 0;   // the clock stops where the game ends
        WorldState.EndingTimer -= 1;
        float t = WorldState.EndingTimer;
        AudioDirector.ForcedMusic = 66;
        if (t < -200)
        {
            if (_image == null)
            {
                // GFX\endingscreen.pt is a JPEG
                var bytes = System.IO.File.ReadAllBytes(GamePaths.Resolve("GFX\\endingscreen.pt"));
                var img = new Image();
                if (img.LoadJpgFromBuffer(bytes) == Error.Ok) _image = ImageTexture.CreateFromImage(img);
                Sfx.Play2D(this, "SFX\\General\\LightSwitch.ogg");
            }
            AudioDirector.ForcedMusic = 23; // "Ending"
        }
        if (before > -450 && t <= -450)
        {
            string e = WorldState.SelectedEnding;
            if (e == "SCP-024") Sfx.Play2D(this, ScpcbD.Annex.AnnexMesh.AssetPath("fanfare024.wav")); // SCP-024's grand prize
            else Sfx.Play2D(this, (e.StartsWith("A") ? "SFX\\Ending\\GateA\\Ending" : "SFX\\Ending\\GateB\\Ending") + e + ".ogg");
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        // the Light sprite: alpha LightFlash +- 0.2 flicker
        if (WorldState.LightFlash > 0 && (WorldState.SelectedEnding == "" || Player.KillTimer >= -360))
            DrawRect(new Rect2(Vector2.Zero, screen), new Color(1, 1, 1, Mathf.Clamp(WorldState.LightFlash + (float)(Rng.NextDouble() * 0.4 - 0.2), 0, 1)));
        if (WorldState.SelectedEnding == "" || Player.KillTimer >= -360) return;

        float t = WorldState.EndingTimer;
        string ending = WorldState.SelectedEnding.ToLowerInvariant();
        float grey = ending is "b2" or "a1" ? Mathf.Max(255 + t * 2.8f, 0) / 255f : 0;
        DrawRect(new Rect2(Vector2.Zero, screen), new Color(grey, grey, grey));
        if (t >= -200 || _image == null) return;

        var at = screen / 2 - new Vector2(400, 400);
        if (t > -700)
        {
            if (Rng.Next(1, 151) < Mathf.Min(Mathf.Abs(t) - 200, 155)) DrawTexture(_image, at);
            else DrawRect(new Rect2(100, 100, screen.X - 200, screen.Y - 200), Colors.Black);
            return;
        }
        DrawTexture(_image, at);
        if (t < -1000)
        {
            var f = _font ?? ThemeDB.FallbackFont;
            float extra = WorldState.EndingNotes.Count * 90;
            var panel = new Rect2(screen / 2 - new Vector2(250, 195 + extra / 2), new Vector2(500, 390 + extra));
            DrawRect(panel, new Color(0, 0, 0, 0.85f));
            DrawRect(panel, Colors.White, false, 2);
            DrawString(f, panel.Position + new Vector2(0, 50), "THE END", HorizontalAlignment.Center, panel.Size.X, 32, Colors.White);
            int rooms = Facility.Layout.Rooms.Count, found = 0;
            for (int x = 0; x < Facility.MapFound.GetLength(0); x++)
                for (int z = 0; z < Facility.MapFound.GetLength(1); z++) if (Facility.MapFound[x, z]) found++;
            var y = panel.Position.Y + 110;
            string through = WorldState.EscapeGate != "" ? $" (Gate {WorldState.EscapeGate})" : "";
            DrawString(f, new Vector2(panel.Position.X + 40, y), $"Ending: {WorldState.SelectedEnding}{through}", HorizontalAlignment.Left, -1, 18, Colors.White);
            DrawString(f, new Vector2(panel.Position.X + 40, y + 30), $"Rooms found: {found}/{rooms}", HorizontalAlignment.Left, -1, 18, Colors.White);
            DrawString(f, new Vector2(panel.Position.X + 40, y + 60), $"Total playtime: {SaveData.FormatPlayTime(_finalTime)}", HorizontalAlignment.Left, -1, 18, Colors.White);
            for (int i = 0; i < WorldState.EndingNotes.Count; i++)
                DrawMultilineString(f, new Vector2(panel.Position.X + 40, y + 105 + i * 90), WorldState.EndingNotes[i], HorizontalAlignment.Left, panel.Size.X - 80, 15, -1, new Color(0.85f, 0.85f, 0.85f));
            DrawString(f, panel.Position + new Vector2(0, panel.Size.Y - 30), "Press R to play again, or Enter for the credits", HorizontalAlignment.Center, panel.Size.X, 16, Colors.White);
        }
    }
}
