using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The keyhole on the greenhouse exit door. Put it on a trigger collider at the keyhole.
/// When the key touches it, the key is taken out of the player's hand, slides into the
/// keyhole, turns, and On Unlocked fires (wire it to each door leaf's HingedDoor.Open).
///
/// The key slot's +Z must point into the door and its +Y up; the key's shaft points along its own +Z.
/// Testing: right-click this component while playing and pick "Test: Insert key".
/// </summary>
[RequireComponent(typeof(Collider))]
public class KeyLock : MonoBehaviour
{
    [SerializeField] private Rigidbody _key;
    [Tooltip("Where the key ends up. Make it a child of the door leaf so the key swings open with the door.")]
    [SerializeField] private Transform _keySlot;
    [Tooltip("Turned off when the key goes in, e.g. the key's grab interaction and MagicKey, so it can't be pulled out.")]
    [SerializeField] private Behaviour[] _disableOnInsert;
    [SerializeField] private GameObject[] _hideOnInsert;

    [Header("Animation")]
    [SerializeField] private float _alignSeconds = 0.35f;
    [Tooltip("How far in front of the keyhole the key lines up before sliding in, in metres.")]
    [SerializeField] private float _approachDistance = 0.06f;
    [SerializeField] private float _insertSeconds = 0.3f;
    [SerializeField] private float _turnAngle = 90f;
    [SerializeField] private float _turnSeconds = 0.5f;
    [Tooltip("Pause after the turn before the doors start opening.")]
    [SerializeField] private float _openDelay = 0.4f;

    [Header("Feedback")]
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _unlockClip;
    [Tooltip("Optional light that brightens as the key turns.")]
    [SerializeField] private Light _glow;
    [SerializeField] private float _glowIntensity = 1.2f;

    public UnityEvent OnUnlocked;

    public bool IsUnlocked { get; private set; }
    private bool _inserting;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (_key != null && other.attachedRigidbody == _key) Insert();
    }

    // Backup for the trigger: a held key is moved by script, so also check its position each frame.
    private void Update()
    {
        if (_inserting || IsUnlocked || _key == null || !_key.gameObject.activeInHierarchy) return;
        if (SeedSocket.Touches(_key.transform, GetComponent<Collider>())) Insert();
    }

    [ContextMenu("Test: Insert key")]
    public void Insert()
    {
        if (_inserting || IsUnlocked || !Application.isPlaying || _key == null || _keySlot == null) return;
        _inserting = true;
        StartCoroutine(InsertRoutine());
    }

    private IEnumerator InsertRoutine()
    {
        // Taking the grab away makes the hand let go; wait for the Grabbable to finish releasing.
        foreach (var b in _disableOnInsert) if (b != null) b.enabled = false;
        foreach (var g in _hideOnInsert) if (g != null) g.SetActive(false);
        _key.gameObject.SetActive(true);
        yield return null;
        yield return null;
        _key.isKinematic = true;
        _key.useGravity = false;

        Transform key = _key.transform;
        key.SetParent(_keySlot, true);
        Vector3 approach = new Vector3(0f, 0f, -_approachDistance);
        yield return Move(key, key.localPosition, approach, key.localRotation, Quaternion.identity, _alignSeconds);
        yield return Move(key, approach, Vector3.zero, Quaternion.identity, Quaternion.identity, _insertSeconds);

        if (_audio != null && _unlockClip != null) _audio.PlayOneShot(_unlockClip);
        Quaternion turned = Quaternion.Euler(0f, 0f, _turnAngle);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _turnSeconds))
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            key.localRotation = Quaternion.Slerp(Quaternion.identity, turned, e);
            if (_glow != null) _glow.intensity = _glowIntensity * e;
            yield return null;
        }
        key.localRotation = turned;
        if (_glow != null) _glow.intensity = _glowIntensity;

        yield return new WaitForSeconds(_openDelay);
        IsUnlocked = true;
        Debug.Log("[KeyLock] Unlocked.");
        OnUnlocked?.Invoke();
    }

    private static IEnumerator Move(Transform t, Vector3 fromPos, Vector3 toPos, Quaternion fromRot, Quaternion toRot, float seconds)
    {
        for (float a = 0f; a < 1f; a += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            float e = Mathf.SmoothStep(0f, 1f, a);
            t.localPosition = Vector3.Lerp(fromPos, toPos, e);
            t.localRotation = Quaternion.Slerp(fromRot, toRot, e);
            yield return null;
        }
        t.localPosition = toPos;
        t.localRotation = toRot;
    }
}
