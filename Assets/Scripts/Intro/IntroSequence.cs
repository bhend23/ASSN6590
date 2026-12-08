using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Title screen and opening cutscene.
///
/// At start the world is hidden (the eye cameras only draw the Intro layer, on black) and the
/// title "A Mage's Story" floats in front of the player with sparkles, orbiting trails and
/// shimmering letters. Point a controller at Play and pull the trigger (or touch it with a hand)
/// to begin: everything fades to black, the story lines appear one by one, then the world fades
/// in with the player looking at the chess board.
///
/// Testing without a headset: right-click this component while playing and pick "Test: Press Play".
/// </summary>
public class IntroSequence : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightHand;
    [Tooltip("Turned off during the intro so the player can't walk around (e.g. FirstPersonLocomotor).")]
    [SerializeField] private Behaviour[] _disableDuringIntro;
    [SerializeField] private bool _playIntro = true;

    [Header("Title")]
    [SerializeField] private Transform _titleRoot;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private float _titleDistance = 2.4f;
    [SerializeField] private Gradient _titleShimmer;
    [SerializeField] private float _letterWave = 0.012f;
    [Tooltip("Trail prefabs that orbit the title (Vefects trails).")]
    [SerializeField] private GameObject[] _orbitTrails;
    [SerializeField] private float _orbitWidth = 0.035f;

    [Header("Play button")]
    [SerializeField] private Collider _playButton;
    [SerializeField] private Transform _playVisual;
    [SerializeField] private Renderer _playFrame;
    [SerializeField] private LineRenderer _leftLaser;
    [SerializeField] private LineRenderer _rightLaser;
    [SerializeField] private Color _frameIdle = new Color(0.35f, 0.15f, 0.6f, 0.55f);
    [SerializeField] private Color _frameHover = new Color(0.9f, 0.6f, 1f, 0.85f);

    [Header("Story")]
    [SerializeField] private TMP_Text _storyText;
    [SerializeField, TextArea] private string[] _lines =
    {
        "You can't remember who you are...",
        "All you know is that you must escape.",
        "You wake up staring at a chess board.\nYou know you must win."
    };
    [SerializeField] private float _lineFadeIn = 1.2f;
    [SerializeField] private float _lineHold = 2.8f;
    [SerializeField] private float _lineFadeOut = 1.2f;
    [SerializeField] private float _lineGap = 0.6f;

    [Header("Fade")]
    [Tooltip("Inside-out black sphere around the head, used to fade the world in and out.")]
    [SerializeField] private Renderer _fadeSphere;
    [SerializeField] private float _fadeToBlackSeconds = 1f;
    [SerializeField] private float _worldFadeInSeconds = 2.5f;

    [Header("Audio (optional)")]
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _playClip;

    public bool IsPlaying { get; private set; } = true;

    private const string IntroLayerName = "Intro";
    private Camera[] _cameras;
    private int[] _savedMasks;
    private CameraClearFlags[] _savedClear;
    private Color[] _savedBackground;
    private Material _fadeMat;
    private bool _started;
    private bool _hovered;
    private Vector3 _playBaseScale;
    private Transform[] _orbiters;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        if (_fadeSphere != null)
        {
            _fadeMat = _fadeSphere.material;
            SetFade(0f);
        }
        if (_playVisual != null) _playBaseScale = _playVisual.localScale;
        if (_storyText != null) { _storyText.text = ""; _storyText.alpha = 0f; }
    }

    private IEnumerator Start()
    {
        if (!_playIntro)
        {
            gameObject.SetActive(false);
            IsPlaying = false;
            yield break;
        }

        HideWorld(true);
        foreach (var b in _disableDuringIntro) if (b != null) b.enabled = false;
        SpawnOrbiters();
        if (_titleRoot != null) _titleRoot.gameObject.SetActive(true);

        // Give head tracking a moment, then put the title in front of the player.
        yield return null;
        yield return new WaitForSeconds(0.3f);
        PlaceInFront(_titleRoot, _titleDistance);
        PlaceInFront(_storyText != null ? _storyText.transform : null, _titleDistance);
    }

    private void Update()
    {
        if (!IsPlaying) return;
        AnimateTitle();
        AnimateOrbiters();
        if (!_started) UpdatePlayButton();
        if (_fadeSphere != null && _head != null) _fadeSphere.transform.position = _head.position;
    }

    // ---- World visibility ----

    private void HideWorld(bool hide)
    {
        int introLayer = LayerMask.NameToLayer(IntroLayerName);
        if (_cameras == null)
        {
            Transform rigRoot = _head != null ? _head.root : null;
            _cameras = rigRoot != null ? rigRoot.GetComponentsInChildren<Camera>(true) : Camera.allCameras;
            _savedMasks = new int[_cameras.Length];
            _savedClear = new CameraClearFlags[_cameras.Length];
            _savedBackground = new Color[_cameras.Length];
            for (int i = 0; i < _cameras.Length; i++)
            {
                _savedMasks[i] = _cameras[i].cullingMask;
                _savedClear[i] = _cameras[i].clearFlags;
                _savedBackground[i] = _cameras[i].backgroundColor;
            }
        }
        for (int i = 0; i < _cameras.Length; i++)
        {
            var c = _cameras[i];
            if (c == null) continue;
            if (hide)
            {
                c.cullingMask = introLayer >= 0 ? 1 << introLayer : 0;
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
            }
            else
            {
                c.cullingMask = _savedMasks[i];
                c.clearFlags = _savedClear[i];
                c.backgroundColor = _savedBackground[i];
            }
        }
    }

    private void PlaceInFront(Transform t, float distance)
    {
        if (t == null || _head == null) return;
        Vector3 fwd = _head.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        t.position = _head.position + fwd * distance;
        t.rotation = Quaternion.LookRotation(fwd, Vector3.up);
    }

    private void SetFade(float alpha)
    {
        if (_fadeMat == null) return;
        _fadeSphere.enabled = alpha > 0.001f;
        _fadeMat.SetColor(BaseColorId, new Color(0f, 0f, 0f, alpha));
    }

    // ---- Title effects ----

    private void AnimateTitle()
    {
        if (_title == null || !_title.gameObject.activeInHierarchy) return;
        _title.ForceMeshUpdate();
        var info = _title.textInfo;
        float t = Time.time;
        for (int i = 0; i < info.characterCount; i++)
        {
            var ch = info.characterInfo[i];
            if (!ch.isVisible) continue;
            int mi = ch.materialReferenceIndex, vi = ch.vertexIndex;
            var verts = info.meshInfo[mi].vertices;
            var cols = info.meshInfo[mi].colors32;
            Vector3 offset = Vector3.up * Mathf.Sin(t * 1.6f + i * 0.45f) * _letterWave;
            Color c = _titleShimmer != null ? _titleShimmer.Evaluate(Mathf.Repeat(t * 0.12f + i * 0.04f, 1f)) : Color.white;
            for (int v = 0; v < 4; v++)
            {
                verts[vi + v] += offset;
                cols[vi + v] = c;
            }
        }
        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
            info.meshInfo[m].mesh.colors32 = info.meshInfo[m].colors32;
            _title.UpdateGeometry(info.meshInfo[m].mesh, m);
        }
    }

    private void SpawnOrbiters()
    {
        if (_orbitTrails == null || _titleRoot == null) return;
        _orbiters = new Transform[_orbitTrails.Length];
        int layer = LayerMask.NameToLayer(IntroLayerName);
        for (int i = 0; i < _orbitTrails.Length; i++)
        {
            if (_orbitTrails[i] == null) continue;
            var go = Instantiate(_orbitTrails[i], _titleRoot);
            foreach (var tr in go.GetComponentsInChildren<TrailRenderer>(true))
            {
                if (tr.name.Contains("Distortion")) { tr.gameObject.SetActive(false); continue; }
                tr.widthMultiplier *= _orbitWidth;
                tr.time = Mathf.Min(tr.time, 0.9f);
            }
            var a = go.GetComponent<AudioSource>();
            if (a != null) a.enabled = false;
            if (layer >= 0) foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            _orbiters[i] = go.transform;
        }
    }

    private void AnimateOrbiters()
    {
        if (_orbiters == null) return;
        float t = Time.time;
        for (int i = 0; i < _orbiters.Length; i++)
        {
            if (_orbiters[i] == null) continue;
            float phase = t * (0.9f + 0.25f * i) + i * Mathf.PI;
            // A tilted ellipse around the title, passing in front and behind the letters.
            _orbiters[i].localPosition = new Vector3(Mathf.Cos(phase) * 0.95f,
                                                     Mathf.Sin(phase * 2f) * 0.12f + (i == 0 ? 0.05f : -0.05f),
                                                     Mathf.Sin(phase) * 0.3f);
        }
    }

    // ---- Play button ----

    private void UpdatePlayButton()
    {
        if (_playButton == null) return;
        bool leftHit = Laser(_leftHand, _leftLaser, out bool _);
        bool rightHit = Laser(_rightHand, _rightLaser, out bool _);
        bool poke = Touching(_leftHand) || Touching(_rightHand);
        bool hover = leftHit || rightHit || poke;

        if (hover != _hovered)
        {
            _hovered = hover;
            if (hover) OVRInput.SetControllerVibration(0.5f, 0.2f, rightHit ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch);
            else { OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch); OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch); }
        }
        if (_playVisual != null)
            _playVisual.localScale = Vector3.Lerp(_playVisual.localScale, _playBaseScale * (hover ? 1.12f : 1f), Time.deltaTime * 10f);
        if (_playFrame != null)
            _playFrame.material.SetColor(BaseColorId, Color.Lerp(_frameIdle, _frameHover, hover ? 0.5f + 0.5f * Mathf.Sin(Time.time * 6f) : 0f));

        bool pressed = poke
            || (rightHit && (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.RHand)))
            || (leftHit && (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch) || OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.LHand)));
        if (pressed) Play();
    }

    private bool Laser(Transform hand, LineRenderer line, out bool valid)
    {
        valid = hand != null && hand.gameObject.activeInHierarchy && hand.position != Vector3.zero;
        if (!valid)
        {
            if (line != null) line.enabled = false;
            return false;
        }
        var ray = new Ray(hand.position, hand.forward);
        bool hit = _playButton.Raycast(ray, out RaycastHit info, 10f);
        if (line != null)
        {
            line.enabled = true;
            line.SetPosition(0, hand.position);
            line.SetPosition(1, hit ? info.point : hand.position + hand.forward * 3f);
            var c = hit ? new Color(1f, 0.85f, 0.4f, 0.9f) : new Color(0.7f, 0.6f, 1f, 0.35f);
            line.startColor = c; line.endColor = new Color(c.r, c.g, c.b, 0f);
        }
        return hit;
    }

    private bool Touching(Transform hand)
    {
        if (hand == null || hand.position == Vector3.zero) return false;
        return _playButton.bounds.Contains(hand.position);
    }

    [ContextMenu("Test: Press Play")]
    public void Play()
    {
        if (_started || !Application.isPlaying) return;
        _started = true;
        if (_audio != null && _playClip != null) _audio.PlayOneShot(_playClip);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
        StartCoroutine(Cutscene());
    }

    // ---- Cutscene ----

    private IEnumerator Cutscene()
    {
        Debug.Log("[Intro] Play pressed - starting the cutscene.");
        if (_leftLaser != null) _leftLaser.enabled = false;
        if (_rightLaser != null) _rightLaser.enabled = false;

        // Fade to black, then drop the title.
        yield return Fade(0f, 1f, _fadeToBlackSeconds);
        if (_titleRoot != null) _titleRoot.gameObject.SetActive(false);
        if (_playVisual != null) _playVisual.gameObject.SetActive(false);
        if (_playButton != null) _playButton.enabled = false;
        yield return new WaitForSeconds(0.4f);
        SetFade(0f); // the world is still hidden, so this stays black

        foreach (var line in _lines)
        {
            PlaceInFront(_storyText.transform, _titleDistance);
            _storyText.text = line;
            yield return FadeText(0f, 1f, _lineFadeIn);
            yield return new WaitForSeconds(_lineHold);
            yield return FadeText(1f, 0f, _lineFadeOut);
            yield return new WaitForSeconds(_lineGap);
        }

        // Bring the world back behind a black fade, then fade it in.
        SetFade(1f);
        HideWorld(false);
        foreach (var b in _disableDuringIntro) if (b != null) b.enabled = true;
        yield return null;
        yield return Fade(1f, 0f, _worldFadeInSeconds);

        IsPlaying = false;
        Debug.Log("[Intro] Done - the game begins.");
        gameObject.SetActive(false);
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            SetFade(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        SetFade(to);
    }

    private IEnumerator FadeText(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            _storyText.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        _storyText.alpha = to;
    }
}
