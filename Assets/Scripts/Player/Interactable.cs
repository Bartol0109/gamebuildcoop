using System.Collections.Generic;
using UnityEngine;

/// Anything the player can use with the interaction key.
public abstract class Interactable : MonoBehaviour
{
    public static readonly List<Interactable> All = new List<Interactable>();

    [Tooltip("What the player has to look at. Empty = this object.")]
    public Transform focus;
    public float focusRadius = .3f;
    public float reach = 2.4f;
    [Tooltip("Wins against larger things around it when it is looked at directly.")]
    public float priority;
    [Tooltip("These glow while the player looks here.")]
    public MeshFilter[] glowing = new MeshFilter[0];

    public virtual Vector3 Focus => focus ? focus.position : transform.position;

    protected virtual void OnEnable() => All.Add(this);
    protected virtual void OnDisable() => All.Remove(this);

    /// What the key would do right now; null when there is nothing to do here.
    public abstract string Prompt(PlayerInteractor player);
    /// False when the prompt only explains what is missing.
    public virtual bool Usable(PlayerInteractor player) => true;
    public abstract void Interact(PlayerInteractor player);
    /// Can also be clicked, like something lying there to be taken.
    public virtual bool ClickToo => false;

    /// The tray moves aside while the player looks at this.
    public virtual bool ClearView => false;

    /// With this in the hand a click does the same as the key.
    public virtual bool Takes(Carryable item) => false;

    /// Degrees between the crosshair and the edge of this thing.
    public virtual float Miss(Vector3 eye, Vector3 forward) => MissPoint(eye, forward, Focus, focusRadius);

    protected static float MissPoint(Vector3 eye, Vector3 forward, Vector3 point, float radius)
    {
        Vector3 to = point - eye;
        return Vector3.Angle(forward, to) - Mathf.Atan2(radius, to.magnitude) * Mathf.Rad2Deg;
    }

    static MaterialPropertyBlock block;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    /// Called every frame while it is lit, with a strength from 0 to 1.
    public virtual void Glow(Material material, float strength)
    {
        foreach (var f in glowing) if (f) Draw(f.sharedMesh, f.transform.localToWorldMatrix, material, strength);
    }

    public static void Draw(Mesh mesh, Matrix4x4 place, Material material, float strength)
    {
        if (!mesh || !material || strength <= 0) return;
        block ??= new MaterialPropertyBlock();
        Color c = material.GetColor(ColorId);
        c.a *= strength;
        block.SetColor(ColorId, c);
        var p = new RenderParams(material) { matProps = block };
        for (int i = 0; i < mesh.subMeshCount; i++) Graphics.RenderMesh(p, mesh, i, place);
    }
}
