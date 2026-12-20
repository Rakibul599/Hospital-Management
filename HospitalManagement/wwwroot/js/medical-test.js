// =========================================================
// Medical Tests tab: add test record + test records list
// Validation is done on the server; this file only shows the
// errors returned by the API.
// =========================================================
(function ($) {
    "use strict";

    const GET_ALL_URL = "/MedicalTest/GetAll";
    const CREATE_URL = "/MedicalTest/Create";
    const COLSPAN = 7;

    const $form = $("#medicalTestForm");
    const $btnSave = $("#btnSaveTest");
    const $alert = $("#formAlert");
    const $tableBody = $("#medicalTestTableBody");
    const $testId = $("#testId");
    const $testAmount = $("#testAmount");

    // ---------- Test records list ----------
    function loadTests(highlightId) {
        $.ajax({ url: GET_ALL_URL, method: "GET", dataType: "json" })
            .done(function (res) {
                renderTests(res.data || [], highlightId);
            })
            .fail(function (xhr) {
                const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load medical tests.";
                $tableBody.html(
                    `<tr><td colspan="${COLSPAN}" class="text-center text-danger py-4">${hm.escapeHtml(msg)}</td></tr>`
                );
            });
    }

    function renderTests(rows, highlightId) {
        if (rows.length === 0) {
            $tableBody.html(`<tr><td colspan="${COLSPAN}" class="text-center text-muted py-4">No medical tests found.</td></tr>`);
            return;
        }

        const e = hm.escapeHtml;
        const html = rows.map(function (t) {
            const rowClass = t.id === highlightId ? ' class="hm-row-new"' : "";
            return `<tr${rowClass}>
                <td>${e(t.testCode)}</td>
                <td>${e(t.registryCode)}</td>
                <td>${e(t.patientName)}</td>
                <td>${e(t.testName)}</td>
                <td>${e(t.testDate)}</td>
                <td class="text-end">${e(hm.formatMoney(t.testAmount))}</td>
                <td>${e(t.resultRemarks)}</td>
            </tr>`;
        });

        $tableBody.html(html.join(""));
    }

    // ---------- Test amount (display only; the server uses the catalog price) ----------
    function showTestAmount() {
        $testAmount.val($testId.find(":selected").data("amount") || "");
    }

    $testId.on("change", showTestAmount);

    // ---------- Form helpers ----------
    function readForm() {
        const val = (id) => $("#" + id).val();
        const intOrNull = (v) => (v === "" || v === null ? null : parseInt(v, 10));

        return {
            registryId: intOrNull(val("registryId")),
            testId: intOrNull(val("testId")),
            testDate: val("testDate"),
            resultRemarks: val("resultRemarks")
        };
    }

    function clearErrors() {
        $form.find(".is-invalid").removeClass("is-invalid");
        $form.find("[data-error-for]").text("");
        $alert.addClass("d-none").removeClass("alert-success alert-danger").text("");
    }

    function showFieldErrors(errors) {
        const unmatched = [];

        Object.keys(errors).forEach(function (field) {
            const messages = errors[field].join(" ");
            const $input = $("#" + field);

            if ($input.length) {
                $input.addClass("is-invalid");
                $form.find(`[data-error-for="${field}"]`).text(messages);
            } else {
                unmatched.push(messages);
            }
        });

        if (unmatched.length) showAlert(unmatched.join(" "), "danger");
    }

    function showAlert(message, type) {
        $alert.removeClass("d-none alert-success alert-danger")
            .addClass("alert-" + type)
            .text(message);
    }

    // ---------- Save ----------
    $form.on("submit", function (evt) {
        evt.preventDefault();
        clearErrors();
        $btnSave.prop("disabled", true).text("Saving...");

        $.ajax({
            url: CREATE_URL,
            method: "POST",
            contentType: "application/json",
            dataType: "json",
            data: JSON.stringify(readForm())
        })
            .done(function (res) {
                // Keep the selected registry: several tests are usually added for one patient
                const registryId = $("#registryId").val();
                $form[0].reset();
                $("#registryId").val(registryId);
                showTestAmount();

                showAlert(res.message || "Test saved successfully.", "success");
                loadTests(res.data && res.data.id);
                $testId.trigger("focus");
            })
            .fail(function (xhr) {
                const res = xhr.responseJSON;
                if (xhr.status === 400 && res && res.errors) {
                    showFieldErrors(res.errors);
                } else {
                    showAlert((res && res.message) || "Something went wrong. Please try again.", "danger");
                }
            })
            .always(function () {
                $btnSave.prop("disabled", false).text("Save Test");
            });
    });

    // Remove the error state as soon as the user edits a field
    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    showTestAmount();
    loadTests();
})(jQuery);
