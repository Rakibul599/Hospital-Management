namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// What a server-side DataTable asks for: one page, an optional search text
    /// and an optional sort column (a name from the page's column list).
    /// Bound from the query string: ?page=2&amp;pageSize=25&amp;search=rakib&amp;sortBy=admitDate&amp;sortDir=desc
    /// </summary>
    public class PageRequest
    {
        public static readonly int[] AllowedPageSizes = [10, 25, 50, 100];
        public const int DefaultPageSize = 10;
        public const int MaxSearchLength = 100;

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        public string? Search { get; set; }
        public string? SortBy { get; set; }
        public string? SortDir { get; set; }

        public bool Descending => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Safe values: page at least 1, page size 10/25/50/100 (else 10),
        /// search trimmed and at most 100 characters (empty = no search).
        /// </summary>
        public PageRequest Normalize()
        {
            var search = Search?.Trim();
            if (search?.Length > MaxSearchLength) search = search[..MaxSearchLength];

            return new PageRequest
            {
                Page = Page < 1 ? 1 : Page,
                PageSize = AllowedPageSizes.Contains(PageSize) ? PageSize : DefaultPageSize,
                Search = string.IsNullOrEmpty(search) ? null : search,
                SortBy = SortBy?.Trim(),
                SortDir = SortDir
            };
        }
    }
}
