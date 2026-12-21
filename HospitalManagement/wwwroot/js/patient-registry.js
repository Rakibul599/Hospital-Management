// =========================================================
// Patient Registry tab: add admission + registry list
// Validation is done on the server; this file only shows the
// errors returned by the API.
// =========================================================
(function ($) {
    "use strict";

    const GET_ALL_URL = "/PatientRegistry/GetAll";
    const CREATE_URL = "/PatientRegistry/Create";
    const RELEASE_BILL_URL = "/PatientRegistry/GetReleaseBill";
    const RELEASE_URL = "/PatientRegistry/Release";
    const STATUS_ADMITTED = 10;

    const $form = $("#registryForm");
    const $btnSave = $("#btnSaveRegistry");
    const $alert = $("#formAlert");
    const $tableBody = $("#registryTableBody");

    const STATUS_BADGE = {
        10: "hm-badge-admitted",
        20: "hm-badge-released",
        30: "hm-badge-deceased"
    };

    // Last loaded rows, by id (used to fill the Release modal)
    let registryById = {};

    // Row to flash after a reload: a registry id, NEWEST (the one just saved) or null
    const NEWEST = "newest";
    let highlight = null;
    let highlightId = null;

    // "08 Dec 2026 — Massive intracerebral hemorrhage" under the Deceased badge
    function deathNote(r) {
        if (!r.dateOfDeath && !r.reasonOfDeath) return "";
        const text = [r.dateOfDeath, r.reasonOfDeath].filter(Boolean).join(" — ");
        return `<span class="hm-death-note" title="${hm.escapeHtml(text)}">${hm.escapeHtml(text)}</span>`;
    }

    // ---------- Registry list (DataTables: 10 rows per page, search, sort) ----------
    const e = hm.escapeHtml;
    const table = hm.dataTable("#registryTable", {
        // Rows come from GetAll; DataTables pages, searches and sorts them in the browser
        ajax: function (_request, callback) {
            $.ajax({ url: GET_ALL_URL, method: "GET", dataType: "json" })
                .done(function (res) {
                    const rows = res.data || [];
                    registryById = {};
                    rows.forEach(function (r) { registryById[r.id] = r; });

                    // ORDER BY Id: the registry just saved has the highest id
                    highlightId = highlight === NEWEST
                        ? rows.reduce(function (max, r) { return Math.max(max, r.id); }, 0)
                        : highlight;
                    callback({ data: rows });
                })
                .fail(function (xhr) {
                    const msg = (xhr.responseJSON && xhr.responseJSON.message) || "Could not load patient registry.";
                    registryById = {};
                    highlightId = null;
                    callback({ data: [] });
                    hm.dtShowError(table, msg);
                });
        },
        columns: [
            { data: "registryCode", render: hm.dtText },
            { data: "patientDisplay", render: hm.dtText },
            { data: "admitDate", render: hm.dtText },
            { data: "diagnosis", render: hm.dtText },
            { data: "doctorDisplay", render: hm.dtText },
            { data: "cabinNo", render: hm.dtText },
            { data: "cabinFeePerDay", render: hm.dtMoney, className: "text-end" },
            { data: "doctorFee", render: hm.dtMoney, className: "text-end" },
            { data: "days", render: hm.dtText, className: "text-end" },
            { data: "releaseDate", render: hm.dtRender(function (v) { return e(v || "—"); }) },
            {
                data: "statusText",
                render: hm.dtRender(function (v, r) {
                    const badgeClass = STATUS_BADGE[r.status] || "hm-badge-default";
                    return `<span class="hm-badge ${badgeClass}">${e(v)}</span>${deathNote(r)}`;
                })
            },
            { data: "paidAmount", render: hm.dtMoney, className: "text-end hm-money-paid" },
            {
                data: "dueAmount",
                render: hm.dtMoney,
                className: "text-end",
                createdCell: function (td, v) { $(td).addClass(v > 0 ? "hm-money-due" : "hm-money-zero"); }
            },
            {
                data: null,
                orderable: false,
                searchable: false,
                render: function (r) {
                    return r.status === STATUS_ADMITTED
                        ? `<button type="button" class="btn hm-btn-release" data-release-id="${r.id}">Release</button>`
                        : "";
                }
            }
        ],
        createdRow: function (tr, r) {
            if (r.id === highlightId) $(tr).addClass("hm-row-new");
        },
        language: { emptyTable: "No registry found.", loadingRecords: "Loading..." }
    });

    // Reload the list, keep the current page, then go to the page of the flashed row
    function loadRegistry(rowToHighlight) {
        highlight = rowToHighlight || null;
        table.ajax.reload(function () {
            if (highlightId) hm.dtShowRow(table, function (r) { return r.id === highlightId; });
        }, false);
    }

    // ---------- Form helpers ----------
    function readForm() {
        const val = (id) => $("#" + id).val();
        const intOrNull = (v) => (v === "" || v === null ? null : parseInt(v, 10));

        return {
            patientId: intOrNull(val("patientId")),
            admitDate: val("admitDate"),
            diagnosis: val("diagnosis"),
            doctorId: intOrNull(val("doctorId")),
            cabinNo: val("cabinNo"),
            cabinFeePerDay: val("cabinFeePerDay"),
            doctorFee: val("doctorFee"),
            otherCharges: val("otherCharges"),
            paidAmount: val("paidAmount")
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
                $form[0].reset();   // admit date back to today, other charges back to 0
                showAlert(res.message || "Registry saved successfully.", "success");
                loadRegistry(NEWEST);   // new registry is the last row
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
                $btnSave.prop("disabled", false).text("Save Registry");
            });
    });

    // Remove the error state as soon as the user edits a field
    $form.on("input change", ".is-invalid", function () {
        $(this).removeClass("is-invalid");
        $form.find(`[data-error-for="${this.id}"]`).text("");
    });

    // =====================================================
    // Release modal
    // =====================================================
    const $releaseModalEl = $("#releaseModal");
    const releaseModal = new bootstrap.Modal($releaseModalEl[0]);
    const $releaseForm = $("#releaseForm");
    const $releaseAlert = $("#releaseAlert");
    const $releaseDate = $("#releaseDate");
    const $paymentAmount = $("#paymentAmount");
    const $btnRelease = $("#btnRelease");

    let releaseId = null;
    let billRequestNo = 0;   // ignore out-of-date bill responses

    // Current local time as yyyy-MM-ddTHH:mm (datetime-local format)
    function nowForInput() {
        const d = new Date();
        const pad = (n) => String(n).padStart(2, "0");
        return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
    }

    function clearReleaseErrors() {
        $releaseForm.find(".is-invalid").removeClass("is-invalid");
        $releaseForm.find("[data-error-for]").text("");
        $releaseAlert.addClass("d-none").text("");
    }

    function showReleaseErrors(errors) {
        const unmatched = [];
        Object.keys(errors).forEach(function (field) {
            const messages = errors[field].join(" ");
            const $input = $releaseForm.find("#" + field);
            if ($input.length) {
                $input.addClass("is-invalid");
                $releaseForm.find(`[data-error-for="${field}"]`).text(messages);
            } else {
                unmatched.push(messages);
            }
        });
        if (unmatched.length) $releaseAlert.removeClass("d-none").text(unmatched.join(" "));
    }

    function setDue(text, help) {
        $("#releaseDueAmount").text(text);
        $("#paymentHelp").text(help || "");
    }

    // Ask the server for the due amount at the chosen release date
    function loadReleaseBill() {
        const requestNo = ++billRequestNo;
        setDue("…");
        $releaseDate.removeClass("is-invalid");
        $releaseForm.find('[data-error-for="releaseDate"]').text("");

        $.ajax({
            url: `${RELEASE_BILL_URL}/${releaseId}`,
            method: "GET",
            dataType: "json",
            data: { releaseDate: $releaseDate.val() }
        })
            .done(function (res) {
                if (requestNo !== billRequestNo) return;
                const due = hm.formatMoney(res.data.dueAmount);
                setDue(due, `Must be exactly ${due}`);
            })
            .fail(function (xhr) {
                if (requestNo !== billRequestNo) return;
                setDue("—");
                const res = xhr.responseJSON;
                if (xhr.status === 400 && res && res.errors) {
                    showReleaseErrors(res.errors);
                } else {
                    $releaseAlert.removeClass("d-none").text((res && res.message) || "Could not calculate due amount.");
                }
            });
    }

    function openReleaseModal(id) {
        const r = registryById[id];
        if (!r) return;

        releaseId = id;
        $releaseForm[0].reset();
        clearReleaseErrors();

        $("#releasePatientName").text(r.patientName);
        $("#releasePatientAge").text(`${r.patientAge} years`);
        $("#releaseAdmitDate").text(r.admitDate);
        $releaseDate.val(nowForInput());
        toggleDeathSection(false);
        $btnRelease.prop("disabled", true);

        loadReleaseBill();
        releaseModal.show();
    }

    $tableBody.on("click", "[data-release-id]", function () {
        openReleaseModal(parseInt($(this).data("release-id"), 10));
    });

    $releaseDate.on("change", loadReleaseBill);

    // Show "Date of Death" + "Reason of Death" only when "Patient deceased" is ticked
    function toggleDeathSection(show) {
        $("#deathSection").toggleClass("d-none", !show);
        if (show) {
            // Default: the release date's day
            $("#dateOfDeath").val(($releaseDate.val() || nowForInput()).substring(0, 10));
            $("#reasonOfDeath").trigger("focus");
        } else {
            $("#dateOfDeath, #reasonOfDeath").val("").removeClass("is-invalid");
            $releaseForm.find('[data-error-for="dateOfDeath"], [data-error-for="reasonOfDeath"]').text("");
        }
    }

    $("#isDeceased").on("change", function () {
        toggleDeathSection(this.checked);
    });

    $("#dateOfDeath, #reasonOfDeath").on("input change", function () {
        $(this).removeClass("is-invalid");
        $releaseForm.find(`[data-error-for="${this.id}"]`).text("");
    });

    $paymentAmount.on("input", function () {
        $btnRelease.prop("disabled", $.trim($(this).val()) === "");
        $(this).removeClass("is-invalid");
        $releaseForm.find('[data-error-for="paymentAmount"]').text("");
    });

    $releaseModalEl.on("shown.bs.modal", function () {
        $paymentAmount.trigger("focus");
    });

    $releaseForm.on("submit", function (evt) {
        evt.preventDefault();
        if (releaseId === null) return;

        clearReleaseErrors();
        $btnRelease.prop("disabled", true).text("Releasing...");

        $.ajax({
            url: `${RELEASE_URL}/${releaseId}`,
            method: "POST",
            contentType: "application/json",
            dataType: "json",
            data: JSON.stringify({
                releaseDate: $releaseDate.val(),
                isDeceased: $("#isDeceased").is(":checked"),
                dateOfDeath: $("#dateOfDeath").val(),
                reasonOfDeath: $("#reasonOfDeath").val(),
                paymentAmount: $paymentAmount.val()
            })
        })
            .done(function (res) {
                releaseModal.hide();
                showAlert(res.message || "Patient released successfully.", "success");
                loadRegistry(releaseId);
            })
            .fail(function (xhr) {
                const res = xhr.responseJSON;
                if (xhr.status === 400 && res && res.errors) {
                    showReleaseErrors(res.errors);
                } else {
                    $releaseAlert.removeClass("d-none").text((res && res.message) || "Something went wrong. Please try again.");
                }
            })
            .always(function () {
                $btnRelease.text("Release")
                    .prop("disabled", $.trim($paymentAmount.val()) === "");
            });
    });

    // The first load is done by the DataTable itself (ajax option above)
})(jQuery);
