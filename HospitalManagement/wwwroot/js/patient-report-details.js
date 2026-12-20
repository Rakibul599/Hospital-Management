// =========================================================
// Patient Details report (opened in a new tab from the Patient Report).
// Loads one registry from the API and fills the page. All numbers
// (days, bill, due) come from the server.
// =========================================================
(function ($) {
    "use strict";

    const $page = $("#detailPage");
    const GET_DETAIL_URL = "/PatientReport/GetDetail";
    const registryId = $page.data("registryId");

    const STATUS_BADGE = {
        10: "hm-badge-admitted",
        20: "hm-badge-released",
        30: "hm-badge-deceased"
    };
    const DECEASED = 30;

    const e = hm.escapeHtml;
    const money = hm.formatMoney;
    const orDash = v => (v === undefined || v === null || v === "") ? "—" : v;

    /** Put each value into every [data-f="key"] element (as text). */
    function fill(values) {
        Object.keys(values).forEach(function (key) {
            $page.find(`[data-f="${key}"]`).text(values[key]);
        });
    }

    function render(d) {
        fill({
            registryCode: d.registryCode,

            patientCode: d.patientCode,
            patientName: d.patientName,
            age: `${d.age} years`,
            gender: orDash(d.gender),
            bloodGroup: orDash(d.bloodGroup),
            phone: orDash(d.phone),
            address: orDash(d.address),
            emergencyContract: orDash(d.emergencyContract),

            diagnosis: d.diagnosis,
            doctorDisplay: d.doctorDisplay,
            cabinNo: d.cabinNo,
            cabinFeePerDay: money(d.cabinFeePerDay),
            admitDate: d.admitDate,
            releaseDate: d.releaseDate || "Still admitted",
            days: d.days,
            dateOfDeath: orDash(d.dateOfDeath),
            reasonOfDeath: orDash(d.reasonOfDeath),

            testCount: d.testCount,
            testTotal: money(d.testTotal),
            cabinTotal: money(d.cabinTotal),
            doctorFee: money(d.doctorFee),
            otherCharges: money(d.otherCharges),
            totalBill: money(d.totalBill),
            paidAmount: money(d.paidAmount),
            dueAmount: money(d.dueAmount)
        });

        // Status badge
        $("#detailStatus")
            .removeClass("d-none")
            .addClass(STATUS_BADGE[d.status] || "hm-badge-default")
            .text(d.statusText);

        // Due in red when something is still unpaid
        $page.find("[data-due]")
            .toggleClass("hm-money-due", d.dueAmount > 0)
            .toggleClass("hm-money-zero", !(d.dueAmount > 0));

        // Death rows only for deceased patients
        $page.find('[data-show="death"]').toggleClass("d-none", d.status !== DECEASED);

        renderTests(d.tests || []);

        document.title = `${d.patientName} (${d.registryCode}) — Patient Details`;
        $("#detailContent").removeClass("d-none");
    }

    function renderTests(tests) {
        const $body = $("#detailTestBody");
        if (tests.length === 0) {
            $body.html(`<tr><td colspan="6" class="text-center text-muted py-4">No tests recorded</td></tr>`);
            return;
        }

        const html = tests.map(function (t, i) {
            return `<tr>
                <td>${i + 1}</td>
                <td>${e(t.testCode)}</td>
                <td>${e(t.testName)}</td>
                <td>${e(t.testDate)}</td>
                <td>${e(orDash(t.resultRemarks))}</td>
                <td class="text-end">${e(money(t.testAmount))}</td>
            </tr>`;
        });
        $body.html(html.join(""));
    }

    function showError(message) {
        $("#detailErrorText").text(message);
        $("#detailError").removeClass("d-none");
        document.title = "Record not found";
    }

    fill({ generated: new Date().toLocaleString("en-GB") });

    $.ajax({ url: `${GET_DETAIL_URL}/${encodeURIComponent(registryId)}`, method: "GET", dataType: "json" })
        .done(function (res) {
            render(res.data || {});
        })
        .fail(function (xhr) {
            if (xhr.status === 404) {
                showError("Registry record not found.");
            } else {
                const res = xhr.responseJSON;
                showError((res && res.message) || "Could not load the details.");
            }
        })
        .always(function () {
            $("#detailLoading").addClass("d-none");
        });
})(jQuery);
