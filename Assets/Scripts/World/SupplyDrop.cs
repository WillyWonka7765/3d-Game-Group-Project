using System.Collections;
using UnityEngine;

/// <summary>A supply crate that comes down by parachute with red smoke. The landing is loud, so be quick.</summary>
public class SupplyDrop : MonoBehaviour
{
    [SerializeField] SearchSpot crate;
    [SerializeField] GameObject parachute;
    [Tooltip("Red light and smoke, so you can find it in the dark.")]
    [SerializeField] GameObject signal;
    [SerializeField] float delay = 8f;
    [SerializeField] float height = 45f;
    [SerializeField] float fallTime = 14f;
    [SerializeField] float landingNoise = 45f;
    [SerializeField] AudioSource voice;
    [SerializeField] AudioClip landSound;

    public static SupplyDrop Active { get; private set; }
    public bool Landed { get; private set; }

    void Awake()
    {
        crate.gameObject.SetActive(false);
        signal.SetActive(false);
    }

    void OnDestroy() { if (Active == this) Active = null; }

    public void Launch()
    {
        if (Active != null) return;
        Active = this;
        StartCoroutine(Fall());
    }

    IEnumerator Fall()
    {
        Notice.Show("Supplies on the way. Watch for red smoke near the tower.");
        signal.SetActive(true);
        yield return new WaitForSeconds(delay);

        Transform box = crate.transform;
        Vector3 ground = box.localPosition;
        Collider reach = crate.GetComponent<Collider>();
        reach.enabled = false;
        crate.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / fallTime)
        {
            float sway = Mathf.Sin(t * 14f) * (1f - t);
            box.localPosition = ground + new Vector3(sway * 1.5f, height * (1f - t), 0f);
            box.localRotation = Quaternion.Euler(0f, t * 60f, sway * 6f);
            yield return null;
        }
        box.localPosition = ground;
        box.localRotation = Quaternion.Euler(0f, 60f, 0f);
        parachute.SetActive(false);
        reach.enabled = true;
        Landed = true;
        if (voice != null && landSound != null) voice.PlayOneShot(landSound);
        NoiseSystem.Emit(transform.position, landingNoise, gameObject);
        Notice.Show("The supply crate has landed. Everything heard it.");
    }
}
