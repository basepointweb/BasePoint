using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Domain.Enumerators;
using FluentAssertions;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Application.Cqrs.QueryProviders
{
    public class ScopedQueryProviderTests
    {
        private readonly Mock<IListItemOutputCqrsQueryProvider<string>> _inner = new();
        private IList<SearchFilterInput> _received;

        public ScopedQueryProviderTests()
        {
            _inner.Setup(x => x.Count(It.IsAny<IList<SearchFilterInput>>()))
                .Callback<IList<SearchFilterInput>>(filters => _received = filters)
                .ReturnsAsync(1);
            _inner.Setup(x => x.GetPaginatedResults(It.IsAny<IList<SearchFilterInput>>(), 2, 10))
                .Callback<IList<SearchFilterInput>, int, int>((filters, _, _) => _received = filters)
                .ReturnsAsync(["item"]);
        }

        private static SearchFilterInput Filter(string property, string value) =>
            new() { FilterProperty = property, FilterType = FilterType.Containing, FilterValue = value };

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Queries_ScopeHasAValue_ReplaceTheFilterOfTheProperty(bool isCount)
        {
            var provider = new ScopedQueryProvider<string>(_inner.Object, "OwnerId", () => "mine");
            IList<SearchFilterInput> filters = [Filter("ownerid", "other"), Filter("Name", "a")];

            if (isCount)
                await provider.Count(filters);
            else
                await provider.GetPaginatedResults(filters, 2, 10);

            _received.Should().BeEquivalentTo(
            [
                Filter("Name", "a"),
                new SearchFilterInput { FilterProperty = "OwnerId", FilterType = FilterType.Equals, FilterValue = "mine" }
            ]);
            filters.Should().HaveCount(2);
        }

        [Fact]
        public async Task GetPaginatedResults_ASortIsChosen_PassesItWithTheScope()
        {
            var provider = new ScopedQueryProvider<string>(_inner.Object, "OwnerId", () => "mine");

            await provider.GetPaginatedResults(null, 2, 10, "Name", true);

            _inner.Verify(x => x.GetPaginatedResults(
                It.Is<IList<SearchFilterInput>>(filters => filters.Single().FilterProperty == "OwnerId"), 2, 10, "Name", true), Times.Once);
        }

        [Fact]
        public async Task Count_ThereAreNoFilters_AddsTheScope()
        {
            await new ScopedQueryProvider<string>(_inner.Object, "OwnerId", () => 7).Count(null);

            _received.Should().ContainSingle().Which.FilterValue.Should().Be("7");
        }

        [Fact]
        public async Task Count_ScopeHasNoValue_KeepsTheFilters()
        {
            IList<SearchFilterInput> filters = [Filter("OwnerId", "other")];
            Guid? scope = null;

            await new ScopedQueryProvider<string>(_inner.Object, "OwnerId", () => scope).Count(filters);

            _received.Should().BeSameAs(filters);
        }
    }
}
