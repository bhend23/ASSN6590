using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The classroom exit door, sealed by magic until the glowing book has been translated.
///
/// Unseal() is wired to the book's Translatable.OnTranslated. TryOpen() is what the Alohomora
/// spell calls: it opens the door (HingedDoor.Open) once the seal is lifted, and before that it
/// is ignored with a log message. Touching the door while it is sealed shows a short hint.
///
/// Put this on the door next to HingedDoor. The door needs a trigger collider slightly bigger
/// than the door itself so the player's hands are noticed when they touch it.
/// </summary>
[RequireComponent(typeof(HingedDoor))]
public class SealedDoor : MonoBehaviour
{
    [Tooltip("The door that swings open. Uses the HingedDoor on this object if empty.")]
    [SerializeField] private HingedDoor _door;

    [Header("Hint")]
    [SerializeField] private string _hint = "The door is sealed by magic…";
    [Tooltip("Player head (CenterEyeAnchor). Uses the main camera if empty.")]
    [SerializeField] private Transform _head;
    [Tooltip("Top of the player rig. Only colliders under it (hands, controllers, body) count as touching the door.")]
    [SerializeField] private Transform _playerRoot;
    [SerializeField] private float _hintSeconds = 3f;
    [Tooltip("Seconds before the hint can show again.")]
    [SerializeField] private float _hintCooldown = 5f;
    [SerializeField] private Color _hintColor = new Color(0.75f, 0.85f, 1f);
    [SerializeField] private AudioClip _sealedClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

    public UnityEvent OnUnsealed;

    public bool IsUnsealed { get; private set; }
    public bool IsOpen => _door != null && _door.IsOpen;

    private float _nextHintTime;
    private GameObject _hintObject;

    private void Awake()
    {
        if (_door == null) _door = GetComponent<HingedDoor>();
    }

    /// <summary>Wire to the book's Translatable.OnTranslated. Lifts the seal.</summary>
    public void Unseal()
    {
        if (IsUnsealed) return;
        IsUnsealed = true;
        Debug.Log("[SealedDoor] The seal on the exit door is lifted - Alohomora will open it now.");
        OnUnsealed?.Invoke();
    }

    /// <summary>Call this from the Alohomora spell. Opens the door if the seal has been lifted.</summary>
    public void TryOpen()
    {
        if (IsOpen)
        {
            Debug.Log("[SealedDoor] The door is already open - ignored.");
            return;
        }
        if (!IsUnsealed)
        {
            Debug.Log("[SealedDoor] Tried to open the door before the book was translated - ignored.");
            return;
        }
        OpenDoor();
    }

    [ContextMenu("Test: Try open")]
    private void TestTryOpen()
    {
        if (!Application.isPlaying) { Debug.Log("[SealedDoor] Enter Play mode to test."); return; }
        TryOpen();
    }

    /// <summary>Testing only: opens the door even while it is sealed.</summary>
    [ContextMenu("Test: Open")]
    private void TestOpen()
    {
        if (!Application.isPlaying) { Debug.Log("[SealedDoor] Enter Play mode to test."); return; }
        Debug.Log("[SealedDoor] Test: opening the door, ignoring the seal.");
        OpenDoor();
    }

    private void OpenDoor()
    {
        HideHint();
        Debug.Log("[SealedDoor] Opening the exit door.");
        _door.Open();
    }

    // The player's hand (or body) reached the door.
    private void OnTriggerEnter(Collider other)
    {
        if (IsUnsealed || IsOpen || !IsPlayer(other)) return;
        if (Time.time < _nextHintTime) return;
        _nextHintTime = Time.time + _hintCooldown;
        Debug.Log("[SealedDoor] Player touched the sealed door.");
        ShowHint();
    }

    private bool IsPlayer(Collider other)
    {
        Transform root = _playerRoot != null ? _playerRoot : (Head() != null ? Head().root : null);
        return root != null && other.transform.IsChildOf(root);
    }

    private void ShowHint()
    {
        Transform head = Head();
        if (head == null) return;
        if (_sealedClip != null) AudioSource.PlayClipAtPoint(_sealedClip, transform.position, _volume);
        HideHint();
        StartCoroutine(HintRoutine(head));
    }

    private void HideHint()
    {
        if (_hintObject != null) Destroy(_hintObject);
        _hintObject = null;
    }

    // Floats the hint just in front of the door, at eye height, facing the player.
    private IEnumerator HintRoutine(Transform head)
    {
        _hintObject = new GameObject("SealedDoorHint");
        var text = _hintObject.AddComponent<TextMeshPro>();
        text.text = _hint;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 0.5f;
        text.fontStyle = FontStyles.Italic;
        text.color = _hintColor;
        text.rectTransform.sizeDelta = new Vector2(1.4f, 0.3f);

        Bounds b = DoorBounds();
        Vector3 toPlayer = Vector3.ProjectOnPlane(head.position - b.center, Vector3.up).normalized;
        Vector3 start = new Vector3(b.center.x, head.position.y - 0.1f, b.center.z) + toPlayer * 0.4f;
        GameObject hint = _hintObject;

        for (float t = 0f; t < 1f && hint != null; t += Time.deltaTime / Mathf.Max(0.1f, _hintSeconds))
        {
            hint.transform.position = start + Vector3.up * (0.06f * t);
            hint.transform.rotation = Quaternion.LookRotation(hint.transform.position - head.position);
            text.alpha = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.3f);
            yield return null;
        }
        if (hint != null) Destroy(hint);
    }

    private Bounds DoorBounds()
    {
        var r = GetComponent<Renderer>();
        return r != null ? r.bounds : new Bounds(transform.position, Vector3.one);
    }

    private Transform Head()
    {
        if (_head != null) return _head;
        return Camera.main != null ? Camera.main.transform : null;
    }
}
