using System.Collections.Generic;
using UnityEngine;

// At the start of the level it picks one random KeyContainer to hold the key and hides
// the Key_Pickup object (the key is found by searching the container). Key_Pickup stays
// in the scene because it is what reappears if the player drops the key later.
public class KeySpawner : MonoBehaviour
{
    public List<KeyContainer> containers = new List<KeyContainer>();
    public GameObject keyPickup;

    void Start()
    {
        containers.RemoveAll(c => c == null);
        if (containers.Count == 0) return; // nothing to choose from: leave the key where it is

        KeyContainer chosen = containers[Random.Range(0, containers.Count)];
        chosen.holdsKey = true;

        if (keyPickup != null)
        {
            keyPickup.SetActive(false);
        }
    }
}
