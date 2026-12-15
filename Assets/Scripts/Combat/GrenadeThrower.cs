using UnityEngine;

/// <summary>Press G to throw a grenade. Each throw uses one grenade item from the Inventory.</summary>
public class GrenadeThrower : MonoBehaviour
{
    [SerializeField] PlayerInputReader input;
    [SerializeField] Inventory inventory;
    [SerializeField] ItemData grenadeItem;
    [SerializeField] Grenade grenadePrefab;
    [SerializeField] Transform throwPoint;   // e.g. right hand / shoulder
    [SerializeField] Camera cam;

    [SerializeField] float throwForce = 14f;
    [SerializeField] float upwardForce = 4f;
    [SerializeField] float cooldown = 1f;

    float nextThrowTime;

    void Awake() { if (cam == null) cam = Camera.main; }

    void OnEnable()  => input.GrenadePressed += Throw;
    void OnDisable() => input.GrenadePressed -= Throw;

    void Throw()
    {
        if (Time.time < nextThrowTime) return;
        if (inventory.Remove(grenadeItem, 1) == 0) return; // none left

        nextThrowTime = Time.time + cooldown;
        Grenade g = Instantiate(grenadePrefab, throwPoint.position, throwPoint.rotation);
        g.Owner = transform.root.gameObject;

        Rigidbody rb = g.GetComponent<Rigidbody>();
        rb.AddForce(cam.transform.forward * throwForce + Vector3.up * upwardForce, ForceMode.VelocityChange);
    }
}
