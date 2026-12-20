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
    const $tableBody = $("#patientTableBody");

    // ---------- Patient list ----------
    function loadPatients(highlightId) {
        $.ajax({ url: GET_ALL_URL, method: "GET", dataType: "json" })
            .done(function (res) {
                renderPatients(res.data || [], highlightId);
            })
            .fail(function (xhr) {
                const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load patients.";
                $tableBody.html(
                    `<tr><td colspan="8" class="text-center text-danger py-4">${hm.escapeHtml(msg)}</td></tr>`
                );
            });
    }

    function renderPatients(patients, highlightId) {
        if (patients.length === 0) {
            $tableBody.html('<tr><td colspan="8" class="text-center text-muted py-4">No patients found.</td></tr>');
            return;
        }

        const e = hm.escapeHtml;
        const rows = patients.map(function (p) {
            const rowClass = p.id === highlightId ? ' class="hm-row-new"' : "";
            return `<tr${rowClass}>
                <td>${e(p.patientCode)}</td>
                <td>${e(p.fullName)}</td>
                <td class="text-end">${e(p.age)}</td>
                <td>${e(p.gender)}</td>
                <td>${e(p.bloodGroup)}</td>
                <td>${e(p.phone)}</td>
                <td>${e(p.address)}</td>
                <td>${e(p.emergencyContract)}</td>
            </tr>`;
        });

        $tableBody.html(rows.join(""));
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
                loadPatients(res.data && res.data.id);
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

    loadPatients();
})(jQuery);
