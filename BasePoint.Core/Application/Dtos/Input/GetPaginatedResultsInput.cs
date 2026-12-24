namespace BasePoint.Core.Application.Dtos.Input
{
    public record GetPaginatedResultsInput
    {
        public IList<SearchFilterInput> Filters { get; set; }
        public int PageNumber { get; set; }
        public int ItemsPerPage { get; set; }
        /// <summary>Name of a sortable column of the list. Without it, the list has its default order.</summary>
        public string SortBy { get; set; }
        public bool SortDescending { get; set; }
    }
}