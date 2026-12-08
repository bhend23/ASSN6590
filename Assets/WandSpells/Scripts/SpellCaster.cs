using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Runs every wand spell the same way Ignis always worked:
///
///   1. Draw the rune  -> the spell LOADS: the wand tip glows in the spell's colour and the mic opens.
///   2. Say the word   -> the spell CASTS.
///
/// Drawing another rune swaps the loaded spell. A loaded spell unloads by itself if its word isn't
/// said within Loaded Seconds. Only learned spells load or cast: before anything happens the rune
/// and the word are checked against SpellBook.Instance.IsLearned(spell). The rune is checked before
/// any rune-teaching place (fireplace, chalkboard, fountain) sees it, so the stroke that teaches a
/// spell never also loads it.
///
/// This is the one owner of the microphone (SpellVoiceListener): it listens for the loaded spell's
/// words, and for "Alohomora" while the player is in the room with the sealed door.
///
///   Lumos      lights the room you're standing in (RoomLumos); in the greenhouse, aimed at the
///              pot, it gives the pot light (GrowingPlant.ReceiveLight) instead
///   Ignis      shoots a fireball (sets FireReactors alight)
///   Levitate   arms LevitateSpell: point at something high up to float it down
///   Translate  aim at the unreadable book            -> Translatable.Translate()
///   Freeze     aim at the dragonfly swarm            -> Freezable.Freeze()
///   Water      arms WaterSpell: point at a cauldron or the pot
///   Grow       aim at the sprout                     -> GrowingPlant.Grow()
///   Alohomora  (no rune) said in the classroom        -> SealedDoor.TryOpen()
///
/// Aimed spells cast at once if the wand already points at a target, otherwise they stay ready
/// (tip still glowing) for Aim Seconds and go off as soon as the wand points at one.
///
/// Testing without a headset: right-click while playing - "Test: Draw ..." feeds a rune,
/// "Test: Say the loaded word" casts it, "Test: Say Alohomora" tries the door.
/// </summary>
public class SpellCaster : MonoBehaviour
{
    [Serializable]
    public class SpellWords
    {
        public string Spell;
        [Tooltip("Spellings that count when said (any case; spaces and punctuation are ignored). " +
                 "Add what the Quest's mic actually transcribes - every transcription is logged as [Voice] Heard \"...\".")]
        public string[] Words;
        [Tooltip("Colour of the wand tip while this spell is loaded.")]
        public Color Glow = Color.white;
    }

    [Header("Wand")]
    [SerializeField] private WandCaster _wand;
    [SerializeField] private SpellVoiceListener _voice;

    [Header("Spell components")]
    [SerializeField] private LevitateSpell _levitate;
    [SerializeField] private WaterSpell _water;
    [Tooltip("The classroom's sealed exit door. Found automatically if empty.")]
    [SerializeField] private SealedDoor _sealedDoor;

    [Header("Timing and aim")]
    [Tooltip("A loaded spell unloads if its word isn't said within this many seconds.")]
    [SerializeField] private float _loadedSeconds = 12f;
    [Tooltip("After the word, an aimed spell (Translate, Freeze, Grow, Lumos at the pot) waits this long for the wand to point at a target.")]
    [SerializeField] private float _aimSeconds = 6f;
    [SerializeField] private float _aimMaxDistance = 15f;
    [Tooltip("How far off the wand's line (degrees) a target may be.")]
    [SerializeField] private float _aimCone = 14f;
    [Tooltip("Alohomora also counts within this distance of the sealed door (besides anywhere in its room).")]
    [SerializeField] private float _alohomoraRange = 6f;

    [Header("Words")]
    [SerializeField] private SpellWords[] _spells =
    {
        new SpellWords { Spell = "Lumos", Glow = new Color(1f, 0.93f, 0.7f),
            Words = new[] { "lumos", "loomis", "lumus", "loomus", "lumose", "lumas", "luminous", "loom us" } },
        new SpellWords { Spell = "Ignis", Glow = new Color(1f, 0.25f, 0.05f),
            Words = new[] { "ignis", "ignus", "egnis", "agnes", "ignace", "ignite", "igness", "ig nis" } },
        new SpellWords { Spell = "Levitate", Glow = new Color(0.6f, 0.8f, 1f),
            Words = new[] { "leviosa", "levi osa", "levy osa", "leviosah", "levioso", "levi oh sa", "leviathan", "levi o sa" } },
        new SpellWords { Spell = "Translate", Glow = new Color(0.75f, 0.5f, 1f),
            Words = new[] { "obscura", "obscure a", "ob scura", "obskura", "obscurer", "obscuro", "abscura", "obscure" } },
        new SpellWords { Spell = "Freeze", Glow = new Color(0.55f, 0.95f, 1f),
            Words = new[] { "immobulus", "immobilus", "immobulous", "immobilize", "immobile us", "emobulus", "i mobile us", "immobile" } },
        new SpellWords { Spell = "Water", Glow = new Color(0.2f, 0.55f, 1f),
            Words = new[] { "augamenti", "auga menti", "aguamenti", "aquamenti", "agua menti", "aqua menti", "augment e", "augmenti", "aguamente" } },
        new SpellWords { Spell = "Grow", Glow = new Color(0.4f, 1f, 0.35f),
            Words = new[] { "crescere", "cresere", "creshere", "kreshere", "crescendo", "cress sara", "grow" } },
    };
    [SerializeField] private string[] _alohomoraWords =
        { "alohomora", "aloha mora", "aloha more a", "aloha mara", "aloha moore", "aloha morah", "allo homora", "aloe homora" };

    public UnityEvent<string> OnSpellLoaded;
    public UnityEvent<string> OnSpellCast;

    /// <summary>The spell waiting for its word, or null.</summary>
    public string Loaded { get; private set; }
    /// <summary>An aimed spell that was spoken and is waiting for a target, or null.</summary>
    public string Aiming { get; private set; }

    private const string Alohomora = "Alohomora";
    private float _loadedUntil;
    private float _aimUntil;
    private float _nextWordsCheck;
    private string _wordsKey = "";
    private readonly Dictionary<string, string[]> _activeWords = new Dictionary<string, string[]>();

    private void Reset()
    {
        _wand = GetComponent<WandCaster>();
    }

    private void OnEnable()
    {
        if (_wand != null) _wand.RuneDrawn += HandleRune;
        if (_voice != null) _voice.SpellHeard += HandleWord;
    }

    private void OnDisable()
    {
        if (_wand != null) _wand.RuneDrawn -= HandleRune;
        if (_voice != null) { _voice.SpellHeard -= HandleWord; _voice.SetWords(null); }
        _wordsKey = "";
    }

    private void Start()
    {
        if (_sealedDoor == null) _sealedDoor = FindAnyObjectByType<SealedDoor>(FindObjectsInactive.Include);
    }

    // ---- Learned check ----

    private static bool IsLearned(string spell)
    {
        var book = SpellBook.Instance;
        return book != null && book.IsLearned(spell);
    }

    // ---- Loading ----

    private void HandleRune(string rune, float confidence)
    {
        string spell = RuneShapes.SpellOf(rune);
        if (spell == null) return; // a decoy shape
        if (!isActiveAndEnabled || _wand == null || !_wand.isActiveAndEnabled) return;
        if (!IsLearned(spell))
        {
            Debug.Log($"[Spells] Drew the {spell} rune, but {spell} isn't learned yet - nothing loads.");
            return;
        }
        Load(spell);
    }

    private void Load(string spell)
    {
        if (Loaded != null && Loaded != spell) Debug.Log($"[Spells] {Loaded} swapped for {spell}.");
        CancelAim();
        Loaded = spell;
        _loadedUntil = Time.time + _loadedSeconds;
        _wand.SetGlow(true, GlowOf(spell), spell);
        _wand.Buzz(0.8f, 0.5f, 0.1f);
        Debug.Log($"[Spells] {spell} loaded - say \"{WordsOf(spell)[0]}\" to cast.");
        RefreshWords(force: true);
        OnSpellLoaded?.Invoke(spell);
    }

    private void Unload(string why)
    {
        if (Loaded == null) return;
        Debug.Log($"[Spells] {Loaded} unloaded ({why}).");
        Loaded = null;
        if (Aiming == null) _wand.SetGlow(false, Color.white);
        RefreshWords(force: true);
    }

    // ---- Voice ----

    private void HandleWord(string spell, string heard)
    {
        if (spell == Alohomora)
        {
            if (_sealedDoor != null)
            {
                if (_sealedDoor.IsUnsealed && !_sealedDoor.IsOpen) Bolt(Alohomora, SpellAim.Center(_sealedDoor));
                _sealedDoor.TryOpen();
            }
            return;
        }
        if (spell != Loaded) return;
        if (!IsLearned(spell))
        {
            Debug.Log($"[Spells] Said {spell}, but it isn't learned - ignored.");
            Unload("not learned");
            return;
        }
        Cast(spell);
    }

    private void Update()
    {
        if (Loaded != null && Time.time > _loadedUntil) Unload("no word said in time");
        if (Aiming != null) UpdateAim();
        if (Time.time >= _nextWordsCheck) RefreshWords(force: false);
    }

    /// <summary>Tells the mic which words count right now (only touches the mic when that changes).</summary>
    private void RefreshWords(bool force)
    {
        _nextWordsCheck = Time.time + 0.5f;
        if (_voice == null) return;
        _activeWords.Clear();
        if (Loaded != null) _activeWords[Loaded] = WordsOf(Loaded);
        if (AlohomoraCounts()) _activeWords[Alohomora] = _alohomoraWords;
        string key = string.Join("|", _activeWords.Keys);
        if (!force && key == _wordsKey) return;
        _wordsKey = key;
        _voice.SetWords(_activeWords);
    }

    private bool AlohomoraCounts()
    {
        if (_sealedDoor == null || _sealedDoor.IsOpen || _wand == null || _wand.Head == null) return false;
        Vector3 head = _wand.Head.position, door = _sealedDoor.transform.position;
        if (Vector3.Distance(head, door) <= _alohomoraRange) return true;
        // The door sits in the room's wall, so allow a margin when asking whether it belongs to the room.
        foreach (var room in RoomLumos.All)
            if (room.Contains(door, 1f) && room.Contains(head)) return true;
        return false;
    }

    // ---- Casting ----

    private void Cast(string spell)
    {
        Debug.Log($"[Spells] Cast {spell}!");
        Loaded = null;
        _wand.Buzz(1f, 0.8f, 0.15f);
        OnSpellCast?.Invoke(spell);

        switch (spell)
        {
            case "Lumos": CastLumos(); break;
            case "Ignis": _wand.SetGlow(false, Color.white); _wand.ShootFireball(); break;
            case "Levitate":
                _wand.SetGlow(false, Color.white);
                if (_levitate != null) _levitate.Arm(); else Debug.LogWarning("[Spells] No LevitateSpell assigned.");
                break;
            case "Water":
                _wand.SetGlow(false, Color.white);
                if (_water != null) _water.Arm(); else Debug.LogWarning("[Spells] No WaterSpell assigned.");
                break;
            case "Translate":
            case "Freeze":
            case "Grow":
                StartAim(spell);
                break;
            default:
                _wand.SetGlow(false, Color.white);
                break;
        }
        RefreshWords(force: true);
    }

    private void CastLumos()
    {
        // Aimed at the greenhouse pot: give it light instead of lighting a room.
        if (TryAimed("Lumos")) { _wand.SetGlow(false, Color.white); return; }
        foreach (var room in RoomLumos.All)
            if (room.TryCast(_wand.Head))
            {
                // Send the light up into the room.
                Bolt("Lumos", _wand.Tip.position + _wand.Tip.forward * 2.5f + Vector3.up * 2f);
                _wand.SetGlow(false, Color.white);
                return;
            }
        // Not in a dark room: wait briefly in case the player is turning towards the pot.
        StartAim("Lumos");
    }

    private void StartAim(string spell)
    {
        if (TryAimed(spell)) { _wand.SetGlow(false, Color.white); return; }
        Aiming = spell;
        _aimUntil = Time.time + _aimSeconds;
        _wand.SetGlow(true, GlowOf(spell), spell);
        Debug.Log($"[Spells] {spell} - point the wand at the target.");
    }

    private void UpdateAim()
    {
        if (TryAimed(Aiming)) { CancelAim(); return; }
        if (Time.time > _aimUntil)
        {
            Debug.Log($"[Spells] {Aiming} fizzled - nothing to cast it on.");
            CancelAim();
        }
    }

    private void CancelAim()
    {
        if (Aiming == null) return;
        Aiming = null;
        if (Loaded == null) _wand.SetGlow(false, Color.white);
    }

    /// <summary>Casts an aimed spell at whatever the wand points at. False if there's no valid target.</summary>
    private bool TryAimed(string spell)
    {
        Transform tip = _wand.Tip;
        switch (spell)
        {
            case "Lumos":
            {
                var plant = SpellAim.Find<GrowingPlant>(tip, _aimMaxDistance, _aimCone);
                if (plant == null || plant.HasSunlight) return false;
                Bolt(spell, SpellAim.Center(plant));
                plant.ReceiveLight();
                return true;
            }
            case "Translate":
            {
                var book = SpellAim.Find<Translatable>(tip, _aimMaxDistance, _aimCone);
                if (book == null || book.IsTranslated || book.IsTranslating) return false;
                Bolt(spell, SpellAim.Center(book));
                book.Translate();
                return true;
            }
            case "Freeze":
            {
                var target = SpellAim.Find<Freezable>(tip, _aimMaxDistance, _aimCone);
                if (target == null || target.IsFrozen) return false;
                Bolt(spell, SpellAim.Center(target));
                target.Freeze();
                return true;
            }
            case "Grow":
            {
                var plant = SpellAim.Find<GrowingPlant>(tip, _aimMaxDistance, _aimCone);
                if (plant == null) return false;
                Bolt(spell, SpellAim.Center(plant));
                plant.Grow();
                return true;
            }
        }
        return false;
    }

    private void Bolt(string spell, Vector3 target)
    {
        if (SpellVfx.Main != null) SpellVfx.Main.Bolt(spell, target);
    }

    // ---- Lookup ----

    private SpellWords Entry(string spell)
    {
        foreach (var s in _spells)
            if (string.Equals(s.Spell, spell, StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }

    private string[] WordsOf(string spell)
    {
        var e = Entry(spell);
        return e != null && e.Words != null && e.Words.Length > 0 ? e.Words : new[] { spell.ToLowerInvariant() };
    }

    private Color GlowOf(string spell)
    {
        var e = Entry(spell);
        return e != null ? e.Glow : Color.white;
    }

    // ---- Testing ----

    private void TestRune(string spell)
    {
        if (!Application.isPlaying || _wand == null) { Debug.Log("[Spells] Enter Play mode first."); return; }
        _wand.SimulateRune(RuneShapes.RuneOf(spell));
    }

    [ContextMenu("Test: Draw Lumos rune")] private void TestL() => TestRune("Lumos");
    [ContextMenu("Test: Draw Ignis rune")] private void TestF() => TestRune("Ignis");
    [ContextMenu("Test: Draw Levitate rune")] private void TestV() => TestRune("Levitate");
    [ContextMenu("Test: Draw Translate rune")] private void TestO() => TestRune("Translate");
    [ContextMenu("Test: Draw Freeze rune")] private void TestH() => TestRune("Freeze");
    [ContextMenu("Test: Draw Water rune")] private void TestW() => TestRune("Water");
    [ContextMenu("Test: Draw Grow rune")] private void TestG() => TestRune("Grow");

    /// <summary>Acts as if the player said something (testing; same matching as the mic).</summary>
    public void SimulateSpeech(string text)
    {
        if (Loaded != null || AlohomoraCounts()) RefreshWords(force: true);
        string spell = _voice != null ? _voice.Match(text) : null;
        Debug.Log($"[Spells] (test) Said \"{text}\" -> {spell ?? "nothing"}");
        if (spell != null) HandleWord(spell, text);
    }

    [ContextMenu("Test: Say the loaded word")]
    private void TestSayLoaded()
    {
        if (Loaded == null) { Debug.Log("[Spells] Nothing is loaded."); return; }
        SimulateSpeech(WordsOf(Loaded)[0]);
    }

    [ContextMenu("Test: Say Alohomora")]
    private void TestSayAlohomora() => SimulateSpeech("alohomora");
}
