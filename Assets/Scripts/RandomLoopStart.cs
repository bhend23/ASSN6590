using UnityEngine;

/// <summary>
/// Starts a looping AudioSource at a random point in its clip, so many copies of the same loop
/// (e.g. candle crackle) don't play in sync. Plays whenever the object is enabled.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class RandomLoopStart : MonoBehaviour
{
    private void OnEnable()
    {
        var a = GetComponent<AudioSource>();
        if (a.clip == null) return;
        a.loop = true;
        a.time = Random.Range(0f, a.clip.length * 0.95f);
        a.pitch = Random.Range(0.94f, 1.06f);
        a.Play();
    }
}
