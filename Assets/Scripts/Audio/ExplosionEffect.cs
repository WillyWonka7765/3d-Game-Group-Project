using UnityEngine;

/// <summary>Blast sound and a flash of light that fades. Goes on the grenade's explosion effect.</summary>
public class ExplosionEffect : MonoBehaviour
{
    [SerializeField] AudioSource source;
    [SerializeField] SoundSet blast;
    [SerializeField] Light glow;
    [SerializeField] float glowTime = 0.35f;

    float startBrightness;

    void Start()
    {
        blast.Play(source);
        startBrightness = glow.intensity;
    }

    void Update() => glow.intensity = Mathf.MoveTowards(glow.intensity, 0f, startBrightness / glowTime * Time.deltaTime);
}
