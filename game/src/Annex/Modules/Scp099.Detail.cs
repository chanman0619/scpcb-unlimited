using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>SCP-099, second pass (user 2026-12-18): "model scp-099's room more. make the barrier in this room solid. model scp-099
/// more. create an effect where closing your eyes (holding the blink button) causes you to still see scp-099" - "put it on blink
/// as well when the screen goes dark" - "make the random scp-099 appearing eyes have a better model and besides blinking they can
/// also occasionally stare at the player when they walk by".
/// The painting is a painted canvas (tools/annex_assets/painting099.py) whose iris follows you; the barrier is a full-width brass
/// and glass rail you cannot pass; once it has its hooks in you (any paranoia) its negative burns through every dark moment of a
/// blink or shut eyes. Eyes on walls now blink while open, and some lie dormant where you have been and open to stare as you pass.</summary>
public sealed partial class Scp099
{
    Node3D? _paint;
    StaticBody3D? _barrier;
    CanvasLayer? _afterLayer;
    TextureRect? _after;
    float _afterT;

    sealed class WallEye { public Node3D N = null!; public Vector3 Normal; public float T, Life, Open, BlinkT, Shut; public bool Watcher, Staring, Armed = true; }
    readonly List<WallEye> _eyes = new();

    // ---------------------------------------------------------------- the barrier and the room

    void Barrier(float rz)
    {
        float hw = Width / 2, len = Width - 0.04f;
        var brass = AnnexMesh.Solid(new Color(0.72f, 0.56f, 0.26f), 0.35f, 0.6f);
        Kit.Box(new Vector3(0, 1.0f, rz), new Vector3(len, 0.05f, 0.05f), brass, 1f, false);   // top rail
        Kit.Box(new Vector3(0, 0.12f, rz), new Vector3(len, 0.04f, 0.04f), brass, 1f, false);  // foot rail
        for (int k = 0; k <= 6; k++)
        {
            float x = -hw + 0.06f + k * (Width - 0.12f) / 6;
            Kit.Cylinder(new Vector3(x, 0.5f, rz), 0.03f, 1.0f, brass, false);
            Kit.Cylinder(new Vector3(x, 1.04f, rz), 0.045f, 0.03f, brass, false);   // finial cap
        }
        // toughened glass between the rails, edge to edge
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.9f, 0.92f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Kit.Box(new Vector3(0, 0.56f, rz + 0.004f), new Vector3(len - 0.02f, 0.8f, 0.012f), glass, 1f, false);
        // the collider: wall to wall, well above head height - nobody leans over it
        var body = _barrier = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Width, 2.6f, 0.14f) }, Position = new Vector3(0, 1.3f, rz) });
        Root.AddChild(body);
        // a brass line let into the floor under it
        Kit.Box(new Vector3(0, 0.002f, rz), new Vector3(Width - 0.02f, 0.004f, 0.06f), brass, 1f, false);
    }

    void DressGallery(float hw, float rz)
    {
        const float Proud = 0.004f;
        var red = AnnexMesh.Solid(new Color(0.35f, 0.06f, 0.07f), 0.95f);
        var wood = AnnexMesh.Solid(new Color(0.25f, 0.15f, 0.08f), 0.7f);
        var brass = AnnexMesh.Solid(new Color(0.72f, 0.56f, 0.26f), 0.35f, 0.6f);
        // a red runner from the door to the barrier, a padded viewing bench on it
        Kit.Box(new Vector3(0, 0.002f, (WallT + rz) / 2), new Vector3(1.4f, 0.004f, rz - WallT - 0.3f), red, 1f, false);
        Kit.Box(new Vector3(0, 0.42f, 2.5f), new Vector3(1.6f, 0.1f, 0.45f), AnnexMesh.Solid(new Color(0.12f, 0.1f, 0.1f), 0.6f), 1f, true);
        foreach (float x in new[] { -0.7f, 0.7f }) Kit.Box(new Vector3(x, 0.185f, 2.5f), new Vector3(0.06f, 0.37f, 0.4f), wood, 1f, false);
        // the sign-in lectern at the barrier
        var lec = new Vector3(-2.4f, 0, rz - 0.55f);
        Kit.Box(lec + new Vector3(0, 0.55f, 0), new Vector3(0.12f, 1.1f, 0.12f), wood, 1f, false);
        Kit.Box(lec + new Vector3(0, 0.03f, 0), new Vector3(0.45f, 0.06f, 0.4f), wood, 1f, false);
        Kit.Box(lec + new Vector3(0, 1.12f, 0), new Vector3(0.55f, 0.04f, 0.42f), wood, 1f, true);
        Kit.Box(lec + new Vector3(0, 1.145f, 0.17f), new Vector3(0.55f, 0.01f, 0.03f), brass, 1f, false);   // the pen ledge
        Doc("Visitor Sign-In (Gallery 27)", SignIn, lec + new Vector3(-0.05f, 1.16f, -0.03f));
        // track lights on the ceiling, cans aimed at the case
        Kit.Box(new Vector3(0, H - 0.025f, rz + 2.6f), new Vector3(0.05f, 0.04f, 3.6f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.4f), 1f, false);
        foreach (float z in new[] { rz + 1.4f, rz + 2.6f, rz + 3.8f })
        {
            var can = AnnexMesh.Cyl(Root, new Vector3(0, H - 0.14f, z), 0.045f, 0.16f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.4f), null, 14);
            can.LookAt(W(PaintAt), Vector3.Up);
            can.RotateObjectLocal(Vector3.Right, Mathf.Pi / 2);   // the cylinder's axis (y) to the look direction
        }
        // two other confiscated works on the side walls, under dust sheets
        var sheet = AnnexMesh.Solid(new Color(0.78f, 0.76f, 0.7f), 1f);
        foreach (var (x, z, yaw) in new[] { (-hw + 0.05f + Proud, 6.6f, 90f), (hw - 0.05f - Proud, 6.2f, 270f) })
        {
            Kit.Box(new Vector3(x, 1.6f, z), new Vector3(0.06f, 0.9f, 1.1f), wood, 1f, false);
            Kit.Box(new Vector3(x + (x < 0 ? 0.02f : -0.02f), 1.45f, z), new Vector3(0.08f, 1.3f, 1.25f), sheet, 1f, false);
        }
        // the camera on the painting, a timer by the barrier, the climate cabinet in the back corner
        Model("camera093", new Vector3(-hw + 0.4f, 2.75f, Depth - 0.4f), 135);
        Model("clock093", new Vector3(hw - Proud, 2.05f, rz + 0.6f), 90);
        WallMount(Kit.Plate("VIEWING TIME\nSTARTS AT THE RAIL", new Vector3(hw - Proud, 1.6f, rz + 0.6f), 270, 0.4f, AnnexPlates.Style.White), "099 timer");
        Kit.Box(new Vector3(hw - 0.3f - Proud, 0.45f, Depth - 0.6f), new Vector3(0.6f, 0.9f, 0.45f), AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.74f), 0.6f, 0.2f), 1f, true);
        for (int k = 0; k < 5; k++) Kit.Box(new Vector3(hw - 0.6f - Proud - 0.003f, 0.55f + k * 0.06f, Depth - 0.6f), new Vector3(0.004f, 0.02f, 0.34f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f), 1f, false);
        WallMount(Kit.Plate("HUMIDITY 45%\nTEMP 19 C", new Vector3(hw - Proud, 1.3f, Depth - 0.6f), 270, 0.3f, AnnexPlates.Style.White), "099 climate");
    }

    const string SignIn = @"GALLERY 27 - VISITOR SIGN-IN
Viewing of SCP-099 is limited to five (5) minutes per person per day, from behind the barrier only.

Name ............ Clearance . In ..... Out ...... Remarks
Dr. Keane ....... L2 ........ 09:02 .. 09:06 .... -
R. Adebayo ...... L2 ........ 11:15 .. 11:19 .... felt watched on way out
Dr. Keane ....... L2 ........ 14:40 .. 14:45 .... ok
J. Mertens ...... L2 ........ 15:01 .. 15:01 .... left at once. ""It looked at me.""
Dr. Keane ....... L2 ........ 16:30 .. 16:35 .... still ok
Dr. Keane ....... L2 ........ 17:50 .. ----- ....
Dr. Keane ....... L2 ........ 18:05 .. ----- ....
Dr. Keane ....... L2 ........ 18:20 .. ----- ....

(Security note, in red ink: Keane is not to be signed in again. He keeps saying he can still see it with his eyes closed.)";

    /// <summary>Line of sight to the painting through the barrier's glass (Sees() hit the barrier's collider: you could never see it).</summary>
    bool SeesPainting()
    {
        var w = W(PaintAt);
        var cam = Player.Camera;
        if (!cam.IsPositionInFrustum(w) || cam.GlobalPosition.DistanceTo(w) > 14) return false;
        var q = ScpcbD.Core.Ray.Q(cam.GlobalPosition, w, 1);
        var ex = new Godot.Collections.Array<Rid>();
        if (_barrier != null && GodotObject.IsInstanceValid(_barrier)) ex.Add(_barrier.GetRid());
        q.Exclude = ex; System.GC.KeepAlive(ex);   // (else the GC may free it mid-call: Core/MeshArrays.cs)
        var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(w) < 0.4f;
    }

    // ---------------------------------------------------------------- the painting's eye follows you

    void FollowIris()
    {
        if (_paint == null || !GodotObject.IsInstanceValid(_paint) || _paint.GetNodeOrNull<Node3D>("Iris") is not { } iris) return;
        var d = _paint.ToLocal(Player.Camera.GlobalPosition) - AnnexModels12.Eye099At;
        if (d.Z < 0.1f) return;
        var off = new Vector2(Mathf.Clamp(d.X / d.Z * 0.03f, -0.03f, 0.03f), Mathf.Clamp(d.Y / d.Z * 0.012f, -0.007f, 0.007f));
        iris.Position = AnnexModels12.Eye099At + new Vector3(off.X, off.Y, 0);
    }

    // ---------------------------------------------------------------- the afterimage behind your eyelids

    void BuildAfterimage()
    {
        _afterLayer = new CanvasLayer { Layer = 2, Name = "Afterimage099" };
        Root.AddChild(_afterLayer);
        _after = new TextureRect { Texture = TextureCache.Load(AnnexMesh.AssetPath("afterimage099.png")), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        var mat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _after.Material = mat;
        _afterLayer.AddChild(_after);
    }

    /// <summary>When the screen goes dark - a blink, or eyes held shut - and it has its hooks in you, you still see it.</summary>
    void Afterimage(float ft)
    {
        if (_after == null) return;
        bool hooked = Paranoia > 0.05f || Lasting;
        float dark = Player.DarkA;
        if (!hooked || dark < 0.02f || Player.KillTimer < 0) { _after.Visible = false; return; }
        _afterT += ft / 70f;
        var vp = _after.GetViewportRect().Size;
        float h = vp.Y * (0.55f + 0.04f * Mathf.Sin(_afterT * 0.7f) + 0.15f * Paranoia);   // it swells as it gets its hooks deeper
        var size = new Vector2(h * 4f / 3f, h);
        var drift = new Vector2(Mathf.Sin(_afterT * 0.37f), Mathf.Cos(_afterT * 0.29f)) * vp.Y * 0.015f;
        _after.Size = size;
        _after.Position = (vp - size) / 2 + drift;
        float strength = Mathf.Clamp(0.45f + Paranoia * 0.7f + (Lasting ? 0.2f : 0), 0, 1);
        _after.Modulate = new Color(1, 1, 1, dark * strength * (0.9f + 0.1f * Mathf.Sin(_afterT * 9)));
        _after.Visible = true;
    }

    // ---------------------------------------------------------------- eyes on the walls

    void TickEyes(float ft)
    {
        _eyeT -= ft * (0.4f + Paranoia);
        if (_eyeT <= 0) { _eyeT = 70 * Rnd(12, 32); SpawnEye(Rng.NextDouble() < 0.45); }
        var cam = Player.Camera.GlobalPosition;
        for (int i = _eyes.Count - 1; i >= 0; i--)
        {
            var e = _eyes[i];
            if (!GodotObject.IsInstanceValid(e.N)) { _eyes.RemoveAt(i); continue; }
            e.T += ft;
            float want;
            if (e.Watcher)
            {
                var to = cam - e.N.GlobalPosition;
                float dist = to.Length();
                bool front = to.Normalized().Dot(e.Normal) > 0.25f;
                if (e.Armed && dist < 3.5f && front)
                {
                    e.Armed = false;
                    if (Rng.NextDouble() < 0.45 + Paranoia * 0.45) { e.Staring = true; e.N.Visible = true; if (Log) GD.Print("[099] a dormant eye opens to stare"); }
                }
                if (e.Staring && (dist > 5.5f || !front)) e.Staring = false;
                if (!e.Armed && !e.Staring && dist > 6f) e.Armed = true;
                want = e.Staring ? 1 : 0;
                if (!e.Staring && e.Open < 0.02f) e.N.Visible = false;   // shut, it is just wall again
                if (e.T > e.Life && !e.Staring && e.Open < 0.02f) { e.N.QueueFree(); _eyes.RemoveAt(i); continue; }
            }
            else
            {
                want = e.T < e.Life * 0.85f ? 1 : 0;
                if (e.T >= e.Life && e.Open < 0.02f) { e.N.QueueFree(); _eyes.RemoveAt(i); continue; }
            }
            e.Open = Mathf.MoveToward(e.Open, want, ft / 70f * (want > e.Open ? 2.2f : 3.5f));
            // blinking while open: a quick shut every few seconds
            if (e.Shut > 0) e.Shut -= ft;
            else if (e.Open > 0.9f && (e.BlinkT -= ft) <= 0) { e.Shut = 70 * 0.18f; e.BlinkT = 70 * Rnd(1.8f, 5f); }
            float open = e.Shut > 0 ? 0 : e.Open;
            foreach (var lid in new[] { "LidTop", "LidBottom" })
                if (e.N.GetNodeOrNull<Node3D>(lid) is { } l) l.Scale = new Vector3(1, Mathf.Lerp(1f, 0.05f, open), 1);
            if (open > 0.1f && e.N.GetNodeOrNull<Node3D>("Iris") is { } iris) iris.LookAt(cam, Vector3.Up, true);
        }
    }

    /// <summary>An eye opening on a wall or door in view (within ~8 m), staring at you; or a dormant one planted on a wall
    /// somewhere round you, hidden and shut until you pass it.</summary>
    void SpawnEye(bool watcher)
    {
        if (watcher && _eyes.FindAll(x => x.Watcher).Count >= 8) watcher = false;
        var camN = Player.Camera;
        var space = camN.GetWorld3D().DirectSpaceState;
        for (int tries = 0; tries < 8; tries++)
        {
            Vector3 dir;
            if (watcher) { float a = Rnd(0, Mathf.Tau); dir = new Vector3(Mathf.Cos(a), Rnd(-0.15f, 0.2f), Mathf.Sin(a)).Normalized(); }
            else dir = (-camN.GlobalBasis.Z + camN.GlobalBasis.X * Rnd(-0.9f, 0.9f) + camN.GlobalBasis.Y * Rnd(-0.3f, 0.4f)).Normalized();
            var hit = space.IntersectRay(Ray.Q(camN.GlobalPosition, camN.GlobalPosition + dir * 8, 1));
            if (hit.Count == 0) continue;
            var pos = (Vector3)hit["position"]; var nrm = (Vector3)hit["normal"];
            if (pos.DistanceTo(camN.GlobalPosition) < 1.5f || Mathf.Abs(nrm.Y) > 0.7f) continue;   // walls and doors
            var eye = AnnexModels.Make("eye099")!;
            A.AddChild(eye);
            eye.GlobalPosition = pos + nrm * 0.012f;
            eye.LookAt(pos + nrm, Vector3.Up, true);
            eye.Scale = Vector3.One * Rnd(0.8f, 1.6f);
            var e = new WallEye { N = eye, Normal = nrm, Watcher = watcher, Life = watcher ? 70 * Rnd(120, 300) : 70 * Rnd(3f, 6f), BlinkT = 70 * Rnd(1, 3) };
            foreach (var lid in new[] { "LidTop", "LidBottom" }) if (eye.GetNodeOrNull<Node3D>(lid) is { } l) l.Scale = Vector3.One;
            if (watcher) eye.Visible = false;
            _eyes.Add(e);
            if (Log) GD.Print($"[099] {(watcher ? "dormant eye planted" : "eye opens")} at {pos}");
            return;
        }
    }

    void ClearEyes() { foreach (var e in _eyes) if (GodotObject.IsInstanceValid(e.N)) e.N.QueueFree(); _eyes.Clear(); }
}
