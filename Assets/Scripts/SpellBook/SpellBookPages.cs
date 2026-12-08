using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The pages of the spellbook: one spread per spell, in game order. The Lumos spread is the
/// book's original writing. The other spreads are quads using the invisible-ink shader
/// (Custom/InvisibleInk): they start blank and the glowing ink fades in (_Permanent 0 -> 1)
/// when SpellBook raises OnSpellLearned for that spell. The book then flips to the new page.
///
/// Turning pages: touch the glowing corner tab on either side with a "poker" (right hand or
/// wand tip), or press X (next) / Y (previous) on the left controller while holding the book.
/// The tabs and buttons are switched on by SpellBookKeeper once the book has been picked up.
///
/// Testing: right-click while playing and pick "Test: Next page" / "Test: Previous page".
/// </summary>
public class SpellBookPages : MonoBehaviour
{
    [Serializable]
    public class Page
    {
        public string Spell;
        [Tooltip("Objects shown only while this page is open.")]
        public GameObject[] Content;
        [Tooltip("Invisible-ink renderers that fill in when the spell is learned. Empty = always written.")]
        public Renderer[] Ink;
    }

    [SerializeField] private SpellBook _spellBook;
    [SerializeField] private Page[] _pages;

    [Header("Ink")]
    [SerializeField] private float _inkFadeSeconds = 1.8f;
    [Tooltip("Flip to a spell's page when it is learned.")]
    [SerializeField] private bool _openToNewSpell = true;

    [Header("Turning")]
    [Tooltip("Pivot on the spine with a page under it, lying on the right-hand side at 0 degrees.")]
    [SerializeField] private Transform _flipPage;
    [SerializeField] private float _flipSeconds = 0.45f;
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _turnClip;

    [Header("Corner tabs")]
    [SerializeField] private Transform _previousTab;
    [SerializeField] private Transform _nextTab;
    [Tooltip("Things that press the tabs (right hand, wand tip).")]
    [SerializeField] private Transform[] _pokers;
    [SerializeField] private float _pokeRadius = 0.06f;

    /// <summary>Set by SpellBookKeeper: tabs and controller buttons only work once the book is owned.</summary>
    public bool TurningEnabled { get; set; }
    /// <summary>Set by SpellBookKeeper while the book is in the player's hand.</summary>
    public bool ButtonsEnabled { get; set; }

    public int CurrentPage { get; private set; }
    public int PageCount => _pages != null ? _pages.Length : 0;

    private static readonly int PermanentId = Shader.PropertyToID("_Permanent");
    private Material[][] _inkMaterials;
    private float[] _inkAmount;
    private Coroutine[] _inkRoutines;
    private Coroutine _turnRoutine;
    private int _pendingPage = -1;
    private bool _tabsArmed = true;

    private void Awake()
    {
        int n = PageCount;
        _inkMaterials = new Material[n][];
        _inkAmount = new float[n];
        _inkRoutines = new Coroutine[n];
        for (int i = 0; i < n; i++)
        {
            var ink = _pages[i].Ink ?? new Renderer[0];
            _inkMaterials[i] = new Material[ink.Length];
            for (int j = 0; j < ink.Length; j++)
            {
                if (ink[j] == null) continue;
                _inkMaterials[i][j] = ink[j].material; // per-page copy
                _inkMaterials[i][j].SetFloat(PermanentId, 0f);
            }
        }
        if (_flipPage != null) _flipPage.gameObject.SetActive(false);
        ShowPage(0);
    }

    private void OnEnable()
    {
        if (_spellBook == null) _spellBook = SpellBook.Instance;
        if (_spellBook != null) _spellBook.OnSpellLearned.AddListener(HandleLearned);
    }

    private void OnDisable()
    {
        if (_spellBook != null) _spellBook.OnSpellLearned.RemoveListener(HandleLearned);
    }

    private void Start()
    {
        if (_spellBook == null) return;
        for (int i = 0; i < PageCount; i++)
            if (_spellBook.IsLearned(_pages[i].Spell)) SetInk(i, 1f);
    }

    public int IndexOf(string spell)
    {
        for (int i = 0; i < PageCount; i++)
            if (string.Equals(_pages[i].Spell, spell, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private void HandleLearned(string spell)
    {
        int i = IndexOf(spell);
        if (i < 0) return;
        if (_openToNewSpell && i != CurrentPage) TurnTo(i);
        if (_inkRoutines[i] != null) StopCoroutine(_inkRoutines[i]);
        _inkRoutines[i] = StartCoroutine(InkIn(i, _openToNewSpell && i != CurrentPage ? _flipSeconds : 0f));
    }

    private IEnumerator InkIn(int page, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        while (_inkAmount[page] < 1f)
        {
            SetInk(page, Mathf.MoveTowards(_inkAmount[page], 1f, Time.deltaTime / Mathf.Max(0.01f, _inkFadeSeconds)));
            yield return null;
        }
        _inkRoutines[page] = null;
    }

    private void SetInk(int page, float amount)
    {
        _inkAmount[page] = amount;
        foreach (var m in _inkMaterials[page]) if (m != null) m.SetFloat(PermanentId, Mathf.SmoothStep(0f, 1f, amount));
    }

    [ContextMenu("Test: Next page")]
    public void NextPage() => TurnTo(Target() + 1);

    [ContextMenu("Test: Previous page")]
    public void PreviousPage() => TurnTo(Target() - 1);

    private int Target() => _pendingPage >= 0 ? _pendingPage : CurrentPage;

    public void TurnTo(int page)
    {
        if (!isActiveAndEnabled || PageCount == 0) return;
        page = Mathf.Clamp(page, 0, PageCount - 1);
        if (page == Target()) return;
        if (_turnRoutine != null) StopCoroutine(_turnRoutine);
        _turnRoutine = StartCoroutine(Turn(page));
    }

    private IEnumerator Turn(int page)
    {
        _pendingPage = page;
        bool forward = page > CurrentPage;
        if (_audio != null && _turnClip != null) _audio.PlayOneShot(_turnClip);
        if (_flipPage == null)
        {
            ShowPage(page);
        }
        else
        {
            _flipPage.gameObject.SetActive(true);
            bool swapped = false;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, _flipSeconds))
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                float angle = forward ? 180f * e : 180f * (1f - e);
                _flipPage.localRotation = Quaternion.Euler(0f, 0f, angle);
                if (!swapped && t >= 0.5f) { ShowPage(page); swapped = true; }
                yield return null;
            }
            if (!swapped) ShowPage(page);
            _flipPage.gameObject.SetActive(false);
        }
        _pendingPage = -1;
        _turnRoutine = null;
    }

    private void ShowPage(int page)
    {
        CurrentPage = page;
        for (int i = 0; i < PageCount; i++)
            if (_pages[i].Content != null)
                foreach (var go in _pages[i].Content) if (go != null) go.SetActive(i == page);
    }

    private void Update()
    {
        if (!TurningEnabled) return;

        if (ButtonsEnabled)
        {
            if (OVRInput.GetDown(OVRInput.RawButton.X)) NextPage();
            else if (OVRInput.GetDown(OVRInput.RawButton.Y)) PreviousPage();
        }

        if (_pokers == null || _pokers.Length == 0) return;
        float nearPrev = Nearest(_previousTab), nearNext = Nearest(_nextTab);
        if (_tabsArmed)
        {
            if (nearNext < _pokeRadius) { NextPage(); _tabsArmed = false; }
            else if (nearPrev < _pokeRadius) { PreviousPage(); _tabsArmed = false; }
        }
        else if (nearPrev > _pokeRadius * 1.8f && nearNext > _pokeRadius * 1.8f)
        {
            _tabsArmed = true;
        }
    }

    private float Nearest(Transform tab)
    {
        if (tab == null || !tab.gameObject.activeInHierarchy) return float.MaxValue;
        float best = float.MaxValue;
        foreach (var p in _pokers)
            if (p != null && p.gameObject.activeInHierarchy) best = Mathf.Min(best, Vector3.Distance(p.position, tab.position));
        return best;
    }

    private void OnDestroy()
    {
        if (_inkMaterials == null) return;
        foreach (var page in _inkMaterials) foreach (var m in page) if (m != null) Destroy(m);
    }
}
