using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The list of spells the player has learned. There is one in the scene (on the spellbook).
///
/// Learn(name) adds a spell and raises OnSpellLearned(name); learning the same spell again is
/// ignored. IsLearned(name) is what the wand should ask before casting. Names are matched
/// without caring about upper/lower case ("Lumos" == "lumos").
///
/// Every SpellSource's OnSpellLearned (dynamic string) is wired to Learn, so finding a spell
/// anywhere in the game lands here.
///
/// Testing: right-click this component while playing and pick "Test: Learn ...".
/// </summary>
public class SpellBook : MonoBehaviour
{
    /// <summary>All spells, in the order the player meets them (also the page order).</summary>
    public static readonly string[] GameOrder = { "Lumos", "Ignis", "Levitate", "Translate", "Freeze", "Water", "Grow" };

    /// <summary>The spellbook in the scene, for code that has no Inspector reference.</summary>
    public static SpellBook Instance { get; private set; }

    public UnityEvent<string> OnSpellLearned;

    private readonly HashSet<string> _learned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> Learned => _learned;

    private void Awake()
    {
        if (Instance != null && Instance != this)
            Debug.LogWarning("[SpellBook] There is more than one SpellBook in the scene; using the newest.", this);
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Adds a spell. Wire SpellSource.OnSpellLearned (dynamic string) to this.</summary>
    public void Learn(string spellName)
    {
        if (string.IsNullOrWhiteSpace(spellName)) return;
        spellName = spellName.Trim();
        if (!_learned.Add(spellName)) return;
        Debug.Log("[SpellBook] Learned " + spellName + ".");
        OnSpellLearned?.Invoke(spellName);
    }

    public bool IsLearned(string spellName)
    {
        return !string.IsNullOrWhiteSpace(spellName) && _learned.Contains(spellName.Trim());
    }

    private void TestLearn(string spellName)
    {
        if (!Application.isPlaying) { Debug.Log("[SpellBook] Enter Play mode first."); return; }
        Learn(spellName);
    }

    [ContextMenu("Test: Learn Lumos")] private void TestLumos() => TestLearn("Lumos");
    [ContextMenu("Test: Learn Ignis")] private void TestIgnis() => TestLearn("Ignis");
    [ContextMenu("Test: Learn Levitate")] private void TestLevitate() => TestLearn("Levitate");
    [ContextMenu("Test: Learn Translate")] private void TestTranslate() => TestLearn("Translate");
    [ContextMenu("Test: Learn Freeze")] private void TestFreeze() => TestLearn("Freeze");
    [ContextMenu("Test: Learn Water")] private void TestWater() => TestLearn("Water");
    [ContextMenu("Test: Learn Grow")] private void TestGrow() => TestLearn("Grow");

    [ContextMenu("Test: Learn all")]
    private void TestAll()
    {
        foreach (var s in GameOrder) TestLearn(s);
    }

    [ContextMenu("Test: Log learned spells")]
    private void TestLog()
    {
        Debug.Log("[SpellBook] Learned: " + (_learned.Count == 0 ? "none" : string.Join(", ", _learned)));
    }
}
