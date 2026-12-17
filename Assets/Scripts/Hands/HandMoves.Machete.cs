using System;
using UnityEngine;

// Swinging the machete: across from the shoulder, and back again for as long as the button is held.
public partial class HandMoves
{
    // Fist around the handle: the blade comes out on the thumb side, with the edge in front of the knuckles
    static readonly Quaternion InFist = Quaternion.LookRotation(Vector3.right, Vector3.back);

    /// <summary>hit is called when the blade lands, again decides whether another swing follows.</summary>
    public bool SwingMachete(Action hit, Func<bool> again)
    {
        if (move != null || !MacheteOut || !weapon.isActiveAndEnabled) return false;
        Slash(false, hit, again);
        return true;
    }

    void Slash(bool backhand, Action hit, Func<bool> again)
    {
        const float Back = 0.18f, Across = 0.3f, End = 0.42f;
        var m = new Move { name = "Machete", length = 0.5f, stopped = StopSwing };
        if (backhand)
        {
            Grip(m, Back, V(-0.2f, 1.48f, 0.3f), V(-0.8f, 0.5f, -0.35f), V(0.1f, 0.5f, 1f));
            Grip(m, Across, V(0.1f, 1.3f, 0.52f), V(-0.35f, 0.05f, 1f), V(1f, -0.2f, 0.2f));
            Grip(m, End, V(0.42f, 1.14f, 0.26f), V(0.85f, -0.25f, 0.5f), V(0.5f, -0.35f, -0.8f));
            m.Bend(0f, spineLean, headLean).Bend(Back, V(2f, -20f, 0f), V(4f, 14f, 0f)).Bend(End, V(9f, 18f, 0f), V(2f, -12f, 0f));
        }
        else
        {
            Grip(m, Back, V(0.36f, 1.68f, 0.06f), V(0.3f, 0.7f, -0.65f), V(-0.2f, 0.7f, 0.7f));
            Grip(m, Across, V(0.1f, 1.38f, 0.54f), V(0.25f, 0.25f, 1f), V(-1f, -0.6f, 0.3f));
            Grip(m, End, V(-0.2f, 1.06f, 0.32f), V(-0.8f, -0.3f, 0.5f), V(-0.4f, -0.8f, -0.5f));
            m.Bend(0f, spineLean, headLean).Bend(Back, V(-2f, 18f, 0f), V(4f, -14f, 0f)).Bend(End, V(12f, -20f, 0f), V(0f, 14f, 0f));
        }
        // The free hand stays up, out of the way of the blade
        m.L(0.02f, From.Body, V(-0.2f, 1.2f, 0.26f), V(0.5f, 0.5f, 1f), V(0.8f, -0.4f, 0.3f), 0.6f)
         .L(Across, From.Body, V(-0.27f, 1.12f, 0.12f), V(0.3f, 0.3f, 1f), V(0.9f, -0.2f, 0f), 0.75f)
         .L(m.length, From.Body, V(-0.24f, 1.16f, 0.2f), V(0.4f, 0.4f, 1f), V(0.8f, -0.4f, 0.2f), 0.6f);
        m.On(Back + 0.03f, () => Sound("Throw")).On(Across - 0.01f, hit);
        m.done = () => { if (again()) Slash(!backhand, hit, again); else StopSwing(); };
        body.FaceCamera = true;
        Play(m);
    }

    void StopSwing()
    {
        body.FaceCamera = false;
        DropHeld();
    }

    // The fist on the handle, given which way the blade points and where its edge faces
    static void Grip(Move m, float t, Vector3 at, Vector3 blade, Vector3 edge)
    {
        blade = blade.normalized;
        edge = Vector3.ProjectOnPlane(edge, blade).normalized;
        m.R(t, From.Body, at, edge, Vector3.Cross(edge, blade), 0.95f);
    }
}
