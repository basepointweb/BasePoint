using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;

namespace BasePoint.Core.Application.UseCases
{
    public abstract class GetByIdUseCase<TQueryProvider, TOutput>(TQueryProvider queryProvider) : BaseUseCase<Guid, TOutput>
        where TQueryProvider : ICqrsQueryProvider<TOutput>
    {
        protected TQueryProvider QueryProvider { get; } = queryProvider;

        /// <summary>"code;message". "{0}" receives the id.</summary>
        protected abstract string NotFoundMessage { get; }

        /// <summary>When false, the answer is the same as for a record that does not exist.</summary>
        protected virtual Task<bool> CanAccessAsync(TOutput output) => Task.FromResult(true);

        public override async Task<UseCaseOutput<TOutput>> InternalExecuteAsync(Guid input)
        {
            var output = await QueryProvider.GetById(input);

            if (output is null || !await CanAccessAsync(output))
                throw new ResourceNotFoundException(NotFoundMessage.Format(input));

            return CreateSuccessOutput(output);
        }
    }
}
