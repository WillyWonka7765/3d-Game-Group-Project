using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    public Slider healthSlider;
    [Tooltip("Drag the Player (or an enemy) here and the bar updates automatically.")]
    public Health health;

    void OnEnable()  { if (health != null) health.Changed += OnHealthChanged; }
    void OnDisable() { if (health != null) health.Changed -= OnHealthChanged; }

    void Start()
    {
        if (health != null) SetSliderMax(health.Max);
    }

    void OnHealthChanged(float current, float max)
    {
        healthSlider.maxValue = max;
        SetSlider(current);
    }

    public void SetSlider(float amount) => healthSlider.value = amount;

    public void SetSliderMax(float amount)
    {
        healthSlider.maxValue = amount;
        SetSlider(amount);
    }
}