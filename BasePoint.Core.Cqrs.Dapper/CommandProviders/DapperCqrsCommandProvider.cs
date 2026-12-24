using BasePoint.Core.Cqrs.Dapper.EntityCommands;
using BasePoint.Core.Cqrs.Dapper.TableDefinitions;
using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Domain.Cqrs.CommandProviders;
using BasePoint.Core.Domain.Entities.Interfaces;
using Dapper;
using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.CommandProviders
{
    /// <summary>
    /// Loads and saves entities. With a table definition and a select command, no method has to be written:
    /// the select command must give the alias "t" to the table of the entity (see <see cref="IdCriteria"/>).
    /// </summary>
    public abstract class DapperCqrsCommandProvider<Entity> : ICqrsCommandProvider<Entity> where Entity : IBaseEntity
    {
        protected IDbConnection _connection;

        /// <summary>The table of the entity. Used by the default commands and by <see cref="ExistsAsync"/>.</summary>
        protected DapperTableDefinition TableDefinition { get; }

        /// <summary>The select of the entity, without "Where", "Order By" or "Limit".</summary>
        protected string SqlSelectCommand { get; }

        protected virtual string IdCriteria => "t.Id = @Id";

        public DapperCqrsCommandProvider(IDbConnection connection)
        {
            _connection = connection;
        }

        public DapperCqrsCommandProvider(
            IDbConnection connection,
            DapperTableDefinition tableDefinition,
            string sqlSelectCommand = null) : this(connection)
        {
            TableDefinition = tableDefinition;
            SqlSelectCommand = sqlSelectCommand;
        }

        public virtual Task<Entity> GetById(Guid id)
        {
            return QueryFirstAsync("Where " + IdCriteria, new { Id = id });
        }

        public virtual IEntityCommand GetAddCommand(Entity entity) => CreateEntityCommand(entity);

        public virtual IEntityCommand GetDeleteCommand(Entity entity) => CreateEntityCommand(entity);

        public virtual IEntityCommand GetUpdateCommand(Entity entity) => CreateEntityCommand(entity);

        /// <summary>
        /// The command of the three operations. Override it to return the command of an aggregate.
        /// </summary>
        protected virtual IEntityCommand CreateEntityCommand(Entity entity)
        {
            return new DapperCommand<Entity>(_connection, entity, GetRequiredTableDefinition());
        }

        /// <summary>
        /// Whether a row has the value in the property. The column comes from the table definition.
        /// A null value never exists, as in a unique index.
        /// </summary>
        /// <param name="propertyName">Name of the entity property, e.g. nameof(Sample.Name).</param>
        /// <param name="value">Value to look for. A referenced entity is compared by its id.</param>
        /// <param name="exceptId">Id of a row to ignore, to look for another one in updates.</param>
        public virtual async Task<bool> ExistsAsync(string propertyName, object value, Guid? exceptId = null)
        {
            var tableDefinition = GetRequiredTableDefinition();
            var column = GetColumn(tableDefinition, propertyName);

            if (value is IBaseEntity referencedEntity)
                value = referencedEntity.Id;

            if (value is null)
                return false;

            var parameters = new DynamicParameters();
            parameters.Add("Value", value);

            var criteria = column.DbFieldName + " = @Value";

            if (exceptId.HasValue)
            {
                criteria += " And " + GetColumn(tableDefinition, nameof(IBaseEntity.Id)).DbFieldName + " <> @ExceptId";
                parameters.Add("ExceptId", exceptId.Value);
            }

            var sql = "Select Case When Exists (Select 1 From " + tableDefinition.TableName + " Where " + criteria + ") Then 1 Else 0 End;";

            return await _connection.ExecuteScalarAsync<bool>(sql, parameters);
        }

        /// <param name="sqlWhere">Clause appended to the select command, keywords included, e.g. "Where t.Code = @Code".</param>
        protected async Task<Entity> QueryFirstAsync(string sqlWhere, object parameters = null)
        {
            return (await QueryAsync(GetSql(sqlWhere), parameters)).FirstOrDefault();
        }

        /// <param name="sqlWhere">Clause appended to the select command, keywords included, e.g. "Where t.Code = @Code".</param>
        protected async Task<IList<Entity>> QueryListAsync(string sqlWhere, object parameters = null)
        {
            return (await QueryAsync(GetSql(sqlWhere), parameters)).ToList();
        }

        /// <summary>
        /// Runs a query of the provider. Override it to load the referenced entities or the children.
        /// </summary>
        protected virtual Task<IEnumerable<Entity>> QueryAsync(string sql, object parameters)
        {
            return _connection.QueryAsync<Entity>(sql, parameters);
        }

        private string GetSql(string sqlWhere)
        {
            if (string.IsNullOrWhiteSpace(SqlSelectCommand))
                throw new InvalidOperationException($"{GetType().Name} has no select command: pass it to the base constructor or override the query.");

            return SqlSelectCommand + " " + sqlWhere;
        }

        private DapperTableDefinition GetRequiredTableDefinition()
        {
            return TableDefinition
                ?? throw new InvalidOperationException($"{GetType().Name} has no table definition: pass it to the base constructor or override the method.");
        }

        private static DapperTableColumnDefinition GetColumn(DapperTableDefinition tableDefinition, string propertyName)
        {
            return tableDefinition.ColumnDefinitions.FirstOrDefault(c => c.EntityFieldName == propertyName)
                ?? throw new ArgumentException($"The property '{propertyName}' is not mapped in the table '{tableDefinition.TableName}'.", nameof(propertyName));
        }
    }
}
