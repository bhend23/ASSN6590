using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spell trails (Vefects Trails VFX). Lives on the wand next to WandCaster.
///   ShowTip(spell) / HideTip()  a small trail of the spell's element follows the wand tip while it is loaded
///   Bolt(spell, from, to)       a trail streaks from the tip to the target when the spell is cast
///   Attach(spell, parent)       a trail rides along on something that flies (the Ignis fireball)
/// The trail prefabs are sized for a big demo character, so widths are scaled down here, and the
/// screen-distortion layer is switched off (it is expensive on Quest).
/// </summary>
public class SpellVfx : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string Spell;
        public GameObject Trail;
        [Tooltip("Cast sound. Replaces the trail's own whoosh when set.")]
        public AudioClip Sound;
        [Tooltip("Play the sound where the bolt lands instead of at the wand tip.")]
        public bool SoundAtTarget;
    }

    public static SpellVfx Main { get; private set; }

    [SerializeField] private Transform _tip;
    [SerializeField] private Entry[] _trails;

    [Header("Bolt (cast)")]
    [Tooltip("Width multiplier for cast bolts (the prefabs are ~1 m wide).")]
    [SerializeField] private float _boltWidth = 0.1f;
    [SerializeField] private float _boltSpeed = 16f;
    [SerializeField] private float _boltArc = 0.3f;
    [SerializeField] private float _boltVolume = 0.5f;
    [SerializeField] private float _soundVolume = 0.9f;

    [Header("Tip (loaded)")]
    [SerializeField] private float _tipWidth = 0.035f;
    [Tooltip("Trail length in seconds while the spell is loaded.")]
    [SerializeField] private float _tipTrailSeconds = 0.35f;

    private readonly Dictionary<string, GameObject> _tipTrails = new Dictionary<string, GameObject>();
    private GameObject _activeTip;

    private void Awake()
    {
        Main = this;
        if (_tip == null)
        {
            var wand = GetComponent<WandCaster>();
            if (wand != null) _tip = wand.Tip;
        }
    }

    private void OnDestroy()
    {
        if (Main == this) Main = null;
    }

    private Entry EntryOf(string spell)
    {
        if (_trails == null || spell == null) return null;
        foreach (var e in _trails)
            if (e != null && string.Equals(e.Spell, spell, StringComparison.OrdinalIgnoreCase)) return e;
        return null;
    }

    private GameObject PrefabOf(string spell) => EntryOf(spell)?.Trail;

    private void PlaySound(AudioClip clip, Vector3 at)
    {
        if (clip == null) return;
        var go = new GameObject("SpellSound_" + clip.name);
        go.transform.position = at;
        var a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = _soundVolume;
        a.spatialBlend = 1f;
        a.minDistance = 1f;
        a.maxDistance = 20f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.Play();
        Destroy(go, clip.length + 0.1f);
    }

    /// <summary>Makes a trail instance with the distortion layer removed and widths scaled.</summary>
    private GameObject Spawn(string spell, Vector3 position, Transform parent, float width, float volume, float trailSeconds = -1f)
    {
        var prefab = PrefabOf(spell);
        if (prefab == null) return null;
        var go = Instantiate(prefab, position, Quaternion.identity, parent);
        foreach (var tr in go.GetComponentsInChildren<TrailRenderer>(true))
        {
            if (tr.name.Contains("Distortion")) { tr.gameObject.SetActive(false); continue; }
            tr.widthMultiplier *= width;
            tr.minVertexDistance = Mathf.Min(tr.minVertexDistance, 0.01f);
            if (trailSeconds > 0f) tr.time = Mathf.Min(tr.time, trailSeconds);
            tr.Clear();
        }
        var audio = go.GetComponent<AudioSource>();
        if (audio != null)
        {
            if (volume <= 0f) audio.enabled = false;
            else
            {
                audio.volume = volume;
                audio.spatialBlend = 1f;
                audio.minDistance = 0.5f;
                audio.maxDistance = 15f;
            }
        }
        return go;
    }

    // ---- Tip ----

    public void ShowTip(string spell)
    {
        HideTip();
        if (_tip == null) return;
        if (!_tipTrails.TryGetValue(spell, out var go) || go == null)
        {
            go = Spawn(spell, _tip.position, _tip, _tipWidth, 0f, _tipTrailSeconds);
            if (go == null) return;
            go.transform.localPosition = Vector3.zero;
            _tipTrails[spell] = go;
        }
        go.SetActive(true);
        foreach (var tr in go.GetComponentsInChildren<TrailRenderer>()) tr.Clear();
        _activeTip = go;
    }

    public void HideTip()
    {
        if (_activeTip != null) _activeTip.SetActive(false);
        _activeTip = null;
    }

    // ---- Bolt ----

    public void Bolt(string spell, Vector3 to)
    {
        if (_tip != null) Bolt(spell, _tip.position, to);
    }

    public void Bolt(string spell, Vector3 from, Vector3 to)
    {
        var e = EntryOf(spell);
        bool hasSound = e != null && e.Sound != null;
        if (hasSound && !e.SoundAtTarget) PlaySound(e.Sound, from);
        var go = Spawn(spell, from, null, _boltWidth, hasSound ? 0f : _boltVolume);
        if (go != null) StartCoroutine(Fly(go, from, to, hasSound && e.SoundAtTarget ? e.Sound : null));
        else if (hasSound && e.SoundAtTarget) PlaySound(e.Sound, to);
    }

    private IEnumerator Fly(GameObject go, Vector3 from, Vector3 to, AudioClip arriveSound)
    {
        float duration = Mathf.Clamp(Vector3.Distance(from, to) / Mathf.Max(0.1f, _boltSpeed), 0.12f, 0.8f);
        Vector3 side = Vector3.Cross(to - from, Vector3.up).normalized;
        Vector3 bend = (Vector3.up * 0.6f + side * 0.4f) * _boltArc;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            if (go == null) yield break;
            go.transform.position = Vector3.Lerp(from, to, t) + bend * Mathf.Sin(t * Mathf.PI);
            yield return null;
        }
        if (go == null) yield break;
        go.transform.position = to;
        PlaySound(arriveSound, to);
        var audio = go.GetComponent<AudioSource>();
        float life = 0f;
        foreach (var tr in go.GetComponentsInChildren<TrailRenderer>()) life = Mathf.Max(life, tr.time);
        // Let the trail catch up and fade, then clean up.
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            if (go == null) yield break;
            if (audio != null) audio.volume = _boltVolume * (1f - t / life);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---- Attach ----

    /// <summary>Puts a trail on a flying object (e.g. the fireball). It is destroyed with it.</summary>
    public void Attach(string spell, Transform parent)
    {
        var e = EntryOf(spell);
        bool hasSound = e != null && e.Sound != null;
        if (hasSound) PlaySound(e.Sound, parent.position);
        var go = Spawn(spell, parent.position, parent, _boltWidth, hasSound ? 0f : _boltVolume);
        if (go != null) go.transform.localPosition = Vector3.zero;
    }
}
