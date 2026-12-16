namespace FinanceTracker.Infrastructure.Imports;

/// <summary>
/// One element of an OFX file, e.g. a <c>STMTTRN</c> with its fields as children, or a field such as <c>TRNAMT</c>
/// with its value.
/// </summary>
/// <param name="name">Its tag, in capitals.</param>
internal sealed class OfxElement(string name)
{
    /// <summary>
    /// Its tag, in capitals.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Its value, for a field.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The elements inside it.
    /// </summary>
    public List<OfxElement> Children { get; } = [];

    /// <summary>
    /// The value of the field inside it called <paramref name="name"/>, null when there's none.
    /// </summary>
    /// <param name="name">The field's tag, in capitals.</param>
    public string? Field(string name) => Children.Find(x => x.Name == name)?.Value;

    /// <summary>
    /// Every element inside it called <paramref name="name"/>, however deep.
    /// </summary>
    /// <param name="name">The tag, in capitals.</param>
    public IEnumerable<OfxElement> Descendants(string name)
    {
        foreach (OfxElement child in Children)
        {
            if (child.Name == name)
            {
                yield return child;
            }

            foreach (OfxElement descendant in child.Descendants(name))
            {
                yield return descendant;
            }
        }
    }
}
