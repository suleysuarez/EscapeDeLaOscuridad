using System;
using UnityEngine;

// Anything that makes noise reports it here, and the monster's senses listen.
//   position  where the noise happened
//   loudness  0..1 (footsteps 0.15, a drawer 0.35, a door 0.4, a dropped item 0.5, running 1)
//   radius    how far it can be heard, in world units (the house is big: about 70 x 50)
// The senses decide whether the monster really hears it (walls and distance by walking route count).
public static class NoiseSystem
{
    public static event Action<Vector3, float, float> NoiseMade;

    public static void Make(Vector3 position, float loudness, float radius)
    {
        if (NoiseMade != null) NoiseMade(position, loudness, radius);
    }
}
