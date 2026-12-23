// =========================================================
// Patients tab: add patient + patient list
// Validation is done on the server; this file only shows the
// errors returned by the API.
// =========================================================
(function ($) {
    "use strict";


    const GET_ALL_URL = "/Patient/GetAll";
    const CREATE_URL = "/Patient/Create";

    const $form = $("#patientForm");
    const $btnSave = $("#btnSavePatient");
    const $alert = $("#formAlert");

    let highlightId = null;     // patient row to flash

    // ---------- Patient list (server-side DataTable) ----------
    // Page size (10/25/50/100), search, sort and pager: each change asks
    // GetAll for just that one page.
    const list = hm.dtServer("#patientTable", {
        url: GET_ALL_URL,
        errorText: "Could not load patients.",
        onData: function (data, info) {
            // After a save the last page is shown: the new patient is its last row
            const items = data.items || [];
            if (info.toLast) highlightId = items.length ? items[items.length - 1].id : null;
            else if (!info.followUp) highlightId = null;
        },
        columns: [
            { data: "patientCode", render: hm.dtText },
            { data: "fullName", render: hm.dtText, orderable: false },
            { data: "age", render: hm.dtText, className: "text-end" },
            { data: "gender", render: hm.dtText, orderable: false },
            { data: "bloodGroup", render: hm.dtText, orderable: false },
            { data: "phone", render: hm.dtText, type: "string", orderable: false },   // digits, but not a number
            { data: "address", render: hm.dtText, orderable: false },
            { data: "emergencyContract", render: hm.dtText, type: "string", orderable: false }
        ],
        createdRow: function (tr, p) {
            if (p.id === highlightId) $(tr).addClass("hm-row-new");
        },
        language: {
            emptyTable: "No patients found.",
            zeroRecords: "No matching patients found.",
            loadingRecords: "Loading..."
        }
    });

    // After a save: reload and show the last page with the new patient flashed
    function showNewestPatient() {
        list.goToLastPage();
    }

    // ---------- Form helpers ----------
    function readForm() {
        const val = (id) => $("#" + id).val();
        const intOrNull = (v) => (v === "" || v === null ? null : parseInt(v, 10));

        return {
            fullName: val("fullName"),
            age: val("age"),
            gender: intOrNull(val("gender")),
            bloodGroup: intOrNull(val("bloodGroup")),
            phone: val("phone"),
            address: val("address"),
            emergencyContract: val("emergencyContract")
        };
    }

    function clearErrors() {
        $form.find(".is-invalid").removeClass("is-invalid");
        $form.find("[data-error-for]").text("");
        $alert.addClass("d-none").removeClass("alert-success alert-danger").text("");
    }

    function showFieldErrors(errors) {
        let unmatched = [];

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
                $form[0].reset();
                showAlert(res.message || "Patient saved successfully.", "success");
                // New patient is the last row (ORDER BY Id), so jump to the last page
                showNewestPatient();
                $("#fullName").trigger("focus");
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
                $btnSave.prop("disabled", false).text("Save Patient");
            });
    });

    // Remove the error state as soon as the user edits a field
    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    // The first load is done by the DataTable itself (ajax option above)
})(jQuery);
