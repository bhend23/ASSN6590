using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Letter-stone lock: the player touches stones to spell the answer.
/// A wrong letter clears what they've typed. Spelling the whole word fires OnSolved.
/// Every LetterTile under this object is a stone. Hands are found automatically from the
/// OVRCameraRig; add more "touchers" (e.g. fingertips) in Extra Touchers if you want.
/// </summary>
public class WordLock : MonoBehaviour
{
    [SerializeField] private string _answer = "EMBER";
    [Tooltip("How close (meters) a hand must get to a stone to press it.")]
    [SerializeField] private float _touchRadius = 0.1f;
    [SerializeField] private Transform[] _extraTouchers;

    [Header("Feedback (optional)")]
    [Tooltip("Shows progress like  E M _ _ _")]
    [SerializeField] private TMP_Text _progressText;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _pressClip;
    [SerializeField] private AudioClip _wrongClip;
    [SerializeField] private AudioClip _solvedClip;
    [SerializeField, Range(0f, 1f)] private float _pressHaptic = 0.3f;
    [SerializeField, Range(0f, 1f)] private float _wrongHaptic = 1f;

    public UnityEvent OnSolved;

    public bool IsSolved { get; private set; }

    private readonly List<Transform> _touchers = new List<Transform>();
    private LetterTile[] _tiles;
    private string _typed = "";

    private void Awake()
    {
        _answer = _answer.ToUpperInvariant().Replace(" ", "");
        _tiles = GetComponentsInChildren<LetterTile>();

        var rig = FindFirstObjectByType<OVRCameraRig>();
        if (rig != null)
        {
            _touchers.Add(rig.leftHandAnchor);
            _touchers.Add(rig.rightHandAnchor);
        }
        else
        {
            Debug.LogWarning("WordLock: no OVRCameraRig found, only Extra Touchers can press stones.");
        }
        if (_extraTouchers != null) _touchers.AddRange(_extraTouchers);

        UpdateProgressText();
    }

    private void Update()
    {
        if (IsSolved) return;

        foreach (var tile in _tiles)
        {
            bool touching = IsTouched(tile);
            if (touching && !tile.WasTouching) Press(tile); // only on the moment of contact
            tile.WasTouching = touching;
        }
    }

    private bool IsTouched(LetterTile tile)
    {
        foreach (var t in _touchers)
        {
            if (t == null) continue;
            Vector3 p = t.position;
            if ((tile.ClosestPoint(p) - p).sqrMagnitude <= _touchRadius * _touchRadius) return true;
        }
        return false;
    }

    private void Press(LetterTile tile)
    {
        tile.PlayPress();

        if (tile.Letter == _answer[_typed.Length])
        {
            _typed += tile.Letter;
            Play(_pressClip);
            Pulse(_pressHaptic);
            UpdateProgressText();
            if (_typed.Length == _answer.Length) Solve();
        }
        else
        {
            _typed = "";
            Play(_wrongClip);
            Pulse(_wrongHaptic);
            UpdateProgressText();
        }
    }

    private void Solve()
    {
        IsSolved = true;
        Play(_solvedClip);
        OnSolved?.Invoke();
    }

    private void UpdateProgressText()
    {
        if (_progressText == null) return;
        var chars = new string[_answer.Length];
        for (int i = 0; i < _answer.Length; i++) chars[i] = i < _typed.Length ? _typed[i].ToString() : "_";
        _progressText.text = string.Join(" ", chars);
    }

    private void Play(AudioClip clip)
    {
        if (_audioSource != null && clip != null) _audioSource.PlayOneShot(clip);
    }

    private void Pulse(float strength)
    {
        if (strength > 0f) StartCoroutine(PulseRoutine(strength));
    }

    private IEnumerator PulseRoutine(float strength)
    {
        OVRInput.SetControllerVibration(1f, strength, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(1f, strength, OVRInput.Controller.RTouch);
        yield return new WaitForSeconds(0.12f);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
    }
}
