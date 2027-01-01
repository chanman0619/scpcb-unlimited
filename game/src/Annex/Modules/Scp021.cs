using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using ScpcbD.Game;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-021 "Tattoo Dragon" (HK-016; photo Micael Faccio). LCZ detention cell 217-A: an observation
/// corridor (document, observation slot, the guard's desk) and the cell behind it, with its host
/// D-139 shirtless, the dragon visibly moving across his chest. Hunched in pain, he lashes out at
/// anyone who comes close; the breach may already have killed him (an easy source).
/// You catch it wound to wound: touch him or his corpse while you're bleeding, or trade blows with
/// him while both of you bleed. As host: stamina lasts far longer, wounds don't slow you, light
/// hits are shrugged off; but the pain flinches come every minute or two, your sanity drains, and
/// at rock bottom you stall now and then, simply giving up. The dragon slithers across your
/// inventory screen. Rid yourself of it by passing it to another bleeding person (touch them),
/// or with SCP-500 / SCP-006.
/// </summary>
public sealed class Scp021 : AnnexModule
{
    public override string Number => "021";
    public override string ObjectClass => "Safe";
    public override string Title => "Tattoo Dragon";
    public override string Zone => "LCZ";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2

    const float H = 3.2f;
    const float Obs = 3.6f;                 // observation corridor z 0..3.6, cell 217-A beyond
    static readonly Vector3 HostAt = new(1.2f, 0, 7.6f);

    NpcHuman _d139 = null!;
    bool _dragonInHim = true, _attacking, _host;
    int _frame;
    float _frameT, _groanT, _lastInj, _flinchT = 70 * 60, _stallT = 70 * 40, _stall, _shrugSaid;
    Texture2D? _icon;

    public override float? PhotoFov => 45;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.0f, 0, 9.5f), new Vector3(1.2f, 0.95f, 7.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // the cell wall: its door, and the observation slot (glass) beside it
        Partition(new Vector3(-hw, 0, Obs), new Vector3(hw, 0, Obs), H, wall,
            new AnnexKit.Hole(hw - 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.6f, 2.2f, 1.15f, 1.75f, true));
        Door(new Vector3(-2.6f, 0, Obs), 0, keycard: 2);
        Kit.Plate("DETENTION 217-A", new Vector3(-2.6f, 2.75f, Obs - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel);
        Kit.Plate("HOST: D-139\nDO NOT ENTER\nWITH OPEN WOUNDS", new Vector3(1.7f, 2.15f, Obs - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Danger);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 1f, 0.96f), 1.0f, 7);
        Kit.Light(new Vector3(0.8f, H - 0.15f, 6.3f), new Color(1f, 0.95f, 0.85f), 0.95f, 7);

        // the observation corridor: the guard's desk, the file, a first-aid cabinet
        Model("desk", new Vector3(2.9f, 0, 1.3f), 180, true);   // knee side toward the chair (user 2026-12-11)
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.9f, 0, 2.2f), 0, 1f, false);
        Doc("Document SCP-021", DocText, new Vector3(2.4f, 0.78f, 1.2f));
        Doc("Medical Note 217-A", MedNote, new Vector3(3.5f, 0.78f, 1.15f));
        CamFeed(new Vector3(hw - 0.35f, H + CamFlush, Depth - 0.35f), 45, // SecurityCam yaw looks along (-sin, -cos): 45 faces the cell
            30, 12, new Vector3(3.3f, 0.78f, 1.55f), 0);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.4f, 0, 1.6f), -90, 1f, true);
        Item("First Aid Kit", "firstaid", new Vector3(-hw + 0.6f, 0.05f, 2.6f));

        // the cell: bunk, sink, scratch marks and blood where he claws at his chest
        Model("bed", new Vector3(-hw + 1.1f, 0, Depth - 1.3f), 90, true);
        Model("sink", new Vector3(hw, 0, Depth - 1.2f), -90, true); // back against the wall (as in 013)
        foreach (var (x, z, s) in new[] { (1.0f, 7.3f, 0.5f), (0.6f, 8.2f, 0.3f), (2.1f, 6.6f, 0.25f), (-1.4f, 8.8f, 0.35f) })
            Decals.SpawnOnFloor(Player, Rand(15, 16), W(new Vector3(x, 0.02f, z)), s);

        // D-139: alive and in pain, or killed in the breach
        bool dead = Rand(1, 10) <= 4;
        if (System.Array.IndexOf(CmdArgs.All, "--annex-test=021:alive") >= 0) dead = false;
        if (System.Array.IndexOf(CmdArgs.All, "--annex-test=021:dead") >= 0) dead = true;
        _d139 = dead ? Corpse(NpcHuman.Kind.ClassD, HostAt, 210, "D-139") : Human(NpcHuman.Kind.ClassD, HostAt, 210, "D-139");
        _d139.Reskin("d139_00.jpg");
        TaperSleeves(_d139);
        _d139.PunchInjury = 0.3f; // he claws
        Click(_d139, 1.7f, Touch);

        Loop("SFX\\Ambient\\Zone1\\Ambient3.ogg", new Vector3(0, 2, 6), 8f, -14);
        _icon = TextureCache.Load(AnnexMesh.AssetPath("dragon021.png"));
        AnnexEffects.CuredAll += Cure;
        InventoryUi.Overlay += DrawDragon;
    }

    /// <summary>The Class-D mesh's shirt has flared short sleeves: painted as skin they still read as a T-shirt
    /// (user 2026-12-11). Pull D-139's sleeve vertices in onto his upper arm, strongly at the hem and not at all
    /// at the shoulder, on his own copy of the mesh. Sleeves and arms are found by UV (classd1.jpg's layout:
    /// the shirt unwraps in x &lt; 420, y &lt; 720 px with the sleeves at its sides; the arms in the strips at y 470..700).</summary>
    static void TaperSleeves(Node n)
    {
        foreach (var mi in n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (mi.Mesh is not ArrayMesh am) continue;
            var copy = new ArrayMesh();
            int moved = 0;
            for (int si = 0; si < am.GetSurfaceCount(); si++)
            {
                AnnexDetail.Fill(am); var arr = am.SurfaceGetArrays(si);
                var mat = am.SurfaceGetMaterial(si);
                var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var uvVar = arr[(int)Mesh.ArrayType.TexUV];
                if (uvVar.VariantType == Variant.Type.Nil) { copy.AddArrays(am.SurfaceGetPrimitiveType(si), arr); if (mat != null) copy.SurfaceSetMaterial(si, mat); continue; }
                var uv = uvVar.AsVector2Array();
                bool Sleeve(Vector2 t) { float x = t.X * 1024, y = t.Y * 1024; return y < 720 && x < 420 && (x < 82 || x > 338); }
                bool Arm(Vector2 t) { float x = t.X * 1024, y = t.Y * 1024; return y > 470 && y < 700 && x > 380 && x < 1000; }
                var arm = new List<Vector3>();
                for (int i = 0; i < vs.Length; i++) if (Arm(uv[i])) arm.Add(vs[i]);
                if (arm.Count > 0)
                {
                    var near = new float[vs.Length]; var anchor = new Vector3[vs.Length]; var armR = new float[vs.Length]; float maxD = 0;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        if (!Sleeve(uv[i])) continue;
                        float bd = float.MaxValue; Vector3 ba = default;
                        foreach (var p in arm) { float dd = p.DistanceSquaredTo(vs[i]); if (dd < bd) { bd = dd; ba = p; } }
                        near[i] = Mathf.Sqrt(bd); maxD = Mathf.Max(maxD, near[i]);
                        // the arm's axis near there: the centroid of the arm vertices around the nearest one
                        float r2 = bd * 4 + 1e-6f; Vector3 c = Vector3.Zero; int k = 0;
                        foreach (var p in arm) if (p.DistanceSquaredTo(ba) < r2 * 2) { c += p; k++; }
                        anchor[i] = k > 0 ? c / k : ba;
                        // the arm's own radius there: the sleeve may come down to it but never inside it
                        float rr = 0; int kk = 0;
                        foreach (var p in arm) if (p.DistanceSquaredTo(ba) < r2 * 2) { rr += p.DistanceTo(anchor[i]); kk++; }
                        armR[i] = kk > 0 ? rr / kk : 0;
                    }
                    for (int i = 0; i < vs.Length; i++)
                    {
                        if (!Sleeve(uv[i]) || maxD <= 0) continue;
                        // (user 2026-12-11: "the arms don't look right now" - pulling to a fixed fraction sank the hem inside
                        // the arm.) Fit the sleeve onto the arm's surface at the hem, easing back to the shirt at the shoulder.
                        float t = Mathf.Clamp(near[i] / maxD, 0, 1); t *= t;
                        var dv = vs[i] - anchor[i]; float d = dv.Length();
                        if (d < 1e-5f) continue;
                        float fit = Mathf.Min(d, armR[i] * 1.04f);
                        vs[i] = anchor[i] + dv / d * Mathf.Lerp(fit, d, t); moved++;
                    }
                    // the shirt's hem flares out over the waistband: pull its bottom rows onto the trousers
                    bool Hem(Vector2 t) { float x = t.X * 1024, y = t.Y * 1024; return x > 70 && x < 350 && ((y > 300 && y < 360) || (y > 640 && y < 720)); }
                    bool Pants(Vector2 t) { float x = t.X * 1024, y = t.Y * 1024; return x > 420 && x < 1010 && y < 120; }
                    var pants = new List<Vector3>();
                    for (int i = 0; i < vs.Length; i++) if (Pants(uv[i])) pants.Add(vs[i]);
                    if (pants.Count > 0)
                        for (int i = 0; i < vs.Length; i++)
                        {
                            if (!Hem(uv[i])) continue;
                            float bd = float.MaxValue; Vector3 ba = default;
                            foreach (var p in pants) { float dd = p.DistanceSquaredTo(vs[i]); if (dd < bd) { bd = dd; ba = p; } }
                            vs[i] = vs[i].Lerp(ba, 0.65f); moved++;
                        }
                    // a body, not a boxy shirt: draw the torso in toward its middle at the waist, less toward the chest
                    bool Body(Vector2 t) { float x = t.X * 1024, y = t.Y * 1024; return y < 720 && x >= 82 && x <= 338; }
                    var bodyIdx = Enumerable.Range(0, vs.Length).Where(i => Body(uv[i]) && !Hem(uv[i])).ToList();
                    if (bodyIdx.Count > 0)
                    {
                        float y0 = bodyIdx.Min(i => vs[i].Y), y1 = bodyIdx.Max(i => vs[i].Y);
                        var mid = Vector3.Zero; foreach (var i in bodyIdx) mid += vs[i]; mid /= bodyIdx.Count;
                        foreach (var i in bodyIdx)
                        {
                            float h = (vs[i].Y - y0) / Mathf.Max(y1 - y0, 1e-4f);
                            float k = Mathf.Lerp(0.88f, 1f, Mathf.Clamp(h * 1.6f, 0, 1));
                            vs[i] = new Vector3(mid.X + (vs[i].X - mid.X) * k, vs[i].Y, mid.Z + (vs[i].Z - mid.Z) * Mathf.Lerp(0.9f, 1f, Mathf.Clamp(h * 1.6f, 0, 1)));
                        }
                    }
                    arr[(int)Mesh.ArrayType.Vertex] = vs;
                }
                copy.AddArrays(am.SurfaceGetPrimitiveType(si), arr);
                if (mat != null) copy.SurfaceSetMaterial(si, mat);
            }
            var overrides = Enumerable.Range(0, am.GetSurfaceCount()).Select(mi.GetSurfaceOverrideMaterial).ToArray();
            mi.Mesh = copy;
            for (int i = 0; i < overrides.Length; i++) if (overrides[i] != null) mi.SetSurfaceOverrideMaterial(i, overrides[i]);
            if (ScpcbD.Core.CmdArgs.All.Contains("--annexlog")) GD.Print($"[021] sleeves tapered: {moved} vertices on {mi.Name}");
        }
    }

    bool Alive => GodotObject.IsInstanceValid(_d139) && !_d139.IsDead;
    bool PlayerBleeding => Player.Injuries > 1f || Player.Bloodloss > 0;

    // ---------------------------------------------------------------- catching it

    void Touch()
    {
        if (!_dragonInHim)
        {
            Say(Alive ? "D-139 flinches away from you. His chest is bare skin now." : "Just a cold body. The tattoo is gone.", 4);
            return;
        }
        if (_host) { Say("The dragon under your skin goes still, as if it's watching the one on his chest.", 4); return; }
        if (!PlayerBleeding)
        {
            if (Alive) { Say("D-139 snarls and lashes out at you.", 3); StartAttack(); }
            else Say("The body is cold. The tattoo on its chest shifts, very slowly, toward your hand. It wants an open wound.", 6);
            return;
        }
        Catch(Alive ? "You press your bleeding arm against the raw scratches on his chest." : "You press your wound against the torn skin of his chest.");
    }

    void Catch(string how)
    {
        _dragonInHim = false;
        if (GodotObject.IsInstanceValid(_d139)) _d139.Reskin("d139_bare.jpg");
        _host = true;
        _lastInj = Player.Injuries;
        _flinchT = 70 * Rnd(40, 70);
        Sfx.Play2D(Root, "SFX\\Character\\D9341\\Damage3.ogg", 0.8f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Say(how + " Something hot slides into the wound and under your skin, coiling round your ribs. Then the pain fades, and you feel strong.", 8);
        if (Alive) Say("D-139 sags, gasping: \"...It's gone. It's GONE. Oh god, thank you. I'm sorry.\"", 6);
        if (Alive) { _attacking = false; _d139.Role = HumanRole.None; }
    }

    void StartAttack()
    {
        if (!Alive || _attacking) return;
        _attacking = true;
        _d139.Crouching = false;
        _d139.State = 0;
        _d139.Role = HumanRole.ClassD;
        _d139.AttackPlayer(berserk: true);
    }

    public override string[] PerPlayer => new[] { "_host", "_lastInj", "_shrugSaid" };
    public override void PlayerTick(float ft) => Host(ft);   // being its host: each player's own

    public override void Tick(float ft)
    {
        if (_dragonInHim && GodotObject.IsInstanceValid(_d139) && (_frameT -= ft) <= 0)
        {
            _frameT = 70 * 1.4f;
            if (_d139.GlobalPosition.DistanceTo(Player.GlobalPosition) < 14) _d139.Reskin($"d139_{(_frame = (_frame + 1) % 8):00}.jpg");
        }
        if (!Alive) return;
        // nobody animates a module's people for it: hunched in pain (or, rid of it, just standing)
        if (!_attacking)
        {
            _d139.Crouching = _dragonInHim;
            _d139.State = 8; // CB's "scripted" state: UpdateD leaves the frame alone
            if (_dragonInHim) _d139.Animate(366, 381, 0.3f * ft, false); else _d139.Animate(210, 235, 0.1f * ft);
        }
        float d = Player.GlobalPosition.DistanceTo(_d139.GlobalPosition);
        // in pain: groans, and lashes out at whoever comes close (a host after the dragon's gone is just tired)
        if ((_groanT -= ft) <= 0 && d < 8 && _dragonInHim)
        {
            _groanT = 70 * Rnd(7, 13);
            Sfx.Play3D(_d139, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 6, 0.6f);
            if (PlayerInside && PlayerLocal.Z > Obs) Say(Rand(0, 2) switch
            {
                0 => "D-139: \"Get OUT. Get away from me!\"",
                1 => "D-139, clawing at his chest: \"It's moving again... it never stops moving...\"",
                _ => "D-139: \"Don't come near me. I'll kill you. I swear I'll kill you.\"",
            }, 4);
        }
        if (_dragonInHim && !_attacking && d < 1.8f) StartAttack();
        if (_attacking)
        {
            // trading blows while you both bleed: it can jump across
            if (!_host && _dragonInHim && Player.Injuries > _lastInjSeen + 0.05f && d < 2f && PlayerBleeding && _d139.Health < 100 && Rand(1, 3) == 1)
                Catch("His fist opens your wound against his own torn chest.");
            if (d > 5f || !_dragonInHim) { _attacking = false; _d139.Role = HumanRole.None; }
        }
        _lastInjSeen = Player.Injuries;
    }
    float _lastInjSeen;

    // ---------------------------------------------------------------- the host

    void Host(float ft)
    {
        var p = Player;
        if (!_host) { p.IgnoreInjurySlow = false; return; }
        // buffs: the dragon carries the pain
        p.StaminaEffect = Mathf.Min(p.StaminaEffect, 0.3f);
        p.StaminaEffectTimer = Mathf.Max(p.StaminaEffectTimer, 2);
        p.IgnoreInjurySlow = true;
        float hit = p.Injuries - _lastInj;
        if (hit > 0 && hit <= 0.55f)
        {
            p.Injuries = _lastInj + hit * 0.2f; // light hits shrugged off
            if ((_shrugSaid -= 1) <= 0) { _shrugSaid = 4; Say("You barely feel it. Something under your skin takes the blow.", 3); }
        }
        _lastInj = p.Injuries;
        // costs: the flinches, the slow despair
        if ((_flinchT -= ft) <= 0)
        {
            _flinchT = 70 * Rnd(50, 110);
            p.CameraShake = Mathf.Max(p.CameraShake, 5);
            AnnexEffects.Slow(0.25f, 70 * 1.5f);
            Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 0.7f);
            Say(Rand(0, 2) switch
            {
                0 => "A searing pain rips across your chest. Something is moving under the skin.",
                1 => "You double over. It feels like claws, from the inside.",
                _ => "The dragon turns over in you. You can't breathe for a moment.",
            }, 4);
        }
        p.RestoreSanity = false;
        p.Sanity = Mathf.Max(-850, p.Sanity - 0.04f * ft);
        if (p.Sanity < -700)
        {
            if (_stall > 0) { _stall -= ft; AnnexEffects.SpeedThisTick(0.05f); }
            else if ((_stallT -= ft) <= 0)
            {
                _stallT = 70 * Rnd(30, 60);
                _stall = 70 * Rnd(2.5f, 4f);
                Say(Rand(0, 2) switch
                {
                    0 => "You stop walking. What's the point. What's the point of any of it.",
                    1 => "You just... stand there. You can't think of a reason to take another step.",
                    _ => "Your legs won't go on. Nothing out there is worth it.",
                }, 4);
            }
        }
    }

    /// <summary>Touching another bleeding person passes the dragon on.</summary>
    public override bool OnInput(InputEvent e)
    {
        if (!_host || e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || Inv.InvOpen) return false;
        if (!PlayerBleeding) return false;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || h.Health >= 95) continue;
            var chest = h.GlobalPosition + Vector3.Up * 0.75f;
            if (chest.DistanceTo(Player.Camera.GlobalPosition) > 1.9f) continue;
            if ((chest - Player.Camera.GlobalPosition).Normalized().Dot(-Player.Camera.GlobalBasis.Z) < 0.9f) continue;
            PassOn(h);
            return true;
        }
        return false;
    }

    void PassOn(NpcHuman h)
    {
        _host = false;
        Player.IgnoreInjurySlow = false;
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Sfx.Play3D(h, "SFX\\Character\\D9341\\Damage5.ogg", 6, 0.8f);
        Say($"You grab {h.DisplayName} and press your wound to theirs. The dragon pours out of you into them. {h.DisplayName} screams. You feel weak, sore, and yourself again.", 7);
        h.Fear = 100;
        if (h == _d139) { _dragonInHim = true; _d139.Reskin("d139_00.jpg"); }
    }

    void Cure()
    {
        if (!_host) return;
        _host = false;
        Player.IgnoreInjurySlow = false;
        Say("The thing under your skin writhes, then goes still, then fades. The dragon is gone.", 5);
    }

    void DrawDragon(InventoryUi ui, Vector2 screen)
    {
        if (!_host || _icon == null) return;
        float t = Time.GetTicksMsec() / 1000f;
        var size = _icon.GetSize() * (screen.Y / 1024f) * 0.45f;
        float span = screen.X + size.X * 2;
        float x = (t * 55f) % span - size.X;
        float y = screen.Y * 0.84f + Mathf.Sin(t * 1.3f) * screen.Y * 0.03f;
        ui.DrawSetTransform(new Vector2(x, y), Mathf.Cos(t * 1.3f) * 0.12f, Vector2.One);
        ui.DrawTextureRect(_icon, new Rect2(-size / 2, size), false, new Color(1, 1, 1, 0.85f));
        ui.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    /// <summary>SCP-030's tincture: the next pain flinch is a long way off.</summary>
    public void Ease() => _flinchT = Mathf.Max(_flinchT, 70 * 300);

    public override string[] Afflictions => new[] { "_host" };   // kept by a save
    public override void AfflictionsRestored()
    {
        if (!_host) return;
        _dragonInHim = false;   // it's in you, not in him
        if (GodotObject.IsInstanceValid(_d139)) _d139.Reskin("d139_bare.jpg");
    }

    public override string Describe() => $"{(Alive ? "D-139 alive" : "D-139 dead")} dragon {(_dragonInHim ? "in him" : _host ? "in YOU" : "passed on")} inj {Player.Injuries:0.00} san {Player.Sanity:0}{(_attacking ? " ATTACKING" : "")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "host": Player.Injuries = 1.5f; Catch("Test:"); break;
            case "bottom": Player.Injuries = 1.5f; Catch("Test:"); Player.Sanity = -800; _stallT = 70 * 2; break;
            case "flinch": Player.Injuries = 1.5f; Catch("Test:"); _flinchT = 70 * 2; break;
            case "attack": StartAttack(); break;
            case "kill": if (Alive) _d139.Die(); break;
        }
    }

    // ---------------------------------------------------------------- documents

    const string DocText = @"Item #: SCP-021

Object Class: Safe

Special Containment Procedures: SCP-021 is an obligate parasite of the human body; containing it is no more difficult than containing an adult human. It is currently hosted by D-139 in detention cell 217-A. Only Class-D personnel are eligible to host SCP-021. A surviving host is exempted from the monthly termination of Class-D personnel.

Description: SCP-021 appears as a tattoo of an eastern dragon, approximately 30 cm long, on the skin of its host. It moves across the host's body at up to 6 cm per minute. SCP-021 is transmitted when an open wound on a new host comes into contact with skin bearing SCP-021, or with an open wound on the current host.

While hosting SCP-021, subjects show greatly increased endurance and resistance to pain and injury, and greatly decreased fatigue. Hosts also report constant pain where the tattoo is located, and progressive depression; several former hosts have attempted suicide.

SCP-021 does not survive the death of its host for long. Recovered from a corpse within hours, it can be transmitted as normal.";

    const string MedNote = @"MEDICAL NOTE - CELL 217-A

D-139 has scratched his chest raw again. Dressings changed; he tore them off within the hour.

Staff: NO ONE enters 217-A with an open wound. Not a cut, not a graze. Gloves and sleeves at all times. If he draws blood, report to medical BEFORE you touch anything else.

He says the dragon ""never stops moving"". Mood very low. Remove anything sharp from the cell.

He asked again whether anyone would take it from him. Request denied.";
}
