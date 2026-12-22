using FinanceTracker.Domain.Classifications;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Domain.OpenBanking.Transactions;

// The bank's classifications, which can be hidden, and the user's own tags.
public sealed partial class BankTransaction
{
    private readonly List<string> _providerClassifications = [];

    private readonly List<Guid> _customClassificationIds = [];

    private readonly List<RuleTag> _ruleTags = [];

    private readonly List<HiddenClassification> _hiddenClassifications = [];

    /// <summary>
    /// Tags supplied by the provider, all of them. Rules look at these, the user sees
    /// <see cref="VisibleProviderClassifications"/>.
    /// </summary>
    public IReadOnlyCollection<string> ProviderClassifications => _providerClassifications.AsReadOnly();

    /// <summary>
    /// The bank's classifications the user or their rules have hidden, e.g. <c>TV</c> on a mortgage payment (Thanks
    /// lloyds?).
    /// </summary>
    public IReadOnlyList<HiddenClassification> HiddenClassifications => _hiddenClassifications.AsReadOnly();

    /// <summary>
    /// The bank's classifications less the hidden ones, what's shown, filtered on and reported.
    /// </summary>
    public IEnumerable<string> VisibleProviderClassifications =>
        HiddenClassification.Visible(_providerClassifications, _hiddenClassifications);

    /// <summary>
    /// <see cref="CustomClassification"/>s applied by the user or by rules, see <see cref="RuleTags"/> for which.
    /// </summary>
    public IReadOnlyCollection<Guid> CustomClassificationIds => _customClassificationIds.AsReadOnly();

    /// <summary>
    /// The <see cref="CustomClassificationIds"/> rules added, with the rule that added each. The rest the user added.
    /// </summary>
    public IReadOnlyCollection<RuleTag> RuleTags => _ruleTags.AsReadOnly();

    /// <summary>
    /// Whether the user has added or removed a tag by hand, after which rules leave its tags alone so a tag the user
    /// removed is never added back.
    /// </summary>
    public bool TagsSetByUser { get; private set; }

    /// <summary>
    /// The user tags the transaction, which from now on rules leave its tags alone, see <see cref="TagsSetByUser"/>.
    /// </summary>
    /// <param name="classification">The tag to add.</param>
    /// <param name="by">Who tags it, the owner or someone they let change it. Only their own tags can be used, or
    /// those shared with them.</param>
    /// <param name="sharedWithThem">The tags another person has shared with <paramref name="by"/>.</param>
    /// <exception cref="InvalidOperationException">The tag is neither <paramref name="by"/>'s nor shared with them,
    /// or the transaction is split and its tags are its parts.</exception>
    public void Classify(CustomClassification classification, Guid by,
        IReadOnlyCollection<Guid>? sharedWithThem = null)
    {
        ArgumentNullException.ThrowIfNull(classification);

        if (classification.UserId != by && sharedWithThem?.Contains(classification.Id) != true)
        {
            throw new DomainRuleException("Cannot apply another user's classification to this transaction.");
        }

        EnsureEitherOfTheirs(classification.UserId, by, "tag");

        if (IsSplit)
        {
            throw new DomainRuleException($"Transaction {Id} is split, tag its parts instead.");
        }

        if (!_customClassificationIds.Contains(classification.Id))
        {
            _customClassificationIds.Add(classification.Id);
        }

        _ruleTags.RemoveAll(x => x.ClassificationId == classification.Id);
        TagsSetByUser = true;
    }

    /// <summary>
    /// The user removes a tag, which from now on rules leave its tags alone, see <see cref="TagsSetByUser"/>.
    /// </summary>
    /// <param name="customClassificationId">The tag to remove.</param>
    /// <exception cref="InvalidOperationException">The transaction is split and its tags are its parts.</exception>
    public void Unclassify(Guid customClassificationId)
    {
        if (IsSplit)
        {
            throw new DomainRuleException($"Transaction {Id} is split, tag its parts instead.");
        }

        RemoveClassification(customClassificationId);
        TagsSetByUser = true;
    }

    /// <summary>
    /// Removes a tag that's been deleted, leaving the parts it was on untagged. Not the user editing this transaction,
    /// so rules still apply to it.
    /// </summary>
    /// <param name="customClassificationId">The tag being deleted.</param>
    public void RemoveDeletedClassification(Guid customClassificationId)
    {
        RemoveClassification(customClassificationId);

        for (int i = 0; i < _splits.Count; i++)
        {
            if (_splits[i].TagId == customClassificationId)
            {
                _splits[i] = _splits[i] with { TagId = null };
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="tagId"/> is on it already, on the whole or on one of its parts.
    /// </summary>
    /// <param name="tagId">The tag to check.</param>
    private bool HasTag(Guid tagId) =>
        _customClassificationIds.Contains(tagId) || _splits.Exists(x => x.TagId == tagId);

    /// <summary>
    /// Hides one of the bank's classifications by hand. A rule hiding it too no longer counts, the user's stands.
    /// </summary>
    /// <param name="classification">One of <see cref="ProviderClassifications"/>, in any case.</param>
    /// <returns>Whether it wasn't already hidden by the user.</returns>
    /// <exception cref="ArgumentException">The bank didn't send <paramref name="classification"/>.</exception>
    public bool HideClassification(string classification)
    {
        string bankClassification = BankClassification(classification)
                                    ?? throw new ArgumentException(
                                        $"The bank didn't classify this as '{classification}'.",
                                        nameof(classification));

        HiddenClassification? hidden = FindHidden(bankClassification);

        if (hidden is { HiddenByUser: true })
        {
            return false;
        }

        if (hidden is not null)
        {
            _hiddenClassifications.Remove(hidden);
        }

        _hiddenClassifications.Add(new HiddenClassification(bankClassification, null));

        return true;
    }

    /// <summary>
    /// Shows a bank classification the user hid. One a rule hid stays hidden until the rule changes.
    /// </summary>
    /// <param name="classification">The bank classification to show, in any case.</param>
    /// <returns>Whether the user had hidden it.</returns>
    public bool ShowClassification(string classification)
    {
        HiddenClassification? hidden = FindHidden(classification);

        if (hidden is not { HiddenByUser: true })
        {
            return false;
        }

        _hiddenClassifications.Remove(hidden);

        return true;
    }

    /// <summary>
    /// The bank's own spelling of <paramref name="classification"/>, null when it didn't send it.
    /// </summary>
    /// <param name="classification">The classification in any case.</param>
    private string? BankClassification(string classification) => _providerClassifications.Find(x =>
        string.Equals(x, classification, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The hiding of <paramref name="classification"/>, in any case, null when it isn't hidden.
    /// </summary>
    /// <param name="classification">The bank classification.</param>
    private HiddenClassification? FindHidden(string classification) => _hiddenClassifications.Find(x =>
        string.Equals(x.Classification, classification, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Takes a tag off, and off the rule tags too.
    /// </summary>
    /// <param name="customClassificationId">The tag.</param>
    private void RemoveClassification(Guid customClassificationId)
    {
        _customClassificationIds.Remove(customClassificationId);
        _ruleTags.RemoveAll(x => x.ClassificationId == customClassificationId);
    }
}
