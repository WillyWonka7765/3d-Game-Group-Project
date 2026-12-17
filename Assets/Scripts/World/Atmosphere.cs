using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Makes the forest at night eerier: a paler, colder mist and washed-out colour.
/// It changes how things look, not how dark the game is. Switch this component off to get the map's own look back.
/// </summary>
public class Atmosphere : MonoBehaviour
{
    [Header("Mist")]
    [SerializeField] float fogDensity = 0.02f;
    [SerializeField] Color fogColor = new Color(0.17f, 0.21f, 0.24f);

    [Header("Picture")]
    [SerializeField, Range(-100f, 0f)] float saturation = -24f;
    [SerializeField, Range(-50f, 50f)] float contrast = 0f;
    [SerializeField] float exposure = 0.1f;
    [SerializeField, Range(0f, 1f)] float vignette = 0.28f;
    [SerializeField, Range(0f, 1f)] float filmGrain = 0.2f;

    float oldDensity;
    Color oldFog;
    Volume volume;
    VolumeProfile profile;

    void OnEnable()
    {
        oldDensity = RenderSettings.fogDensity;
        oldFog = RenderSettings.fogColor;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogColor = fogColor;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var colour = profile.Add<ColorAdjustments>();
        colour.saturation.Override(saturation);
        colour.contrast.Override(contrast);
        colour.postExposure.Override(exposure);
        var edges = profile.Add<Vignette>();
        edges.intensity.Override(vignette);
        edges.smoothness.Override(0.6f);
        var grain = profile.Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Medium2);
        grain.intensity.Override(filmGrain);
        grain.response.Override(0.75f);

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 5; // over the map's own look, under the blur behind the menus
        volume.sharedProfile = profile;
    }

    void OnDisable()
    {
        RenderSettings.fogDensity = oldDensity;
        RenderSettings.fogColor = oldFog;
        if (volume != null) Destroy(volume);
        if (profile != null) Destroy(profile);
    }
}
