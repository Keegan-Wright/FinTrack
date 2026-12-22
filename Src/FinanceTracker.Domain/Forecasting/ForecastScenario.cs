using FinanceTracker.Domain.Common;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// A what if the user saved by name to come back to, e.g. <c>Drop two subscriptions</c>. Its changes are only ever
/// tried on a copy of the forecast, see <see cref="ForecastWhatIf"/>, so nothing real changes.
/// </summary>
public sealed class ForecastScenario : AggregateRoot
{
    /// <summary>
    /// The most changes one can have.
    /// </summary>
    public const int MaximumChanges = 20;

    /// <summary>
    /// The longest a name can be.
    /// </summary>
    public const int MaximumNameLength = 100;

    private readonly List<ScenarioChange> _changes = [];

    [Obsolete("EF Use Only")]
    private ForecastScenario()
    {
        Name = string.Empty;
    }

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="name">What they call it.</param>
    /// <param name="changes">What it tries.</param>
    /// <exception cref="DomainRuleException">The name is empty or too long, or there are no changes or too many.
    /// </exception>
    public ForecastScenario(Guid userId, string name, IEnumerable<ScenarioChange> changes) : base(userId)
    {
        Name = string.Empty;
        Change(name, changes);
    }

    /// <summary>
    /// What the user calls it.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// What it tries, in order.
    /// </summary>
    public IReadOnlyList<ScenarioChange> Changes => _changes.AsReadOnly();

    /// <summary>
    /// Renames it and replaces what it tries.
    /// </summary>
    /// <param name="name">What they call it.</param>
    /// <param name="changes">What it tries.</param>
    /// <exception cref="DomainRuleException">The name is empty or too long, or there are no changes or too many.
    /// </exception>
    public void Change(string name, IEnumerable<ScenarioChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        string trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            throw new DomainRuleException("A what if needs a name");
        }

        if (trimmed.Length > MaximumNameLength)
        {
            throw new DomainRuleException($"A name can be at most {MaximumNameLength} characters");
        }

        List<ScenarioChange> replacing = [.. changes];

        if (replacing.Count == 0)
        {
            throw new DomainRuleException("A what if needs at least one change");
        }

        if (replacing.Count > MaximumChanges)
        {
            throw new DomainRuleException($"A what if can have at most {MaximumChanges} changes");
        }

        Name = trimmed;
        _changes.Clear();
        _changes.AddRange(replacing);
    }
}
