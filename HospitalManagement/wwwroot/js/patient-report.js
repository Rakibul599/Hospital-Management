// =========================================================
// Patient Report tab: summary cards + filtered full report
// Filter validation is done on the server; this file only shows
// the errors returned by the API.
// =========================================================
(function ($) {
    "use strict";

    const GET_REPORT_URL = "/PatientReport/GetReport";
    const COLSPAN = 17;
    const FOOT_LABEL_COLSPAN = 11;   // columns before "Tests"

    const $form = $("#reportFilterForm");
    const $btnView = $("#btnView");
    const $alert = $("#reportAlert");
    const $tableBody = $("#reportTableBody");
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

    function loadReport() {
        clearErrors();
        $btnView.prop("disabled", true).text("Loading...");

        $.ajax({ url: GET_REPORT_URL, method: "GET", dataType: "json", data: readFilter() })
            .done(function (res) {
                const report = res.data || {};
                renderSummary(report.summary || {});
                renderRows(report.rows || []);
                renderGrandTotal(report.grandTotal || {}, (report.rows || []).length);
            })
            .fail(function (xhr) {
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

    function renderRows(rows) {
        if (rows.length === 0) {
            $tableBody.html(`<tr><td colspan="${COLSPAN}" class="text-center text-muted py-4">No records found.</td></tr>`);
            return;
        }

        const html = rows.map(function (r) {
            const badgeClass = STATUS_BADGE[r.status] || "hm-badge-default";
            const dueClass = r.dueAmount > 0 ? "hm-money-due" : "hm-money-zero";

            return `<tr>
                <td>${e(r.patientCode)}</td>
                <td class="fw-bold">${e(r.patientName)}</td>
                <td class="text-end">${e(r.age)}</td>
                <td>${e(r.gender)}</td>
                <td>${e(r.registryCode)}</td>
                <td>${e(r.diagnosis)}</td>
                <td>${e(r.doctorDisplay)}</td>
                <td>${e(r.cabinNo)}</td>
                <td>${e(r.admitDate)}</td>
                <td>${e(r.releaseDate || "—")}</td>
                <td><span class="hm-badge ${badgeClass}">${e(r.statusText)}</span></td>
                <td class="text-end">${e(r.testCount)}</td>
                <td class="text-end">${e(money(r.testTotal))}</td>
                <td class="text-end">${e(money(r.totalBill))}</td>
                <td class="text-end hm-money-paid">${e(money(r.paidAmount))}</td>
                <td class="text-end ${dueClass}">${e(money(r.dueAmount))}</td>
                <td><a class="btn hm-btn-details" href="/PatientReport/Details/${encodeURIComponent(r.registryId)}" target="_blank" rel="noopener">Details ↗</a></td>
            </tr>`;
        });

        $tableBody.html(html.join(""));
    }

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
        loadReport();
    });

    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    loadReport();
})(jQuery);
