using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Configurations;
using FluentAssertions;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Configurations
{
    public class AddPaginatedListTests
    {
        private class Provider : IListItemOutputCqrsQueryProvider<string>
        {
            public Task<int> Count(IList<SearchFilterInput> filters) => Task.FromResult(1);

            public Task<IList<string>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage) =>
                Task.FromResult<IList<string>>(["own"]);
        }

        private static readonly GetPaginatedResultsInput Input = new() { PageNumber = 1, ItemsPerPage = 10 };

        private static async Task<IList<string>> Execute(IServiceCollection services)
        {
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();

            var useCase = scope.ServiceProvider
                .GetRequiredService<GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<string>, string>>();

            var output = await useCase.ExecuteAsync(Input);

            return output.OutputObject.ResultsInPage;
        }

        [Fact]
        public async Task AddPaginatedList_WithoutDecoration_UsesTheProvider()
        {
            var services = new ServiceCollection().AddPaginatedList<string, Provider>();

            var results = await Execute(services);

            results.Should().Equal("own");
        }

        [Fact]
        public async Task AddPaginatedList_WithDecoration_UsesTheWrappedProvider()
        {
            var wrapper = new Mock<IListItemOutputCqrsQueryProvider<string>>();
            wrapper.Setup(x => x.GetPaginatedResults(It.IsAny<IList<SearchFilterInput>>(), 1, 10)).ReturnsAsync(["wrapped"]);
            wrapper.Setup(x => x.Count(It.IsAny<IList<SearchFilterInput>>())).ReturnsAsync(1);

            var services = new ServiceCollection().AddPaginatedList<string, Provider>((_, _) => wrapper.Object);

            var results = await Execute(services);

            results.Should().Equal("wrapped");
        }

        [Fact]
        public void AddPaginatedList_CalledTwice_RegistersOneValidator()
        {
            var services = new ServiceCollection()
                .AddPaginatedList<string, Provider>()
                .AddPaginatedList<string, Provider>();

            services.Count(x => x.ServiceType == typeof(IValidator<GetPaginatedResultsInput>)).Should().Be(1);
        }
    }
}
