namespace backend.Services;

internal static class CsvHelper
{
    internal static string SafeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // Prefix text that spreadsheet apps may interpret as a formula, even after leading spaces.
        var trimmed = value.TrimStart();
        bool startsWithControlCharacter = value[0] is '\t' or '\r' or '\n';
        bool startsWithFormulaMarker = trimmed.Length > 0 &&
            trimmed[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠';
        if (startsWithControlCharacter || startsWithFormulaMarker)
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
