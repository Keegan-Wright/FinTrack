using System.Linq.Expressions;

namespace FinanceTracker.Infrastructure.Common.Persistence;

/// <summary>
/// Swaps one parameter for another in an expression, so a lambda's body can be joined to another lambda's.
/// </summary>
/// <param name="from">The parameter to swap out.</param>
/// <param name="to">What goes in its place.</param>
internal sealed class ParameterReplacer(ParameterExpression from, Expression to) : ExpressionVisitor
{
    /// <summary>
    /// <paramref name="expression"/> with <paramref name="from"/> swapped for <paramref name="to"/>.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="from">The parameter to swap out.</param>
    /// <param name="to">What goes in its place.</param>
    public static Expression Replace(Expression expression, ParameterExpression from, Expression to) =>
        new ParameterReplacer(from, to).Visit(expression);

    /// <inheritdoc/>
    protected override Expression VisitParameter(ParameterExpression node)
    {
        if (node == from)
        {
            return to;
        }

        return base.VisitParameter(node);
    }
}
