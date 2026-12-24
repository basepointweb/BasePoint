using BasePoint.Core.Cqrs.Dapper.Handlers;
using Dapper;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.Handlers
{
    public sealed class DateOnlyTypeHandlerTests : IDisposable
    {
        private record Row
        {
            public DateOnly Day { get; init; }
            public DateOnly? OptionalDay { get; init; }
        }

        private readonly SqliteConnection _connection;

        public DateOnlyTypeHandlerTests()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();
        }

        public void Dispose() => _connection.Dispose();

        [Theory]
        [InlineData("2024-02-29")]
        [InlineData("2024-02-29 23:59:59")]
        public async Task Query_ColumnHasADate_ReadsTheDay(string value)
        {
            var row = await _connection.QuerySingleAsync<Row>("Select @Value As Day, @Value As OptionalDay", new { Value = value });

            row.Day.Should().Be(new DateOnly(2024, 2, 29));
            row.OptionalDay.Should().Be(new DateOnly(2024, 2, 29));
        }

        [Fact]
        public async Task Query_NullableColumnIsNull_ReadsNull()
        {
            var row = await _connection.QuerySingleAsync<Row>("Select '2024-01-01' As Day, Null As OptionalDay");

            row.OptionalDay.Should().BeNull();
        }

        [Fact]
        public async Task Query_DateOnlyParameter_IsWrittenAsADate()
        {
            DateOnly? day = new DateOnly(2024, 12, 31);
            DateOnly? none = null;

            var row = await _connection.QuerySingleAsync<Row>("Select @Day As Day, @None As OptionalDay", new { Day = day, None = none });

            row.Day.Should().Be(day);
            row.OptionalDay.Should().BeNull();
        }

        [Theory]
        [InlineData(1, 1, 1)]
        [InlineData(9999, 12, 31)]
        public void Parse_ValueIsADateTime_ReturnsTheDay(int year, int month, int day)
        {
            var result = new DateOnlyTypeHandler().Parse(new DateTime(year, month, day, 12, 0, 0));

            result.Should().Be(new DateOnly(year, month, day));
        }
    }
}
