using UnityEngine;
using UnityEngine.UI;

/// <summary>A small X and a soft tick when you hit a zombie. The X is red when you kill it.</summary>
public class HitMarker : MonoBehaviour
{
    [SerializeField] CanvasGroup group;
    [SerializeField] Graphic[] lines;
    [SerializeField] AudioSource source;
    [SerializeField] SoundSet tick;
    [SerializeField] Color hitColor = Color.white;
    [SerializeField] Color killColor = new Color(0.851f, 0.282f, 0.184f);
    [SerializeField] float showFor = 0.22f;

    float left;

    void OnEnable()
    {
        ZombieSounds.HitByPlayer += Show;
        left = group.alpha = 0f;
    }

    void OnDisable() => ZombieSounds.HitByPlayer -= Show;

    void Show(bool killed)
    {
        left = killed ? showFor * 1.6f : showFor;
        foreach (Graphic line in lines) line.color = killed ? killColor : hitColor;
        tick.Play(source);
    }

    void Update()
    {
        if (left <= 0f) return;
        left -= Time.deltaTime;
        group.alpha = Mathf.Clamp01(left / showFor * 1.5f);
    }
}
