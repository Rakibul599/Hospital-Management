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

    // Rows of the page shown, by id (used to fill the Release modal)
    let registryById = {};

    // Row to flash: the registry just released (pendingHighlight) or just saved (last row)
    let pendingHighlight = null;
    let highlightId = null;

    // "08 Dec 2026 — Massive intracerebral hemorrhage" under the Deceased badge
    function deathNote(r) {
        if (!r.dateOfDeath && !r.reasonOfDeath) return "";
        const text = [r.dateOfDeath, r.reasonOfDeath].filter(Boolean).join(" — ");
        return `<span class="hm-death-note" title="${hm.escapeHtml(text)}">${hm.escapeHtml(text)}</span>`;
    }

    // ---------- Registry list (server-side DataTable: page, search, sort on the server) ----------
    const e = hm.escapeHtml;
    const list = hm.dtServer("#registryTable", {
        url: GET_ALL_URL,
        errorText: "Could not load patient registry.",
        onData: function (data, info) {
            const items = data.items || [];
            registryById = {};
            items.forEach(function (r) { registryById[r.id] = r; });

            // After a save the last page is shown (by Id): the new registry is its last row
            if (info.toLast) highlightId = items.length ? items[items.length - 1].id : null;
            else if (!info.followUp) highlightId = pendingHighlight;
            pendingHighlight = null;
        },
        columns: [
            { data: "registryCode", render: hm.dtText },
            { data: "patientDisplay", render: hm.dtText, orderable: false },
            { data: "admitDate", render: hm.dtText, orderable: false },
            { data: "diagnosis", render: hm.dtText, orderable: false },
            { data: "doctorDisplay", render: hm.dtText, orderable: false },
            { data: "cabinNo", render: hm.dtText, orderable: false },
            { data: "cabinFeePerDay", render: hm.dtMoney, className: "text-end", orderable: false },
            { data: "doctorFee", render: hm.dtMoney, className: "text-end", orderable: false },
            { data: "days", render: hm.dtText, className: "text-end", orderable: false },   // worked out from the bill
            { data: "releaseDate", render: hm.dtRender(function (v) { return e(v || "—"); }), orderable: false },
            {
                data: "statusText",
                orderable: false,
                render: hm.dtRender(function (v, r) {
                    const badgeClass = STATUS_BADGE[r.status] || "hm-badge-default";
                    return `<span class="hm-badge ${badgeClass}">${e(v)}</span>${deathNote(r)}`;
                })
            },
            { data: "paidAmount", render: hm.dtMoney, className: "text-end hm-money-paid", orderable: false },
            {
                data: "dueAmount",
                render: hm.dtMoney,
                className: "text-end",
                orderable: false,   // worked out from the bill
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

    // After a save: last page, new registry flashed
    function showNewestRegistry() {
        list.goToLastPage();
    }

    // After a release: same page again, the released row flashed
    function reloadAndFlash(id) {
        pendingHighlight = id;
        list.reload(true);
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
                showNewestRegistry();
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
                setDue(due, `Due: ${due} (partial payment allowed)`);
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
                reloadAndFlash(releaseId);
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
