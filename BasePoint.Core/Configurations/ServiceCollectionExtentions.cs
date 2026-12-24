using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Application.Dtos.Validators;
using BasePoint.Core.Application.Services;
using BasePoint.Core.Application.Services.Interfaces;
using BasePoint.Core.Application.UseCases;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BasePoint.Core.Configurations
{
    public static class ServiceCollectionExtentions
    {
        public static void MapDefaultApplicationServices(this IServiceCollection service)
        {
            service.AddScoped<ITokenAuthentication, TokenAuthentication>();
        }

        /// <summary>
        /// Registers a paginated list: the query provider, its <see cref="GetPaginatedResultsUseCase{QueryProvider, Output}"/>
        /// and, if there is none yet, the validator of the input.
        /// </summary>
        /// <param name="decorate">
        /// Wraps the provider that the use case receives, e.g. in a <see cref="ScopedQueryProvider{ResultOutput}"/>.
        /// Who asks for the provider itself still receives it unwrapped.
        /// </param>
        public static IServiceCollection AddPaginatedList<TOutput, TProvider>(
            this IServiceCollection service,
            Func<IServiceProvider, IListItemOutputCqrsQueryProvider<TOutput>, IListItemOutputCqrsQueryProvider<TOutput>> decorate = null)
            where TProvider : class, IListItemOutputCqrsQueryProvider<TOutput>
        {
            service.AddScoped<IListItemOutputCqrsQueryProvider<TOutput>, TProvider>();

            service.AddScoped(provider =>
            {
                var queryProvider = provider.GetRequiredService<IListItemOutputCqrsQueryProvider<TOutput>>();

                return new GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<TOutput>, TOutput>(
                    provider.GetRequiredService<IValidator<GetPaginatedResultsInput>>(),
                    decorate is null ? queryProvider : decorate(provider, queryProvider));
            });

            service.TryAddSingleton<IValidator<GetPaginatedResultsInput>, GetPaginatedResultsInputValidator>();

            return service;
        }
    }
}