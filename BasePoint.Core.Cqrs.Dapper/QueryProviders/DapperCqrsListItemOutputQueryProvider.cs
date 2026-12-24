using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.Shared;
using Dapper;
using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.QueryProviders
{
    /// <summary>
    /// Base of the paginated list queries. A derived class only has to override <see cref="SqlSelectCommand"/>,
    /// <see cref="SqlCountSelectCommand"/>, <see cref="OrderByClause"/> and <see cref="FilterableColumns"/>.
    /// Extra conditions go in <see cref="BuildWhere"/>, and another way of reading the rows in <see cref="QueryPageAsync"/>.
    /// </summary>
    public abstract class DapperCqrsListItemOutputQueryProvider<ResultOutput> : IListItemOutputCqrsQueryProvider<ResultOutput>
    {
        protected IDbConnection _connection;

        public DapperCqrsListItemOutputQueryProvider(IDbConnection connection)
        {
            _connection = connection;
        }

        /// <summary>Select and joins, without Where, Order By or Limit.</summary>
        protected virtual string SqlSelectCommand => throw NotOverridden(nameof(SqlSelectCommand));

        /// <summary>Count of the same rows, with the joins that the filterable columns need.</summary>
        protected virtual string SqlCountSelectCommand => throw NotOverridden(nameof(SqlCountSelectCommand));

        /// <summary>Columns of the Order By. End it with a unique column, so that pages do not overlap.</summary>
        protected virtual string OrderByClause => throw NotOverridden(nameof(OrderByClause));

        /// <summary>Filter property names accepted from the client. Use a case insensitive comparer.</summary>
        protected virtual IReadOnlyDictionary<string, FilterableColumn> FilterableColumns =>
            throw NotOverridden(nameof(FilterableColumns));

        /// <summary>
        /// Names accepted to order by, each with its expression in the select, such as ["Name"] = "t.Name". The
        /// expression is written into the SQL: never build it from received text. Use a case insensitive comparer.
        /// </summary>
        protected virtual IReadOnlyDictionary<string, string> SortableColumns => NoSortableColumns;

        private static readonly Dictionary<string, string> NoSortableColumns = [];

        public virtual async Task<int> Count(IList<SearchFilterInput> filters)
        {
            var parameters = new DynamicParameters();
            var sqlWhere = BuildWhere(filters, parameters);

            return await _connection.ExecuteScalarAsync<int>(SqlCountSelectCommand + sqlWhere, parameters);
        }

        public virtual Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage)
        {
            return GetPaginatedResults(filters, pageNumber, itemsPerPage, null, false);
        }

        public virtual async Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage, string sortBy, bool sortDescending)
        {
            var parameters = new DynamicParameters();
            var sqlWhere = BuildWhere(filters, parameters);

            parameters.Add("Offset", (pageNumber - 1) * itemsPerPage);
            parameters.Add("ItemsPerPage", itemsPerPage);

            var sql = SqlSelectCommand + sqlWhere + " Order By " + BuildOrderBy(sortBy, sortDescending) + " Limit @ItemsPerPage Offset @Offset;";

            return await QueryPageAsync(sql, parameters);
        }

        /// <summary>
        /// The chosen column, followed by <see cref="OrderByClause"/>, which breaks the ties so that pages do not overlap.
        /// </summary>
        protected virtual string BuildOrderBy(string sortBy, bool sortDescending)
        {
            if (string.IsNullOrEmpty(sortBy))
                return OrderByClause;

            if (!SortableColumns.TryGetValue(sortBy, out var column))
                throw new InvalidInputException(Constants.ErrorMessages.PropertyIsInvalid.Format(sortBy));

            return $"{column} {(sortDescending ? "Desc" : "Asc")}, {OrderByClause}";
        }

        /// <summary>The Where clause of the count and of the page. Empty when there is nothing to filter.</summary>
        protected virtual string BuildWhere(IList<SearchFilterInput> filters, DynamicParameters parameters)
        {
            return SearchFilterSqlBuilder.BuildWhere(filters, FilterableColumns, parameters);
        }

        /// <summary>Reads the rows of the page. Override it for multi-mapping or to complete the rows.</summary>
        protected virtual async Task<IList<ResultOutput>> QueryPageAsync(string sql, object parameters)
        {
            return (await _connection.QueryAsync<ResultOutput>(sql, parameters)).ToList();
        }

        /// <summary>
        /// Adds a condition to the clause of <see cref="BuildWhere"/>. The condition is written into the SQL: pass
        /// received values as parameters.
        /// </summary>
        protected static string AppendCondition(string sqlWhere, string condition)
        {
            return sqlWhere + (string.IsNullOrEmpty(sqlWhere) ? " Where " : " And ") + "(" + condition + ")";
        }

        private NotSupportedException NotOverridden(string member) =>
            new($"{GetType().Name} must override {member}, or override Count and GetPaginatedResults.");
    }
}
