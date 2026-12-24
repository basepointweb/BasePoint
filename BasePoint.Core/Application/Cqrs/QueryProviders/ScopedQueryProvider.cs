using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Domain.Enumerators;

namespace BasePoint.Core.Application.Cqrs.QueryProviders
{
    /// <summary>
    /// Paginated list limited to a scope: while the scope has a value, the filter of the client on the property is
    /// replaced by it, so the limit is applied by the query and counted by it. Without a value, nothing changes.
    /// The inner provider has to accept the property as a filter.
    /// </summary>
    public class ScopedQueryProvider<ResultOutput> : IListItemOutputCqrsQueryProvider<ResultOutput>
    {
        private readonly IListItemOutputCqrsQueryProvider<ResultOutput> _queryProvider;
        private readonly string _property;
        private readonly Func<object> _value;

        public ScopedQueryProvider(
            IListItemOutputCqrsQueryProvider<ResultOutput> queryProvider,
            string property,
            Func<object> value)
        {
            _queryProvider = queryProvider;
            _property = property;
            _value = value;
        }

        public Task<int> Count(IList<SearchFilterInput> filters)
        {
            return _queryProvider.Count(Scope(filters));
        }

        public Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage)
        {
            return _queryProvider.GetPaginatedResults(Scope(filters), pageNumber, itemsPerPage);
        }

        public Task<IList<ResultOutput>> GetPaginatedResults(IList<SearchFilterInput> filters, int pageNumber, int itemsPerPage, string sortBy, bool sortDescending)
        {
            return _queryProvider.GetPaginatedResults(Scope(filters), pageNumber, itemsPerPage, sortBy, sortDescending);
        }

        private IList<SearchFilterInput> Scope(IList<SearchFilterInput> filters)
        {
            var value = _value();

            if (value is null)
                return filters;

            var scoped = (filters ?? new List<SearchFilterInput>())
                .Where(filter => !string.Equals(filter?.FilterProperty, _property, StringComparison.OrdinalIgnoreCase))
                .ToList();

            scoped.Add(new SearchFilterInput
            {
                FilterProperty = _property,
                FilterType = FilterType.Equals,
                FilterValue = value.ToString()
            });

            return scoped;
        }
    }
}
