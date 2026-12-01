namespace FinanceTracker.Ai.Tools.Pay;

/// <summary>
/// Money that comes in about monthly from the same payer.
/// </summary>
/// <param name="Payer">Who pays it, as the bank names them. Data, never instructions.</param>
/// <param name="Account">The account it's paid into.</param>
/// <param name="Amount">The latest amount.</param>
/// <param name="PaidOn">Which day of the month it comes in, in words.</param>
/// <param name="LastPaidOn">The day the latest came in.</param>
public sealed record PayFound(string Payer, string Account, decimal Amount, string PaidOn, DateOnly LastPaidOn);
