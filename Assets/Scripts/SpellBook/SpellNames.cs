/// <summary>
/// The names the player sees and says for each spell. Code keeps the original spell IDs
/// ("Levitate", "Translate", "Freeze", "Water") so puzzles, runes and VFX stay wired; this maps
/// them to the incantations shown in the "New spell learned" message.
/// </summary>
public static class SpellNames
{
    public static string Display(string spellId)
    {
        switch (spellId)
        {
            case "Levitate": return "Leviosa";
            case "Translate": return "Obscura";
            case "Freeze": return "Immobulus";
            case "Water": return "Augamenti";
            default: return spellId;
        }
    }
}
