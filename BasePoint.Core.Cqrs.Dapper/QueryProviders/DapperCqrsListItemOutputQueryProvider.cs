using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using Dapper;
using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.QueryProviders
{
    /// <summary>
    /// Base of the paginated list queries. A derived class only has to override <see cref="SqlSelectCommand"/>,
    /// <see cref="SqlCountSelectCommand"/>, <see cref="OrderByClause"/> and <see cref="FilterableColumns"/>.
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

        public virtual async Task<int> Count(IList<SearchFilterInput> filters)
        {
            var parameters = new DynamicParameters();
            var sqlWhere = SearchFilterSqlBuilder.BuildWhere(filters, FilterableColumns, parameters);

            return await _connection.ExecuteScalarAsync<int>(SqlCountSelectCommand + sqlWhere, parameters);
        }

        public virtual async Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage)
        {
            var parameters = new DynamicParameters();
            var sqlWhere = SearchFilterSqlBuilder.BuildWhere(filters, FilterableColumns, parameters);

            parameters.Add("Offset", (pageNumber - 1) * itemsPerPage);
            parameters.Add("ItemsPerPage", itemsPerPage);

            var sql = SqlSelectCommand + sqlWhere + " Order By " + OrderByClause + " Limit @ItemsPerPage Offset @Offset;";

            return (await _connection.QueryAsync<ResultOutput>(sql, parameters)).ToList();
        }

        private NotSupportedException NotOverridden(string member) =>
            new($"{GetType().Name} must override {member}, or override Count and GetPaginatedResults.");
    }
}
