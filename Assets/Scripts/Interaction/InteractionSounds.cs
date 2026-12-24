using UnityEngine;

// The small sounds the player hears when using the world (all of them go through the
// "Efectos y ambiente" volume of the pause menu):
//   Door()       a wooden creak when a door opens or closes
//   Furniture()  a dull knock when a wardrobe, drawer or the fridge is opened
//   Pickup()     the click of an item going into the inventory
//   Drop()       the click of an item landing on the floor
//   Flashlight() the switch of the flashlight (F)
// Nothing has to be set up in the scene: each one plays in 3D at the position given and
// the object that carries the sound removes itself.
public static class InteractionSounds
{
    public static void Door(Vector3 position)
    {
        Play(ProceduralSounds.Creak(), position, 0.55f, 40f);
    }

    public static void Furniture(Vector3 position)
    {
        Play(ProceduralSounds.Click(), position, 0.5f, 20f);
    }

    public static void Pickup(Vector3 position)
    {
        Play(ProceduralSounds.Click(), position, 0.6f, 20f);
    }

    public static void Drop(Vector3 position)
    {
        Play(ProceduralSounds.Click(), position, 0.45f, 20f);
    }

    public static void Flashlight(Vector3 position)
    {
        Play(ProceduralSounds.Click(), position, 0.4f, 20f);
    }

    // Every interaction follows the saved SFX volume (AudioSettingsController.SfxScale).
    static void Play(AudioClip clip, Vector3 position, float volume, float maxDistance)
    {
        ProceduralSounds.PlayAt(clip, position, volume * AudioSettingsController.SfxScale, maxDistance);
    }
}
