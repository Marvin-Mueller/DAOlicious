namespace DAOlicious.Data;

/// <summary>The unit words a recipe line writes after its amount, for the shopping list name.</summary>
internal static class WrittenUnits
{
    /// <summary>
    /// Unit words the ingest recognises after an amount (<c>UNIT_PATTERNS</c> in
    /// <c>ingest/daolicious_ingest/amount_and_unit.py</c>), in the forms a recipe writes them.
    /// <c>ingest/tests/test_unit_words_sync.py</c> fails when the two lists drift apart.
    /// </summary>
    private static readonly HashSet<string> Words = new(
    [
        "kg", "g", "Gramm", "ml", "dl", "cl", "l", "Liter", "Litern", "EL", "Esslöffel", "Essloffel", "TL", "Teelöffel", "Teeloffel",
        "Dose", "Dosen", "Büchse", "Büchsen", "Buechse", "Buechsen", "Prise", "Prisen", "Packung", "Packungen", "Pack", "Packs", "Pck", "Pkt", "Päckchen", "Päckli", "Paeckli", "Briefchen", "Becher", "Bund", "Kistchen", "Kistli",
        "Schale", "Schalen", "Schälchen", "Schaelchen",
        "Zweig", "Zweige", "Zweiglein", "Zweig/e",
        "Msp", "Messerspitze", "Messerspitzen", "Kugel", "Kugeln", "Stange", "Stangen", "Stängel", "Stiel", "Stiele",
        "Tasse", "Tassen", "Tüte", "Tüten", "Beutel", "Flasche", "Flaschen", "Knolle", "Knollen", "Kopf", "Köpfe",
        "Würfel", "Rolle", "Rollen", "Blatt", "Tropfen", "Scheibe", "Scheiben", "Tranche", "Tranchen", "cm", "Stück", "Stk", "Zehe", "Zehen", "Schnitz", "Schnitze",
        "Handvoll", "Glas", "Gl", "Schuss", "Spritzer",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A unit word after the amount. Without its stored unit, "Schale" is peel ("1 Schale einer
    /// Zitrone") and "Pack" is part of the cabbage ("1 Pack Choi").
    /// </summary>
    internal static bool IsUnit(string token, string? unit) =>
        Words.Contains(token)
        && (token.StartsWith("Schale", StringComparison.OrdinalIgnoreCase)
            ? string.Equals(unit?.Trim(), "schale", StringComparison.OrdinalIgnoreCase)
            : !IsPack(token) || string.Equals(unit?.Trim(), "packung", StringComparison.OrdinalIgnoreCase));

    private static bool IsPack(string token) =>
        token.Equals("Pack", StringComparison.OrdinalIgnoreCase) || token.Equals("Packs", StringComparison.OrdinalIgnoreCase);
}
