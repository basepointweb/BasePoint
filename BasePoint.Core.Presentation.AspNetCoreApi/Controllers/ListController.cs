using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Application.Dtos.Output;
using BasePoint.Core.Application.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Controllers
{
    /// <summary>
    /// Controller with the paginated list on "get-by-filter". To restrict who calls it, override the method
    /// and put the attribute on it.
    /// </summary>
    public abstract class ListController<TOutput> : BaseController
    {
        private readonly GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<TOutput>, TOutput> _getPaginatedResultsUseCase;

        protected ListController(
            IHttpContextAccessor httpContextAccessor,
            GetPaginatedResultsUseCase<IListItemOutputCqrsQueryProvider<TOutput>, TOutput> getPaginatedResultsUseCase)
            : base(httpContextAccessor)
        {
            _getPaginatedResultsUseCase = getPaginatedResultsUseCase;
        }

        [HttpPost("get-by-filter")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        public virtual async Task<ActionResult<PaginatedOutput<TOutput>>> GetByFilter(GetPaginatedResultsInput input)
        {
            return (ActionResult)OutputConverter(await _getPaginatedResultsUseCase.ExecuteAsync(input));
        }
    }
}
