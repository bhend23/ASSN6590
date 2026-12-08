using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// While the vines still cover the spell room door, touching them (head or either hand inside
/// the area) floats "Thick vines block the way..." in front of the door, at most once every few
/// seconds - the same hint as SealedDoor. Once the vines have burned it stays quiet.
///
/// Uses a distance check, not a collider, so it never gets in the way of spells.
///
/// Testing: right-click while playing and pick "Test: Touch vine door".
/// </summary>
public class VineDoorHint : MonoBehaviour
{
    [SerializeField] private BurningVines _vines;
    [Tooltip("Area in front of the door, in this object's space.")]
    [SerializeField] private Vector3 _areaSize = new Vector3(2.3f, 2.6f, 0.9f);
    [Tooltip("Head and hands. Leave empty to use the main camera only.")]
    [SerializeField] private Transform[] _touchers;
    [SerializeField] private Transform _head;
    [TextArea] [SerializeField] private string _hint = "Thick vines block the way…";
    [SerializeField] private float _hintCooldown = 5f;
    [SerializeField] private float _hintSeconds = 3f;
    [SerializeField] private Color _hintColor = new Color(0.75f, 0.85f, 1f, 1f);
    [SerializeField] private AudioClip _clip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

    private float _nextHintTime;
    private GameObject _hintObject;

    private Transform Head => _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);

    private void Update()
    {
        if (_vines != null && _vines.IsBurned) return;
        if (Time.time < _nextHintTime) return;
        if (_touchers != null && _touchers.Length > 0)
        {
            foreach (var t in _touchers)
                if (t != null && t.gameObject.activeInHierarchy && Inside(t.position)) { Touch(); return; }
        }
        else if (Head != null && Inside(Head.position)) Touch();
    }

    private bool Inside(Vector3 world)
    {
        Vector3 local = transform.InverseTransformPoint(world);
        Vector3 h = _areaSize * 0.5f;
        return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y - h.y) <= h.y && Mathf.Abs(local.z) <= h.z;
    }

    private void Touch()
    {
        _nextHintTime = Time.time + _hintCooldown;
        Debug.Log("[VineDoorHint] Player touched the vines.");
        ShowHint();
    }

    [ContextMenu("Test: Touch vine door")]
    private void TestTouch()
    {
        if (!Application.isPlaying) { Debug.Log("[VineDoorHint] Enter Play mode first."); return; }
        if (_vines != null && _vines.IsBurned) { Debug.Log("[VineDoorHint] The vines have burned; no hint."); return; }
        if (Time.time < _nextHintTime) { Debug.Log("[VineDoorHint] Still cooling down."); return; }
        Touch();
    }

    private void ShowHint()
    {
        Transform head = Head;
        if (head == null) return;
        if (_clip != null) AudioSource.PlayClipAtPoint(_clip, transform.position, _volume);
        if (_hintObject != null) Destroy(_hintObject);
        StartCoroutine(HintRoutine(head));
    }

    // Floats the hint just in front of the door, at eye height, facing the player.
    private IEnumerator HintRoutine(Transform head)
    {
        _hintObject = new GameObject("VineDoorHint_Text");
        var text = _hintObject.AddComponent<TextMeshPro>();
        text.text = _hint;
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 0.5f;
        text.fontStyle = FontStyles.Italic;
        text.color = _hintColor;
        text.rectTransform.sizeDelta = new Vector2(1.4f, 0.3f);

        Vector3 center = transform.position;
        Vector3 toPlayer = Vector3.ProjectOnPlane(head.position - center, Vector3.up).normalized;
        Vector3 start = new Vector3(center.x, head.position.y - 0.1f, center.z) + toPlayer * 0.4f;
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.5f);
        Gizmos.DrawWireCube(new Vector3(0f, _areaSize.y * 0.5f, 0f), _areaSize);
    }
}
