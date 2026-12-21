using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// Drinking a cup from SCP-294 (Main.bb Case "cup") and Update294's lingering effects: camera
/// shake, the vomiting timer (coughs, retching, then a pool of green vomit and a few seconds unable
/// to move) and the death timer. The blur from a drink isn't rendered; the rest is CB's numbers.
/// </summary>
public static class Drinks
{
    // co-op (2026-12-20): each player has their own (PlayerController.DrinkFx); these read the focused player's, so the
    // code below and every caller elsewhere still say Drinks.BlurTimer and get the right player's.
    static readonly DrinkState _none = new();
    static DrinkState S => Players.Focus?.DrinkFx ?? _none;
    public static float CameraShakeTimer { get => S.CameraShakeTimer; set => S.CameraShakeTimer = value; }
    public static float VomitTimer { get => S.VomitTimer; set => S.VomitTimer = value; }
    public static float DeathTimer { get => S.DeathTimer; set => S.DeathTimer = value; }
    public static float BlurTimer { get => S.BlurTimer; set => S.BlurTimer = value; }
    // public so the save keeps them (a game saved mid-vomit loads mid-vomit, with the injuries to give back)
    public static bool _vomit { get => S.Vomit; set => S.Vomit = value; }
    public static bool _regurgitate { get => S.Regurgitate; set => S.Regurgitate = value; }
    public static float _prevInjuries { get => S.PrevInjuries; set => S.PrevInjuries = value; }
    public static float _prevBloodloss { get => S.PrevBloodloss; set => S.PrevBloodloss = value; }

    /// <summary>A new game or a load starts clean: nothing drunk in the last game carries over.</summary>
    public static void Reset() { foreach (var p in Players.All) p.DrinkFx.Reset(); _none.Reset(); }
    static readonly System.Random Rng = new();

    /// <summary>Returns true when the cup was emptied (the caller swaps it for an Empty Cup).</summary>
    public static bool Drink(PlayerController p, string cupName, float itemState)
    {
        string name = Scp294.Strip(cupName);
        var s = Scp294.Find(name);
        if (s == null) return true;
        float x2 = itemState + 1;
        string msg = s.Get("message");
        if (msg != "") Messages.Show(msg, 70 * 6);
        if (s.GetInt("lethal") == 1 || s.GetInt("deathtimer") != 0)
        {
            p.DeathMsg = s.Get("deathmessage");
            if (s.GetInt("lethal") == 1) p.Kill(p.DeathMsg);
        }
        BlurTimer = s.GetInt("blur") * 70;
        if (VomitTimer == 0) VomitTimer = s.GetInt("vomit");
        CameraShakeTimer = s.GetFloat("camerashake");
        p.Injuries = Mathf.Max(p.Injuries + s.GetInt("damage"), 0);
        p.Bloodloss = Mathf.Max(p.Bloodloss + s.GetInt("blood loss"), 0);
        string snd = s.Get("sound");
        if (snd != "") Sfx.Play2D(p, snd);
        DeathTimer = s.GetInt("deathtimer") * 70;
        p.BlinkEffect = s.GetFloat("blink effect", 1) * x2;
        p.BlinkEffectTimer = s.GetFloat("blink effect timer", 1) * x2;
        p.StaminaEffect = s.GetFloat("stamina effect", 1) * x2;
        p.StaminaEffectTimer = s.GetFloat("stamina effect timer", 1) * x2;
        string refuse = s.Get("refusemessage");
        if (refuse != "") { Messages.Show(refuse, 70 * 6); return false; }
        return true;
    }

    /// <summary>Update294 plus the DeathTimer part of MovePlayer, once per tick.</summary>
    public static void Tick(PlayerController p)
    {
        const float dt = 1f / 70f;
        if (BlurTimer > 0) BlurTimer = Mathf.Max(BlurTimer - 1, 0);
        if (CameraShakeTimer > 0) { CameraShakeTimer -= dt; p.CameraShake = 2; }
        ulong ms = Time.GetTicksMsec();
        if (VomitTimer > 0)
        {
            VomitTimer -= dt;
            if ((int)(ms % 1600) < Rng.Next(200, 401)) p.CameraShake = (float)Rng.NextDouble() * 2;
            if (Rng.Next(1, 51) == 50 && ms % 4000 < 200) Sfx.Play2D(p, $"SFX\\Character\\D9341\\Cough{Rng.Next(1, 4)}.ogg");
            if (VomitTimer < 10 && Rng.NextDouble() * 500 * VomitTimer < 2 && !_regurgitate)
            {
                Sfx.Play2D(p, $"SFX\\SCP\\294\\Retch{Rng.Next(1, 3)}.ogg");
                _regurgitate = true;
                p.PitchDeg = Mathf.Min(p.PitchDeg + 10, 70);
            }
        }
        else if (VomitTimer < 0)
        {
            VomitTimer -= dt;
            if (VomitTimer > -5) { if (ms % 400 < 50) p.CameraShake = 4; p.Playable = false; }
            else p.Playable = true;
            if (!_vomit)
            {
                Sfx.Play2D(p, "SFX\\SCP\\294\\Vomit.ogg");
                _prevInjuries = p.Injuries; _prevBloodloss = p.Bloodloss;
                p.Injuries = 1.5f; p.Bloodloss = 70; p.EyeIrritation = 9 * 70;
                var at = p.GlobalPosition / Units.BlitzToMeters;
                var de = World.Decals.Spawn(p.GetParent(), 5, new Vector3(at.X, at.Y - 0.3f + 0.005f, -at.Z), 90, 180, 0, 0.001f)?.Grow(0.001f, 0.6f);
                if (de?.MaterialOverride is StandardMaterial3D m) m.AlbedoColor = new Color(0, Rng.Next(200, 256) / 255f, 0);
                _vomit = true;
            }
            p.PitchDeg = Mathf.Min(p.PitchDeg + Mathf.Max(1 + VomitTimer / 10, 0), 70);
            if (VomitTimer < -15)
            {
                VomitTimer = 0;
                p.Playable = true;
                p.Injuries = _prevInjuries; p.Bloodloss = _prevBloodloss;
                _vomit = false; _regurgitate = false;
            }
        }
        if (DeathTimer > 0) { DeathTimer -= 1; if (DeathTimer < 1) DeathTimer = -1; }
        else if (DeathTimer < 0) { DeathTimer = 0; p.Kill(p.DeathMsg); }
    }
}

/// <summary>One player's lingering drink effects (see <see cref="Drinks"/>).</summary>
public sealed class DrinkState
{
    public float CameraShakeTimer, VomitTimer, DeathTimer, BlurTimer, PrevInjuries, PrevBloodloss;
    public bool Vomit, Regurgitate;
    public void Reset() { CameraShakeTimer = VomitTimer = DeathTimer = BlurTimer = PrevInjuries = PrevBloodloss = 0; Vomit = Regurgitate = false; }
}
