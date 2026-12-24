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

        /// <summary>The criteria of <see cref="GetByIds"/>. Override it together with <see cref="IdCriteria"/>.</summary>
        protected virtual string GetIdsCriteria(string parameterList) => $"t.Id In ({parameterList})";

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

        /// <summary>
        /// Uses the select command and <see cref="QueryAsync"/>: a provider that loads more in an override of
        /// <see cref="GetById"/> has to override this method too.
        /// </summary>
        public virtual async Task<IList<Entity>> GetByIds(IEnumerable<Guid> ids)
        {
            var requestedIds = ids.Distinct().ToList();

            // "In ()" is not valid SQL.
            if (requestedIds.Count == 0)
                return [];

            // One parameter for each id: Dapper does not apply the type handlers to the items of a list.
            var parameters = new DynamicParameters();

            for (var index = 0; index < requestedIds.Count; index++)
                parameters.Add("Id" + index, requestedIds[index]);

            var parameterList = string.Join(", ", requestedIds.Select((_, index) => "@Id" + index));

            return await QueryListAsync("Where " + GetIdsCriteria(parameterList), parameters);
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

        /// <summary>Whether any of the columns has the id, e.g. to refuse the delete of a record in use.</summary>
        /// <param name="id">Id referenced by the columns.</param>
        /// <param name="references">Tables and columns that point to the entity. Never take them from user input.</param>
        protected async Task<bool> IsReferencedAsync(Guid id, params (string TableName, string ColumnName)[] references)
        {
            if (references.Length == 0)
                return false;

            var criteria = string.Join(" Or ", references.Select(reference =>
                $"Exists (Select 1 From {Identifier(reference.TableName)} Where {Identifier(reference.ColumnName)} = @Id)"));

            return await _connection.ExecuteScalarAsync<bool>($"Select Case When {criteria} Then 1 Else 0 End;", new { Id = id });
        }

        /// <summary>How many rows of the table have the id in the column.</summary>
        /// <param name="tableName">Table to count in. Never take it from user input.</param>
        /// <param name="columnName">Column that holds the id. Never take it from user input.</param>
        /// <param name="id">Id to count.</param>
        protected Task<int> CountByAsync(string tableName, string columnName, Guid id)
        {
            var sql = $"Select Count(*) From {Identifier(tableName)} Where {Identifier(columnName)} = @Id;";

            return _connection.ExecuteScalarAsync<int>(sql, new { Id = id });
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

        // Table and column names cannot be parameters, so only plain names are written in the command.
        private static string Identifier(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '`'))
                throw new ArgumentException($"'{name}' is not a table or column name.");

            return name;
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
