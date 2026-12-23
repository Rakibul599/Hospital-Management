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

/** Show an error message in place of the rows (until the next draw). */
hm.dtShowError = function (table, message) {
    const cols = table.columns().count();
    $(table.table().body()).html(
        `<tr><td colspan="${cols}" class="text-center text-danger py-4">${hm.escapeHtml(message)}</td></tr>`
    );
};

/**
 * Server-side DataTable: the server pages, searches and sorts; the browser
 * only shows one page. Sends GET url?page&pageSize&search&sortBy&sortDir
 * (+ params()); the response data is, or holds, a PagedResult
 * { items, page, pageSize, totalCount, allCount }.
 *
 * options:
 *   url, columns, createdRow, language   as in DataTables; a sortable column is
 *                                       sent by its `name` (or its `data` name)
 *                                       and the server sorts only by names it knows
 *   params()             extra query values (e.g. the report filter)
 *   paged(data)          the PagedResult inside res.data (default: res.data)
 *   onData(data, info)   runs before the rows are drawn; info.toLast is true
 *                        for the load started by goToLastPage(), info.followUp
 *                        for the extra draw that moves the pager to the page
 *                        the server used
 *   beforeSend(), complete()  run around every request
 *   onError(xhr)         return true to keep the rows shown (error shown elsewhere)
 *   errorText            message when loading fails
 *
 * Returns { table, reload(keepPage), goToLastPage() }.
 */
hm.dtServer = function (selector, options) {
    const LAST_PAGE = 2147483647;   // the server moves a page past the end to the last page
    let toLast = false;
    let fixing = false;
    let table = null;

    table = hm.dataTable(selector, Object.assign({
        serverSide: true,
        searchDelay: 400,
        columns: options.columns,
        createdRow: options.createdRow,
        language: options.language,
        ajax: function (request, callback) {
            const shownPage = Math.floor(request.start / request.length) + 1;
            const info = { toLast: toLast, followUp: fixing };
            toLast = false;
            fixing = false;

            const order = request.order && request.order[0];
            const column = order ? request.columns[order.column] : null;
            const sortBy = column ? (column.name || column.data || "") : "";   // server sort key

            if (options.beforeSend) options.beforeSend();

            $.ajax({
                url: options.url,
                method: "GET",
                dataType: "json",
                data: Object.assign({}, options.params ? options.params() : {}, {
                    page: info.toLast ? LAST_PAGE : shownPage,
                    pageSize: request.length,
                    search: request.search.value,
                    sortBy: sortBy || "",
                    sortDir: sortBy ? order.dir : ""
                })
            })
                .done(function (res) {
                    const data = res.data || {};
                    const paged = (options.paged ? options.paged(data) : data) || {};
                    if (options.onData) options.onData(data, info);

                    callback({
                        draw: request.draw,
                        recordsTotal: paged.allCount || 0,
                        recordsFiltered: paged.totalCount || 0,
                        data: paged.items || []
                    });

                    // The server used another page (last page, or a page past the end):
                    // move the pager there too so "Showing x to y" matches the rows
                    if (paged.page && paged.page !== shownPage && !info.followUp) {
                        fixing = true;
                        setTimeout(function () { table.page(paged.page - 1).draw("page"); });
                    }
                })
                .fail(function (xhr) {
                    if (options.onError && options.onError(xhr)) {
                        const pi = table.page.info();
                        callback({
                            draw: request.draw,
                            recordsTotal: pi.recordsTotal,
                            recordsFiltered: pi.recordsDisplay,
                            data: table.rows().data().toArray()
                        });
                        return;
                    }

                    callback({ draw: request.draw, recordsTotal: 0, recordsFiltered: 0, data: [] });
                    const msg = (xhr.responseJSON && xhr.responseJSON.message) || options.errorText || "Could not load the list.";
                    hm.dtShowError(table, msg);
                })
                .always(function () {
                    if (options.complete) options.complete();
                });
        }
    }, options.dtOptions));

    return {
        table: table,
        // keepPage: stay on the page shown (true) or go back to page 1 (false)
        reload: function (keepPage) {
            table.ajax.reload(null, !keepPage);
        },
        // After a save: default order (by Id), last page, where the new row is
        goToLastPage: function () {
            toLast = true;
            table.order([]);
            table.ajax.reload(null, false);
        }
    };
};
