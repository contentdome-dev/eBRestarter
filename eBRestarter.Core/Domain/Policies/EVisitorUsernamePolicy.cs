using System.Text.RegularExpressions;

namespace eBRestarter.Domain.Policies;

/// <summary>
/// Fachliche Richtlinie (Policy) für gültige eVisitor-Benutzernamen in der Domäne.
/// </summary>
public static partial class EVisitorUsernamePolicy
{
    private const int MaximumLength = 64;

    public const string RuleDescription = "The username may only contain letters, digits, dots, hyphens and underscores (1–64 characters).";

    public static bool IsValid(string? username)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > MaximumLength)
        {
            return false;
        }

        return AllowedUsernameRegex().IsMatch(username);
    }

    // \z instead of $: $ also matches before a trailing line break, so "user\n" would be valid.
    // RegexOptions.NonBacktracking is omitted because [GeneratedRegex] cannot source-generate it (SYSLIB1044),
    // and this single anchored character class cannot backtrack.
    [GeneratedRegex(@"^[A-Za-z0-9._-]+\z", RegexOptions.None, matchTimeoutMilliseconds: 100)]
    private static partial Regex AllowedUsernameRegex();
}

