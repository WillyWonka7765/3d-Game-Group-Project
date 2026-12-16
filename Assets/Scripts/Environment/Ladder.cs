using UnityEngine;

/// <summary>
/// A ladder the player can climb with E. Put this object where the player stands at the bottom, facing the
/// rungs (blue arrow toward the ladder), and give it a tall trigger collider that covers the whole ladder.
/// The rungs must be 0.42 m in front, 0.3 m apart, and Height must be 2.15 m plus a multiple of 0.6 m,
/// so that hands and feet land on the rungs.
/// </summary>
public class Ladder : MonoBehaviour, IInteractable
{
    [Tooltip("From the ground to the floor at the top.")]
    [SerializeField] float height = 13.55f;

    public float Height => height;

    LadderClimber climber;

    void Start() => climber = FindAnyObjectByType<LadderClimber>();

    public string GetPrompt()
    {
        if (climber == null) return null;
        if (climber.Current == this) return climber.OnRungs ? "[W/S] Climb   [E] Let go" : null;
        if (climber.IsClimbing || !InReach(climber.transform.position)) return null;
        return IsAtTop(climber.transform.position) ? "[E] Climb down" : "[E] Climb ladder";
    }

    public void Interact(Interactor interactor)
    {
        LadderClimber player = interactor.GetComponent<LadderClimber>();
        if (player == null) return;

        if (player.Current == this) player.LetGo();
        else if (InReach(player.transform.position)) player.Climb(this);
    }

    public bool IsAtTop(Vector3 position) => transform.InverseTransformPoint(position).y > height - 0.6f;

    // Only from the front at the bottom, and only close to the opening at the top
    bool InReach(Vector3 position)
    {
        Vector3 p = transform.InverseTransformPoint(position);
        if (IsAtTop(position)) return Mathf.Abs(p.x) < 1.2f && p.z > 0.5f && p.z < 2.4f;
        return Mathf.Abs(p.x) < 1.3f && p.z < 0.25f;
    }
}
