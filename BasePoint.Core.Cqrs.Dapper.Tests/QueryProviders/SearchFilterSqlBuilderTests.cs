using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Cqrs.Dapper.QueryProviders;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Exceptions;
using Dapper;
using FluentAssertions;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.QueryProviders
{
    public class SearchFilterSqlBuilderTests
    {
        private static readonly Dictionary<string, FilterableColumn> Columns = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = FilterableColumn.Text("t.Name"),
            ["Year"] = FilterableColumn.Integer("t.Year"),
            ["IsActive"] = FilterableColumn.Boolean("t.IsActive"),
            ["Day"] = FilterableColumn.Enum<DayOfWeek>("t.Day")
        };

        private readonly DynamicParameters _parameters = new();

        private string Build(string property, FilterType type, object value) =>
            SearchFilterSqlBuilder.BuildWhere(
                [new SearchFilterInput { FilterProperty = property, FilterType = type, FilterValue = value }],
                Columns,
                _parameters);

        [Fact]
        public void BuildWhere_ThereAreNoFilters_ReturnsEmpty()
        {
            SearchFilterSqlBuilder.BuildWhere(null, Columns, _parameters).Should().BeEmpty();
            SearchFilterSqlBuilder.BuildWhere([], Columns, _parameters).Should().BeEmpty();
        }

        [Theory]
        [InlineData(FilterType.Equals, " Where t.Name = @Filter0", "a_b")]
        [InlineData(FilterType.Containing, " Where t.Name Like @Filter0", "%a\\_b%")]
        [InlineData(FilterType.StartsWith, " Where t.Name Like @Filter0", "a\\_b%")]
        [InlineData(FilterType.EndsWith, " Where t.Name Like @Filter0", "%a\\_b")]
        public void BuildWhere_TextFilter_ReturnsParameterizedCondition(FilterType type, string expected, string parameter)
        {
            Build("name", type, "a_b").Should().Be(expected);
            _parameters.Get<string>("Filter0").Should().Be(parameter);
        }

        [Theory]
        [InlineData("Monday")]
        [InlineData("1")]
        public void BuildWhere_EnumByNameOrNumber_ConvertsToNumber(string value)
        {
            Build("Day", FilterType.Equals, value);

            _parameters.Get<int>("Filter0").Should().Be(1);
        }

        [Theory]
        [InlineData("1=1 -- ", "x")]
        [InlineData(null, "x")]
        [InlineData("Year", "abc")]
        [InlineData("Year", "99999999999")]
        [InlineData("IsActive", "yes")]
        [InlineData("Day", "99")]
        public void BuildWhere_PropertyOrValueIsInvalid_ThrowsException(string property, string value)
        {
            var action = () => Build(property, FilterType.Equals, value);

            action.Should().Throw<InvalidInputException>();
        }

        [Theory]
        [InlineData("", "")]
        [InlineData("abc", "abc")]
        [InlineData("50%_a\\b", "50\\%\\_a\\\\b")]
        public void EscapeLike_Always_EscapesTheWildcards(string text, string expected)
        {
            SearchFilterSqlBuilder.EscapeLike(text).Should().Be(expected);
        }

        [Fact]
        public void Search_SeveralColumns_FiltersTheirConcatenation()
        {
            var column = FilterableColumn.Search("t.Name", "t.Email");

            column.SqlName.Should().Be("CONCAT_WS(' ', t.Name, t.Email)");
            column.Convert("a").Should().Be("a");
        }

        [Fact]
        public void BuildWhere_FilterTypeIsOutOfTheEnum_ThrowsException()
        {
            var action = () => Build("Name", (FilterType)99, "x");

            action.Should().Throw<InvalidInputException>();
        }
    }
}
