using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace PassItOn.Util;

public static partial class Validate
{
    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$")]
    private static partial Regex EmailPattern();

    public static string Text(string? value) => value?.Trim() ?? "";

    /// <summary>Counts characters as a person sees them (code points), so a Thai name or an emoji counts right.</summary>
    public static bool Length(string value, int min, int max)
    {
        int n = value.EnumerateRunes().Count();
        return n >= min && n <= max;
    }

    public static int? IntBetween(string? value, int min, int max) =>
        int.TryParse(value?.Trim(), out int n) && n >= min && n <= max ? n : null;

    public static bool IsEmail(string value) => value.Length <= 120 && EmailPattern().IsMatch(value);

    public static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}

/// <summary>
/// Like [StringLength], but counts code points and treats a missing value as "".
/// The custom validator of Lecture 14, written as an attribute.
/// </summary>
public sealed class TextLengthAttribute(int min, int max) : ValidationAttribute
{
    public override bool IsValid(object? value) => PassItOn.Util.Validate.Length(value as string ?? "", min, max);
}
