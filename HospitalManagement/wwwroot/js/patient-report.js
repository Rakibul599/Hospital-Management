// =========================================================
// Patient Report tab: summary cards + filtered full report
// Filter validation is done on the server; this file only shows
// the errors returned by the API.
// =========================================================
(function ($) {
    "use strict";

    const GET_REPORT_URL = "/PatientReport/GetReport";
    const FOOT_LABEL_COLSPAN = 11;   // columns before "Tests"

    const $form = $("#reportFilterForm");
    const $btnView = $("#btnView");
    const $alert = $("#reportAlert");
    const $tableFoot = $("#reportTableFoot");

    const STATUS_BADGE = {
        10: "hm-badge-admitted",
        20: "hm-badge-released",
        30: "hm-badge-deceased"
    };

    const e = hm.escapeHtml;
    const money = hm.formatMoney;

    // ---------- Load ----------
    function readFilter() {
        return {
            fromDate: $("#fromDate").val(),
            toDate: $("#toDate").val(),
            status: $("#status").val(),
            payment: $("#payment").val()
        };
    }

    // BR-17: the filter used by every load (page, sort, search) is the one applied with View.
    // The page opens with no filter (all records).
    let appliedFilter = { fromDate: "", toDate: "", status: "", payment: "" };
    function getAppliedFilter() {
        return appliedFilter;
    }

    // ---------- Render ----------
    function renderSummary(s) {
        $("#statTotalPatients").text(s.totalPatients ?? 0);
        $("#statAdmitted").text(s.currentlyAdmitted ?? 0);
        $("#statDeceased").text(s.deceased ?? 0);
        $("#statBilled").text(money(s.totalBilled ?? 0));
        $("#statPaid").text(money(s.totalPaid ?? 0));
        $("#statDue").text(money(s.totalDue ?? 0));
    }

    // ---------- Report rows (server-side DataTable: page, search, sort on the server) ----------
    // Summary cards are for all records; the grand total in <tfoot> is for the shown rows (filter + search).
    const list = hm.dtServer("#reportTable", {
        url: GET_REPORT_URL,
        params: getAppliedFilter,
        dtOptions: { layout: { topStart: null } },
        paged: function (report) { return report.rows; },
        onData: function (report) {
            renderSummary(report.summary || {});
            renderGrandTotal(report.grandTotal || {}, (report.rows || {}).totalCount || 0);
        },
        beforeSend: function () {
            clearErrors();
            $btnView.prop("disabled", true).text("Loading...");
        },
        complete: function () {
            $btnView.prop("disabled", false).text("View");
        },
        // Bad filter: keep the rows already shown; only show what went wrong
        onError: function (xhr) {
            const res = xhr.responseJSON;
            if (xhr.status === 400 && res && res.errors) {
                showFieldErrors(res.errors);
            } else {
                $alert.removeClass("d-none").text((res && res.message) || "Could not load the report.");
            }
            return true;
        },
        columns: [
            { data: "patientCode", render: hm.dtText },
            { data: "patientName", render: hm.dtText, className: "fw-bold", orderable: false },
            { data: "age", render: hm.dtText, className: "text-end" },
            { data: "gender", render: hm.dtText, orderable: false },
            { data: "registryCode", render: hm.dtText, orderable: false },
            { data: "diagnosis", render: hm.dtText, orderable: false },
            { data: "doctorDisplay", render: hm.dtText, orderable: false },
            { data: "cabinNo", render: hm.dtText, orderable: false },
            { data: "admitDate", render: hm.dtText, orderable: false },
            { data: "releaseDate", render: hm.dtRender(function (v) { return e(v || "—"); }), orderable: false },
            {
                data: "statusText",
                orderable: false,
                render: hm.dtRender(function (v, r) {
                    const badgeClass = STATUS_BADGE[r.status] || "hm-badge-default";
                    return `<span class="hm-badge ${badgeClass}">${e(v)}</span>`;
                })
            },
            { data: "testCount", render: hm.dtText, className: "text-end", orderable: false },
            { data: "testTotal", render: hm.dtMoney, className: "text-end", orderable: false },
            { data: "totalBill", render: hm.dtMoney, className: "text-end", orderable: false },
            { data: "paidAmount", render: hm.dtMoney, className: "text-end hm-money-paid", orderable: false },
            {
                data: "dueAmount",
                orderable: false,
                render: hm.dtMoney,
                className: "text-end",
                createdCell: function (td, v) { $(td).addClass(v > 0 ? "hm-money-due" : "hm-money-zero"); }
            },
            {
                data: "registryId",
                orderable: false,
                searchable: false,
                render: function (id) {
                    return `<a class="btn hm-btn-details" href="/PatientReport/Details/${encodeURIComponent(id)}" target="_blank" rel="noopener">View</a>`;
                }
            }
        ],
        language: { emptyTable: "No records found.", loadingRecords: "Loading..." }
    });

    function renderGrandTotal(t, rowCount) {
        if (rowCount === 0) {
            $tableFoot.empty();
            return;
        }

        const dueClass = t.due > 0 ? "hm-money-due" : "hm-money-zero";
        $tableFoot.html(`<tr class="hm-total-row">
            <td colspan="${FOOT_LABEL_COLSPAN}">Grand Total (${e(t.records)} records)</td>
            <td class="text-end">${e(t.tests)}</td>
            <td class="text-end">${e(money(t.testTotal))}</td>
            <td class="text-end">${e(money(t.totalBill))}</td>
            <td class="text-end hm-money-paid">${e(money(t.paid))}</td>
            <td class="text-end ${dueClass}">${e(money(t.due))}</td>
            <td></td>
        </tr>`);
    }

    // ---------- Errors ----------
    function clearErrors() {
        $form.find(".is-invalid").removeClass("is-invalid");
        $form.find("[data-error-for]").text("");
        $alert.addClass("d-none").text("");
    }

    function showFieldErrors(errors) {
        const unmatched = [];
        Object.keys(errors).forEach(function (field) {
            const messages = errors[field].join(" ");
            const $input = $form.find("#" + field);
            if ($input.length) {
                $input.addClass("is-invalid");
                $form.find(`[data-error-for="${field}"]`).text(messages);
            } else {
                unmatched.push(messages);
            }
        });
        if (unmatched.length) $alert.removeClass("d-none").text(unmatched.join(" "));
    }

    // ---------- Events ----------
    $form.on("submit", function (evt) {
        evt.preventDefault();
        appliedFilter = readFilter();
        const len = parseInt($("#pageSize").val(), 10);
        if (list.table.page.len() !== len) {
            list.table.page.len(len).draw();
        } else {
            list.reload(false);   // new filter: back to page 1
        }
    });

    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    // The first load is done by the DataTable itself (hm.dtServer above)
})(jQuery);
