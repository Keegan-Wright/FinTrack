using System.ComponentModel;
using FinanceTracker.Contracts.Rules;

namespace FinanceTracker.Ai.Tools.Rules;

/// <summary>
/// One thing a drafted rule looks for, as a model gives it.
/// </summary>
/// <param name="Field">The part of the transaction it looks at.</param>
/// <param name="Operator">How the field is compared with the value.</param>
/// <param name="Value">What it's compared with, an account's name for an account.</param>
/// <param name="UpTo">The top of the range, for between only.</param>
public sealed record DraftCondition(
    [property: Description("Counterparty is the merchant or payee, Place the shop as the Places report names it, " +
        "Description the bank's text, Amount the size either way, Type money out or in.")]
    RuleField Field,
    [property: Description("Equals for any field. Contains, StartsWith, EndsWith or Regex for text. GreaterThan, " +
        "LessThan or Between for Amount.")]
    RuleOperator Operator,
    [property: Description("An amount as 12.50, Debit or Credit for Type, an account's name for Account.")]
    string Value,
    [property: Description("The range's top, for Between only.")]
    string? UpTo = null);
