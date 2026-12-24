using BasePoint.Core.Cqrs.Dapper.CommandProviders;
using BasePoint.Core.Cqrs.Dapper.EntityCommands;
using BasePoint.Core.Cqrs.Dapper.Handlers;
using BasePoint.Core.Cqrs.Dapper.TableDefinitions;
using BasePoint.Core.Cqrs.Dapper.Tests.Domain.Entities;
using BasePoint.Core.Cqrs.Dapper.Tests.TableDefinitions;
using BasePoint.Core.Domain.Cqrs;
using Dapper;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using System.Data;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.Domain.Cqrs.CommandProviders
{
    /// <summary>
    /// The default commands and queries of the provider, against a real database in memory.
    /// </summary>
    public sealed class DapperCqrsCommandProviderDefaultsTests : IDisposable
    {
        private const string SqlSelect = "Select t.Id, t.Code, t.Name From EntityTestTable t";

        private class TestProvider : DapperCqrsCommandProvider<DapperTestEntity>
        {
            public TestProvider(IDbConnection connection)
                : base(connection, DapperTestEntityTableDefinition.TableDefinition, SqlSelect)
            {
            }

            public Task<DapperTestEntity> First(string sqlWhere, object parameters) => QueryFirstAsync(sqlWhere, parameters);

            public Task<IList<DapperTestEntity>> List(string sqlWhere, object parameters = null) => QueryListAsync(sqlWhere, parameters);

            public Task<bool> IsReferenced(Guid id, params (string, string)[] references) => IsReferencedAsync(id, references);

            public Task<int> CountBy(string tableName, string columnName, Guid id) => CountByAsync(tableName, columnName, id);
        }

        private class OverridingProvider : TestProvider
        {
            public string LastSql { get; private set; }

            public OverridingProvider(IDbConnection connection) : base(connection)
            {
            }

            protected override Task<IEnumerable<DapperTestEntity>> QueryAsync(string sql, object parameters)
            {
                LastSql = sql;

                return Task.FromResult<IEnumerable<DapperTestEntity>>([]);
            }
        }

        private class BareProvider : DapperCqrsCommandProvider<DapperTestEntity>
        {
            public BareProvider(IDbConnection connection) : base(connection)
            {
            }
        }

        private readonly SqliteConnection _connection;
        private readonly TestProvider _provider;

        public DapperCqrsCommandProviderDefaultsTests()
        {
            SqlMapper.AddTypeHandler(new MySqlGuidTypeHandler());
            SqlMapper.RemoveTypeMap(typeof(Guid));

            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
            _connection.Execute("Create Table EntityTestTable (Id TEXT, Code TEXT, Name TEXT);");

            _provider = new TestProvider(_connection);
        }

        public void Dispose() => _connection.Dispose();

        private async Task<DapperTestEntity> Add(string code, string name)
        {
            var entity = new DapperTestEntity { Code = code, Name = name };

            await _provider.GetAddCommand(entity).ExecuteAsync();

            return entity;
        }

        [Fact]
        public async Task GetAddCommand_Always_InsertsTheEntity()
        {
            var entity = await Add("001", "First");

            var saved = await _provider.GetById(entity.Id);

            saved.Id.Should().Be(entity.Id);
            saved.Code.Should().Be("001");
            saved.Name.Should().Be("First");
        }

        [Fact]
        public async Task GetUpdateCommand_APropertyChanged_UpdatesOnlyThatEntity()
        {
            var entity = await Add("001", "First");
            var other = await Add("002", "Second");
            entity.SetStateAsUnchanged();
            entity.Name = "Changed";
            entity.SetStateAsUpdated();

            await _provider.GetUpdateCommand(entity).ExecuteAsync();

            (await _provider.GetById(entity.Id)).Name.Should().Be("Changed");
            (await _provider.GetById(other.Id)).Name.Should().Be("Second");
        }

        [Fact]
        public async Task GetDeleteCommand_Always_DeletesOnlyThatEntity()
        {
            var entity = await Add("001", "First");
            var other = await Add("002", "Second");
            entity.SetStateAsUnchanged();
            entity.SetStateAsDeleted();

            await _provider.GetDeleteCommand(entity).ExecuteAsync();

            (await _provider.GetById(entity.Id)).Should().BeNull();
            (await _provider.GetById(other.Id)).Should().NotBeNull();
        }

        [Fact]
        public async Task QueryFirstAndList_Always_ApplyTheClause()
        {
            await Add("001", "First");
            await Add("002", "Second");

            (await _provider.First("Where t.Code = @Code", new { Code = "002" })).Name.Should().Be("Second");
            (await _provider.First("Where t.Code = @Code", new { Code = "999" })).Should().BeNull();
            (await _provider.List("Order By t.Code")).Select(e => e.Code).Should().Equal("001", "002");
        }

        [Fact]
        public async Task GetById_QueryAsyncIsOverridden_UsesIt()
        {
            var provider = new OverridingProvider(_connection);

            await provider.GetById(Guid.NewGuid());

            provider.LastSql.Should().Be(SqlSelect + " Where t.Id = @Id");
        }

        [Theory]
        [InlineData("001", true)]
        [InlineData("999", false)]
        [InlineData(null, false)]
        public async Task ExistsAsync_ByValue_ReturnsWhetherThereIsARow(string code, bool expected)
        {
            await Add("001", "First");

            (await _provider.ExistsAsync(nameof(DapperTestEntity.Code), code)).Should().Be(expected);
        }

        [Fact]
        public async Task ExistsAsync_WithExceptId_IgnoresThatRow()
        {
            var entity = await Add("001", "First");

            (await _provider.ExistsAsync(nameof(DapperTestEntity.Code), "001", entity.Id)).Should().BeFalse();
            (await _provider.ExistsAsync(nameof(DapperTestEntity.Code), "001", Guid.NewGuid())).Should().BeTrue();
        }

        [Theory]
        [InlineData("NotMapped")]
        [InlineData("Name = Name Or 1 = 1")]
        public async Task ExistsAsync_PropertyIsNotInTheTable_Throws(string propertyName)
        {
            var act = () => _provider.ExistsAsync(propertyName, "x");

            await act.Should().ThrowAsync<ArgumentException>();
        }

        [Fact]
        public async Task GetByIds_Always_ReturnsOnlyTheExistingOnes()
        {
            var first = await Add("001", "First");
            await Add("002", "Second");
            var third = await Add("003", "Third");

            var found = await _provider.GetByIds([first.Id, third.Id, first.Id, Guid.NewGuid()]);

            found.Select(e => e.Code).Should().BeEquivalentTo("001", "003");
        }

        [Fact]
        public async Task GetByIds_NoIds_DoesNotQuery()
        {
            var provider = new OverridingProvider(_connection);

            (await provider.GetByIds([])).Should().BeEmpty();

            provider.LastSql.Should().BeNull();
        }

        [Fact]
        public async Task IsReferencedAsync_Always_LooksInEveryColumn()
        {
            var id = Guid.NewGuid();
            _connection.Execute("Create Table First (OwnerId TEXT); Create Table Second (OwnerId TEXT);");
            _connection.Execute("Insert Into Second Values (@Id);", new { Id = id });

            (await _provider.IsReferenced(id, ("First", "OwnerId"), ("Second", "OwnerId"))).Should().BeTrue();
            (await _provider.IsReferenced(id, ("First", "OwnerId"))).Should().BeFalse();
            (await _provider.IsReferenced(Guid.NewGuid(), ("Second", "OwnerId"))).Should().BeFalse();
            (await _provider.IsReferenced(id)).Should().BeFalse();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        public async Task CountByAsync_Always_CountsTheRowsOfTheId(int rows)
        {
            var id = Guid.NewGuid();
            _connection.Execute("Create Table First (OwnerId TEXT);");
            _connection.Execute("Insert Into First Values (@Id);", new { Id = Guid.NewGuid() });

            for (var i = 0; i < rows; i++)
                _connection.Execute("Insert Into First Values (@Id);", new { Id = id });

            (await _provider.CountBy("First", "OwnerId", id)).Should().Be(rows);
        }

        [Theory]
        [InlineData("", "OwnerId")]
        [InlineData("First Where 1 = 1", "OwnerId")]
        [InlineData("First", "OwnerId = OwnerId Or 1")]
        public async Task CountByAsync_NameIsNotAnIdentifier_Throws(string tableName, string columnName)
        {
            var act = () => _provider.CountBy(tableName, columnName, Guid.NewGuid());

            await act.Should().ThrowAsync<ArgumentException>();
        }

        [Fact]
        public void GetAddCommand_WithoutTableDefinition_Throws()
        {
            var act = () => new BareProvider(_connection).GetAddCommand(new DapperTestEntity());

            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public async Task GetById_WithoutSelectCommand_Throws()
        {
            var act = () => new BareProvider(_connection).GetById(Guid.NewGuid());

            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        private class OverridingCommand(IDbConnection connection, DapperTestEntity entity)
            : DapperCommand<DapperTestEntity>(connection, entity, DapperTestEntityTableDefinition.TableDefinition)
        {
            public override IList<CommandDefinition> CreateCommandDefinitions(DapperTestEntity entity)
                => base.CreateCommandDefinitions(entity);
        }

        [Fact]
        public void CreateCommandDefinitions_OverrideCallsBase_AddsNothing()
        {
            var entity = new DapperTestEntity { Code = "001", Name = "First" };

            var definitions = new OverridingCommand(_connection, entity).CreateCommandDefinitions(entity);

            definitions.Should().BeEmpty();
        }

        [Fact]
        public void CreateCommandDefinitions_WithoutSubclass_FollowsTheState()
        {
            var entity = new DapperTestEntity { Code = "001", Name = "First" };
            var command = new DapperCommand<DapperTestEntity>(_connection, entity, DapperTestEntityTableDefinition.TableDefinition);

            var definitions = command.CreateCommandDefinitions(entity);

            definitions.Should().ContainSingle().Which.CommandText.Should().StartWith("Insert Into EntityTestTable");
        }
    }
}
