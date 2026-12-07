using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The Starbloom pot. Put it on the pot object, so a spell that hits any part of the pot can find it with
/// hit.collider.GetComponentInParent&lt;GrowingPlant&gt;(). The plant goes through five stages, each a child
/// object shown on its own: Soil, Sprout, Tall Stem, Closed Bud, Open Flower.
///
///   PlantSeed()      the seed goes into the soil (called by SeedSocket)        -> Soil
///   ReceiveWater()   Water spell (ignored until Water is learned)
///   ReceiveLight()   Lumos spell
///                    seed + water + light, in any order                         -> Sprout (OnSprouted)
///   Grow()           Grow spell, once sprouted and Grow is learned              -> Tall Stem, Closed Bud, Open Flower (OnBloomed)
///
/// Wire OnSprouted to the gardening book's StandBook.RevealHidden so the Grow page appears, and
/// OnBloomed to whatever reveals the key. Calls that come too early are ignored with a log message.
///
/// Each stage can be swapped for any model: put it under that stage's object. A stage's Grow Part
/// (if set) grows from Grow From scale when the stage appears; a PetalOpener on the stage opens its
/// petals. Outside Play mode, right-click > "Preview: Next stage" / "Preview: Empty pot" step
/// through the stages to look at or edit them.
/// </summary>
public class GrowingPlant : MonoBehaviour
{
    [Serializable]
    public class Stage
    {
        public string name;
        public GameObject root;
        [Tooltip("Part that grows into place when this stage appears (e.g. the stem). Empty = the whole stage just appears.")]
        public Transform growPart;
        [Tooltip("Scale the Grow Part starts at, as a fraction of its normal size.")]
        public Vector3 growFrom = new Vector3(0.2f, 0.2f, 0.2f);
        [Tooltip("Seconds the stage takes to grow in.")]
        public float seconds = 1.5f;
    }

    private const int Soil = 0, Sprout = 1, TallStem = 2, ClosedBud = 3, OpenFlower = 4;

    [Tooltip("Soil, Sprout, Tall Stem, Closed Bud, Open Flower - in that order.")]
    [SerializeField] private Stage[] _stages = new Stage[5];
    [Header("Learned from")]
    [Tooltip("The fountain's Water SpellSource. ReceiveWater() is ignored until it has been learned. Empty = no check.")]
    [SerializeField] private SpellSource _waterLearnedFrom;
    [Tooltip("The book's Grow SpellSource. Grow() is ignored until it has been learned. Empty = no check.")]
    [SerializeField] private SpellSource _growLearnedFrom;

    [Header("Feedback")]
    [Tooltip("Shown once the pot has been watered (e.g. damp soil).")]
    [SerializeField] private GameObject _wetSoil;
    [Tooltip("Shown once the pot has been given light (e.g. a sunbeam).")]
    [SerializeField] private GameObject _sunbeam;
    [Tooltip("Pause between Tall Stem, Closed Bud and Open Flower when Grow is cast.")]
    [SerializeField] private float _pauseBetweenStages = 0.6f;
    [Tooltip("Optional sound played each time the plant reaches a new stage.")]
    [SerializeField] private AudioClip _growClip;
    [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

    public UnityEvent OnSeedPlanted;
    public UnityEvent OnSprouted;
    public UnityEvent OnBloomed;

    /// <summary>-1 = nothing planted yet, otherwise the index of the stage being shown.</summary>
    public int CurrentStage { get; private set; } = -1;
    public bool IsWatered { get; private set; }
    public bool HasSunlight { get; private set; }
    public bool IsGrowing { get; private set; }

    private void Start()
    {
        CurrentStage = -1;
        ShowOnly(-1);
        if (_wetSoil != null) _wetSoil.SetActive(false);
        if (_sunbeam != null) _sunbeam.SetActive(false);
    }

    [ContextMenu("Test: Plant seed")]
    public void PlantSeed()
    {
        if (CurrentStage >= Soil) { Debug.Log("[Plant] The seed is already planted - ignored."); return; }
        Debug.Log("[Plant] Seed planted.");
        StartCoroutine(ShowStage(Soil));
        OnSeedPlanted?.Invoke();
        TrySprout();
    }

    /// <summary>Water spell cast on the pot. Only works once Water has been learned at the fountain.</summary>
    [ContextMenu("Test: Receive water")]
    public void ReceiveWater()
    {
        if (IsWatered) return;
        if (_waterLearnedFrom != null && !_waterLearnedFrom.IsLearned)
        {
            Debug.Log($"[Plant] Water cast before {_waterLearnedFrom.SpellName} was learned - ignored.");
            return;
        }
        IsWatered = true;
        if (_wetSoil != null) _wetSoil.SetActive(true);
        Debug.Log("[Plant] Watered.");
        TrySprout();
    }

    /// <summary>Lumos cast on the pot.</summary>
    [ContextMenu("Test: Receive light (Lumos)")]
    public void ReceiveLight()
    {
        if (HasSunlight) return;
        HasSunlight = true;
        if (_sunbeam != null) _sunbeam.SetActive(true);
        Debug.Log("[Plant] Given light.");
        TrySprout();
    }

    /// <summary>Grow spell cast on the pot. Only works once it has sprouted and Grow has been learned from the book.</summary>
    [ContextMenu("Test: Grow")]
    public void Grow()
    {
        if (CurrentStage < Sprout) { Debug.Log("[Plant] Grow cast before the plant sprouted - ignored."); return; }
        if (CurrentStage >= TallStem || IsGrowing) return;
        if (_growLearnedFrom != null && !_growLearnedFrom.IsLearned)
        {
            Debug.Log($"[Plant] Grow cast before {_growLearnedFrom.SpellName} was learned - ignored.");
            return;
        }
        StartCoroutine(GrowToFlower());
    }

    private void TrySprout()
    {
        if (CurrentStage != Soil || !IsWatered || !HasSunlight) return;
        StartCoroutine(SproutRoutine());
    }

    private IEnumerator SproutRoutine()
    {
        IsGrowing = true;
        yield return ShowStage(Sprout);
        IsGrowing = false;
        Debug.Log("[Plant] Sprouted.");
        OnSprouted?.Invoke();
    }

    private IEnumerator GrowToFlower()
    {
        IsGrowing = true;
        Debug.Log("[Plant] Growing.");
        for (int s = TallStem; s <= OpenFlower; s++)
        {
            yield return ShowStage(s);
            if (s < OpenFlower) yield return new WaitForSeconds(_pauseBetweenStages);
        }
        IsGrowing = false;
        Debug.Log("[Plant] Bloomed.");
        OnBloomed?.Invoke();
    }

    private IEnumerator ShowStage(int index)
    {
        CurrentStage = index;
        ShowOnly(index);
        var stage = Get(index);
        if (stage == null || stage.root == null) yield break;
        if (_growClip != null) AudioSource.PlayClipAtPoint(_growClip, stage.root.transform.position, _volume);

        var opener = stage.root.GetComponentInChildren<PetalOpener>(true);
        if (opener != null) opener.SetOpen(0f);

        if (stage.growPart != null)
        {
            Vector3 full = stage.growPart.localScale;
            Vector3 from = Vector3.Scale(full, stage.growFrom);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, stage.seconds))
            {
                float e = 1f - Mathf.Pow(1f - t, 3f); // ease out
                stage.growPart.localScale = Vector3.LerpUnclamped(from, full, e);
                yield return null;
            }
            stage.growPart.localScale = full;
        }

        if (opener != null) yield return opener.Open();
    }

    private void ShowOnly(int index)
    {
        for (int i = 0; i < _stages.Length; i++)
            if (_stages[i] != null && _stages[i].root != null) _stages[i].root.SetActive(i == index);
    }

    private Stage Get(int index) => index >= 0 && index < _stages.Length ? _stages[index] : null;

    // ---- Editing helpers (instant, work outside Play mode) ----

    [ContextMenu("Preview: Next stage")]
    private void PreviewNextStage()
    {
        int next = CurrentStage + 1 >= _stages.Length ? -1 : CurrentStage + 1;
        PreviewStage(next);
    }

    [ContextMenu("Preview: Empty pot")]
    private void PreviewEmpty() => PreviewStage(-1);

    private void PreviewStage(int index)
    {
        CurrentStage = index;
        ShowOnly(index);
        var stage = Get(index);
        if (stage?.root != null)
        {
            var opener = stage.root.GetComponentInChildren<PetalOpener>(true);
            if (opener != null) opener.SetOpen(1f);
        }
        Debug.Log("[Plant] Showing " + (stage != null ? stage.name : "the empty pot") + ".");
    }
}
