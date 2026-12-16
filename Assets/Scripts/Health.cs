using System;
using UnityEngine;
using UnityEngine.Events;

public interface IDamageable
{
    void TakeDamage(float amount, Vector3 hitPoint, GameObject source);
}

/// <summary>Shared by the player and enemies.</summary>
public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] float maxHealth = 100f;
    [Tooltip("Multiplies all incoming damage. 1 = normal, 0.5 = half damage, 0 = invincible.")]
    [SerializeField, Range(0f, 2f)] float damageTakenMultiplier = 1f;
    public UnityEvent onDied; // hook up death/reset, loot drops, etc. in the Inspector

    public float Current { get; private set; }
    public float Max => maxHealth;
    public bool IsDead { get; private set; }

    public event Action<float, float> Changed;   // current, max
    public event Action<GameObject> Damaged;     // source
    public event Action Died;

    void Awake() => Current = maxHealth;

    public void TakeDamage(float amount, Vector3 hitPoint, GameObject source)
    {
        amount *= damageTakenMultiplier;
        if (IsDead || amount <= 0f) return;
        Current = Mathf.Max(0f, Current - amount);
        Changed?.Invoke(Current, maxHealth);
        Damaged?.Invoke(source);

        if (Current <= 0f)
        {
            IsDead = true;
            Died?.Invoke();
            onDied?.Invoke();
        }
    }

    /// <summary>Returns false if nothing was healed (dead or already full).</summary>
    public bool Heal(float amount)
    {
        if (IsDead || Current >= maxHealth) return false;
        Current = Mathf.Min(maxHealth, Current + amount);
        Changed?.Invoke(Current, maxHealth);
        return true;
    }

    public void ResetHealth()
    {
        IsDead = false;
        Current = maxHealth;
        Changed?.Invoke(Current, maxHealth);
    }
}