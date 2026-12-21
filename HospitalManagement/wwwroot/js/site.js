// Shared helpers used by page scripts.
window.hm = window.hm || {};

/** Escape text before inserting into HTML. */
hm.escapeHtml = function (value) {
    if (value === null || value === undefined) return "";
    return String(value)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
};

/** Format a number as taka, e.g. 3500 -> "৳ 3,500.00". */
hm.formatMoney = function (value) {
    if (value === null || value === undefined || value === "") return "";
    const n = Number(value);
    if (isNaN(n)) return String(value);
    return "৳ " + n.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
};

// ---------- DataTables (paging + search + sort on the list tables) ----------

/**
 * Create a DataTable with the project's defaults: 10 rows per page and the
 * row order the server sent (no initial sort). `options` override the defaults.
 */
hm.dataTable = function (selector, options) {
    options = options || {};
    return new DataTable(selector, Object.assign({
        pageLength: 10,
        lengthMenu: [10, 25, 50, 100],
        order: [],
        autoWidth: false,
        processing: true
    }, options, {
        language: Object.assign({ search: "", searchPlaceholder: "Search..." }, options.language)
    }));
};

/**
 * Column renderer: `display(value, row)` builds the cell HTML for display;
 * sorting and searching use the raw value, so money and numbers sort as numbers.
 */
hm.dtRender = function (display) {
    return function (value, type, row) {
        return type === "display" ? display(value, row) : value;
    };
};

/** Column renderer for plain text: escaped for display, raw for sort/search. */
hm.dtText = hm.dtRender(function (value) { return hm.escapeHtml(value); });

/** Column renderer for money: "৳ 3,500.00" for display, the number for sorting. */
hm.dtMoney = hm.dtRender(function (value) { return hm.escapeHtml(hm.formatMoney(value)); });

/** Go to the page that holds the first row where match(rowData) is true. */
hm.dtShowRow = function (table, match) {
    const rowIdx = table.rows().indexes().toArray()
        .find(function (i) { return match(table.row(i).data()); });
    if (rowIdx === undefined) return;

    const pos = table.rows({ order: "applied", search: "applied" }).indexes().indexOf(rowIdx);
    if (pos >= 0) table.page(Math.floor(pos / table.page.len())).draw(false);
};

/** Show an error message in place of the rows (until the next draw). */
hm.dtShowError = function (table, message) {
    const cols = table.columns().count();
    $(table.table().body()).html(
        `<tr><td colspan="${cols}" class="text-center text-danger py-4">${hm.escapeHtml(message)}</td></tr>`
    );
};
