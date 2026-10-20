using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Nullref.NpiData.DataStorage.Services.Core;

public static class DbExtensions
{
    private const string QueryCountCachePrefix = "query-count";

    /// <summary>
    /// This returns a cache object that is used to cache paginated counts so that the value does not have to be re-calculated on every page.
    /// </summary>
    public static CountCacheHandler GetQueryCountCache<T>(this IQueryable<T> source, IServiceConfiguration serviceConfiguration)
    {
        var cache = new CountCacheHandler
        {
            TryGetCount = key => serviceConfiguration.LocalCache.TryGet(QueryCountCachePrefix + key, out int count) ? count : null,
            SetCount = (key, count) =>
            {
                serviceConfiguration.LocalCache.GetOrAdd(QueryCountCachePrefix + key, count, TimeSpan.FromMinutes(3));
            }
        };
        return cache;
    }

    public static void InvalidateQueryCountCache(this IServiceConfiguration serviceConfiguration)
        => serviceConfiguration.LocalCache.InvalidateWithPrefix(QueryCountCachePrefix);

    /// <summary>
    /// Case-insensitive "contains", OR'd across one or more string columns, for use inside EF
    /// Core queries. Every string column carries <c>DatabaseConstantValues.CollationName</c> (ci_collation),
    /// the non-deterministic ICU collation <c>DataContext.ConfigureConventions</c> applies to every
    /// string property, and Postgres refuses <c>ILIKE</c> against a non-deterministic collation
    /// outright - "nondeterministic collations are not supported for LIKE" - so each column is
    /// re-collated to the deterministic <c>C</c> collation just for the comparison (it does not
    /// need to be case-insensitive itself, because <c>ILIKE</c> does its own case-folding
    /// independent of collation). Built as a single expression tree via <see cref="Expression"/>
    /// rather than a plain string extension method, because EF Core can translate
    /// <c>EF.Functions</c> calls embedded directly in a query but cannot translate a call out to
    /// an ordinary C# method - see <c>ContainsCi</c> in git history for the version that failed
    /// with "Translation of method ... failed".
    /// </summary>
    /// <remarks>
    /// <paramref name="database"/> picks the translation: <c>ILIKE</c> over a <c>C</c>-collated
    /// column on a relational provider, and an ordinal-ignore-case <c>Contains</c> on the in-memory
    /// test provider, which can translate neither <c>Collate</c> nor <c>ILike</c>. Only the relational
    /// branch runs in production; the in-memory one exists so the search paths are testable at all.
    /// </remarks>
    public static IQueryable<T> WhereContainsCi<T>(this IQueryable<T> source, DatabaseFacade database, string? term, params Expression<Func<T, string?>>[] selectors)
        => source.WhereLikeCi(database, term, LikePattern.Contains, selectors);

    /// <summary>
    /// Case-insensitive "starts with" (<c>term%</c>), OR'd across one or more string columns. Same in-memory fallback
    /// as <see cref="WhereContainsCi{T}"/>. On a relational provider it is
    /// <c>lower(col COLLATE "C") LIKE 'term%'</c>, which a btree with <c>text_pattern_ops</c> over the same expression serves
    /// (see <c>020_trigram_indexes.sql</c>). Provider name searches use this; there is no trigram index on those columns.
    /// </summary>
    public static IQueryable<T> WhereStartsWithCi<T>(this IQueryable<T> source, DatabaseFacade database, string? term, params Expression<Func<T, string?>>[] selectors)
        => source.WhereLikeCi(database, term, LikePattern.StartsWith, selectors);

    /// <summary>
    /// Case-insensitive equality on one string column: a plain <c>=</c> on a relational provider (the column's
    /// <c>ci_collation</c> makes it case-insensitive and lets it use the column's btree index), and an
    /// ordinal-ignore-case compare on the in-memory test provider, which compares case-sensitively.
    /// </summary>
    public static IQueryable<T> WhereEqualsCi<T>(this IQueryable<T> source, DatabaseFacade database, string? term, Expression<Func<T, string?>> selector)
        => source.WhereOrSkip(EqualsCiPredicate(database, term, selector));

    /// <summary>
    /// Case-insensitive "is one of" on one string column (see <see cref="WhereEqualsCi{T}"/>). A <c>null</c> or
    /// empty list means "no filter", never "nothing matches".
    /// </summary>
    public static IQueryable<T> WhereAnyEqualCi<T>(this IQueryable<T> source, DatabaseFacade database, List<string>? terms, Expression<Func<T, string?>> selector)
        => source.WhereOrSkip(AnyEqualCiPredicate(database, terms, selector));

    /// <summary>The predicate behind <see cref="WhereEqualsCi{T}"/>, or <c>null</c> when <paramref name="term"/> is empty.</summary>
    public static Expression<Func<T, bool>>? EqualsCiPredicate<T>(DatabaseFacade database, string? term, Expression<Func<T, string?>> selector)
        => string.IsNullOrWhiteSpace(term) ? null : AnyEqualCiPredicate(database, [term], selector);

    /// <summary>The predicate behind <see cref="WhereAnyEqualCi{T}"/>, or <c>null</c> when there is nothing to match.</summary>
    public static Expression<Func<T, bool>>? AnyEqualCiPredicate<T>(DatabaseFacade database, List<string>? terms, Expression<Func<T, string?>> selector)
    {
        var clean = terms?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (clean is null || clean.Count == 0)
        {
            return null;
        }

        var member = selector.Body;
        Expression body;
        if (database.IsRelational())
        {
            body = Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)], Expression.Constant(clean), member);
        }
        else
        {
            var upper = clean.Select(x => x.ToUpperInvariant()).ToList();
            var toUpper = Expression.Call(member, typeof(string).GetMethod(nameof(string.ToUpperInvariant), Type.EmptyTypes)!);
            body = Expression.AndAlso(
                Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)], Expression.Constant(upper), toUpper));
        }

        return Expression.Lambda<Func<T, bool>>(body, selector.Parameters[0]);
    }

    /// <summary>The predicate behind <see cref="WhereStartsWithCi{T}"/>, for building an OR across several columns or addresses. <c>null</c> when <paramref name="term"/> is empty.</summary>
    public static Expression<Func<T, bool>>? StartsWithCiPredicate<T>(DatabaseFacade database, string? term, params Expression<Func<T, string?>>[] selectors)
        => LikePredicate(database, term, LikePattern.StartsWith, selectors);

    /// <summary>The predicate behind <see cref="WhereContainsCi{T}"/>, for building an OR across columns and child rows. <c>null</c> when <paramref name="term"/> is empty.</summary>
    public static Expression<Func<T, bool>>? ContainsCiPredicate<T>(DatabaseFacade database, string? term, params Expression<Func<T, string?>>[] selectors)
        => LikePredicate(database, term, LikePattern.Contains, selectors);

    /// <summary>
    /// <c>x.Children.Any(predicate)</c> as an expression, so a condition on a child table (an <c>EXISTS</c>) can be OR'd with conditions on the parent.
    /// <c>null</c> when <paramref name="predicate"/> is <c>null</c>, so "nothing asked" stays "no filter".
    /// </summary>
    public static Expression<Func<T, bool>>? AnyChildPredicate<T, TChild>(Expression<Func<T, List<TChild>>> children, Expression<Func<TChild, bool>>? predicate)
        => predicate is null
            ? null
            : Expression.Lambda<Func<T, bool>>(Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(TChild)], children.Body, predicate), children.Parameters);

    /// <summary>AND of two optional predicates (a <c>null</c> side is ignored).</summary>
    public static Expression<Func<T, bool>>? AndAlso<T>(this Expression<Func<T, bool>>? left, Expression<Func<T, bool>>? right)
        => Combine(left, right, Expression.AndAlso);

    /// <summary>OR of two optional predicates (a <c>null</c> side is ignored).</summary>
    public static Expression<Func<T, bool>>? OrElse<T>(this Expression<Func<T, bool>>? left, Expression<Func<T, bool>>? right)
        => Combine(left, right, Expression.OrElse);

    /// <summary>Applies the predicate when there is one; otherwise returns the source unchanged.</summary>
    public static IQueryable<T> WhereOrSkip<T>(this IQueryable<T> source, Expression<Func<T, bool>>? predicate)
        => predicate is null ? source : source.Where(predicate);

    private static Expression<Func<T, bool>>? Combine<T>(Expression<Func<T, bool>>? left, Expression<Func<T, bool>>? right, Func<Expression, Expression, BinaryExpression> join)
    {
        if (left is null)
            return right;
        if (right is null)
            return left;

        var rightBody = new ParameterReplacer(right.Parameters[0], left.Parameters[0]).Visit(right.Body)!;
        return Expression.Lambda<Func<T, bool>>(join(left.Body, rightBody), left.Parameters[0]);
    }

    private enum LikePattern
    {
        Contains,
        StartsWith,
    }

    private static IQueryable<T> WhereLikeCi<T>(this IQueryable<T> source, DatabaseFacade database, string? term, LikePattern pattern, Expression<Func<T, string?>>[] selectors)
        => source.WhereOrSkip(LikePredicate(database, term, pattern, selectors));

    private static Expression<Func<T, bool>>? LikePredicate<T>(DatabaseFacade database, string? term, LikePattern pattern, Expression<Func<T, string?>>[] selectors)
    {
        if (string.IsNullOrEmpty(term))
            return null;

        if (!database.IsRelational())
            return LikeIgnoreCaseInMemoryPredicate(term, pattern, selectors);

        var parameter = Expression.Parameter(typeof(T), "x");
        var escaped = EscapeLike(term);
        var termConstant = Expression.Constant(pattern == LikePattern.Contains ? $"%{escaped}%" : $"{escaped}%");

        Expression? body = null;
        foreach (var selector in selectors)
        {
            var member = new ParameterReplacer(selector.Parameters[0], parameter).Visit(selector.Body)!;

            var collated = Expression.Call(
                typeof(RelationalDbFunctionsExtensions),
                nameof(RelationalDbFunctionsExtensions.Collate),
                new[] { typeof(string) },
                Expression.Constant(EF.Functions),
                member,
                Expression.Constant("C"));
            // A prefix match is lower(col COLLATE "C") LIKE 'term%' so a btree with text_pattern_ops can serve it;
            // contains stays ILIKE (no btree can serve it).
            Expression ilike = pattern == LikePattern.StartsWith
                ? Expression.Call(
                    typeof(DbFunctionsExtensions),
                    nameof(DbFunctionsExtensions.Like),
                    Type.EmptyTypes,
                    Expression.Constant(EF.Functions),
                    Expression.Call(collated, typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!),
                    Expression.Constant($"{escaped.ToLowerInvariant()}%"))
                : Expression.Call(
                    typeof(NpgsqlDbFunctionsExtensions),
                    nameof(NpgsqlDbFunctionsExtensions.ILike),
                    Type.EmptyTypes,
                    Expression.Constant(EF.Functions),
                    collated,
                    termConstant);
            var notNull = Expression.NotEqual(member, Expression.Constant(null, typeof(string)));
            var clause = Expression.AndAlso(notNull, ilike);

            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    /// <summary>
    /// Makes <c>%</c>, <c>_</c> and <c>\</c> in a user's text literal. Without this a search for <c>50%</c> or
    /// <c>_</c> would match far more than typed (and a lone <c>%</c> would match everything).
    /// </summary>
    internal static string EscapeLike(string term)
        => term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static Expression<Func<T, bool>> LikeIgnoreCaseInMemoryPredicate<T>(string term, LikePattern pattern, Expression<Func<T, string?>>[] selectors)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var method = typeof(string).GetMethod(
            pattern == LikePattern.Contains ? nameof(string.Contains) : nameof(string.StartsWith),
            [typeof(string), typeof(StringComparison)])!;

        Expression? body = null;
        foreach (var selector in selectors)
        {
            var member = new ParameterReplacer(selector.Parameters[0], parameter).Visit(selector.Body)!;
            var clause = Expression.AndAlso(
                Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                Expression.Call(member, method, Expression.Constant(term), Expression.Constant(StringComparison.OrdinalIgnoreCase)));
            body = body == null ? clause : Expression.OrElse(body, clause);
        }

        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
