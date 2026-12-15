using System;
using UnityEngine;

/// <summary>
/// Global "sound" events so enemies can hear gunshots and explosions.
/// </summary>
public static class NoiseSystem
{
    public static event Action<Vector3, float, GameObject> NoiseMade; // position, radius, source

    public static void Emit(Vector3 position, float radius, GameObject source) =>
        NoiseMade?.Invoke(position, radius, source);
}
