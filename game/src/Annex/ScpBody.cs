using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// A hit box for an annex SCP that isn't an NPC (SCP-053, SCP-058, SCP-060-Alpha): a capsule on the NPC layer (8) that the
/// gun's ray and the melee check find. The player may not hurt it unless ScpAttack allows its number; the attempt is
/// still reported (ScpAttack.Attempt), and an allowed hit calls OnShot / OnPunched.
/// </summary>
public partial class ScpBody : StaticBody3D, IShootable, IMeleeable
{
    public string Number = "";
    public float Height = 1.7f, Radius = 0.3f;
    public System.Func<bool> IsAlive = () => true;
    public System.Action<float>? OnShot;
    public System.Action<bool, Vector3>? OnPunched;

    public string ScpNumber => Number;
    public Node3D Body => this;
    public bool Alive => IsAlive();
    public float ChestHeight => Height * 0.7f;

    public static ScpBody Make(Node3D parent, string number, float height, float radius)
    {
        var b = new ScpBody { Number = number, Height = height, Radius = radius, CollisionLayer = 8, CollisionMask = 0, Name = "Body" + number };
        b.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = radius, Height = Mathf.Max(height, radius * 2) }, Position = new Vector3(0, height / 2, 0) });
        parent.AddChild(b);
        IMeleeable.All.Add(b);
        return b;
    }

    public override void _ExitTree() => IMeleeable.All.Remove(this);

    public void Shot(float dmg) => OnShot?.Invoke(dmg);
    public void Punched(bool shove, Vector3 from) => OnPunched?.Invoke(shove, from);
}
