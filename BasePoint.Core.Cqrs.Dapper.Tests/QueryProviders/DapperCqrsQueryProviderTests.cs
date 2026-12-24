using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Cqrs.Dapper.QueryProviders;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Exceptions;
using Dapper;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using System.Data;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.QueryProviders
{
    /// <summary>
    /// The default queries of the query providers, against a real database in memory.
    /// </summary>
    public sealed class DapperCqrsQueryProviderTests : IDisposable
    {
        private record Output
        {
            public string Name { get; init; }
        }

        private class Provider : DapperCqrsQueryProvider<Output>
        {
            public Provider(IDbConnection connection) : base(connection)
            {
            }

            protected override string SqlSelectCommand => "Select t.Name From Sample t";
            protected override string OrderByClause => "t.Name";
            protected override string IdCriteria => "t.Code = 'b' And @Id Is Not Null";
        }

        private class BareProvider : DapperCqrsQueryProvider<Output>
        {
            public BareProvider(IDbConnection connection) : base(connection)
            {
            }
        }

        private class ListProvider : DapperCqrsListItemOutputQueryProvider<Output>
        {
            public string ExtraCondition { get; set; }

            public ListProvider(IDbConnection connection) : base(connection)
            {
            }

            protected override string SqlSelectCommand => "Select t.Name From Sample t";
            protected override string SqlCountSelectCommand => "Select Count(*) From Sample t";
            protected override string OrderByClause => "t.Name";

            protected override IReadOnlyDictionary<string, string> SortableColumns =>
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Name"] = "t.Name" };

            protected override IReadOnlyDictionary<string, FilterableColumn> FilterableColumns =>
                new Dictionary<string, FilterableColumn> { ["Name"] = FilterableColumn.Text("t.Name") };

            protected override string BuildWhere(IList<SearchFilterInput> filters, DynamicParameters parameters)
            {
                var sqlWhere = base.BuildWhere(filters, parameters);

                return ExtraCondition is null ? sqlWhere : AppendCondition(sqlWhere, ExtraCondition);
            }

            protected override async Task<IList<Output>> QueryPageAsync(string sql, object parameters)
            {
                var page = await base.QueryPageAsync(sql, parameters);

                return page.Select(output => output with { Name = output.Name.ToUpperInvariant() }).ToList();
            }
        }

        private readonly SqliteConnection _connection;

        public DapperCqrsQueryProviderTests()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
            _connection.Execute("Create Table Sample (Code TEXT, Name TEXT);");
            _connection.Execute("Insert Into Sample Values ('c', 'gamma'), ('a', 'alpha'), ('b', 'beta');");
        }

        public void Dispose() => _connection.Dispose();

        [Fact]
        public async Task GetById_Always_UsesTheIdCriteria()
        {
            var result = await new Provider(_connection).GetById(Guid.NewGuid());

            result.Name.Should().Be("beta");
        }

        [Fact]
        public async Task GetById_ThereIsNoRow_ReturnsNull()
        {
            _connection.Execute("Delete From Sample;");

            var result = await new Provider(_connection).GetById(Guid.NewGuid());

            result.Should().BeNull();
        }

        [Fact]
        public async Task GetAll_Always_ReturnsInTheOrder()
        {
            var results = await new Provider(_connection).GetAll();

            results.Select(x => x.Name).Should().Equal("alpha", "beta", "gamma");
        }

        [Fact]
        public async Task GetById_SelectIsNotOverridden_ThrowsException()
        {
            var action = () => new BareProvider(_connection).GetById(Guid.NewGuid());

            await action.Should().ThrowAsync<NotSupportedException>();
        }

        [Theory]
        [InlineData(null, "", 3)]
        [InlineData("t.Name = 'alpha' Or t.Name = 'beta'", "", 2)]
        [InlineData("t.Name = 'alpha' Or t.Name = 'beta'", "a", 1)]
        [InlineData("t.Name = 'alpha' Or t.Name = 'beta'", "gam", 0)]
        public async Task CountAndGetPaginatedResults_ThereIsAnExtraCondition_ApplyItWithTheFilters(
            string condition, string name, int expected)
        {
            var provider = new ListProvider(_connection) { ExtraCondition = condition };
            IList<SearchFilterInput> filters = name.Length == 0
                ? null
                : [new SearchFilterInput { FilterProperty = "Name", FilterType = FilterType.StartsWith, FilterValue = name }];

            var count = await provider.Count(filters);
            var results = await provider.GetPaginatedResults(filters, 1, 10);

            count.Should().Be(expected);
            results.Should().HaveCount(expected);
        }

        [Theory]
        [InlineData("Name", false, "ALPHA")]
        [InlineData("name", true, "GAMMA")]
        [InlineData(null, true, "ALPHA")]
        [InlineData("", true, "ALPHA")]
        public async Task GetPaginatedResults_ASortIsChosen_OrdersByIt(string sortBy, bool descending, string first)
        {
            var results = await new ListProvider(_connection).GetPaginatedResults(null, 1, 10, sortBy, descending);

            results[0].Name.Should().Be(first);
        }

        [Theory]
        [InlineData("Code")]
        [InlineData("t.Name")]
        [InlineData("Name; Drop Table Sample")]
        public async Task GetPaginatedResults_TheColumnIsNotSortable_ThrowsException(string sortBy)
        {
            var action = () => new ListProvider(_connection).GetPaginatedResults(null, 1, 10, sortBy, false);

            await action.Should().ThrowAsync<InvalidInputException>();
        }

        [Fact]
        public async Task GetPaginatedResults_QueryPageIsOverridden_ReceivesTheRequestedPage()
        {
            var results = await new ListProvider(_connection).GetPaginatedResults(null, 2, 2);

            results.Select(x => x.Name).Should().Equal("GAMMA");
        }
    }
}
