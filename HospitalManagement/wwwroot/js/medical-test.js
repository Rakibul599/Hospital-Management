// =========================================================
// Medical Tests tab: add test record + test records list
// Validation is done on the server; this file only shows the
// errors returned by the API.
// =========================================================
(function ($) {
    "use strict";

    const GET_ALL_URL = "/MedicalTest/GetAll";
    const CREATE_URL = "/MedicalTest/Create";

    const $form = $("#medicalTestForm");
    const $btnSave = $("#btnSaveTest");
    const $alert = $("#formAlert");
    const $testId = $("#testId");
    const $testAmount = $("#testAmount");

    // ---------- Test records list (server-side DataTable: page, search, sort on the server) ----------
    // After a save the last page is shown (by Id) and the new record, its last row, is flashed
    let highlightId = null;

    const list = hm.dtServer("#medicalTestTable", {
        url: GET_ALL_URL,
        errorText: "Could not load medical tests.",
        onData: function (data, info) {
            const items = data.items || [];
            if (info.toLast) highlightId = items.length ? items[items.length - 1].id : null;
            else if (!info.followUp) highlightId = null;
        },
        columns: [
            { data: "testCode", render: hm.dtText },
            { data: "registryCode", render: hm.dtText },
            { data: "patientName", render: hm.dtText, orderable: false },
            { data: "testName", render: hm.dtText, orderable: false },
            { data: "testDate", render: hm.dtText, orderable: false },
            { data: "testAmount", render: hm.dtMoney, className: "text-end", orderable: false },
            { data: "resultRemarks", render: hm.dtText, orderable: false }
        ],
        createdRow: function (tr, t) {
            if (t.id === highlightId) $(tr).addClass("hm-row-new");
        },
        language: { emptyTable: "No medical tests found.", loadingRecords: "Loading..." }
    });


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
                list.goToLastPage();   // flash the record just saved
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
    // The first load is done by the DataTable itself (ajax option above)
})(jQuery);
