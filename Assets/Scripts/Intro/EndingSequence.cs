using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The ending. Once the greenhouse exit door is unlocked and the player walks out through it,
/// the world fades to black while an alarm grows from quiet to loud. On black the message appears,
/// the alarm stops a few seconds later, and a Replay button reloads the game (back to the title).
///
/// Testing without a headset: right-click this component while playing and pick "Test: Trigger Ending".
/// </summary>
public class EndingSequence : MonoBehaviour
{
    [Header("Trigger")]
    [SerializeField] private KeyLock _lock;
    [Tooltip("The exit door. The ending starts once the head is this far past it (along its forward axis).")]
    [SerializeField] private Transform _exitDoor;
    [SerializeField] private float _outsideDistance = 1f;

    [Header("Player")]
    [SerializeField] private Transform _head;
    [SerializeField] private Behaviour[] _disableOnEnd;

    [Header("Fade")]
    [SerializeField] private Renderer _fadeSphere;
    [SerializeField] private float _fadeSeconds = 4f;

    [Header("Alarm")]
    [SerializeField] private AudioSource _alarm;
    [SerializeField] private float _alarmStartVolume = 0.05f;
    [SerializeField] private float _alarmMaxVolume = 1f;
    [Tooltip("How long the alarm keeps ringing after the screen is fully black.")]
    [SerializeField] private float _alarmAfterBlack = 3f;
    [SerializeField] private float _alarmFadeOut = 1.5f;

    [Header("Message")]
    [SerializeField] private Transform _contentRoot;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private float _distance = 2.4f;
    [SerializeField] private float _messageFadeIn = 0.8f;
    [SerializeField] private float _shake = 0.006f;

    [Header("Replay")]
    [SerializeField] private VrPointerButton _replay;
    [SerializeField] private float _replayDelay = 2f;

    private bool _unlocked;
    private bool _started;
    private Material _fadeMat;
    private Vector3 _messageBase;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        if (_fadeSphere != null)
        {
            _fadeMat = _fadeSphere.material;
            _fadeSphere.enabled = false;
        }
        if (_contentRoot != null) _contentRoot.gameObject.SetActive(false);
        if (_replay != null)
        {
            _replay.gameObject.SetActive(false);
            _replay.OnPressed.AddListener(Replay);
        }
        if (_lock != null) _lock.OnUnlocked.AddListener(() => _unlocked = true);
    }

    private void Update()
    {
        if (_head == null) return;
        if (_fadeSphere != null && _fadeSphere.enabled) _fadeSphere.transform.position = _head.position;

        if (!_started && _unlocked && _exitDoor != null
            && Vector3.Dot(_head.position - _exitDoor.position, _exitDoor.forward) > _outsideDistance)
            TriggerEnding();

        // A little urgent jitter on the message.
        if (_message != null && _message.gameObject.activeInHierarchy)
            _message.transform.localPosition = _messageBase + (Vector3)(Random.insideUnitCircle * _shake);
    }

    [ContextMenu("Test: Trigger Ending")]
    public void TriggerEnding()
    {
        if (_started || !Application.isPlaying) return;
        _started = true;
        StartCoroutine(Ending());
    }

    private IEnumerator Ending()
    {
        Debug.Log("[Ending] Player left the greenhouse - fading out.");
        var intro = FindAnyObjectByType<IntroSequence>();
        if (intro != null) intro.gameObject.SetActive(false);
        foreach (var b in _disableOnEnd) if (b != null) b.enabled = false;

        // Fade to black while the alarm swells.
        if (_alarm != null)
        {
            _alarm.volume = _alarmStartVolume;
            _alarm.loop = true;
            _alarm.Play();
        }
        if (_fadeSphere != null) _fadeSphere.enabled = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _fadeSeconds))
        {
            SetFade(Mathf.SmoothStep(0f, 1f, t));
            if (_alarm != null) _alarm.volume = Mathf.Lerp(_alarmStartVolume, _alarmMaxVolume, t * t);
            yield return null;
        }
        SetFade(1f);
        if (_alarm != null) _alarm.volume = _alarmMaxVolume;

        // Fully black: only the ending layer is drawn from here on.
        int layer = _contentRoot != null ? _contentRoot.gameObject.layer : 0;
        foreach (var cam in _head.root.GetComponentsInChildren<Camera>(true))
        {
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        if (_fadeSphere != null) _fadeSphere.enabled = false;

        PlaceInFront();
        _contentRoot.gameObject.SetActive(true);
        _messageBase = _message.transform.localPosition;
        for (float t = 0f; t < 1f; t += Time.deltaTime / _messageFadeIn)
        {
            _message.alpha = t;
            yield return null;
        }
        _message.alpha = 1f;

        // Let it ring a few more seconds, then fade it out so it isn't annoying.
        float waited = _messageFadeIn;
        float replayAt = _replayDelay;
        bool replayShown = false;
        float stopAt = Mathf.Max(0f, _alarmAfterBlack - waited);
        for (float t = 0f; t < stopAt; t += Time.deltaTime)
        {
            if (!replayShown && t >= replayAt) { ShowReplay(); replayShown = true; }
            yield return null;
        }
        if (_alarm != null)
        {
            float from = _alarm.volume;
            for (float t = 0f; t < 1f; t += Time.deltaTime / _alarmFadeOut)
            {
                _alarm.volume = Mathf.Lerp(from, 0f, t);
                yield return null;
            }
            _alarm.Stop();
        }
        if (!replayShown) ShowReplay();
    }

    private void ShowReplay()
    {
        if (_replay != null) _replay.gameObject.SetActive(true);
    }

    private void PlaceInFront()
    {
        if (_contentRoot == null) return;
        Vector3 fwd = _head.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        _contentRoot.position = _head.position + fwd * _distance;
        _contentRoot.rotation = Quaternion.LookRotation(fwd, Vector3.up);
    }

    private void SetFade(float alpha)
    {
        if (_fadeMat != null) _fadeMat.SetColor(BaseColorId, new Color(0f, 0f, 0f, alpha));
    }

    public void Replay()
    {
        Debug.Log("[Ending] Replay - reloading to the title screen.");
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
