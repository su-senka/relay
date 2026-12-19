using System.Linq.Expressions;

namespace Relay.Core.Common.Extensions;

/// <summary>
/// Combines predicate expressions while keeping them translatable by EF: the operands are
/// rewritten onto a single parameter rather than invoked, so no <c>Invoke</c> node survives.
/// </summary>
public static class PredicateExtensions
{
    public static Expression<Func<T, bool>> Or<T>(
        this Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var body = Expression.OrElse(
            Rebind(left, parameter),
            Rebind(right, parameter));

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    public static Expression<Func<T, bool>> And<T>(
        this Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var body = Expression.AndAlso(
            Rebind(left, parameter),
            Rebind(right, parameter));

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }

    private static Expression Rebind<T>(Expression<Func<T, bool>> source, ParameterExpression parameter)
        => new ParameterRebinder(source.Parameters[0], parameter).Visit(source.Body);

    private sealed class ParameterRebinder(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
            => node == from ? to : base.VisitParameter(node);
    }
}
