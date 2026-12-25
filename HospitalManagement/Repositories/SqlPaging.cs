using HospitalManagement.Models.DTOs;

namespace HospitalManagement.Repositories
{
    /// <summary>
    /// Counts for a pager, read with SetResultTransformer(AliasToBean):
    /// SELECT ... AS TotalCount (after search), ... AS AllCount (before search).
    /// </summary>
    public class PageCountRow
    {
        public int TotalCount { get; set; }
        public int AllCount { get; set; }
    }

    /// <summary>
    /// Small helpers shared by the server-side paged lists.
    /// </summary>
    public static class SqlPaging
    {
        /// <summary>"%text%" for LIKE with [, %, _ in the text taken literally; null for no search.</summary>
        public static string? LikePattern(string? search) =>
            string.IsNullOrEmpty(search)
                ? null
                : "%" + search.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";

        /// <summary>A page past the end becomes the last page (so "go to last page" works).</summary>
        public static int ClampPage(int page, int pageSize, int totalCount)
        {
            var lastPage = totalCount == 0 ? 1 : (totalCount + pageSize - 1) / pageSize;
            return page > lastPage ? lastPage : page;
        }

        /// <summary>Rows to skip for a page (long, so a huge page such as "go to last page" cannot overflow).</summary>
        public static long Skip(int page, int pageSize) => (long)(page - 1) * pageSize;

        /// <summary>
        /// ORDER BY text. Only names in sortColumns are used (never the raw request text);
        /// tieBreaker keeps the order stable and is used alone when there is no valid sort.
        /// </summary>
        public static string OrderBy(PageRequest request, IReadOnlyDictionary<string, string> sortColumns, string tieBreaker)
        {
            if (request.SortBy is not null && sortColumns.TryGetValue(request.SortBy, out var column))
                return $"ORDER BY {column} {(request.Descending ? "DESC" : "ASC")}, {tieBreaker}";

            return $"ORDER BY {tieBreaker}";
        }
    }
}
