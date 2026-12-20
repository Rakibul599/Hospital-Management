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
    const $pager = $("#patientPager");

    // A page past the end is moved to the last page by the server
    const LAST_PAGE = 2147483647;
    let currentPage = 1;

    // ---------- Patient list ----------
    function loadPatients(page, highlightLastRow) {
        $.ajax({ url: GET_ALL_URL, method: "GET", dataType: "json", data: { page: page || 1 } })
            .done(function (res) {
                const data = res.data || { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
                currentPage = data.page;
                const items = data.items || [];
                const highlightId = highlightLastRow && items.length ? items[items.length - 1].id : null;
                renderPatients(items, highlightId);
                renderPager(data);
            })
            .fail(function (xhr) {
                const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load patients.";
                $tableBody.html(
                    `<tr><td colspan="8" class="text-center text-danger py-4">${hm.escapeHtml(msg)}</td></tr>`
                );
                $pager.empty();
            });
    }

    // "Showing 11–20 of 35"  « Prev 1 2 3 Next »
    function renderPager(data) {
        if (data.totalCount === 0) {
            $pager.empty();
            return;
        }

        const from = (data.page - 1) * data.pageSize + 1;
        const to = from + data.items.length - 1;
        const btn = (label, page, disabled, active) =>
            `<button type="button" class="hm-page-btn${active ? " active" : ""}" data-page="${page}"${disabled ? " disabled" : ""}>${label}</button>`;

        let buttons = btn("&laquo; Prev", data.page - 1, data.page === 1, false);
        for (let i = 1; i <= data.totalPages; i++) {
            buttons += btn(i, i, false, i === data.page);
        }
        buttons += btn("Next &raquo;", data.page + 1, data.page === data.totalPages, false);

        $pager.html(
            `<span class="hm-pager-info">Showing ${from}&ndash;${to} of ${data.totalCount}</span>
             <div class="hm-pager-buttons">${buttons}</div>`
        );
    }

    $pager.on("click", ".hm-page-btn:not([disabled]):not(.active)", function () {
        loadPatients(parseInt($(this).data("page"), 10));
    });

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
                // New patient is the last row (ORDER BY Id), so jump to the last page
                loadPatients(LAST_PAGE, true);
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

    loadPatients(1);
})(jQuery);
