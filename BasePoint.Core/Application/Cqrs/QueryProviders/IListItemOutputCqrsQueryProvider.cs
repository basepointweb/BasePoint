using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.Shared;

namespace BasePoint.Core.Application.Cqrs.QueryProviders
{
    public interface IListItemOutputCqrsQueryProvider<ResultOutput>
    {
        Task<int> Count(IList<SearchFilterInput> filters);
        Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage);

        /// <summary>
        /// The page ordered by a column chosen by the client. A provider without sortable columns refuses any name.
        /// </summary>
        Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage, string sortBy, bool sortDescending)
        {
            if (string.IsNullOrEmpty(sortBy))
                return GetPaginatedResults(filters, pageNumber, itemsPerPage);

            throw new InvalidInputException(Constants.ErrorMessages.PropertyIsInvalid.Format(sortBy));
        }
    }
}