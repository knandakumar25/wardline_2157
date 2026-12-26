using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Wardline;

/// <summary>Single-pass named interpolation: inserted values can never expand another placeholder.</summary>
public static class LocalizedTemplate
{
    private static readonly Regex Field = new(@"\{(?<name>[A-Za-z_][A-Za-z_0-9]*)\}", RegexOptions.Compiled);

    /// <summary>Substitutes known {name} fields; unknown fields stay visible so validation reports them.</summary>
    public static string Fill(string template, IReadOnlyDictionary<string, object> values) => Field.Replace(template, found =>
        values.TryGetValue(found.Groups["name"].Value, out object value)
            ? System.Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
            : found.Value);
}
