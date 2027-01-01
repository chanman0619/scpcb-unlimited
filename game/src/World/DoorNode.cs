using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// A CB door (CreateDoor in Main.bb): frame, two sliding halves and two buttons, built from the
/// original meshes. <see cref="_PhysicsProcess"/> ports UpdateDoors (sine-eased slide at 70
/// ticks/s, open timer, remote auto-close, pushing the player out of a closing doorway) and
/// <see cref="Use"/> ports UseDoor. Keycard/scanner checks wait on the inventory; keypads on
/// the keypad screen.
/// </summary>
public partial class DoorNode : Node3D
{
    /// <summary>Players the doors push and auto-close for (one now; several in multiplayer).</summary>
    public static readonly List<PlayerController> Players = new();
    /// <summary>CB's RemoteDoorOn (remote door control lever in the electrical room).</summary>
    public static bool RemoteDoorOn
    {
        get => _remoteDoorOn;
        // an open auto-close door sleeps while the remote control is off: wake them all when it comes back on
        set { if (value && !_remoteDoorOn) foreach (var d in Awake) if (IsInstanceValid(d)) d.Wake(); _remoteDoorOn = value; }
    }
    static bool _remoteDoorOn = true;
    static readonly HashSet<DoorNode> Awake = new();   // every door (woken by the remote-door lever)

    public DoorInstance Data = null!;
    // a door at rest (shut, or open with no timer to run) doesn't tick: 800 doors at 70 Hz were most of the per-tick
    // calls into scripts that did nothing (2026-12-17 perf pass). Anything that changes its state wakes it.
    /// <summary>A dead end's door (key 6, no buttons) is scenery: there is nothing behind it, not even a floor. SCPs that force doors opened
    /// them, and people then walked out into the void for ever (user's save 2026-12-28). It never opens, whoever tries.</summary>
    public bool Dummy => Data is { KeyCard: 6, Kind: 1 } && Data.Room?.Template.Name == "endroom";
    public bool Open { get => _open; set { if (Glued) value = false; else if (Stuck) value = true; if (Gone && Data.Kind != 3) value = true; if (value && Dummy) value = false; if (_open != value) { _open = value; Wake(); } } }
    bool _open;
    /// <summary>Wrecked and stuck open (melted, eaten, torn: SCP-058, 060, 068, 075, 088): nothing shuts it again. It was only left open and locked, and
    /// an event room shut it again once nobody was near, or the other half of an airlock did: locked for good (user 2027-01-01).</summary>
    public bool Stuck;
    public void Wreck() { Stuck = true; AutoClose = false; Timer = 0; TimerState = 0; Open = true; Locked = true; }
    /// <summary>0 closed .. 180 open.</summary>
    public float OpenState { get => _openState; set { if (_openState != value) { _openState = value; Wake(); } } }
    float _openState;
    public void Wake() { if (!IsPhysicsProcessing()) SetPhysicsProcess(true); }
    /// <summary>Where it is: remembered till it moves (Core/KeptPos.cs).</summary>
    public new Vector3 GlobalPosition { get => _kept.Has(this, out var v) ? v : _kept.Keep(this, base.GlobalPosition); set { base.GlobalPosition = value; _kept.Forget(); } }
    ScpcbD.Core.KeptPos _kept;
    public override void _Ready() => SetNotifyTransform(true);   // (a door hung on something that moves)
    public override void _Notification(int what) => _kept.Note(this, what);
    public override void _EnterTree() => Awake.Add(this);
    public override void _ExitTree() => Awake.Remove(this);
    public int FastOpen;
    /// <summary>Sealed with SCP-170: nothing opens it again (user 2026-12-28), whoever asks and however.</summary>
    public bool Glued;
    /// <summary>The cracks to be seen on one side of it (f: +1 or -1, along its z), and how far out the leaf's face is there: down both edges of a leaf that
    /// covers the whole doorway, down the middle where two halves meet.</summary>
    public (float[] at, float z) Cracks(int f)
    {
        float z = 0, a = 0, b = 0; var inv = GlobalTransform.AffineInverse(); foreach (var body in new[] { _body1, _body2 })
        {
            if (body == null) continue; float bz = -9, ba = 9, bb = -9; foreach (var n in body.FindChildren("*", "MeshInstance3D", true, false)) { var mi = (MeshInstance3D)n; if (mi.Mesh == null) continue; var box = inv * mi.GlobalTransform * mi.GetAabb(); bz = Mathf.Max(bz, f > 0 ? box.End.Z : -box.Position.Z); ba = Mathf.Min(ba, box.Position.X); bb = Mathf.Max(bb, box.End.X); }
            if (bz > z + 0.004f) { z = bz; a = ba; b = bb; }
        }
        return z == 0 ? (new[] { 0f }, 0.085f) : a < -0.3f && b > 0.3f ? (new[] { a, b }, z) : (new[] { 0f }, z);
    }
    public bool Locked;
    public bool AutoClose { get => _autoClose; set { if (_autoClose != value) { _autoClose = value; Wake(); } } }
    bool _autoClose;
    /// <summary>Destroyed (SCP-063's brush, SCP-068, SCP-115, SCP-123): the leaves and what they collide with are gone for good,
    /// and it counts as open whatever its room's event says - Gate A's kept shutting its big door, so a brushed one came back
    /// as an invisible wall (user 2026-12-25). An elevator's door keeps opening and shutting in name: the lift waits for it.</summary>
    public bool Gone { get; private set; }
    public void Dissolve()
    {
        if (Gone || Dummy) return;
        Gone = true; AutoClose = false; Timer = 0; TimerState = 0;
        foreach (var body in new[] { _body1, _body2 }) if (body != null) { body.Visible = false; body.CollisionLayer = 0; }
        if (Data.Kind == 3) return;
        Locked = true; Open = true; OpenState = 180;
    }

    /// <summary>Re-dresses both leaves (every mesh under them) in one material: an annex vault plate, etc.</summary>
    public void SetLeafMaterial(Material m)
    {
        foreach (var body in new[] { _body1, _body2 })
            if (body != null)
                foreach (var mi in body.FindChildren("*", "MeshInstance3D", true, false))
                    ((MeshInstance3D)mi).MaterialOverride = m;
    }

    /// <summary>The leaves rise up into the wall over the doorway (a shutter) instead of sliding aside.</summary>
    /// <summary>Up/down leaves. Set after the door is built: a door built open had its leaves slid aside already, so they're
    /// put back and raised instead (user 2026-12-17: 091's booth door "starts open and causes issues").</summary>
    public bool Vertical
    {
        get => _vertical;
        set
        {
            if (_vertical == value) return;
            _vertical = value;
            if (_body1 == null || !Open) return;
            PlaceClosed(); OpenState = 0;
            while (Open && OpenState < 180) Step(1f);
        }
    }
    bool _vertical;
    /// <summary>How far a vertical door's leaves rise for the sideways travel they'd have had (2.7 m for a normal door).</summary>
    public float VerticalLift = 3.6f;
    /// <summary>IsElevatorDoor (set by UpdateElevators): 1 can be called, 2 moving, 3 already here.</summary>
    public int IsElevatorDoor;
    /// <summary>PlayerRoom is a room2elevator (CB checks PlayerRoom, not the door's room).</summary>
    public static bool PlayerInRoom2Elevator;
    /// <summary>Ticks a door stays open before closing itself (0 = never); timerstate counts it down.</summary>
    public float Timer;
    public float TimerState { get => _timerState; set { if (_timerState != value) { _timerState = value; Wake(); } } }
    float _timerState;
    public DoorNode? LinkedDoor;
    /// <summary>A linked pair that starts alike (the lockroom: both shut) opens and shuts together, as CB's
    /// toggle of the partner does; a pair that starts one open, one shut (checkpoints) is an airlock and
    /// stays interlocked. The lockroom used to be treated as an airlock, so it only ever opened one side
    /// (user report 2026-12-09: locked in, the NPC "does not open both doors").</summary>
    public bool LinkedInStep;

    /// <summary>Button models (CB d\buttons) and the pick shapes used to aim at them.</summary>
    public readonly Node3D?[] Buttons = new Node3D?[2];
    public readonly CollisionShape3D?[] ButtonPicks = new CollisionShape3D?[2];

    /// <summary>Collision layer of button pick shapes (the player doesn't collide with it).</summary>
    public const uint ButtonLayer = 2;
    /// <summary>Door leaves: their own layer so InitWayPoints-style rays can ignore them.</summary>
    public const uint DoorLayer = 16;
    /// <summary>Solid to the player only: props in a gap NPCs' collision spheres (0.64 m across a
    /// Class-D) are too big for but their bodies fit through (room2gw's jammed door).</summary>
    public const uint PlayerOnlyLayer = 32;

    Node3D _obj = null!;
    Node3D? _obj2;
    AnimatableBody3D? _body1, _body2;

    const float RS = RMesh.RoomScale;
    static float K => Units.BlitzToMeters;

    public static DoorNode Create(DoorInstance d)
    {
        var node = new DoorNode { Data = d, Name = $"Door{d.Index}" };
        node.Build();
        if (d.Vertical) node.Vertical = true;   // the map asked for a shutter (a tram hub's heavy door by the power room)
        return node;
    }

    void Build()
    {
        var d = Data;
        Position = Units.FromBlitz(d.X, d.Y, d.Z);
        Rotation = new Vector3(0, Mathf.DegToRad(d.Angle), 0);
        Open = d.Open;
        AutoClose = d.AutoClose;
        Locked = d.Locked;
        Timer = d.Timer;

        float k = K;
        Node3D? frame;
        var __dm = ScpcbD.Core.LoadProf.T("Door.Models");
        switch (d.Model)
        {
            case 1: // big containment door
                _obj = Load("GFX\\map\\ContDoorLeft.x", 55 * RS * k);
                _obj2 = Load("GFX\\map\\ContDoorRight.x", 55 * RS * k);
                frame = Load("GFX\\map\\doorcoll.x", RS * k, visible: false);
                break;
            case 2: // heavy door
                _obj = Load("GFX\\map\\heavydoor1.x", RS * k);
                _obj2 = Load("GFX\\map\\heavydoor2.x", RS * k);
                frame = Load("GFX\\map\\doorframe.x", RS * k);
                break;
            case 3: // elevator door
                _obj = Load("GFX\\map\\elevatordoor.b3d", RS * k);
                _obj2 = Load("GFX\\map\\elevatordoor.b3d", RS * k);
                frame = Load("GFX\\map\\doorframe.x", RS * k);
                break;
            default:
                {
                    // ScaleEntity(obj, 204*RS/MeshWidth, 312*RS/MeshHeight, 16*RS/MeshDepth)
                    var path = GamePaths.Resolve("GFX\\map\\door01.x");
                    _obj = ModelBuilder.InstantiateMerged(path) ?? new Node3D();
                    var size = MeshAabb(_obj).Size;
                    var sc = new Vector3(204 * RS / size.X, 312 * RS / size.Y, 16 * RS / size.Z) * k;
                    _obj.Scale = sc;
                    if (d.HasObj2)
                    {
                        _obj2 = ModelBuilder.InstantiateMerged(path) ?? new Node3D();
                        _obj2.Scale = sc;
                    }
                    frame = Load("GFX\\map\\doorframe.x", RS * k);
                    break;
                }
        }
        if (frame != null) { frame.Scale *= new Vector3(1, 0.9992f, 1); /* 2 mm under the opening it stands in, not on its plane */ frame.Name = "Frame"; AddChild(frame); }
        if (!d.HasObj2) { _obj2?.Free(); _obj2 = null; }

        __dm.Dispose(); var __db = ScpcbD.Core.LoadProf.T("Door.Bodies");
        // Halves: obj at the door position, obj2 turned 180 degrees (same angle for big doors).
        _body1 = WrapInBody(_obj, "Half1");
        if (_obj2 != null)
        {
            _body2 = WrapInBody(_obj2, "Half2");
            if (d.Model != 1) _body2.Rotation = new Vector3(0, Mathf.Pi, 0);
        }

        __db.Dispose(); var __dbt = ScpcbD.Core.LoadProf.T("Door.Buttons");
        // Buttons (scale 0.03) at the world positions/yaws CreateDoor and FillRoom gave them.
        var inv = new Basis(Vector3.Up, -Rotation.Y);
        string button = d.Code != "" ? "ButtonCode.x" : d.KeyCard > 0 ? "ButtonKeycard.x" : d.KeyCard < 0 ? "ButtonScanner.x" : "Button.x";
        for (int i = 0; i < 2; i++)
        {
            if (!d.HasButton[i]) continue;
            var b = Load("GFX\\map\\" + button, 0.03f * k);
            if (b == null) continue;
            b.Name = $"Button{i}";
            var bp = d.ButtonPos[i];
            b.Position = inv * (Units.FromBlitz(bp.X, bp.Y, bp.Z) - Position);
            b.Rotation = new Vector3(0, Mathf.DegToRad(d.ButtonYaw[i] - d.Angle), 0);
            AddChild(b);
            Buttons[i] = b;
            ButtonPicks[i] = AddPickShape(b);
        }

        __dbt.Dispose(); using var __do = ScpcbD.Core.LoadProf.T("Door.Place");
        // CB starts open doors at the frame and animates them open; skip straight to the end.
        if (Open) { while (OpenState < 180) Step(1f); }
        else PlaceClosed();
    }

    /// <summary>EntityPickMode(button, 2): a box around the button mesh on its own layer, so
    /// the camera ray can tell it was the first thing hit.</summary>
    static CollisionShape3D AddPickShape(Node3D button)
    {
        var box = MeshAabb(button);
        var body = new StaticBody3D { Name = "Pick", CollisionLayer = ButtonLayer, CollisionMask = 0 };
        var shape = new CollisionShape3D { Shape = new BoxShape3D { Size = box.Size }, Position = box.GetCenter() };
        body.AddChild(shape);
        button.AddChild(body);
        return shape;
    }

    static readonly Dictionary<string, ConcavePolygonShape3D?> ShapeCache = new();

    AnimatableBody3D WrapInBody(Node3D model, string name)
    {
        var body = new AnimatableBody3D { Name = name, SyncToPhysics = false, CollisionLayer = DoorLayer, CollisionMask = 0 };
        // the same model at the same transform gives the same faces: one shape shared by every such half
        // (building it per door was most of the ~3.7 ms each door took to load)
        var key = new System.Text.StringBuilder(model.Transform.ToString());
        void Meshes(Node n) { if (n is MeshInstance3D mi && mi.Mesh != null) key.Append('|').Append(mi.Mesh.GetInstanceId()).Append(mi.Transform); foreach (var c in n.GetChildren()) Meshes(c); }
        Meshes(model);
        if (!ShapeCache.TryGetValue(key.ToString(), out var shape))
        {
            var faces = new List<Vector3>();
            ModelBuilder.AppendCollisionFaces(model, model.Transform, faces);
            if (faces.Count > 0) { shape = new ConcavePolygonShape3D { BackfaceCollision = true }; shape.SetFaces(faces.ToArray()); }
            ShapeCache[key.ToString()] = shape;
        }
        if (shape != null) body.AddChild(new CollisionShape3D { Shape = shape });
        body.AddChild(model);
        AddChild(body);
        return body;
    }

    static Node3D? Load(string cbPath, float scale, bool visible = true)
    {
        var n = ModelBuilder.InstantiateMerged(GamePaths.Resolve(cbPath));
        if (n == null) return null;
        n.Scale = Vector3.One * scale;
        n.Visible = visible;
        return n;
    }

    /// <summary>Bounds of all meshes under <paramref name="n"/>, in n's own (unscaled) space.</summary>
    static Aabb MeshAabb(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box : new Aabb(-Vector3.One / 2, Vector3.One);
    }

    public bool Moving => OpenState > 0 && OpenState < 180;
    /// <summary>Extra ticks for a door on the move (SCP-150's arm helps it along). The leaves have to go with the timer:
    /// OpenState set on its own leaves them short of their pockets.</summary>
    public void Hurry(float ticks) { if (Moving && _body1 != null) Step(ticks); }
    /// <summary>How far the first leaf has slid from shut (metres; the door checks).</summary>
    public float Travel => _body1?.Position.Length() ?? 0;

    /// <summary>do\open = False : do\openstate = 0 (slammed shut instantly).</summary>
    /// <summary>Open fully at once (the start room's big door).</summary>
    public void SnapOpen() { if (Glued) return; Open = true; while (Open && OpenState < 180) Step(1f); }

    /// <summary>A plain button door anybody with a hand can work: no lock, card, code or lift. The rule for SCP-049 and everything else
    /// on two legs that hunts (user 2027-01-01).</summary>
    public bool ByButton => !Locked && !Gone && Data.KeyCard == 0 && Data.Code == "" && IsElevatorDoor == 0 && (Data.HasButton[0] || Data.HasButton[1]);

    public void SnapClosed() { Open = false; OpenState = 0; PlaceClosed(); }

    // ---------------------------------------------------------------- UseDoor

    /// <summary>UseDoor(d, showmsg, playsfx). <paramref name="inv"/> supplies SelectedItem (a
    /// keycard or severed hand); CB clears the selection whenever a card or hand is tried.</summary>
    /// <summary>Gets first say on a player's use (an annex door with a lock of its own, e.g. SCP-087's release key);
    /// true when it handled the use.</summary>
    public System.Func<Inventory?, bool>? UseHook;

    public void Use(Inventory? inv = null, bool showMsg = true, bool playSfx = true)
    {
        if (Gone && Data.Kind != 3) { if (inv != null && showMsg) Messages.Show("You pushed the button but nothing happened.", 70 * 5); return; }
        if (inv != null && UseHook?.Invoke(inv) == true) return;
        if (inv != null && ScpcbD.Player.PlayerGate.Stop("door", () => Use(inv, showMsg, playSfx))) return;   // SCP-078
        if (Data.KeyCard > 0)
        {
            int level = inv?.SelectedKeyLevel() ?? 0;
            bool zeroCard = level == 0 && (inv?.SelectedItem?.Data.TempName == "key0" || inv?.SelectedItem?.Data.TempName == "smartwallet"); // a card, just too low
            if (level <= 0 && !zeroCard)
            {
                if (showMsg && (!Messages.Text.Contains("The keycard") && !Messages.Text.Contains("A keycard with") || Messages.Timer < 70 * 3))
                    Messages.Show("A keycard is required to operate this door.", 70 * 7);
                return;
            }
            var card = inv!.SelectedItem;
            inv.SelectedItem = null;
            if (level >= Data.KeyCard)
            {
                if (showMsg)
                {
                    if (Locked)
                    {
                        Sfx.Play2D(this, "SFX\\Interact\\KeyCardUse2.ogg");
                        Messages.Show("The keycard was inserted into the slot but nothing happened.", 70 * 7);
                        return;
                    }
                    Sfx.Play2D(this, "SFX\\Interact\\KeyCardUse1.ogg");
                    Messages.Show("The keycard was inserted into the slot.", 70 * 7);
                }
                if (!Locked) ScpcbD.Annex.Scp117.Worked(inv.Player, card);
            }
            else
            {
                if (showMsg)
                {
                    Sfx.Play2D(this, "SFX\\Interact\\KeyCardUse2.ogg");
                    Messages.Show(Locked ? "The keycard was inserted into the slot but nothing happened."
                                         : Data.KeyCard >= 6 ? "This door only accepts an Omni keycard." : $"A keycard with security clearance {Data.KeyCard} or higher is required to operate this door.", 70 * 7);
                }
                return;
            }
        }
        else if (Data.KeyCard < 0)
        {
            var hand = inv?.SelectedItem; string held = hand?.Data.TempName ?? "";
            bool ok = (held == "hand" && Data.KeyCard == -1) || (held == "hand2" && Data.KeyCard == -2);
            if (inv != null) inv.SelectedItem = null;
            // SCP-005 opens any lock, a palm scanner too (user 2026-12-14: SCP-682's chamber)
            if (held == "scp005")
            {
                Sfx.Play2D(this, "SFX\\Interact\\ScannerUse1.ogg");
                if (Locked) { if (showMsg) Messages.Show("The key slides into a slot under the scanner, but the door is sealed tight.", 70 * 6); return; }
                if (showMsg) Messages.Show("You hold the key to the scanner and find a keyhole beneath the glass. The scanner reads: \"Access granted.\"", 70 * 8);
            }
            else if (ok)
            {
                Sfx.Play2D(this, "SFX\\Interact\\ScannerUse1.ogg");
                if (!Messages.Text.Contains("You placed your") || Messages.Timer < 70 * 3)
                    Messages.Show("You place the palm of the hand onto the scanner. The scanner reads: \"DNA verified. Access granted.\"", 70 * 10);
                else Messages.Show(Messages.Text, 70 * 10);
                ScpcbD.Annex.Scp117.Worked(inv?.Player, hand);
            }
            else
            {
                if (showMsg)
                {
                    Sfx.Play2D(this, "SFX\\Interact\\ScannerUse2.ogg");
                    Messages.Show("You placed your palm onto the scanner. The scanner reads: \"DNA does not match known sample. Access denied.\"", 70 * 10);
                }
                return;
            }
        }
        else if (Locked)
        {
            if (showMsg)
            {
                if (IsElevatorDoor <= 0)
                {
                    Sfx.Play2D(this, "SFX\\Interact\\Button2.ogg");
                    if (PlayerInRoom2Elevator) Messages.Show("The elevator appears to be broken.", 70 * 5);
                    else Messages.Show(Open ? "You pushed the button but nothing happened." : "The door appears to be locked.", 70 * 5);
                }
                else if (IsElevatorDoor == 1) Messages.Show("You called the elevator.", 70 * 5);
                else if (IsElevatorDoor == 3) Messages.Show("The elevator is already on this floor.", 70 * 5);
                else if (Messages.Text != "You called the elevator." && (Messages.Text == "You already called the elevator." || Messages.Timer < 70 * 3))
                    Messages.Show(Sfx.Rand(1, 10) switch
                    {
                        1 => "Stop spamming the button.",
                        2 => "Pressing it harder does not make the elevator come faster.",
                        3 => "If you continue pressing this button I will generate a Memory Access Violation.",
                        _ => "You already called the elevator.",
                    }, 70 * 7);
            }
            return;
        }

        Open = !Open;
        // CB toggles the partner; set it opposite instead, which is the same for a pair in step and
        // puts a pair back in step after a timer shut one side (a toggle then opened both)
        if (LinkedDoor != null)
        {
            bool was = LinkedDoor.Open;
            LinkedDoor.Open = LinkedInStep ? Open : !Open;
            if (LinkedInStep && was != LinkedDoor.Open && playSfx) LinkedDoor.PlayDoorSound(LinkedDoor.Open);
        }
        if (Open)
        {
            if (LinkedDoor != null) LinkedDoor.TimerState = LinkedDoor.Timer;
            TimerState = Timer;
        }
        if (playSfx) PlayDoorSound(Open);
    }

    /// <summary>
    /// An NPC opening the door (it has already checked it may). Does what pressing the button does,
    /// except the partner of a linked pair is shut outright rather than toggled, so a pair (lockroom,
    /// checkpoint) always keeps exactly one side open; and the door's close timer starts. NPCs used to
    /// set Open directly, which left both sides of an interlock open and put every later press out of
    /// step (user report 2026-12-09: "they break both door mechanisms").
    /// </summary>
    /// <summary>Physics frame an NPC last opened this door (for checkpoint turn-taking).</summary>
    public ulong NpcOpenedAt;
    /// <summary>On an interlocked pair, an NPC waits its turn: the far door was opened for someone
    /// less than 4 s ago, so they're still in the airlock. Without this, escapees on both sides
    /// pressed every frame, slamming each other's door (and playing two door sounds) 70 times a
    /// second - the 9 fps drops (seed 60rs9zc).</summary>
    public bool NpcMustWait => LinkedDoor is { Stuck: false } && !LinkedInStep && LinkedDoor.Open && Engine.GetPhysicsFrames() - LinkedDoor.NpcOpenedAt < 70 * 4;

    public void NpcOpen(bool playSfx = true)
    {
        if (Open || NpcMustWait) return;
        Open = true;
        NpcOpenedAt = Engine.GetPhysicsFrames();
        TimerState = Timer;
        if (LinkedDoor != null && LinkedInStep && !LinkedDoor.Open)
        { LinkedDoor.Open = true; LinkedDoor.NpcOpenedAt = NpcOpenedAt; LinkedDoor.TimerState = LinkedDoor.Timer; if (playSfx) LinkedDoor.PlayDoorSound(true); }
        else if (LinkedDoor is { Stuck: false } && !LinkedInStep && LinkedDoor.Open) { LinkedDoor.Open = false; LinkedDoor.TimerState = 0; LinkedDoor.PlayDoorSound(false); }
        if (playSfx) PlayDoorSound(true);
    }

    static readonly string[] OpenSfx = { "SFX\\Door\\DoorOpen", "SFX\\Door\\BigDoorOpen", "SFX\\Door\\Door2Open", "SFX\\Door\\ElevatorOpen" };
    static readonly string[] CloseSfx = { "SFX\\Door\\DoorClose", "SFX\\Door\\BigDoorClose", "SFX\\Door\\Door2Close", "SFX\\Door\\ElevatorClose" };

    /// <summary>Per-door sounds (CB paths, played together, loud and far), e.g. SCP-022's vault: heavy steel.</summary>
    public string[]? OpenSounds, CloseSounds;
    public float SoundRange = 10f;
    /// <summary>Raised whenever the door starts to open (by anyone).</summary>
    public event System.Action? Opening;

    void PlayDoorSound(bool open, int? dirOverride = null)
    {
        if (open) Opening?.Invoke();
        if ((open ? OpenSounds : CloseSounds) is { } custom)
        {
            foreach (var c in custom) Sfx.Play3D(_body1!, c, SoundRange, 1f);
            return;
        }
        int dir = Mathf.Clamp(dirOverride ?? Data.Kind, 0, 3);
        int n = dir == 1 ? Sfx.Rand(0, 1) : Sfx.Rand(0, 2);
        Sfx.Play3D(_body1!, (open ? OpenSfx : CloseSfx)[dir] + (n + 1) + ".ogg");
    }

    // ---------------------------------------------------------------- UpdateDoors

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.DoorNode");
        const float fps = 1f; // FPSfactor at 70 Hz
        if (Gone && Data.Kind != 3) { SetPhysicsProcess(false); return; }
        if (Open)
        {
            if (OpenState < 180) Step(fps);
            else
            {
                FastOpen = 0;
                if (TimerState > 0)
                {
                    TimerState = Mathf.Max(0, TimerState - fps);
                    if (TimerState + fps > 110 && TimerState <= 110) Sfx.Play3D(_body1!, "SFX\\Room\\LockroomSiren.ogg");
                    if (TimerState == 0) { Open = false; PlayDoorSound(false); }
                }
                if (AutoClose && RemoteDoorOn)
                {
                    foreach (var p in Players)
                    {
                        if (p.Camera.GlobalPosition.DistanceTo(_body1!.GlobalPosition) >= 2.1f * K) continue;
                        Sfx.Play2D(this, "SFX\\Horror\\Horror7.ogg"); // (unless wearing SCP-714)
                        Open = false; AutoClose = false;
                        PlayDoorSound(false, Mathf.Min(Data.Kind, 1));
                        break;
                    }
                }
            }
        }
        else if (OpenState > 0)
        {
            Step(fps);
            PushPlayersOut();
        }
        bool rest = Open ? OpenState >= 180 && TimerState <= 0 && !(AutoClose && RemoteDoorOn) : OpenState <= 0;
        if (rest) SetPhysicsProcess(false);
    }

    /// <summary>A closing door shoves anyone standing in the doorway (within 0.15 units of the
    /// door plane) out to the nearer side.</summary>
    void PushPlayersOut()
    {
        float halfWidth = 0.7f * (Data.Kind * 2 + 1);
        foreach (var p in Players)
        {
            if (p.Noclip) continue;
            var local = ToLocal(p.GlobalPosition) / K; // door space, Blitz units
            if (Mathf.Abs(local.Z) >= 0.15f || Mathf.Abs(local.X) >= halfWidth) continue;
            float side = local.Z >= 0 ? 1f : -1f;
            local.Z = Units.CurveValue(0.15f * side, local.Z, 5f);
            p.GlobalPosition = ToGlobal(local * K);
        }
    }

    /// <summary>Closed rest pose: halves at the frame; normal doors' two leaves sit 8 units out
    /// along their own z (back to back).</summary>
    /// <summary>room2storage's loop: take another door's open state and panel positions (CB copies
    /// open, openstate and PositionEntity's the halves).</summary>
    public void CopyPanelsFrom(DoorNode o)
    {
        Open = o.Open; OpenState = o.OpenState;
        if (_body1 != null && o._body1 != null) _body1.GlobalPosition = o._body1.GlobalPosition + (GlobalPosition - o.GlobalPosition);
        if (_body2 != null && o._body2 != null) _body2.GlobalPosition = o._body2.GlobalPosition + (GlobalPosition - o.GlobalPosition);
    }

    /// <summary>Closes without animating and parks both halves where another door's halves are.</summary>
    public void ParkPanelsAt(DoorNode o)
    {
        Open = false; OpenState = 0;
        if (_body1 != null && o._body1 != null) _body1.GlobalPosition = o._body1.GlobalPosition;
        if (_body2 != null && o._body2 != null) _body2.GlobalPosition = o._body2.GlobalPosition;
    }

    void PlaceClosed()
    {
        FastOpen = 0;
        _body1!.Position = Vector3.Zero;
        if (_body2 != null) _body2.Position = Vector3.Zero;
        if (_body2 != null && Data.Kind == 0 && Data.HasObj2)
        {
            MoveLocal(_body1, new Vector3(0, 0, 8 * RS));
            MoveLocal(_body2, new Vector3(0, 0, 8 * RS));
        }
    }

    /// <summary>One UpdateDoors tick. MoveEntity moves along the half's own (rotated) axes.</summary>
    void Step(float fps)
    {
        float m1 = 0, m2 = 0, s;
        if (Open)
        {
            switch (Data.Kind)
            {
                case 0: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen * 2 + 1) * fps / 80f; m2 = s * (FastOpen + 1) * fps / 80f; break;
                case 1: OpenState = Mathf.Min(180, OpenState + fps * 0.8f); s = Sin(); m1 = s * fps / 180f; m2 = -s * fps / 180f; break;
                case 2: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen + 1) * fps / 85f; m2 = s * (FastOpen * 2 + 1) * fps / 120f; break;
                case 4: OpenState = Mathf.Min(180, OpenState + fps * 1.4f); s = Sin(); m1 = s * fps / 114f; break; // SCP-914 booths: one leaf
                default: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen * 2 + 1) * fps / 162f; m2 = s * (FastOpen * 2 + 1) * fps / 162f; break;
            }
        }
        else
        {
            switch (Data.Kind)
            {
                case 0: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 80f; m2 = -s * (FastOpen + 1) * fps / 80f; break;
                case 1: OpenState = Mathf.Max(0, OpenState - fps * 0.8f); s = Sin(); m1 = -s * fps / 180f; m2 = s * fps / 180f; break;
                case 2: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 85f; m2 = -s * (FastOpen + 1) * fps / 120f; break;
                case 4: OpenState = Mathf.Min(180, OpenState - fps * 1.4f); s = Sin(); m1 = -s * fps / 114f; break; // CB uses Min here too
                default: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 162f; m2 = -s * (FastOpen + 1) * fps / 162f; break;
            }
        }
        if (Vertical)
        {
            // a shutter (annex, user 2026-12-11): both leaves rise into the wall over the doorway instead of
            // sliding aside, for doors with a window or wall fixture right beside them
            MoveLocal(_body1!, new Vector3(0, Mathf.Abs(m1) * Mathf.Sign(Open ? 1 : -1) * VerticalLift, 0));
            if (_body2 != null) MoveLocal(_body2, new Vector3(0, Mathf.Abs(m2) * Mathf.Sign(Open ? 1 : -1) * VerticalLift, 0));
        }
        else
        {
            MoveLocal(_body1!, new Vector3(m1, 0, 0));
            if (_body2 != null) MoveLocal(_body2, new Vector3(m2, 0, 0));
        }
        if (OpenState <= 0 && !Open) PlaceClosed();

        float Sin() => Mathf.Sin(Mathf.DegToRad(OpenState));
    }

    /// <summary>MoveEntity: a Blitz-space offset along the node's own axes (unscaled).</summary>
    static void MoveLocal(Node3D n, Vector3 blitz)
    {
        var b = n.Basis.Orthonormalized();
        n.Position += b * new Vector3(blitz.X, blitz.Y, -blitz.Z) * K;
    }
}
