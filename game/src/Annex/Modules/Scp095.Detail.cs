using Godot;

namespace ScpcbD.Annex;

/// <summary>SCP-095's office, second pass (user 2026-12-18: "model scp-095's office room a little more. make sure furniture in
/// this room is correct"): a bookcase of archive binders, a visitor's chair, a framed cover reprint, archive boxes, a box of
/// cotton handling gloves and a magnifier on the desk, a bin, a coat stand, a wall clock.</summary>
public sealed partial class Scp095
{
    void DressOffice(float hw)
    {
        const float Proud = 0.004f;
        Model("bookcase", new Vector3(-1.0f, 0, Depth - 0.14f - Proud), 0, true);   // front -z, back to the back wall
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(0.1f, 0, -0.85f), 180);   // the visitor's side, facing the desk
        // a framed reprint of issue #1's cover on the right wall, by the door
        var frame = AnnexMesh.Solid(new Color(0.2f, 0.14f, 0.08f), 0.7f);
        Kit.Box(new Vector3(hw - 0.015f - Proud, 1.6f, 2.3f), new Vector3(0.03f, 0.72f, 0.54f), frame, 1f, false);
        WallMount(Kit.Plate("RONNIE RAY-GUN\nNo. 1 - 10 CENTS\nTHE ATOMIC MENACE!", new Vector3(hw - 0.03f - Proud - 0.002f, 1.6f, 2.3f), 270, 0.46f, AnnexPlates.Style.Danger), "095 cover");
        // archive boxes stacked by the cabinet
        var card = AnnexMesh.Solid(new Color(0.68f, 0.58f, 0.42f), 0.95f);
        var lid = AnnexMesh.Solid(new Color(0.62f, 0.52f, 0.37f), 0.95f);
        foreach (var (x, y, z, yaw) in new[] { (2.95f, 0f, 3.35f, 3f), (2.95f, 0.318f, 3.37f, -4f), (2.95f, 0f, 2.85f, 0f) })
        {
            Kit.Box(new Vector3(x, y + 0.15f, z), new Vector3(0.4f, 0.3f, 0.32f), card, 1f, true, null, yaw);
            Kit.Box(new Vector3(x, y + 0.305f, z), new Vector3(0.41f, 0.02f, 0.33f), lid, 1f, false, null, yaw);
        }
        // on the desk: a box of white cotton handling gloves, a lighted magnifier on its arm
        Kit.Box(DeskAt + new Vector3(0.25f, 0.78f + 0.05f, 0.05f), new Vector3(0.2f, 0.1f, 0.12f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.92f), 0.8f), 1f, false);
        Kit.Box(DeskAt + new Vector3(0.25f, 0.78f + 0.1f + 0.003f, 0.05f), new Vector3(0.08f, 0.004f, 0.05f), AnnexMesh.Solid(new Color(0.98f, 0.98f, 0.98f), 0.9f), 1f, false);
        var grey = AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.5f, 0.3f);
        AnnexMesh.Cyl(Root, DeskAt + new Vector3(0.62f, 0.79f, 0.2f), 0.07f, 0.02f, grey, null, 16);
        AnnexMesh.Cyl(Root, DeskAt + new Vector3(0.62f, 1.0f, 0.2f), 0.012f, 0.4f, grey, null, 8);
        AnnexMesh.Cyl(Root, DeskAt + new Vector3(0.5f, 1.2f, 0.28f), 0.012f, 0.3f, grey, new Vector3(0, 0, 60), 8);
        AnnexMesh.Cyl(Root, DeskAt + new Vector3(0.38f, 1.18f, 0.3f), 0.08f, 0.03f, grey, null, 20);
        AnnexMesh.Cyl(Root, DeskAt + new Vector3(0.38f, 1.163f, 0.3f), 0.065f, 0.004f, AnnexMesh.Solid(new Color(0.85f, 0.9f, 1f), 0.1f, 0, 0.6f), null, 20);
        // a bin by the desk, a coat stand in the front corner, a clock over the door
        AnnexMesh.Cyl(Root, new Vector3(DeskAt.X - 1.0f, 0.17f, DeskAt.Z + 0.5f), 0.14f, 0.34f, AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.3f), 0.6f, 0.4f), null, 14, 0.16f);
        var wood = AnnexMesh.Solid(new Color(0.3f, 0.2f, 0.12f), 0.8f);
        var stand = new Vector3(-hw + 0.45f, 0, WallT + 0.45f);
        AnnexMesh.Cyl(Root, stand + new Vector3(0, 0.9f, 0), 0.025f, 1.8f, wood, null, 10);
        AnnexMesh.Cyl(Root, stand + new Vector3(0, 0.02f, 0), 0.22f, 0.04f, wood, null, 16);
        for (int k = 0; k < 4; k++) AnnexMesh.Cyl(Root, stand + new Vector3(Mathf.Cos(k * Mathf.Pi / 2) * 0.09f, 1.72f, Mathf.Sin(k * Mathf.Pi / 2) * 0.09f), 0.01f, 0.2f, wood, new Vector3(Mathf.Sin(k * Mathf.Pi / 2) * 50, 0, -Mathf.Cos(k * Mathf.Pi / 2) * 50), 6);
        AnnexMesh.Box(Root, stand + new Vector3(0.12f, 1.45f, 0), new Vector3(0.06f, 0.5f, 0.32f), AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.9f));   // a lab coat on a hook
        Model("clock093", new Vector3(-1.6f, 2.45f, WallT + Proud), 180);
    }
}
