using UnityEngine;

/// <summary>Everything that makes one gun different from another. GunBelt hands it to Weapon when you switch.</summary>
[CreateAssetMenu(menuName = "Extraction/Gun", fileName = "NewGun")]
public class GunData : ScriptableObject
{
    public string displayName = "Gun";
    [Tooltip("The gun itself, as an item. Carry it to be able to use it. Empty = you always have it.")]
    public ItemData item;
    [Tooltip("Part of the free loadout: you have it without the item when you choose that at the door.")]
    public bool inFreeLoadout;
    public ItemData ammo;
    public float damage = 25f;
    [Tooltip("Shots per second.")]
    public float fireRate = 5f;
    public float range = 100f;
    [Tooltip("Bullets per shot. Damage is for each one.")]
    [Min(1)] public int pellets = 1;
    [Min(1)] public int magazineSize = 12;
    [Tooltip("Seconds. For shell by shell: seconds for each one.")]
    public float reloadTime = 1.5f;
    public bool shellByShell;
    [Tooltip("Degrees.")]
    public float hipSpread = 2.5f, aimSpread = 0.4f;
    [Tooltip("How far zombies hear a shot.")]
    public float noiseRadius = 35f;
    public SoundSet shot;

    [Header("In the hand")]
    public GameObject model;
    public Vector3 muzzle = new Vector3(0f, 0.085f, 0.565f);
    [Tooltip("Where the left hand holds it. Zero = leave the arm as animated.")]
    public Vector3 leftHand;
    [Tooltip("Carry the gun in front of the chest with both hands around the grip.")]
    public bool pistolGrip;
}
