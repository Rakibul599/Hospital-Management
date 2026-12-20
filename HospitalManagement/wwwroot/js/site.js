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
