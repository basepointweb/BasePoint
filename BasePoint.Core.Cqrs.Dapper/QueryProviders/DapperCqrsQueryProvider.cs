using BasePoint.Core.Application.Cqrs.QueryProviders;
using Dapper;
using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.QueryProviders
{
    /// <summary>
    /// Base of the queries of one output. A derived class only has to override <see cref="SqlSelectCommand"/> and,
    /// to list all, <see cref="OrderByClause"/>. The select must give the alias "t" to the main table
    /// (see <see cref="IdCriteria"/>).
    /// </summary>
    public abstract class DapperCqrsQueryProvider<ResultOutput> : ICqrsQueryProvider<ResultOutput>, IListAllCqrsQueryProvider<ResultOutput>
    {
        protected IDbConnection _connection;

        public DapperCqrsQueryProvider(IDbConnection connection)
        {
            _connection = connection;
        }

        /// <summary>Select and joins, without Where, Order By or Limit.</summary>
        protected virtual string SqlSelectCommand => throw NotOverridden(nameof(SqlSelectCommand));

        /// <summary>Columns of the Order By of <see cref="GetAll"/>.</summary>
        protected virtual string OrderByClause => throw NotOverridden(nameof(OrderByClause));

        protected virtual string IdCriteria => "t.Id = @Id";

        public virtual async Task<ResultOutput> GetById(Guid id)
        {
            var results = await QueryAsync(SqlSelectCommand + " Where " + IdCriteria, new { Id = id });

            return results.FirstOrDefault();
        }

        public virtual async Task<IList<ResultOutput>> GetAll()
        {
            return (await QueryAsync(SqlSelectCommand + " Order By " + OrderByClause, null)).ToList();
        }

        /// <summary>Reads the rows of the queries above. Override it for multi-mapping.</summary>
        protected virtual Task<IEnumerable<ResultOutput>> QueryAsync(string sql, object parameters)
        {
            return _connection.QueryAsync<ResultOutput>(sql, parameters);
        }

        private NotSupportedException NotOverridden(string member) =>
            new($"{GetType().Name} must override {member}, or override the methods that use it.");
    }
}
