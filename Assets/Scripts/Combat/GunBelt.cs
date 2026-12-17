using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Switches between guns: 1 = the rifle you start with, 2 = pistol, 3 = shotgun. You can use a gun while it is in your backpack.
/// There is still only one Weapon. This gives it other numbers and shows another model, so the HUD, sounds and animations keep working.
/// </summary>
[DefaultExecutionOrder(150)] // after SurvivorAnimator has aimed the body
public class GunBelt : MonoBehaviour
{
    [Tooltip("Keys 2, 3 and so on. The rifle on key 1 uses the numbers on the Weapon component.")]
    [SerializeField] GunData[] found;

    Weapon weapon;
    PlayerInputReader input;
    Inventory bag;
    GunData[] guns;
    GameObject[] models;
    int[] ammo;
    Animator body;
    SurvivorAnimator pose;
    Transform muzzle, hand, upperArm, lowerArm, leftHand;
    int current;

    public int Current => current;
    public Transform Model => models[current].transform;
    public string NameOf(int i) => guns[i].displayName;
    /// <summary>Not for the rifle, which has no item.</summary>
    public Sprite Icon(int i) => found[i - 1].item.icon;

    void Awake()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        weapon = FindAnyObjectByType<Weapon>();
        if (player == null || weapon == null) { enabled = false; return; }
        input = player.GetComponent<PlayerInputReader>();
        bag = player.GetComponent<Inventory>();
        bag.Changed += OnBagChanged;
        hand = weapon.transform.parent;
        Transform rifle = weapon.transform.GetChild(0);
        muzzle = rifle.Find("Muzzle");
        weapon.Barrel = muzzle;

        guns = new GunData[found.Length + 1];
        models = new GameObject[guns.Length];
        ammo = new int[guns.Length];
        guns[0] = weapon.AsGun("Rifle");
        guns[0].muzzle = muzzle.localPosition;
        models[0] = rifle.gameObject;
        for (int i = 0; i < found.Length; i++)
        {
            guns[i + 1] = found[i];
            models[i + 1] = Instantiate(found[i].model, weapon.transform, false);
            models[i + 1].SetActive(false);
        }
        for (int i = 0; i < guns.Length; i++) ammo[i] = guns[i].magazineSize;

        body = player.GetComponentInChildren<Animator>();
        pose = player.GetComponent<SurvivorAnimator>();
        upperArm = body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        lowerArm = body.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        leftHand = body.GetBoneTransform(HumanBodyBones.LeftHand);
    }

    void OnDestroy()
    {
        if (bag != null) bag.Changed -= OnBagChanged;
    }

    public bool Has(int i) => guns[i].item == null || bag.Count(guns[i].item) > 0;

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || !input.GameplayEnabled || !weapon.isActiveAndEnabled) return;
        for (int i = 0; i < guns.Length; i++)
            if (kb[Key.Digit1 + i].wasPressedThisFrame) Switch(i);
    }

    public void Switch(int to)
    {
        if (to == current || to < 0 || to >= guns.Length) return;
        if (!Has(to)) { Notice.Show($"You haven't found a {guns[to].displayName.ToLower()} yet."); return; }
        if (HandMoves.Instance != null && HandMoves.Instance.isActiveAndEnabled)
        {
            if (!HandMoves.Instance.Busy && !weapon.IsReloading) HandMoves.Instance.ChangeGun(to, () => Swap(to));
        }
        else Swap(to);
    }

    void Swap(int to)
    {
        ammo[current] = weapon.AmmoInMag;
        models[current].SetActive(false);
        current = to;
        models[current].SetActive(true);
        muzzle.localPosition = guns[current].muzzle;
        weapon.SetGun(guns[current], ammo[current]);
    }

    // Dropped the gun you were holding: back to the rifle
    void OnBagChanged()
    {
        if (!Has(current)) Swap(0);
    }

    // The animations hold a rifle. Bend the left arm so the hand reaches this gun instead.
    void LateUpdate()
    {
        Vector3 hold = guns[current].leftHand;
        if (hold == Vector3.zero || weapon.transform.parent != hand || !weapon.isActiveAndEnabled) return;
        if (pose != null && !pose.isActiveAndEnabled) return;
        float weight = pose != null ? pose.SupportWeight : body.GetLayerWeight(1);
        if (weight <= 0f) return;
        if (guns[current].pistolGrip && pose != null && HandMoves.Instance != null && HandMoves.Instance.isActiveAndEnabled)
        {
            HandMoves.Instance.CarryPistol(hold, weight, Time.deltaTime);
            return;
        }
        Quaternion grip = leftHand.rotation;
        Vector3 wrist = weapon.transform.TransformPoint(hold) - leftHand.up * 0.08f; // the palm, not the wrist, touches the gun
        if (HandMoves.Instance != null && HandMoves.Instance.isActiveAndEnabled)
        {
            HandMoves.Instance.SupportPose(hold, out wrist, out Quaternion turn);
            grip = Quaternion.Slerp(grip, turn, weight);
        }
        Vector3 goal = Vector3.Lerp(leftHand.position, wrist, weight);

        // Two bones and a target make a triangle: find where the elbow goes, then point each bone
        Vector3 shoulder = upperArm.position;
        float upper = Vector3.Distance(shoulder, lowerArm.position), lower = Vector3.Distance(lowerArm.position, leftHand.position);
        Vector3 line = goal - shoulder;
        float reach = Mathf.Clamp(line.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.01f);
        line.Normalize();
        float along = (upper * upper - lower * lower + reach * reach) / (2f * reach);
        Vector3 side = Vector3.ProjectOnPlane(Vector3.down - weapon.transform.right * 0.6f, line).normalized; // elbow down and out
        Vector3 elbow = shoulder + line * along + side * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        upperArm.rotation = Quaternion.FromToRotation(lowerArm.position - shoulder, elbow - shoulder) * upperArm.rotation;
        lowerArm.rotation = Quaternion.FromToRotation(leftHand.position - lowerArm.position, shoulder + line * reach - lowerArm.position) * lowerArm.rotation;
        leftHand.rotation = grip;
    }
}
