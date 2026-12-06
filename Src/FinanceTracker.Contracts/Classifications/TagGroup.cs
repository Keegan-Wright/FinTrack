using System.Text.Json.Serialization;

namespace FinanceTracker.Contracts.Classifications;

/// <summary>
/// Which of needs, wants and savings a tag's money counts towards, for the 50/30/20 view.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TagGroup>))]
public enum TagGroup
{
    /// <summary>
    /// Something that has to be paid, e.g. rent, food or bills.
    /// </summary>
    Need = 1,

    /// <summary>
    /// Something chosen, e.g. eating out or a holiday.
    /// </summary>
    Want = 2,

    /// <summary>
    /// Money put by, e.g. into a savings account, a goal or an overpayment.
    /// </summary>
    Savings = 3
}
