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

    // ---------- Test records list (DataTables: 10 rows per page, search, sort) ----------
    // After a save the newest record (highest id, ORDER BY Id) is flashed and shown
    let highlightNewest = false;
    let highlightId = null;

    const table = hm.dataTable("#medicalTestTable", {
        // Rows come from GetAll; DataTables pages, searches and sorts them in the browser
        ajax: function (_request, callback) {
            $.ajax({ url: GET_ALL_URL, method: "GET", dataType: "json" })
                .done(function (res) {
                    const rows = res.data || [];
                    highlightId = highlightNewest
                        ? rows.reduce(function (max, t) { return Math.max(max, t.id); }, 0)
                        : null;
                    callback({ data: rows });
                })
                .fail(function (xhr) {
                    const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load medical tests.";
                    highlightId = null;
                    callback({ data: [] });
                    hm.dtShowError(table, msg);
                });
        },
        columns: [
            { data: "testCode", render: hm.dtText },
            { data: "registryCode", render: hm.dtText },
            { data: "patientName", render: hm.dtText },
            { data: "testName", render: hm.dtText },
            { data: "testDate", render: hm.dtText },
            { data: "testAmount", render: hm.dtMoney, className: "text-end" },
            { data: "resultRemarks", render: hm.dtText }
        ],
        createdRow: function (tr, t) {
            if (t.id === highlightId) $(tr).addClass("hm-row-new");
        },
        language: { emptyTable: "No medical tests found.", loadingRecords: "Loading..." }
    });

    // Reload the list, keep the current page; after a save go to the new record's page
    function loadTests(showNewest) {
        highlightNewest = !!showNewest;
        table.ajax.reload(function () {
            if (highlightId) hm.dtShowRow(table, function (t) { return t.id === highlightId; });
        }, false);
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
                loadTests(true);   // flash the record just saved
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
