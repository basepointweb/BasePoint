using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.Shared;
using Dapper;

namespace BasePoint.Core.Cqrs.Dapper.QueryProviders
{
    /// <summary>
    /// Builds a parameterized Where clause from the filters of the client. Only the given columns can be filtered,
    /// and no received text is ever written into the SQL.
    /// </summary>
    public static class SearchFilterSqlBuilder
    {
        public static string BuildWhere(
            IEnumerable<SearchFilterInput> filters,
            IReadOnlyDictionary<string, FilterableColumn> columns,
            DynamicParameters parameters)
        {
            var conditions = new List<string>();

            foreach (var filter in filters ?? Enumerable.Empty<SearchFilterInput>())
            {
                var errorMessage = Constants.ErrorMessages.PropertyIsInvalid.Format(filter?.FilterProperty);

                if (filter?.FilterProperty is null
                    || !columns.TryGetValue(filter.FilterProperty, out var column)
                    || !Enum.IsDefined(filter.FilterType))
                    throw new InvalidInputException(errorMessage);

                var name = "Filter" + conditions.Count;
                var text = filter.FilterValue?.ToString() ?? string.Empty;

                object Converted()
                {
                    try
                    {
                        return column.Convert(text);
                    }
                    catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
                    {
                        throw new InvalidInputException(errorMessage);
                    }
                }

                var (condition, value) = filter.FilterType switch
                {
                    FilterType.Containing => ($"{column.SqlName} Like @{name}", $"%{EscapeLike(text)}%"),
                    FilterType.StartsWith => ($"{column.SqlName} Like @{name}", $"{EscapeLike(text)}%"),
                    FilterType.EndsWith => ($"{column.SqlName} Like @{name}", $"%{EscapeLike(text)}"),
                    FilterType.DifferentFrom => ($"{column.SqlName} <> @{name}", Converted()),
                    FilterType.LessThan => ($"{column.SqlName} < @{name}", Converted()),
                    FilterType.LessThanOrEqualTo => ($"{column.SqlName} <= @{name}", Converted()),
                    FilterType.GreaterThan => ($"{column.SqlName} > @{name}", Converted()),
                    FilterType.GreaterThanOrEqualTo => ($"{column.SqlName} >= @{name}", Converted()),
                    FilterType.Empty => ($"Coalesce({column.SqlName}, '') = ''", (object)null),
                    FilterType.NotEmpty => ($"Coalesce({column.SqlName}, '') <> ''", (object)null),
                    _ => ($"{column.SqlName} = @{name}", Converted())
                };

                conditions.Add(condition);

                if (value is not null)
                    parameters.Add(name, value);
            }

            return conditions.Count == 0 ? string.Empty : " Where " + string.Join(" And ", conditions);
        }

        /// <summary>
        /// Escapes the wildcards of Like, so that the text is searched as it was written. For searches written by hand:
        /// the filters built here are already escaped.
        /// </summary>
        public static string EscapeLike(string text) =>
            text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
    }
}
