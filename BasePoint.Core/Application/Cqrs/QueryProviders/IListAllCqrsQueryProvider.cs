namespace BasePoint.Core.Application.Cqrs.QueryProviders
{
    public interface IListAllCqrsQueryProvider<ResultOutput>
    {
        Task<IList<ResultOutput>> GetAll();
    }
}
