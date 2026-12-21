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

    // Called by the DataTable on start and on every "View" (table.ajax.reload)
    function fetchReport(_request, callback) {
        clearErrors();
        $btnView.prop("disabled", true).text("Loading...");

        $.ajax({ url: GET_REPORT_URL, method: "GET", dataType: "json", data: readFilter() })
            .done(function (res) {
                const report = res.data || {};
                const rows = report.rows || [];
                renderSummary(report.summary || {});
                renderGrandTotal(report.grandTotal || {}, rows.length);
                callback({ data: rows });
            })
            .fail(function (xhr) {
                // Keep the rows already shown; only show what went wrong
                callback({ data: table.rows().data().toArray() });

                const res = xhr.responseJSON;
                if (xhr.status === 400 && res && res.errors) {
                    showFieldErrors(res.errors);
                } else {
                    $alert.removeClass("d-none").text((res && res.message) || "Could not load the report.");
                }
            })
            .always(function () {
                $btnView.prop("disabled", false).text("View");
            });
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

    // ---------- Report rows (DataTables: 10 rows per page, search, sort) ----------
    // The grand total in <tfoot> stays the total of the whole filtered report.
    const table = hm.dataTable("#reportTable", {
        ajax: fetchReport,
        columns: [
            { data: "patientCode", render: hm.dtText },
            { data: "patientName", render: hm.dtText, className: "fw-bold" },
            { data: "age", render: hm.dtText, className: "text-end" },
            { data: "gender", render: hm.dtText },
            { data: "registryCode", render: hm.dtText },
            { data: "diagnosis", render: hm.dtText },
            { data: "doctorDisplay", render: hm.dtText },
            { data: "cabinNo", render: hm.dtText },
            { data: "admitDate", render: hm.dtText },
            { data: "releaseDate", render: hm.dtRender(function (v) { return e(v || "—"); }) },
            {
                data: "statusText",
                render: hm.dtRender(function (v, r) {
                    const badgeClass = STATUS_BADGE[r.status] || "hm-badge-default";
                    return `<span class="hm-badge ${badgeClass}">${e(v)}</span>`;
                })
            },
            { data: "testCount", render: hm.dtText, className: "text-end" },
            { data: "testTotal", render: hm.dtMoney, className: "text-end" },
            { data: "totalBill", render: hm.dtMoney, className: "text-end" },
            { data: "paidAmount", render: hm.dtMoney, className: "text-end hm-money-paid" },
            {
                data: "dueAmount",
                render: hm.dtMoney,
                className: "text-end",
                createdCell: function (td, v) { $(td).addClass(v > 0 ? "hm-money-due" : "hm-money-zero"); }
            },
            {
                data: "registryId",
                orderable: false,
                searchable: false,
                render: function (id) {
                    return `<a class="btn hm-btn-details" href="/PatientReport/Details/${encodeURIComponent(id)}" target="_blank" rel="noopener">Details ↗</a>`;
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
        table.ajax.reload();   // new filter: back to page 1
    });

    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    // The first load is done by the DataTable itself (ajax option above)
})(jQuery);
