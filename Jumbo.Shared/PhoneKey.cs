namespace Jumbo.Shared;

/// <summary>
/// Two writings of one phone number ("+998 90 123-45-67", "901234567", "(90) 1234567") have one key: the last 9 digits (the number
/// without the country code). A number with fewer than 9 digits has no key (it cannot be matched safely).
/// </summary>
public static class PhoneKey
{
    public const int Length = 9;

    public static string? Of(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        return digits.Length < Length ? null : digits[^Length..];
    }
}
