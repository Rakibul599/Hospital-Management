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

    // A page past the end is moved to the last page by the server
    const LAST_PAGE = 2147483647;

    let goToLastPage = false;   // set after a save: show the last page (new patient is the last row)
    let fixingPage = false;     // a follow-up draw to the page the server actually used
    let highlightId = null;     // patient row to flash

    // ---------- Patient list (DataTables, paged on the server) ----------
    // The page size selector (10/25/50/100), search box and pager are DataTables';
    // each change asks GetAll for just that one page.
    const table = hm.dataTable("#patientTable", {
        serverSide: true,
        ordering: false,        // the server always orders by Id
        searchDelay: 400,
        ajax: function (request, callback) {
            const shownPage = Math.floor(request.start / request.length) + 1;
            const flashNewest = goToLastPage;
            const isFollowUp = fixingPage;
            goToLastPage = false;
            fixingPage = false;
            if (!flashNewest && !isFollowUp) highlightId = null;

            $.ajax({
                url: GET_ALL_URL,
                method: "GET",
                dataType: "json",
                data: {
                    page: flashNewest ? LAST_PAGE : shownPage,
                    pageSize: request.length,
                    search: request.search.value
                }
            })
                .done(function (res) {
                    const data = res.data || { items: [], page: 1, totalCount: 0, allCount: 0 };
                    const items = data.items || [];
                    if (flashNewest && items.length) highlightId = items[items.length - 1].id;

                    callback({
                        draw: request.draw,
                        recordsTotal: data.allCount,
                        recordsFiltered: data.totalCount,
                        data: items
                    });

                    // The server moved us (last page after a save, or a page past the end):
                    // move the pager there too so "Showing x to y" matches the rows
                    if (data.page !== shownPage && !isFollowUp) {
                        fixingPage = true;
                        setTimeout(function () { table.page(data.page - 1).draw("page"); });
                    }
                })
                .fail(function (xhr) {
                    const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load patients.";
                    callback({ draw: request.draw, recordsTotal: 0, recordsFiltered: 0, data: [] });
                    hm.dtShowError(table, msg);
                });
        },
        columns: [
            { data: "patientCode", render: hm.dtText },
            { data: "fullName", render: hm.dtText },
            { data: "age", render: hm.dtText, className: "text-end" },
            { data: "gender", render: hm.dtText },
            { data: "bloodGroup", render: hm.dtText },
            { data: "phone", render: hm.dtText, type: "string" },   // digits, but not a number
            { data: "address", render: hm.dtText },
            { data: "emergencyContract", render: hm.dtText, type: "string" }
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
        goToLastPage = true;
        table.ajax.reload(null, false);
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
