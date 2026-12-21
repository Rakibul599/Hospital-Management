namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// One page of a list plus what the pager needs.
    /// </summary>
    public class PagedResult<T>
    {
        public IEnumerable<T> Items { get; set; } = [];
        public int Page { get; set; }          // current page (1-based)
        public int PageSize { get; set; }
        public int TotalCount { get; set; }    // rows in all pages (after the search filter)
        public int AllCount { get; set; }      // rows before the search filter
        public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    }
}
