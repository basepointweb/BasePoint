using BasePoint.Core.Shared;
using System.Linq.Expressions;
using System.Reflection;

namespace BasePoint.Core.Extensions
{
    public record GroupingResult<T>
    {
        public int DistinctCount { get; init; }
        public int TotalItems { get; init; }
        public T MaxItem { get; init; }
        public T MinItem { get; init; }
    }

    public static class EnumerableExtension
    {
        public static GroupingResult<T> Grouping<T>(
            this IEnumerable<T> source,
            params Expression<Func<T, object>>[] keySelectors)
        {
            var distinctItems = source.SafeSelect(item =>
                keySelectors.SafeSelect(selector => selector.Compile()(item)).ToList()).Distinct();

            return new GroupingResult<T>
            {
                DistinctCount = distinctItems.Count(),
                TotalItems = source.Count(),
                MaxItem = source.Max(),
                MinItem = source.Min()
            };
        }

        public static Dictionary<T, int> FrequencyDistribution<T>(
            this IEnumerable<T> source)
        {
            return source
             .GroupBy(item => item)
             .ToDictionary(g => g.Key, g => g.Count());
        }

        public static void ForEach<T>(this IEnumerable<T> source, Action<T> action)
        {
            foreach (T element in source)
                action(element);
        }

        public static void ForEachWhen<T>(
            this IEnumerable<T> source,
            Func<T, bool> predicate,
            Action<T> action)
        {
            ArgumentNullException.ThrowIfNull(source, nameof(source));
            ArgumentNullException.ThrowIfNull(predicate, nameof(predicate));
            ArgumentNullException.ThrowIfNull(action, nameof(action));

            foreach (var item in source)
            {
                if (predicate(item))
                    action(item);
            }
        }

        public static bool IsNullOrEmpty<T>(this IEnumerable<T> collection)
        {
            return collection == null || !collection.Any();
        }

        public static bool AnyNull<T>(this IEnumerable<T> collection)
        {
            return collection == null || collection.Any(x => x is null);
        }

        public static bool AllNull<T>(this IEnumerable<T> collection)
        {
            return collection == null || collection.Count(x => x is null) == collection.Count();
        }

        public static bool HasDuplicates<T, TKey>(this IEnumerable<T> source, params Expression<Func<T, TKey>>[] keySelectors)
        {
            return source.GetDuplicates(keySelectors).Any();
        }

        public static IEnumerable<T> GetDuplicates<T, TKey>(this IEnumerable<T> source, params Expression<Func<T, TKey>>[] keySelectors)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelectors == null || keySelectors.Length == 0) throw new ArgumentException("At least one key selector must be provided.", nameof(keySelectors));

            var seenKeys = new HashSet<string>();
            var duplicates = new List<T>();

            var compiledSelectors = keySelectors.Select(s => s.Compile()).ToArray();

            foreach (var item in source)
            {
                var keyValues = compiledSelectors.Select(selector => selector(item));
                var compositeKey = string.Join("|", keyValues);

                if (!seenKeys.Add(compositeKey))
                {
                    duplicates.Add(item);
                }
            }

            return duplicates;
        }

        public static IEnumerable<TResult> SafeSelect<TSource, TResult>(this IEnumerable<TSource> source, Func<TSource, TResult> selector)
        {
            return source?.Select(selector) ?? Enumerable.Empty<TResult>();
        }

        public static int LastIndex<T>(this IEnumerable<T> source)
        {
            return source.IsNullOrEmpty() ? Constants.QuantityMinusOne : source.Count().ToZeroBasedIndex();
        }

        public static IEnumerable<T> WhereIn<T, TKey>(this IEnumerable<T> source, Func<T, TKey> propertySelector, params TKey[] values)
        {
            return WhereIn(source, propertySelector, values.AsEnumerable());
        }

        public static IEnumerable<T> WhereIn<T, TKey>(this IEnumerable<T> source, Func<T, TKey> propertySelector, IEnumerable<TKey> values)
        {
            if (source == null || propertySelector == null || values == null)
                return Enumerable.Empty<T>();

            HashSet<TKey> valueSet = new HashSet<TKey>(values);
            return source.Where(item => valueSet.Contains(propertySelector(item)));
        }

        private static bool IsInRange<TKey>(TKey value, TKey start, TKey end)
        where TKey : IComparable<TKey>
        {
            if (value == null)
                return false;

            return value.CompareTo(start) >= 0 && value.CompareTo(end) <= 0;
        }

        public static IEnumerable<T> WhereIsEmpty<T>(this IEnumerable<T> source, Func<T, string> propertySelector)
        {
            if (source == null || propertySelector == null)
                return Enumerable.Empty<T>();

            return source.Where(item =>
            {
                var value = propertySelector(item);
                return string.IsNullOrWhiteSpace(value);
            });
        }

        public static IEnumerable<T> WhereIsZero<T>(this IEnumerable<T> source, Func<T, decimal> propertySelector)
        {
            if (source == null || propertySelector == null)
                return Enumerable.Empty<T>();

            return source.Where(item =>
            {
                var value = propertySelector(item);
                return value == decimal.Zero;
            });
        }

        public static IEnumerable<T> WhereGte<T>(this IEnumerable<T> source, Func<T, decimal> propertySelector, decimal comparativeValue)
        {
            if (source == null || propertySelector == null)
                return Enumerable.Empty<T>();

            return source.Where(item =>
            {
                var value = propertySelector(item);
                return value >= comparativeValue;
            });
        }

        public static IEnumerable<T> WhereLte<T>(this IEnumerable<T> source, Func<T, decimal> propertySelector, decimal comparativeValue)
        {
            if (source == null || propertySelector == null)
                return Enumerable.Empty<T>();

            return source.Where(item =>
            {
                var value = propertySelector(item);
                return value <= comparativeValue;
            });
        }

        public static IEnumerable<T> WhereInRange<T, TKey>(
            this IEnumerable<T> source,
            Func<T, TKey> selector,
            TKey start,
            TKey end)
            where TKey : IComparable<TKey>
        {
            if (source == null || selector == null)
                return Enumerable.Empty<T>();

            return source.Where(x => IsInRange(selector(x), start, end));
        }

        public static IEnumerable<T> WhereNotInRange<T, TKey>(
            this IEnumerable<T> source,
            Func<T, TKey> selector,
            TKey start,
            TKey end)
            where TKey : IComparable<TKey>
        {
            if (source == null || selector == null)
                return Enumerable.Empty<T>();

            return source.Where(x => !IsInRange(selector(x), start, end));
        }

        public static IEnumerable<T> WhereNotIn<T, TKey>(this IEnumerable<T> source, Func<T, TKey> propertySelector, params TKey[] values)
        {
            return WhereNotIn(source, propertySelector, values.AsEnumerable());
        }

        public static IEnumerable<T> WhereNotIn<T, TKey>(this IEnumerable<T> source, Func<T, TKey> propertySelector, IEnumerable<TKey> values)
        {

            if (source == null || propertySelector == null || values == null)
                return Enumerable.Empty<T>();

            HashSet<TKey> valueSet = new HashSet<TKey>(values);
            return source.Where(item => !valueSet.Contains(propertySelector(item)));
        }

        public static void RoundProperty<T>(
            this IEnumerable<T> source,
            Expression<Func<T, decimal>> propertyExpression,
            int decimals = 2)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (propertyExpression == null) throw new ArgumentNullException(nameof(propertyExpression));

            if (propertyExpression.Body is not MemberExpression memberExpr)
                throw new ArgumentException("A expressão deve referenciar uma propriedade.", nameof(propertyExpression));

            if (memberExpr.Member is not PropertyInfo propertyInfo)
                throw new ArgumentException("A expressão deve referenciar uma propriedade válida.", nameof(propertyExpression));

            if (!propertyInfo.CanWrite)
                throw new InvalidOperationException("A propriedade deve ter setter público.");

            var getter = propertyExpression.Compile();

            var paramTarget = Expression.Parameter(typeof(T), "target");
            var paramValue = Expression.Parameter(typeof(decimal), "value");

            var setterCall = Expression.Call(
                paramTarget,
                propertyInfo.GetSetMethod(),
                paramValue);

            var setter = Expression.Lambda<Action<T, decimal>>(setterCall, paramTarget, paramValue).Compile();

            foreach (var item in source)
            {
                var originalValue = getter(item);
                var roundedValue = Math.Round(originalValue, decimals);
                setter(item, roundedValue);
            }
        }

        public static IEnumerable<T> AllMinBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> selector)
            where TKey : IComparable<TKey>
        {
            if (source.IsNullOrEmpty())
                return Enumerable.Empty<T>();

            var minValue = source.Min(selector);

            return source.Where(item => selector(item).CompareTo(minValue) == Constants.ComparisonEquals);
        }

        public static IEnumerable<T> AllMaxBy<T, TKey>(this IEnumerable<T> source, Func<T, TKey> selector)
            where TKey : IComparable<TKey>
        {
            if (source.IsNullOrEmpty())
                return Enumerable.Empty<T>();

            var maxValue = source.Max(selector);

            return source.Where(item => selector(item).CompareTo(maxValue) == Constants.ComparisonEquals);
        }
    }
}