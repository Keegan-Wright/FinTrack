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
    [property: Description("What it looks at. Counterparty is the merchant or payee, Place the shop as the Places " +
        "report names it, Description the bank's text, Amount the size of the payment whichever way it went, Type " +
        "whether money went out or came in, Account one of the user's accounts.")]
    RuleField Field,
    [property: Description("How it compares. Contains, Equals, StartsWith, EndsWith or Regex for text. Equals, " +
        "GreaterThan, LessThan or Between for Amount. Equals for Type and Account.")]
    RuleOperator Operator,
    [property: Description("What it's compared with. An amount as 12.50, Debit for money out or Credit for money in " +
        "for Type, an account's name for Account.")]
    string Value,
    [property: Description("The top of the range as 12.50, for Between only. Leave out otherwise.")]
    string? UpTo = null);
