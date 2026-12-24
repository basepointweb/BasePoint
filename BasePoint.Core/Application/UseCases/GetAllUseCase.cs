using BasePoint.Core.Application.Cqrs.QueryProviders;

namespace BasePoint.Core.Application.UseCases
{
    public class GetAllUseCase<TQueryProvider, TOutput>(TQueryProvider queryProvider) : BaseUseCase<object, IList<TOutput>>
        where TQueryProvider : IListAllCqrsQueryProvider<TOutput>
    {
        public override async Task<UseCaseOutput<IList<TOutput>>> InternalExecuteAsync(object input)
        {
            return CreateSuccessOutput(await queryProvider.GetAll());
        }
    }
}
