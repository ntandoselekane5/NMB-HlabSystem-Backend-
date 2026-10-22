/* ============================================================
   doctor-ui.js - NMB-HLabSys Doctor Portal
   ------------------------------------------------------------
   A small declarative layer so that *actions never move you*.
   Views stay plain Razor; behaviour is attached with data-dc-*
   attributes, which keeps every screen consistent by default.

     data-dc-modal="/url"        open a server partial in a modal
     data-dc-drawer="/url"       open a server partial in the side drawer
     data-dc-download="/url"     save that file and show it (data-dc-filename)
     data-dc-load="/url"         replace a region with a server partial
       data-dc-target="#sel"       ...into this element
     data-dc-title="Text"        heading for modal/drawer
     data-dc-tabs="groupName"    segmented control (works with data-dc-load)
     data-dc-filter="#sel"       live client-side filter over rows in #sel
     data-dc-confirm="Message"   confirm before following a link/submitting
     data-dc-ajax                submit a form via fetch, expect a JSON envelope
     data-dc-close               close the nearest overlay

   Server JSON envelope understood by this file:
     { ok, message, tone, close, reload, redirect,
       refresh: [{ url, target }], drawer, errors: { field: msg } }
   ============================================================ */
(function () {
    "use strict";

    var DC = window.DC = {};

    /* ── tiny helpers ───────────────────────────────────── */
    function $(sel, root) { return (root || document).querySelector(sel); }
    function $$(sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); }
    function el(tag, cls, html) {
        var n = document.createElement(tag);
        if (cls) n.className = cls;
        if (html != null) n.innerHTML = html;
        return n;
    }
    function on(node, evt, fn) { node && node.addEventListener(evt, fn); }

    var FOCUSABLE = 'a[href],button:not([disabled]),input:not([disabled]):not([type=hidden]),' +
        'select:not([disabled]),textarea:not([disabled]),[tabindex]:not([tabindex="-1"])';

    /* ── toasts ─────────────────────────────────────────── */
    var toastHost;
    DC.toast = function (message, tone, opts) {
        if (!message) return;
        opts = opts || {};
        toastHost = toastHost || $("#dcToastHost") || document.body.appendChild(el("div", "dc-toast-host"));
        if (!toastHost.id) toastHost.id = "dcToastHost";

        var t = el("div", "dc-toast dc-toast--" + (tone || "info"));
        t.setAttribute("role", tone === "error" ? "alert" : "status");
        t.innerHTML =
            '<span class="dc-toast__icon" aria-hidden="true">' + toastIcon(tone) + '</span>' +
            '<span class="dc-toast__msg"></span>' +
            '<button type="button" class="dc-toast__close" aria-label="Dismiss">&times;</button>';
        $(".dc-toast__msg", t).textContent = message;
        toastHost.appendChild(t);
        requestAnimationFrame(function () { t.classList.add("is-in"); });

        var timer = setTimeout(dismiss, opts.duration || 4600);
        on($(".dc-toast__close", t), "click", dismiss);

        function dismiss() {
            clearTimeout(timer);
            t.classList.remove("is-in");
            setTimeout(function () { t.remove(); }, 220);
        }
    };

    function toastIcon(tone) {
        if (tone === "ok") return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4"><path d="M20 6L9 17l-5-5"/></svg>';
        if (tone === "error") return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><circle cx="12" cy="12" r="9"/><path d="M12 8v5M12 16h.01"/></svg>';
        return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/></svg>';
    }

    /* ── overlay stack (modals, drawer, confirm) ────────── */
    var stack = [];

    function pushOverlay(node, onClose) {
        var entry = { node: node, onClose: onClose, opener: document.activeElement };
        stack.push(entry);
        document.body.classList.add("dc-locked");
        requestAnimationFrame(function () { node.classList.add("is-open"); });
        setTimeout(function () {
            var first = $("[autofocus]", node) || $(FOCUSABLE, node);
            (first || node).focus({ preventScroll: true });
        }, 60);
        return entry;
    }

    function closeTop() {
        var entry = stack.pop();
        if (!entry) return;
        entry.node.classList.remove("is-open");
        if (!stack.length) document.body.classList.remove("dc-locked");
        setTimeout(function () {
            if (entry.onClose) entry.onClose();
        }, 220);
        if (entry.opener && document.contains(entry.opener)) {
            try { entry.opener.focus({ preventScroll: true }); } catch (e) { /* opener went away */ }
        }
    }

    DC.closeTop = closeTop;
    DC.closeAll = function () { while (stack.length) closeTop(); };

    // Escape always closes the topmost layer - the fastest way out of anywhere.
    on(document, "keydown", function (e) {
        if (e.key !== "Escape" || !stack.length) return;
        var top = stack[stack.length - 1].node;
        if (top.dataset.dcNoEscape === "true") return;
        e.preventDefault();
        closeTop();
    });

    // Keep Tab inside the topmost layer.
    on(document, "keydown", function (e) {
        if (e.key !== "Tab" || !stack.length) return;
        var node = stack[stack.length - 1].node;
        var items = $$(FOCUSABLE, node).filter(function (n) { return n.offsetParent !== null; });
        if (!items.length) return;
        var first = items[0], last = items[items.length - 1];
        if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
        else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    });

    /* ── fetch helpers ──────────────────────────────────── */
    function fetchHtml(url) {
        return fetch(url, {
            headers: { "X-Requested-With": "XMLHttpRequest" },
            credentials: "same-origin"
        }).then(function (res) {
            if (!res.ok) throw new Error("Could not load that view (" + res.status + ").");
            return res.text();
        });
    }

    function tokenFor(form) {
        var input = form && $('input[name="__RequestVerificationToken"]', form);
        return input ? input.value : (($('input[name="__RequestVerificationToken"]') || {}).value || "");
    }

    var ackedNotices = {};
    DC.noticePending = 0;

    function paintCount(node, count) {
        if (!node) return;
        var n = Math.max(0, count | 0);
        node.textContent = String(n);
        if (n > 0) node.removeAttribute("hidden");
        else node.setAttribute("hidden", "");
    }

    function shownCount(sel) {
        var node = $(sel);
        if (!node || node.hasAttribute("hidden")) return 0;
        return parseInt(node.textContent, 10) || 0;
    }

    DC.paintNoticeCounts = function (unread, abnormalUnread) {
        var n = Math.max(0, abnormalUnread | 0);
        $$("[data-notif-count], [data-nav-count='alerts']").forEach(function (node) {
            node.textContent = String(n);
            if (n > 0) node.removeAttribute("hidden");
            else node.setAttribute("hidden", "");
        });
    };

    DC.acknowledge = function (nodes) {
        var btn = $("#notifBtn");
        if (!btn) return;
        var url = btn.getAttribute("data-ack-url");
        var keys = [];
        var abnormal = 0;
        (nodes || []).forEach(function (node) {
            if (!node || !node.getAttribute) return;
            var id = node.getAttribute("data-notif-id");
            if (!id || ackedNotices[id]) return;
            var bellCard = $("#notifPopover [data-notif-id='" + id + "']");
            if (bellCard && bellCard.classList.contains("is-read")) {
                ackedNotices[id] = true;
                return;
            }
            if (!bellCard) return;
            ackedNotices[id] = true;
            keys.push(id);
            bellCard.classList.add("is-read");
            var flag = bellCard.getAttribute("data-abnormal");
            if (flag === "1" || flag === "true") abnormal += 1;
        });
        if (!keys.length || !url) return;

        var nextAbnormal = Math.max(0, shownCount("[data-nav-count='alerts']") - abnormal);
        DC.paintNoticeCounts(nextAbnormal, nextAbnormal);

        var body = new FormData();
        keys.forEach(function (k) { body.append("keys", k); });
        var token = tokenFor();
        if (token) body.append("__RequestVerificationToken", token);
        DC.noticePending += 1;
        fetch(url, {
            method: "POST",
            body: body,
            credentials: "same-origin",
            keepalive: true,
            headers: {
                "X-Requested-With": "XMLHttpRequest",
                "RequestVerificationToken": token || ""
            }
        }).then(function (res) { return res.ok ? res.json() : null; })
            .then(function (data) {
                if (data) DC.paintNoticeCounts(data.unread, data.abnormalUnread);
            })
            .catch(function () { })
            .finally(function () { DC.noticePending = Math.max(0, DC.noticePending - 1); });
    };

    /* ── modal ──────────────────────────────────────────── */
    var modalSeq = 0;

    DC.modal = {
        open: function (url, opts) {
            opts = opts || {};
            var shell = buildShell("modal", opts);
            document.body.appendChild(shell.overlay);
            var entry = pushOverlay(shell.overlay, function () { shell.overlay.remove(); });

            fetchHtml(url)
                .then(function (html) {
                    shell.body.innerHTML = html;
                    shell.overlay.classList.remove("is-loading");
                    hydrate(shell.body);
                    var t = shell.body.querySelector("[data-dc-set-title]");
                    if (t) shell.title.textContent = t.getAttribute("data-dc-set-title");
                    var eb = shell.body.querySelector("[data-dc-set-eyebrow]");
                    if (eb) setEyebrow(shell.overlay, eb.getAttribute("data-dc-set-eyebrow"));
                    var first = $("[autofocus]", shell.body) || $(FOCUSABLE, shell.body);
                    if (first) first.focus({ preventScroll: true });
                })
                .catch(function (err) {
                    shell.overlay.classList.remove("is-loading");
                    shell.body.innerHTML = '<div class="dc-empty dc-empty--error">' +
                        '<p>' + escapeHtml(err.message) + '</p>' +
                        '<button type="button" class="btn btn-outline" data-dc-close>Close</button></div>';
                    hydrate(shell.body);
                });

            return entry;
        },

        html: function (html, opts) {
            opts = opts || {};
            var shell = buildShell("modal", opts);
            document.body.appendChild(shell.overlay);
            shell.overlay.classList.remove("is-loading");
            shell.body.innerHTML = html;
            hydrate(shell.body);
            return pushOverlay(shell.overlay, function () { shell.overlay.remove(); });
        },

        close: closeTop
    };

    DC.drawer = {
        open: function (url, opts) {
            opts = opts || {};
            opts.variant = "drawer";
            var shell = buildShell("drawer", opts);
            document.body.appendChild(shell.overlay);
            var entry = pushOverlay(shell.overlay, function () { shell.overlay.remove(); });

            fetchHtml(url)
                .then(function (html) {
                    shell.body.innerHTML = html;
                    shell.overlay.classList.remove("is-loading");
                    hydrate(shell.body);
                    var t = shell.body.querySelector("[data-dc-set-title]");
                    if (t) shell.title.textContent = t.getAttribute("data-dc-set-title");
                    var eb = shell.body.querySelector("[data-dc-set-eyebrow]");
                    if (eb) setEyebrow(shell.overlay, eb.getAttribute("data-dc-set-eyebrow"));
                })
                .catch(function (err) {
                    shell.overlay.classList.remove("is-loading");
                    shell.body.innerHTML = '<div class="dc-empty dc-empty--error"><p>' +
                        escapeHtml(err.message) + '</p></div>';
                });

            return entry;
        },
        close: closeTop
    };

    function saveBlob(blob, filename) {
        var objectUrl = URL.createObjectURL(blob);
        var a = document.createElement("a");
        a.href = objectUrl;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(function () { URL.revokeObjectURL(objectUrl); }, 4000);
    }

    // Saves a same-origin PDF. The picker is opened during the click so the
    // browser still treats it as the user's action after the file arrives.
    DC.file = function (url, filename) {
        filename = filename || "download.pdf";
        var picker = null;
        if (window.showSaveFilePicker) {
            try {
                picker = window.showSaveFilePicker({
                    suggestedName: filename,
                    types: [{ description: "PDF", accept: { "application/pdf": [".pdf"] } }]
                });
            } catch (err) {
                picker = Promise.reject(err);
            }
        }

        return fetch(url, { credentials: "same-origin" })
            .then(function (res) {
                if (!res.ok) {
                    throw new Error(res.status === 404
                        ? "That PDF is not ready yet."
                        : "Could not download that PDF.");
                }
                return res.blob();
            })
            .then(function (blob) {
                var typed = blob.type === "application/pdf"
                    ? blob
                    : new Blob([blob], { type: "application/pdf" });
                if (!picker) {
                    saveBlob(typed, filename);
                    DC.toast("Downloaded " + filename, "ok");
                    return;
                }
                return picker.then(function (handle) {
                    return handle.createWritable().then(function (writable) {
                        return writable.write(typed).then(function () { return writable.close(); });
                    });
                }).then(function () {
                    DC.toast("Downloaded " + filename, "ok");
                }).catch(function (err) {
                    if (err && err.name === "AbortError") return;
                    saveBlob(typed, filename);
                    DC.toast("Downloaded " + filename, "ok");
                });
            })
            .catch(function (err) {
                if (err && err.name === "AbortError") return;
                DC.toast((err && err.message) || "Could not download that PDF.", "error");
            });
    };

    function buildShell(kind, opts) {
        var id = "dcOverlay" + (++modalSeq);
        var overlay = el("div", "dc-overlay dc-overlay--" + kind + " is-loading");
        overlay.id = id;
        overlay.setAttribute("role", "dialog");
        overlay.setAttribute("aria-modal", "true");
        overlay.setAttribute("aria-label", opts.title || "Dialog");
        overlay.tabIndex = -1;
        if (opts.size) overlay.classList.add("dc-overlay--" + opts.size);

        overlay.innerHTML =
            '<div class="dc-overlay__scrim" data-dc-close></div>' +
            '<div class="dc-panel" role="document">' +
            '<header class="dc-panel__head">' +
            '<div class="dc-panel__heading">' +
            '<span class="dc-panel__eyebrow" hidden></span>' +
            '<h2 class="dc-panel__title"></h2>' +
            '</div>' +
            '<button type="button" class="dc-panel__close" data-dc-close aria-label="Close">' +
            '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">' +
            '<path d="M18 6L6 18M6 6l12 12"/></svg>' +
            '</button>' +
            '</header>' +
            '<div class="dc-panel__body">' +
            '<div class="dc-loading" role="status" aria-live="polite">' +
            '<span class="dc-spinner" aria-hidden="true"></span>' +
            '<span>Loading…</span>' +
            '</div>' +
            '</div>' +
            '</div>';

        var title = $(".dc-panel__title", overlay);
        title.textContent = opts.title || "Details";
        setEyebrow(overlay, opts.eyebrow);

        return { overlay: overlay, body: $(".dc-panel__body", overlay), title: title };
    }

    /**
     * The small line above a panel title. Content can change it while it is
     * open (a wizard's step counter, say) so it never contradicts the screen.
     */
    function setEyebrow(scope, text) {
        var node = $(".dc-panel__eyebrow", scope);
        if (!node) return;
        node.textContent = text || "";
        node.hidden = !text;
    }

    DC.setEyebrow = function (fromNode, text) {
        var panel = fromNode && fromNode.closest ? fromNode.closest(".dc-panel") : null;
        if (panel) setEyebrow(panel, text);
    };

    /* ── confirm dialog (replaces window.confirm) ───────── */
    DC.confirm = function (opts) {
        opts = opts || {};
        return new Promise(function (resolve) {
            var ack = opts.acknowledge || null;
            var iconClass = (opts.danger || ack) ? "bi-exclamation-triangle" : "bi-question-lg";
            var overlay = el("div", "dc-overlay dc-overlay--modal dc-overlay--sm");
            overlay.setAttribute("role", "alertdialog");
            overlay.setAttribute("aria-modal", "true");
            overlay.tabIndex = -1;
            overlay.innerHTML =
                '<div class="dc-overlay__scrim"></div>' +
                '<div class="dc-panel dc-panel--confirm" role="document">' +
                '<div class="nmb-confirm" data-tone="' + (opts.danger ? 'danger' : 'warning') + '">' +
                '<div class="nmb-confirm__icon" aria-hidden="true">' +
                '<i class="bi ' + iconClass + '"></i>' +
                '</div>' +
                '<h2 class="nmb-confirm__title"></h2>' +
                '<p class="nmb-confirm__text"></p>' +
                '<div class="nmb-confirm__actions">' +
                '<button type="button" class="nmb-confirm__btn is-ghost" data-role="cancel"></button>' +
                '<button type="button" class="nmb-confirm__btn ' + (opts.danger ? 'is-danger' : 'is-primary') + '" data-role="ok"></button>' +
                '</div>' +
                '</div>' +
                '</div>';

            $(".nmb-confirm__title", overlay).textContent = opts.title || "Are you sure?";
            $(".nmb-confirm__text", overlay).textContent = opts.message || "";
            $('[data-role="cancel"]', overlay).textContent = opts.cancelText || "Go back";
            var okBtn = $('[data-role="ok"]', overlay);
            okBtn.textContent = opts.confirmText || "Continue";

            var ackBox = null;
            if (ack) {
                var ackWrap = el("div", "nmb-confirm__ack");
                ackWrap.innerHTML =
                    '<label class="nmb-confirm__ack-row">' +
                    '<input type="checkbox" data-role="ack" />' +
                    '<span data-role="ack-label"></span>' +
                    '</label>' +
                    '<span class="nmb-confirm__ack-help" data-role="ack-help"></span>';
                $("[data-role='ack-label']", ackWrap).textContent = ack.label || "I confirm this action.";
                var help = $("[data-role='ack-help']", ackWrap);
                help.textContent = ack.help || "";
                if (!ack.help) help.hidden = true;
                $(".nmb-confirm__text", overlay).insertAdjacentElement("afterend", ackWrap);
                ackBox = $("[data-role='ack']", ackWrap);
                ackBox.setAttribute("autofocus", "autofocus");
                okBtn.disabled = true;
                on(ackBox, "change", function () { okBtn.disabled = !ackBox.checked; });
            }

            var settled = false;
            function finish(v, alreadyClosing) {
                if (settled) return;
                settled = true;
                if (!alreadyClosing) closeTop();
                resolve(!!v);
            }

            document.body.appendChild(overlay);
            pushOverlay(overlay, function () {
                overlay.remove();
                finish(false, true);
            });

            on($('[data-role="cancel"]', overlay), "click", function () { finish(false); });
            on($(".dc-overlay__scrim", overlay), "click", function () { finish(false); });
            on(okBtn, "click", function () {
                if (ackBox && !ackBox.checked) return;
                finish(true);
            });
        });
    };

    /* ── region loading (dynamic view rendering) ────────── */
    DC.load = function (url, target, opts) {
        opts = opts || {};
        var node = typeof target === "string" ? $(target) : target;
        if (!node) return Promise.resolve();

        node.classList.add("is-busy");
        node.setAttribute("aria-busy", "true");

        return fetchHtml(url)
            .then(function (html) {
                node.innerHTML = html;
                hydrate(node);
                node.dispatchEvent(new CustomEvent("dc:loaded", { bubbles: true, detail: { url: url } }));
                if (opts.scroll) node.scrollIntoView({ behavior: "smooth", block: "nearest" });
            })
            .catch(function (err) {
                node.innerHTML = '<div class="dc-empty dc-empty--error"><p>' + escapeHtml(err.message) + '</p></div>';
            })
            .finally(function () {
                node.classList.remove("is-busy");
                node.removeAttribute("aria-busy");
            });
    };

    /* ── envelope handling ──────────────────────────────── */
    function applyEnvelope(data, ctx) {
        if (data.message) DC.toast(data.message, data.tone || (data.ok ? "ok" : "error"));

        if (data.redirect) { window.location.href = data.redirect; return; }
        if (data.reload) {
            setTimeout(function () { window.location.reload(); }, data.message ? 900 : 0);
            return;
        }

        if (data.close) closeTop();
        if (data.closeAll) DC.closeAll();

        (data.refresh || []).forEach(function (r) {
            if (r && r.url && r.target) DC.load(r.url, r.target);
        });

        if (data.drawer) DC.drawer.open(data.drawer, { title: data.drawerTitle || "Details" });
        if (data.modal) DC.modal.open(data.modal, { title: data.modalTitle || "Details" });

        if (data.badges) {
            Object.keys(data.badges).forEach(function (sel) {
                $$(sel).forEach(function (n) { n.textContent = data.badges[sel]; });
            });
        }

        if (ctx && ctx.form) {
            if (data.reset && data.ok) {
                ctx.form.reset();
                $$(".valid, .invalid", ctx.form).forEach(function (n) { n.classList.remove("valid", "invalid"); });
                $$(".has-error", ctx.form).forEach(function (n) { n.classList.remove("has-error"); });
                $$(".val-msg", ctx.form).forEach(function (n) { n.className = "val-msg"; n.innerHTML = ""; });
            }
            ctx.form.dispatchEvent(new CustomEvent("dc:saved", { bubbles: true, detail: data }));
        }
    }
    DC.apply = applyEnvelope;

    /* ── ajax form submission ───────────────────────────── */
    function submitForm(form) {
        if (form.dataset.dcBusy === "1") return;

        if (form.hasAttribute("data-dc-liveval")) {
            if (!runLiveForm(form)) return;
        } else {
            clearErrors(form);
            if (!form.checkValidity()) {
                form.reportValidity();
                return;
            }
        }

        var submitBtns = $$('button[type="submit"],[data-dc-submit]', form)
            .concat($$('button[form="' + form.id + '"]'));
        var url = form.getAttribute("action") || window.location.pathname;
        var body = new FormData(form);
        var token = tokenFor(form);
        if (token && !body.has("__RequestVerificationToken")) body.append("__RequestVerificationToken", token);

        form.dataset.dcBusy = "1";
        submitBtns.forEach(function (b) { b.disabled = true; b.classList.add("is-busy"); });

        fetch(url, {
            method: (form.getAttribute("method") || "post").toUpperCase(),
            body: body,
            credentials: "same-origin",
            headers: { "X-Requested-With": "XMLHttpRequest", "RequestVerificationToken": token }
        })
            .then(function (res) {
                var type = res.headers.get("content-type") || "";
                if (type.indexOf("application/json") === -1) {
                    throw new Error("The server did not return a valid response.");
                }
                return res.json();
            })
            .then(function (data) {
                if (data.errors) showErrors(form, data.errors);
                applyEnvelope(data, { form: form });
            })
            .catch(function (err) {
                DC.toast(err.message || "Something went wrong. Please try again.", "error");
            })
            .finally(function () {
                form.dataset.dcBusy = "0";
                submitBtns.forEach(function (b) { b.disabled = false; b.classList.remove("is-busy"); });
            });
    }
    DC.submit = submitForm;

    function clearErrors(form) {
        $$(".dc-field-error", form).forEach(function (n) { n.remove(); });
        $$(".has-error", form).forEach(function (n) { n.classList.remove("has-error"); });
        var summary = $(".dc-form-summary", form);
        if (summary) summary.remove();
    }

    var valIcon = {
        error: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round"><circle cx="12" cy="12" r="10"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg>',
        success: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round"><polyline points="20 6 9 17 4 12"/></svg>'
    };

    function showValMsg(slot, type, text) {
        if (!slot) return;
        slot.className = "val-msg show " + type;
        slot.innerHTML = valIcon[type] + escapeHtml(text);
    }

    function clearValMsg(slot) {
        if (!slot) return;
        slot.className = "val-msg";
        slot.innerHTML = "";
    }

    function fieldMsgSlot(field) {
        var explicit = field.getAttribute("data-dc-msg");
        if (explicit) return $(explicit) || document.getElementById(explicit.replace(/^#/, ""));
        if (field.id) {
            var byId = document.getElementById(field.id + "-msg");
            if (byId) return byId;
        }
        var group = field.closest(".form-group");
        return group ? $(".val-msg", group) : null;
    }

    function ensureMsgSlot(field) {
        var slot = fieldMsgSlot(field);
        if (slot) return slot;
        slot = el("div", "val-msg");
        if (field.id) slot.id = field.id + "-msg";
        var group = field.closest(".form-group") || field.parentNode;
        var help = group && $(".field-help", group);
        if (help) group.insertBefore(slot, help);
        else group.appendChild(slot);
        return slot;
    }

    function todayIso() {
        var d = new Date();
        return d.getFullYear() + "-" +
            String(d.getMonth() + 1).padStart(2, "0") + "-" +
            String(d.getDate()).padStart(2, "0");
    }

    function dobFromSaId(id) {
        var digits = String(id || "").replace(/\D/g, "");
        if (digits.length < 6) return "";
        var yy = parseInt(digits.slice(0, 2), 10);
        var mm = digits.slice(2, 4);
        var dd = digits.slice(4, 6);
        var month = parseInt(mm, 10);
        var day = parseInt(dd, 10);
        if (month < 1 || month > 12 || day < 1 || day > 31) return "";
        var nowY = new Date().getFullYear() % 100;
        var year = (yy > nowY ? 1900 : 2000) + yy;
        function iso(y) { return y + "-" + mm + "-" + dd; }
        var candidate = iso(year);
        var parsed = new Date(candidate + "T00:00:00");
        if (isNaN(parsed.getTime()) || parsed.getDate() !== day || parsed > new Date()) {
            candidate = iso(year - 100);
            parsed = new Date(candidate + "T00:00:00");
        }
        if (isNaN(parsed.getTime()) || parsed.getDate() !== day || parsed > new Date()) return "";
        return candidate;
    }

    function saIdChecksumOk(id) {
        if (!/^\d{13}$/.test(id)) return false;
        var sum = 0;
        for (var i = 0; i < 12; i++) {
            var d = parseInt(id.charAt(i), 10);
            if (i % 2 === 0) sum += d;
            else {
                var doubled = d * 2;
                sum += Math.floor(doubled / 10) + (doubled % 10);
            }
        }
        var check = (10 - (sum % 10)) % 10;
        return check === parseInt(id.charAt(12), 10);
    }

    function validateKind(kind, field) {
        var raw = field.value || "";
        var val = raw.trim();
        var required = field.getAttribute("data-dc-required");

        if (kind === "required") {
            if (!val) return { ok: false, text: required || "This field is required." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "letters") {
            if (!val) return { ok: false, text: required || "This field is required." };
            if (!/^[A-Za-z]+(?:[ '\-][A-Za-z]+)*$/.test(val))
                return { ok: false, text: "Use letters only. Spaces, hyphens and apostrophes are allowed." };
            return { ok: true };
        }
        if (kind === "sa-id") {
            if (!val) return { ok: false, text: "SA ID number is required." };
            if (!/^\d{13}$/.test(val)) return { ok: false, text: "An SA ID number must be exactly 13 digits." };
            if (!saIdChecksumOk(val)) return { ok: false, text: "That SA ID number fails the official checksum check." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "phone") {
            if (!val) return { ok: false, text: required || "A cellphone number is required." };
            if (!/^(07|08|04)\d{8}$/.test(val))
                return { ok: false, text: "Enter a 10-digit SA number starting with 07, 08 or 04." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "phone-optional") {
            if (!val) return { ok: true };
            var digits = val.replace(/\D/g, "");
            if (digits.length < 9 || digits.length > 11 || /^0+$/.test(digits))
                return { ok: false, text: "Enter a valid contact number." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "email") {
            if (!val) return { ok: false, text: required || "A valid e-mail address is required." };
            if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(val) || val.length > 254)
                return { ok: false, text: "Enter a valid e-mail address." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "date-past") {
            if (!val) return { ok: false, text: required || "Date of birth is required." };
            if (val > todayIso()) return { ok: false, text: "Date of birth cannot be in the future." };
            return { ok: true, success: "Looks good!" };
        }
        if (kind === "select-required") {
            if (field.multiple) {
                var selected = Array.prototype.slice.call(field.selectedOptions || [])
                    .map(function (o) { return (o.value || "").trim(); })
                    .filter(Boolean);
                if (!selected.length) return { ok: false, text: required || "Please select an option, or None." };
                return { ok: true };
            }
            if (!val) return { ok: false, text: required || "Please select an option, or None." };
            return { ok: true };
        }
        if (kind === "password") {
            if (!raw) return { ok: false, text: required || "Password is required." };
            if (raw.length < 8) return { ok: false, text: "Password must be at least 8 characters." };
            if (!/[A-Z]/.test(raw) || !/\d/.test(raw) || !/[^A-Za-z\d]/.test(raw))
                return { ok: false, text: "Use an uppercase letter, a number and a special character." };
            return { ok: true };
        }
        if (kind === "password-confirm") {
            var otherSel = field.getAttribute("data-dc-match");
            var other = otherSel ? $(otherSel, field.form) : null;
            if (!raw) return { ok: false, text: "Confirm the new password." };
            if (other && raw !== other.value) return { ok: false, text: "The two new passwords do not match." };
            return { ok: true, success: "Looks good!" };
        }
        return { ok: true };
    }

    function runLiveField(field) {
        var kind = field.getAttribute("data-dc-validate");
        if (!kind) return true;
        var result = validateKind(kind, field);
        var slot = ensureMsgSlot(field);
        field.classList.remove("valid", "invalid");
        var group = field.closest(".form-group");
        if (group) group.classList.remove("has-error");

        if (!result.ok) {
            field.classList.add("invalid");
            if (group) group.classList.add("has-error");
            showValMsg(slot, "error", result.text);
            return false;
        }
        if (kind === "phone-optional" && !(field.value || "").trim()) {
            clearValMsg(slot);
            return true;
        }
        field.classList.add("valid");
        var patientForm = /savepatient/i.test((field.form && field.form.getAttribute("action")) || "");
        if (result.success && !patientForm) showValMsg(slot, "success", result.success);
        else clearValMsg(slot);
        return true;
    }

    function runLiveForm(form) {
        var fields = $$("[data-dc-validate]", form);
        var ok = true;
        var first = null;
        fields.forEach(function (field) {
            if (!runLiveField(field) && !first) first = field;
            if (field.classList.contains("invalid")) ok = false;
        });

        $$("[data-dc-check-group]", form).forEach(function (group) {
            if (!validateCheckGroup(group) && !first) {
                first = group.querySelector("[data-hist-add]") ||
                    group.querySelector("[data-picker-search]") ||
                    group.querySelector("[data-picker-select]") ||
                    group.querySelector('input[type="checkbox"]');
                ok = false;
            }
        });

        if (first && first.focus) first.focus({ preventScroll: false });
        return ok;
    }

    function markField(field, kind, requiredMsg, extra) {
        if (!field) return;
        field.setAttribute("data-dc-validate", kind);
        if (requiredMsg) field.setAttribute("data-dc-required", requiredMsg);
        if (extra) {
            Object.keys(extra).forEach(function (k) { field.setAttribute(k, extra[k]); });
        }
        ensureMsgSlot(field);
    }

    function validateCheckGroup(group) {
        if (!group) return true;
        var boxes = $$('input[type="checkbox"]', group);
        var checked = boxes.filter(function (b) { return b.checked; });
        var slot = $("[data-dc-group-msg]", group) || $(".val-msg", group);
        var name = group.getAttribute("data-dc-check-group") || "selection";
        var messages = {
            conditions: "Add at least one condition, or None.",
            allergies: "Add at least one allergy, or None.",
            medications: "Add at least one medication, or None."
        };
        group.classList.remove("has-error");
        if (!checked.length) {
            group.classList.add("has-error");
            if (slot) showValMsg(slot, "error", messages[name] || "Tick at least one option, or None.");
            return false;
        }
        if (slot) clearValMsg(slot);
        return true;
    }

    /** Checkbox catalogues: "None" clears others, and any other tick clears None. */
    function bindCheckGroup(group) {
        if (!group || group.dataset.dcCheckBound === "1") return;
        group.dataset.dcCheckBound = "1";
        var boxes = $$('input[type="checkbox"]', group);
        var none = boxes.filter(function (b) { return b.hasAttribute("data-dc-none") || b.value === "None"; })[0];

        boxes.forEach(function (box) {
            on(box, "change", function () {
                if (none) {
                    if (box === none && none.checked) {
                        boxes.forEach(function (b) { if (b !== none) b.checked = false; });
                    } else if (box !== none && box.checked) {
                        none.checked = false;
                    }
                }
                validateCheckGroup(group);
            });
        });
    }

    /** Searchable catalogue: category tabs and checkbox rows post the same field names. */
    function bindBrowsePicker(group) {
        var search = group.querySelector("[data-picker-search]");
        var canvas = group.querySelector("[data-picker-canvas]");
        var empty = group.querySelector("[data-picker-empty]");
        var nomatch = group.querySelector("[data-picker-nomatch]");
        var more = group.querySelector("[data-picker-more]");
        var count = group.querySelector("[data-picker-count]");
        var tablist = group.querySelector("[data-picker-tabs]");
        if (!search || !canvas) return;

        var rows = $$("[data-picker-row]", group);
        var tabs = $$("[data-picker-cat]", group);
        var pinnedCategory = "";
        var query = "";
        var maxRows = 80;
        var countLabel = (count && count.getAttribute("data-count-label")) || "Selected";

        function boxes() { return $$('input[type="checkbox"]', group); }

        function chip(name, categoryName, box) {
            var el = document.createElement("span");
            el.className = "clinical-chip" + (box.hasAttribute("data-dc-none") ? " is-none" : "");
            var label = document.createElement("span");
            label.className = "clinical-chip__name";
            label.textContent = name;
            el.appendChild(label);
            if (categoryName) {
                var cat = document.createElement("span");
                cat.className = "clinical-chip__cat";
                cat.textContent = categoryName;
                el.appendChild(cat);
            }
            var remove = document.createElement("button");
            remove.type = "button";
            remove.className = "clinical-chip__remove";
            remove.setAttribute("aria-label", "Remove " + name);
            remove.textContent = "\u2715";
            on(remove, "click", function () {
                box.checked = false;
                box.dispatchEvent(new Event("change", { bubbles: true }));
                search.focus();
            });
            el.appendChild(remove);
            return el;
        }

        function sync() {
            canvas.textContent = "";
            var none = boxes().filter(function (b) { return b.hasAttribute("data-dc-none"); })[0];
            var n = 0;
            if (none && none.checked) canvas.appendChild(chip("None", "", none));
            boxes().forEach(function (box) {
                if (!box.checked || box.hasAttribute("data-dc-none")) return;
                n++;
                var row = box.closest("[data-picker-row]");
                canvas.appendChild(chip(box.value, row ? (row.getAttribute("data-category") || "") : "", box));
            });
            if (count) {
                count.textContent = (none && none.checked)
                    ? "None selected"
                    : countLabel + " (" + n + ")";
            }
            if (empty) empty.hidden = canvas.childElementCount > 0;
        }

        function paintTabs(active) {
            tabs.forEach(function (tab) {
                var on = (tab.getAttribute("data-picker-cat") || "") === active;
                tab.classList.toggle("is-active", on);
                tab.setAttribute("aria-selected", on ? "true" : "false");
                tab.tabIndex = on ? 0 : -1;
            });
            group.setAttribute("data-browse-scope", active ? "category" : "all");
        }

        function apply() {
            var q = query.trim().toLowerCase();
            var active = q ? "" : pinnedCategory;
            var shown = 0;
            var matched = 0;
            rows.forEach(function (row) {
                if (row.hasAttribute("data-picker-none")) return;
                var name = (row.getAttribute("data-name") || "").toLowerCase();
                var cat = (row.getAttribute("data-category") || "").toLowerCase();
                var hit = (!q || name.indexOf(q) !== -1) &&
                    (!active || cat === active.toLowerCase());
                if (!hit) { row.hidden = true; return; }
                matched++;
                if (shown >= maxRows) { row.hidden = true; return; }
                shown++;
                row.hidden = false;
            });
            if (nomatch) nomatch.hidden = matched !== 0;
            if (more) {
                more.hidden = matched <= maxRows;
                if (!more.hidden)
                    more.textContent = "Showing " + shown + " of " + matched + ". Refine the search to see the rest.";
            }
            paintTabs(active);
        }

        on(search, "input", function () {
            query = search.value;
            apply();
        });

        tabs.forEach(function (tab) {
            on(tab, "click", function () {
                pinnedCategory = tab.getAttribute("data-picker-cat") || "";
                if (query) {
                    query = "";
                    search.value = "";
                }
                apply();
            });
        });

        if (tablist) {
            on(tablist, "keydown", function (e) {
                if (["ArrowLeft", "ArrowRight", "Home", "End"].indexOf(e.key) < 0) return;
                var current = tabs.indexOf(document.activeElement);
                if (current < 0) return;
                e.preventDefault();
                var next = current;
                if (e.key === "Home") next = 0;
                else if (e.key === "End") next = tabs.length - 1;
                else if (e.key === "ArrowRight") next = (current + 1) % tabs.length;
                else next = (current - 1 + tabs.length) % tabs.length;
                tabs[next].focus();
                tabs[next].click();
            });
        }

        boxes().forEach(function (box) { on(box, "change", sync); });
        apply();
        sync();
    }

    /** Hierarchical clinical picker: the dropdown adds a chip; the hidden checkbox is what the form posts. */
    function bindClinicalPicker(group) {
        if (!group || !group.hasAttribute("data-clinical-picker") || group.dataset.pickerBound === "1") return;
        group.dataset.pickerBound = "1";
        if (group.hasAttribute("data-picker-browse")) {
            bindBrowsePicker(group);
            return;
        }
        var select = group.querySelector("[data-picker-select]");
        var canvas = group.querySelector("[data-picker-canvas]");
        var empty = group.querySelector("[data-picker-empty]");
        if (!select || !canvas) return;

        function boxes() { return $$('input[type="checkbox"]', group); }

        function chip(name, category, box) {
            var el = document.createElement("span");
            el.className = "clinical-chip" + (box.hasAttribute("data-dc-none") ? " is-none" : "");
            var label = document.createElement("span");
            label.className = "clinical-chip__name";
            label.textContent = name;
            el.appendChild(label);
            if (category) {
                var cat = document.createElement("span");
                cat.className = "clinical-chip__cat";
                cat.textContent = category;
                el.appendChild(cat);
            }
            var remove = document.createElement("button");
            remove.type = "button";
            remove.className = "clinical-chip__remove";
            remove.setAttribute("aria-label", "Remove " + name);
            remove.textContent = "\u2715";
            on(remove, "click", function () {
                box.checked = false;
                box.dispatchEvent(new Event("change", { bubbles: true }));
            });
            el.appendChild(remove);
            return el;
        }

        function sync() {
            canvas.textContent = "";
            var none = boxes().filter(function (b) { return b.hasAttribute("data-dc-none"); })[0];
            if (none && none.checked) canvas.appendChild(chip("None", "", none));
            boxes().forEach(function (box) {
                if (!box.checked || box.hasAttribute("data-dc-none")) return;
                var opt = null;
                Array.prototype.forEach.call(select.options, function (candidate) {
                    if (candidate.value === box.value) opt = candidate;
                });
                canvas.appendChild(chip(box.value, opt ? (opt.getAttribute("data-category") || "") : "", box));
            });
            Array.prototype.forEach.call(select.options, function (opt) {
                if (!opt.value || opt.value === "None") { opt.disabled = false; return; }
                var box = boxes().filter(function (b) { return b.value === opt.value; })[0];
                opt.disabled = !!(box && box.checked);
            });
            if (empty) empty.hidden = canvas.childElementCount > 0;
            select.value = "";
        }

        on(select, "change", function () {
            var value = select.value;
            if (!value) return;
            var box = boxes().filter(function (b) { return b.value === value; })[0];
            if (!box || box.checked) { select.value = ""; return; }
            box.checked = true;
            box.dispatchEvent(new Event("change", { bubbles: true }));
        });

        boxes().forEach(function (box) { on(box, "change", sync); });
        sync();
    }

    function decorateLiveVal(form) {
        if (form.dataset.dcLivevalReady === "1") return;
        var action = (form.getAttribute("action") || "").toLowerCase();
        var known = form.hasAttribute("data-dc-liveval") ||
            /savepatient/.test(action) ||
            /updateprofile/.test(action) ||
            /updatepassword/.test(action);
        if (!known) return;

        form.dataset.dcLivevalReady = "1";
        form.setAttribute("novalidate", "novalidate");
        form.setAttribute("data-dc-liveval", "");

        if (/savepatient/.test(action)) {
            markField(form.querySelector('[name="name"]'), "letters", "First name is required.");
            markField(form.querySelector('[name="surname"]'), "letters", "Surname is required.");
            markField(form.querySelector('[name="saIdNumber"]'), "sa-id");
            markField(form.querySelector('[name="dateOfBirth"]'), "date-past", "Date of birth is required.");
            markField(form.querySelector('[name="cellphone"]'), "phone", "A cellphone number is required.");
            markField(form.querySelector('[name="email"]'), "email",
                "A valid e-mail address is required - it becomes the patient's username.");

            $$("[data-dc-check-group]", form).forEach(function (group) {
                bindCheckGroup(group);
                bindClinicalPicker(group);
            });

            var idField = form.querySelector('[name="saIdNumber"]');
            var dobField = form.querySelector('[name="dateOfBirth"]');
            function fillDobFromId() {
                if (!idField || !dobField) return;
                var iso = dobFromSaId(idField.value);
                if (iso) {
                    dobField.value = iso;
                    runLiveField(dobField);
                }
            }
            on(idField, "input", fillDobFromId);
            on(idField, "blur", fillDobFromId);
        }

        if (/updateprofile/.test(action)) {
            markField(form.querySelector('[name="name"]'), "required", "Display name is required.");
            markField(form.querySelector('[name="email"]'), "email", "A valid e-mail address is required.");
            markField(form.querySelector('[name="phone"]'), "phone-optional");
        }

        if (/updatepassword/.test(action)) {
            markField(form.querySelector('[name="currentPassword"]'), "required", "Current password is required.");
            markField(form.querySelector('[name="newPassword"]'), "password", "New password is required.");
            markField(form.querySelector('[name="confirmPassword"]'), "password-confirm", null, {
                "data-dc-match": "#pwNew"
            });
        }

        $$("[data-dc-validate]", form).forEach(function (field) {
            if (!field) return;
            on(field, "blur", function () { runLiveField(field); });
            on(field, "input", function () {
                if (field.classList.contains("invalid") || field.getAttribute("data-dc-validate") === "password-confirm")
                    runLiveField(field);
            });
            on(field, "change", function () {
                if (field.classList.contains("invalid") || field.tagName === "SELECT" || field.type === "date")
                    runLiveField(field);
            });
        });

        if (/updatepassword/.test(action)) {
            var pwNew = form.querySelector('[name="newPassword"]');
            var pwConfirm = form.querySelector('[name="confirmPassword"]');
            on(pwNew, "input", function () {
                if (pwConfirm && (pwConfirm.value || pwConfirm.classList.contains("invalid")))
                    runLiveField(pwConfirm);
            });
        }
    }

    function showErrors(form, errors) {
        var keys = Object.keys(errors);
        if (!keys.length) return;

        keys.forEach(function (key) {
            var groupWrap = form.querySelector('[data-dc-check-group="' + key + '"]');
            if (groupWrap) {
                groupWrap.classList.add("has-error");
                var groupSlot = $("[data-dc-group-msg]", groupWrap) || $(".val-msg", groupWrap);
                if (groupSlot) showValMsg(groupSlot, "error", errors[key]);
                return;
            }

            var field = form.querySelector('[name="' + key + '"]');
            if (!field) return;
            var group = field.closest(".form-group") || field.parentNode;
            group.classList.add("has-error");
            field.classList.add("invalid");
            field.classList.remove("valid");

            var slot = ensureMsgSlot(field);
            if (slot) {
                showValMsg(slot, "error", errors[key]);
                return;
            }

            var msg = el("span", "dc-field-error");
            msg.textContent = errors[key];
            group.appendChild(msg);
        });

        var first = form.querySelector(".invalid, .has-error [name], .has-error");
        if (first && first.focus) first.focus({ preventScroll: false });
    }

    function escapeHtml(s) {
        return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
            return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
        });
    }
    DC.escapeHtml = escapeHtml;

    /* ── declarative wiring ─────────────────────────────── */

    /**
     * innerHTML never executes <script> tags, so any partial that ships its
     * own behaviour would silently do nothing. Re-create each script node so
     * a partial can be self-contained.
     */
    function runScripts(root) {
        $$("script", root).forEach(function (old) {
            if (old.dataset.dcRan === "1") return;
            var fresh = document.createElement("script");
            Array.prototype.forEach.call(old.attributes, function (a) {
                fresh.setAttribute(a.name, a.value);
            });
            fresh.dataset.dcRan = "1";
            fresh.textContent = old.textContent;
            old.parentNode.replaceChild(fresh, old);
        });
    }

    function hydrate(root) {
        root = root || document;
        if (root !== document) runScripts(root);

        // Segmented tab groups: mark the active button and load its view.
        $$("[data-dc-tabs]", root).forEach(function (group) {
            if (group.dataset.dcTabsReady === "1") return;
            group.dataset.dcTabsReady = "1";
        });

        // Live filters over a table/list.
        $$("[data-dc-filter]", root).forEach(function (input) {
            if (input.dataset.dcFilterReady === "1") return;
            input.dataset.dcFilterReady = "1";
            var run = debounce(function () { runFilter(input); }, 120);
            on(input, "input", run);
            on(input, "keydown", function (e) {
                if (e.key !== "Enter") return;
                e.preventDefault();
                openFilterMatch(input);
            });
        });

        // Sort controls (e.g. Name A–Z / Z–A on the patients list).
        $$("[data-dc-sort]", root).forEach(function (select) {
            if (select.dataset.dcSortReady === "1") return;
            select.dataset.dcSortReady = "1";
            on(select, "change", function () { runSort(select); });
            runSort(select);
        });

        $$("form[data-dc-ajax]", root).forEach(decorateLiveVal);

        initPagedScope(root);
        initLabHub(root);
        bindResultsFilters(root);
        prefillResultsSearch(root);
        bindAppointmentWhen(root);
        bindReleaseGuards(root);

        // Auto-run any inline init scripts shipped with a partial.
        $$("[data-dc-autofocus]", root).forEach(function (n) { n.focus({ preventScroll: true }); });
    }
    DC.hydrate = hydrate;

    function openFilterMatch(input) {
        runFilter(input);
        var scope = $(input.getAttribute("data-dc-filter"));
        if (!scope) return;
        var matches = $$("[data-dc-filter-row]", scope).filter(function (row) {
            return row.getAttribute("data-dc-hit") !== "0" &&
                (row.getAttribute("data-dc-row-href") || row.getAttribute("data-dc-row-drawer"));
        });
        if (matches.length !== 1) {
            var locked = $$("[data-dc-filter-row]", scope).filter(function (row) {
                return row.getAttribute("data-dc-hit") !== "0" && row.hasAttribute("data-dc-locked-row");
            });
            if (matches.length === 0 && locked.length === 1) {
                DC.toast(locked[0].getAttribute("data-dc-locked-row"), "error");
            }
            return;
        }
        var row = matches[0];
        var href = row.getAttribute("data-dc-row-href");
        if (href) {
            window.location.href = href;
            return;
        }
        DC.drawer.open(row.getAttribute("data-dc-row-drawer"), {
            title: row.getAttribute("data-dc-title") || "Details",
            eyebrow: row.getAttribute("data-dc-eyebrow")
        });
    }

    function runFilter(input) {
        var scope = $(input.getAttribute("data-dc-filter"));
        if (!scope) return;
        var q = input.value.trim().toLowerCase();
        var rows = $$("[data-dc-filter-row]", scope);
        var shown = 0;

        rows.forEach(function (row) {
            var hay = (row.getAttribute("data-dc-filter-text") || row.textContent).toLowerCase();
            var match = (!q || hay.indexOf(q) !== -1) && rowMatchesLabFilters(row);
            row.setAttribute("data-dc-hit", match ? "1" : "0");
            row.hidden = !match;
            if (!match) {
                row.classList.remove("is-open");
                row.setAttribute("aria-expanded", "false");
            }
            syncExpandPanel(row);
            if (match) shown++;
        });

        var counter = input.getAttribute("data-dc-filter-count");
        if (counter) $$(counter).forEach(function (n) { n.textContent = shown; });

        var empty = $("[data-dc-filter-empty]", scope);
        if (empty) empty.hidden = shown !== 0;

        if (scope.getAttribute("data-dc-page-size")) {
            if (scope.getAttribute("data-dc-filter-q") !== q) {
                scope.dataset.dcPage = "1";
                scope.setAttribute("data-dc-filter-q", q);
            }
            applyPager(scope);
        }
    }

    function rowMatchesLabFilters(row) {
        var bar = document.querySelector("[data-lab-filters]");
        if (!bar || !row.hasAttribute("data-lab-date")) return true;
        var cat = (bar.querySelector("[data-lab-category]") || {}).value || "";
        var status = (bar.querySelector("[data-lab-status]") || {}).value || "";
        var from = (bar.querySelector("[data-lab-from]") || {}).value || "";
        var to = (bar.querySelector("[data-lab-to]") || {}).value || "";
        if (cat) {
            var cats = (row.getAttribute("data-lab-category") || "").split("|");
            if (cats.indexOf(cat) === -1) return false;
        }
        if (status === "pending" && row.getAttribute("data-lab-pending") !== "1") return false;
        if (status === "reviewed" && row.getAttribute("data-lab-reviewed") !== "1") return false;
        if (status === "flagged" && row.getAttribute("data-lab-flagged") !== "1") return false;
        if (status === "critical" && row.getAttribute("data-lab-critical") !== "1") return false;
        var date = row.getAttribute("data-lab-date") || "";
        if (from && date < from) return false;
        if (to && date > to) return false;
        return true;
    }

    function bindResultsFilters(root) {
        var bar = (root.querySelector ? root : document).querySelector("[data-lab-filters]");
        if (!bar || bar.dataset.labFiltersBound === "1") return;
        if (root !== document && root.contains && !root.contains(bar)) return;
        bar.dataset.labFiltersBound = "1";
        var search = document.getElementById("resultsSearch");
        function rerun() {
            if (!search) return;
            var scope = $(search.getAttribute("data-dc-filter"));
            if (scope) scope.dataset.dcPage = "1";
            runFilter(search);
        }
        $$("select, input", bar).forEach(function (el) {
            on(el, "change", rerun);
            on(el, "input", rerun);
        });
    }

    function initLabHub(root) {
        $$("[data-lab-hub]", root).forEach(function (hub) {
            if (hub.dataset.labHubBound === "1") return;
            hub.dataset.labHubBound = "1";
            var rows = $$("[data-hub-row]", hub);
            var empty = hub.querySelector("[data-hub-empty]");
            var count = hub.querySelector("[data-hub-count]");
            function valueOf(sel) { return (hub.querySelector(sel) || {}).value || ""; }
            function apply() {
                var q = valueOf("[data-hub-q]").trim().toLowerCase();
                var cat = valueOf("[data-hub-category]");
                var status = valueOf("[data-hub-status]");
                var from = valueOf("[data-hub-from]");
                var to = valueOf("[data-hub-to]");
                var shown = 0;
                rows.forEach(function (row) {
                    var text = (row.getAttribute("data-hub-text") || "").toLowerCase();
                    var rowStatus = row.getAttribute("data-hub-status") || "";
                    var flagged = rowStatus === "out-of-range" || rowStatus === "critical";
                    var ok = (!q || text.indexOf(q) !== -1) &&
                        (!cat || row.getAttribute("data-hub-category") === cat) &&
                        (!status || rowStatus === status || (status === "flagged" && flagged)) &&
                        (!from || (row.getAttribute("data-hub-date") || "") >= from) &&
                        (!to || (row.getAttribute("data-hub-date") || "") <= to);
                    row.hidden = !ok;
                    if (ok) shown++;
                });
                if (count) count.textContent = String(shown);
                if (empty) empty.hidden = shown !== 0;
                $$("[data-hub-pane]", hub).forEach(function (pane) {
                    var paneRows = $$("[data-hub-row]", pane);
                    var visible = paneRows.some(function (row) { return !row.hidden; });
                    var paneEmpty = pane.querySelector("[data-hub-pane-empty]");
                    if (paneEmpty) paneEmpty.hidden = paneRows.length === 0 || visible;
                });
            }
            $$("input, select", hub).forEach(function (el) {
                if (el.closest("[data-hub-row]")) return;
                on(el, "input", apply);
                on(el, "change", apply);
            });
            var reset = hub.querySelector("[data-hub-reset]");
            if (reset) on(reset, "click", function () {
                $$("input, select", hub).forEach(function (el) {
                    if (el.closest("[data-hub-row]")) return;
                    if (el.tagName === "SELECT") el.selectedIndex = 0;
                    else el.value = "";
                });
                apply();
            });
            apply();
        });
    }

    function prefillResultsSearch(root) {
        if (root !== document) return;
        var input = document.getElementById("resultsSearch");
        if (!input || input.dataset.prefilled === "1") return;
        var q = new URLSearchParams(window.location.search).get("q");
        if (!q) return;
        input.dataset.prefilled = "1";
        input.value = q;
        runFilter(input);
    }

    function openLinkedResult() {
        var params = new URLSearchParams(window.location.search);
        var id = params.get("id");
        if (!id) {
            var parts = window.location.pathname.split("/").filter(Boolean);
            var last = parts[parts.length - 1] || "";
            if (/^\d+$/.test(last)) id = last;
        }
        if (!id) return;
        var row = document.querySelector('[data-dc-expand-toggle][data-request-id="' + id + '"]');
        if (!row) return;
        var scope = row.closest("[data-dc-page-size]");
        if (scope) {
            var hits = $$("[data-dc-filter-row]", scope).filter(function (hit) {
                return hit.getAttribute("data-dc-hit") !== "0";
            });
            var index = hits.indexOf(row);
            var size = parseInt(scope.getAttribute("data-dc-page-size") || "5", 10);
            if (index >= 0 && size > 0) {
                scope.dataset.dcPage = String(Math.floor(index / size) + 1);
                applyPager(scope);
            }
        }
        row.hidden = false;
        row.classList.add("is-open");
        row.setAttribute("aria-expanded", "true");
        syncExpandPanel(row);
        var item = params.get("item");
        var panel = row.nextElementSibling;
        var target = item && panel ? panel.querySelector('[data-item-id="' + item + '"]') : row;
        if (target) {
            target.classList.add("is-linked");
            target.scrollIntoView({ block: "center" });
        }
    }

    function syncExpandPanel(row) {
        var panel = row.nextElementSibling;
        if (!panel || !panel.classList.contains("dc-expand-panel")) return;
        var open = row.getAttribute("aria-expanded") === "true";
        panel.hidden = row.hidden || !open;
    }

    function runSort(select) {
        var scope = $(select.getAttribute("data-dc-sort"));
        if (!scope) return;

        var key = select.getAttribute("data-dc-sort-key") || "name";
        var dir = (select.value || "asc").toLowerCase() === "desc" ? -1 : 1;
        var attr = key === "name" ? "data-dc-sort-name" : ("data-dc-sort-" + key);
        var tbody = $("tbody", scope);
        if (!tbody) return;

        var rows = $$("[data-dc-filter-row]", tbody);
        rows.sort(function (a, b) {
            var av = (a.getAttribute(attr) || "").toLowerCase();
            var bv = (b.getAttribute(attr) || "").toLowerCase();
            if (av < bv) return -1 * dir;
            if (av > bv) return 1 * dir;
            return 0;
        });

        var empty = $("[data-dc-filter-empty]", tbody);
        rows.forEach(function (row) { tbody.appendChild(row); });
        if (empty) tbody.appendChild(empty);

        scope.dataset.dcPage = "1";

        var filterInput = $$("[data-dc-filter]").filter(function (el) {
            return $(el.getAttribute("data-dc-filter")) === scope;
        })[0];
        if (filterInput) runFilter(filterInput);
        else if (scope.getAttribute("data-dc-page-size")) applyPager(scope);
    }

    function pagedScopes(root) {
        var list = [];
        if (root && root.getAttribute && root.getAttribute("data-dc-page-size")) list.push(root);
        $$("[data-dc-page-size]", root).forEach(function (n) { list.push(n); });
        return list;
    }

    function initPagedScope(root) {
        pagedScopes(root).forEach(function (scope) {
            var input = $$("[data-dc-filter]").filter(function (el) {
                return $(el.getAttribute("data-dc-filter")) === scope;
            })[0];
            if (input) runFilter(input);
            else applyPager(scope);
        });
    }

    function applyPager(scope) {
        var size = parseInt(scope.getAttribute("data-dc-page-size") || "0", 10);
        if (!size) return;

        var hits = $$("[data-dc-filter-row]", scope).filter(function (row) {
            return row.getAttribute("data-dc-hit") !== "0";
        });
        var total = hits.length;
        var pages = Math.max(1, Math.ceil((total || 1) / size));
        if (total === 0) pages = 1;
        var page = parseInt(scope.dataset.dcPage || "1", 10);
        if (page > pages) page = pages;
        if (page < 1) page = 1;
        scope.dataset.dcPage = String(page);

        var start = (page - 1) * size;
        hits.forEach(function (row, i) {
            row.hidden = i < start || i >= start + size;
            if (row.hidden) {
                row.classList.remove("is-open");
                row.setAttribute("aria-expanded", "false");
            }
            syncExpandPanel(row);
        });

        // Keep expand panels for non-hit / off-page rows closed and hidden.
        $$("[data-dc-filter-row]", scope).forEach(function (row) {
            if (hits.indexOf(row) === -1) syncExpandPanel(row);
        });

        renderPager(scope, page, Math.max(1, Math.ceil(total / size) || 1), total, size);
    }

    function pageWindow(page, pages) {
        var set = {};
        [1, pages, page - 1, page, page + 1].forEach(function (n) {
            if (n >= 1 && n <= pages) set[n] = true;
        });
        return Object.keys(set).map(Number).sort(function (a, b) { return a - b; });
    }

    function renderPager(scope, page, pages, total, size) {
        var bar = $("[data-dc-pager]", scope);
        if (!bar) return;
        if (total === 0) {
            bar.hidden = true;
            bar.innerHTML = "";
            return;
        }
        bar.hidden = false;
        var from = (page - 1) * size + 1;
        var to = Math.min(page * size, total);
        var nums = pageWindow(page, pages);
        var buttons = '<button type="button" class="dc-pager__btn" data-dc-page="prev"' +
            (page <= 1 ? " disabled" : "") + ">Previous</button>";
        var last = 0;
        nums.forEach(function (n) {
            if (last && n > last + 1) buttons += '<span class="dc-pager__gap">…</span>';
            buttons += '<button type="button" class="dc-pager__btn' + (n === page ? " is-active" : "") +
                '" data-dc-page="' + n + '">' + n + "</button>";
            last = n;
        });
        buttons += '<button type="button" class="dc-pager__btn" data-dc-page="next"' +
            (page >= pages ? " disabled" : "") + ">Next</button>";
        bar.innerHTML =
            '<div class="dc-pager__nav">' + buttons + "</div>" +
            '<span class="dc-pager__meta">Showing ' + from + " to " + to + " of " + total + " patients</span>";
    }

    function debounce(fn, wait) {
        var t;
        return function () {
            var args = arguments, ctx = this;
            clearTimeout(t);
            t = setTimeout(function () { fn.apply(ctx, args); }, wait);
        };
    }
    DC.debounce = debounce;

    function bindAppointmentWhen(root) {
        $$("[data-appt-when]", root).forEach(function (box) {
            var form = box.closest("form");
            if (!form || form.dataset.apptReady === "1") return;
            form.dataset.apptReady = "1";
            var sync = function () {
                var slot = form.querySelector("[data-appt-when]");
                if (!slot) return;
                var input = slot.querySelector("[name='appointmentAt']");
                var always = slot.getAttribute("data-appt-when") === "always";
                var picked = form.querySelector("input[name='releaseMode']:checked");
                var on = always || (picked && picked.value === "appointment");
                slot.hidden = !on;
                if (!input) return;
                input.required = on;
                if (!on) input.value = input.getAttribute("data-appt-default") || "";
            };
            on(form, "change", function (ev) {
                if (ev.target && ev.target.name === "releaseMode") sync();
            });
            sync();
        });
    }

    function selectionState(form) {
        var modeEl = form.querySelector("input[name='releaseMode']:checked");
        var mode = modeEl ? modeEl.value : "results";
        var selected = $$("input[name='requestItemIds']:checked", form);
        var abnormal = 0;
        selected.forEach(function (box) {
            if (box.getAttribute("data-abnormal") === "1") abnormal += 1;
        });
        return {
            mode: mode,
            count: selected.length,
            abnormal: abnormal,
            normal: selected.length - abnormal
        };
    }

    function setConsultFlag(form, on) {
        var flag = form.querySelector("[data-consult-flag]");
        if (!flag) return;
        flag.value = on ? "true" : "false";
    }

    function abnormalEmailMessage(state) {
        var subject;
        if (state.abnormal === state.count) {
            subject = state.abnormal === 1
                ? "The selected result is outside the reference range."
                : "All " + state.abnormal + " selected results are outside the reference range.";
        } else {
            subject = state.abnormal === 1
                ? "The selection includes a result outside the reference range."
                : "The selection includes " + state.abnormal + " results outside the reference range.";
        }
        return subject + " Those numbers will be e-mailed to the patient. Confirm that you discussed them directly before sending.";
    }

    function bindReleaseGuards(root) {
        $$("form[action*='ReleaseResults']", root).forEach(function (form) {
            if (form.dataset.releaseReady === "1") return;
            form.dataset.releaseReady = "1";
            var sync = function () {
                var state = selectionState(form);
                var email = form.querySelector("input[name='releaseMode'][value='results']");
                var button = form.querySelector("[data-release-submit]");
                var label = form.querySelector("[data-release-label]");
                if (email) email.disabled = false;
                if (button) button.disabled = state.count === 0;
                if (label) label.textContent = state.mode === "appointment" ? "Book appointment" : "Send e-mail";
            };
            on(form, "change", sync);
            on(form, "submit", function (ev) {
                if (form.dataset.abnormalEmailConfirmed === "1") {
                    form.dataset.abnormalEmailConfirmed = "";
                    return;
                }
                var state = selectionState(form);
                var emailingAbnormal = state.mode === "results" && state.abnormal > 0;
                if (!emailingAbnormal) {
                    setConsultFlag(form, false);
                    return;
                }
                if (!form.checkValidity()) return;
                ev.preventDefault();
                ev.stopPropagation();
                DC.confirm({
                    title: "Send out-of-range results?",
                    message: abnormalEmailMessage(state),
                    confirmText: "Send e-mail",
                    cancelText: "Go back",
                    acknowledge: {
                        label: "Doctor confirmed direct discussion with patient.",
                        help: "Required before out-of-range results can be e-mailed."
                    }
                }).then(function (yes) {
                    if (!yes) return;
                    setConsultFlag(form, true);
                    form.dataset.abnormalEmailConfirmed = "1";
                    if (typeof form.requestSubmit === "function") form.requestSubmit();
                });
            });
            sync();
        });
    }

    /* ── global delegated events ────────────────────────── */
    on(document, "click", function (e) {
        var closer = e.target.closest("[data-dc-close]");
        if (closer) { e.preventDefault(); closeTop(); return; }

        var calDay = e.target.closest("[data-cal-day]");
        if (calDay) {
            var cal = calDay.closest("[data-dash-cal]");
            if (!cal) return;
            var n = calDay.getAttribute("data-cal-day");
            $$("[data-cal-day]", cal).forEach(function (b) {
                var onDay = b === calDay;
                b.classList.toggle("is-picked", onDay);
                b.setAttribute("aria-pressed", onDay ? "true" : "false");
            });
            var latest = cal.querySelector("[data-cal-latest]");
            var dayList = cal.querySelector("[data-cal-daylist]");
            if (latest) latest.hidden = true;
            if (dayList) dayList.hidden = false;
            $$("[data-cal-item]", cal).forEach(function (item) {
                item.hidden = item.getAttribute("data-cal-item") !== n;
            });
            var caption = cal.querySelector("[data-cal-caption]");
            if (caption) caption.textContent = calDay.getAttribute("data-cal-label") || "";
            return;
        }

        // Results table: expand / collapse a request row.
        var expandRow = e.target.closest("[data-dc-expand-toggle]");
        if (expandRow && !e.target.closest("a,button,input,select,textarea,label")) {
            e.preventDefault();
            var panel = expandRow.nextElementSibling;
            if (!panel || !panel.classList.contains("dc-expand-panel")) return;
            var open = expandRow.getAttribute("aria-expanded") === "true";
            var table = expandRow.closest("[data-dc-expand-table]");

            // Accordion behaviour - only one request open at a time.
            if (table) {
                $$("[data-dc-expand-toggle]", table).forEach(function (row) {
                    if (row === expandRow) return;
                    row.classList.remove("is-open");
                    row.setAttribute("aria-expanded", "false");
                    var other = row.nextElementSibling;
                    if (other && other.classList.contains("dc-expand-panel")) other.hidden = true;
                });
            }

            expandRow.classList.toggle("is-open", !open);
            expandRow.setAttribute("aria-expanded", open ? "false" : "true");
            panel.hidden = open;
            if (!open) DC.acknowledge($$("[data-notif-id]", panel));
            return;
        }

        // Results sheet filter (scoped to one expanded request).
        var rpFilter = e.target.closest("[data-rp-filter]");
        if (rpFilter) {
            var scope = rpFilter.closest("[data-rp-scope]");
            if (scope) {
                var group = rpFilter.closest(".dc-segmented");
                if (group) {
                    Array.prototype.forEach.call(group.children, function (b) {
                        b.classList.toggle("is-active", b === rpFilter);
                    });
                }
                var body = scope.querySelector("[data-rp-body]");
                var abnormalOnly = rpFilter.getAttribute("data-rp-filter") === "abnormal";
                if (body) {
                    Array.prototype.forEach.call(body.querySelectorAll("tr[data-abnormal]"), function (row) {
                        row.hidden = abnormalOnly && row.getAttribute("data-abnormal") !== "true";
                    });
                }
            }
            return;
        }

        var tab = e.target.closest("[data-dc-tabs] [data-dc-load]");
        if (tab) {
            $$("[data-dc-load]", tab.closest("[data-dc-tabs]")).forEach(function (b) {
                b.classList.toggle("is-active", b === tab);
                b.setAttribute("aria-selected", b === tab ? "true" : "false");
            });
        }

        var loader = e.target.closest("[data-dc-load]");
        if (loader) {
            e.preventDefault();
            // A tab group can name the shared target once instead of on every button.
            var group = loader.closest("[data-dc-tabs]");
            var target = loader.getAttribute("data-dc-target") ||
                (group && group.getAttribute("data-dc-target"));
            if (target) DC.load(loader.getAttribute("data-dc-load"), target);
            return;
        }

        var fileBtn = e.target.closest("[data-dc-download]");
        if (fileBtn) {
            e.preventDefault();
            DC.file(fileBtn.getAttribute("data-dc-download"), fileBtn.getAttribute("data-dc-filename"));
            return;
        }

        var modalBtn = e.target.closest("[data-dc-modal]");
        if (modalBtn) {
            e.preventDefault();
            DC.modal.open(modalBtn.getAttribute("data-dc-modal"), {
                title: modalBtn.getAttribute("data-dc-title") || "Details",
                eyebrow: modalBtn.getAttribute("data-dc-eyebrow"),
                size: modalBtn.getAttribute("data-dc-size")
            });
            return;
        }

        var drawerBtn = e.target.closest("[data-dc-drawer]");
        if (drawerBtn) {
            e.preventDefault();
            DC.drawer.open(drawerBtn.getAttribute("data-dc-drawer"), {
                title: drawerBtn.getAttribute("data-dc-title") || "Details",
                eyebrow: drawerBtn.getAttribute("data-dc-eyebrow")
            });
            return;
        }

        // Row-level "open" targets: whole row is clickable but inner controls win.
        var navRow = e.target.closest("[data-dc-row-href]");
        if (navRow && !e.target.closest("a,button,input,select,textarea,label")) {
            window.location.href = navRow.getAttribute("data-dc-row-href");
            return;
        }

        var row = e.target.closest("[data-dc-row-drawer]");
        if (row && !e.target.closest("a,button,input,select,textarea,label")) {
            DC.drawer.open(row.getAttribute("data-dc-row-drawer"), {
                title: row.getAttribute("data-dc-title") || "Details",
                eyebrow: row.getAttribute("data-dc-eyebrow")
            });
            return;
        }

        var confirmEl = e.target.closest("[data-dc-confirm]");
        if (confirmEl && confirmEl.dataset.dcConfirmed !== "1") {
            e.preventDefault();
            e.stopPropagation();
            DC.confirm({
                title: confirmEl.getAttribute("data-dc-confirm-title") || "Please confirm",
                message: confirmEl.getAttribute("data-dc-confirm"),
                confirmText: confirmEl.getAttribute("data-dc-confirm-ok") || "Continue",
                danger: confirmEl.hasAttribute("data-dc-danger")
            }).then(function (yes) {
                if (!yes) return;
                confirmEl.dataset.dcConfirmed = "1";
                confirmEl.click();
                delete confirmEl.dataset.dcConfirmed;
            });
            return;
        }

        var resetBtn = e.target.closest("[data-dc-filter-reset]");
        if (resetBtn) {
            e.preventDefault();
            var input = $(resetBtn.getAttribute("data-dc-filter-reset")) ||
                (resetBtn.closest(".dc-toolbar") && resetBtn.closest(".dc-toolbar").querySelector("[data-dc-filter]"));
            if (input) {
                input.value = "";
                runFilter(input);
                input.focus();
            }
            return;
        }

        var pageBtn = e.target.closest("[data-dc-page]");
        if (pageBtn && !pageBtn.disabled) {
            var scope = pageBtn.closest("[data-dc-page-size]");
            if (scope) {
                e.preventDefault();
                var cur = parseInt(scope.dataset.dcPage || "1", 10);
                var which = pageBtn.getAttribute("data-dc-page");
                if (which === "prev") scope.dataset.dcPage = String(cur - 1);
                else if (which === "next") scope.dataset.dcPage = String(cur + 1);
                else scope.dataset.dcPage = which;
                applyPager(scope);
            }
            return;
        }

        var lockedRow = e.target.closest("[data-dc-locked-row]");
        if (lockedRow && !e.target.closest("a,button,input,select,textarea,label")) {
            DC.toast(lockedRow.getAttribute("data-dc-locked-row") || "This file is locked.", "error");
            return;
        }
    });

    on(document, "submit", function (e) {
        var form = e.target;
        if (!form.hasAttribute("data-dc-ajax")) return;
        e.preventDefault();
        submitForm(form);
    });

    function digitLimit(el) {
        if (!el || !el.getAttribute) return null;
        var raw = el.getAttribute("data-dc-digits");
        if (raw == null || raw === "") return null;
        var n = parseInt(raw, 10);
        return isNaN(n) ? null : n;
    }

    // Expandable results rows - Enter / Space toggles like a click.
    on(document, "keydown", function (e) {
        var row = e.target.closest("[data-dc-expand-toggle]");
        if (!row || (e.key !== "Enter" && e.key !== " ")) return;
        e.preventDefault();
        row.click();
    });

    // Strip letters/spaces and cap length while typing (ID = 13, cellphone = 10).
    on(document, "keydown", function (e) {
        var t = e.target;
        var max = digitLimit(t);
        if (max == null) return;
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        var nav = ["Backspace", "Delete", "Tab", "Escape", "Enter",
            "Home", "End", "ArrowLeft", "ArrowRight"];
        if (nav.indexOf(e.key) !== -1) return;
        if (!/^\d$/.test(e.key)) {
            e.preventDefault();
            return;
        }
        var selected = (typeof t.selectionStart === "number" && typeof t.selectionEnd === "number")
            ? (t.selectionEnd - t.selectionStart)
            : 0;
        var digits = String(t.value || "").replace(/\D/g, "");
        if (selected === 0 && digits.length >= max) e.preventDefault();
    });

    on(document, "input", function (e) {
        var t = e.target;
        var max = digitLimit(t);
        if (max == null) return;
        var digits = String(t.value || "").replace(/\D/g, "").slice(0, max);
        if (t.value !== digits) t.value = digits;
    });

    on(document, "paste", function (e) {
        var t = e.target;
        var max = digitLimit(t);
        if (max == null || !e.clipboardData) return;
        e.preventDefault();
        var pasted = (e.clipboardData.getData("text") || "").replace(/\D/g, "").slice(0, max);
        var start = t.selectionStart || 0;
        var end = t.selectionEnd || 0;
        var next = (t.value.slice(0, start) + pasted + t.value.slice(end))
            .replace(/\D/g, "").slice(0, max);
        t.value = next;
    });

    function lettersOnly(el) {
        return el && el.hasAttribute && el.hasAttribute("data-dc-letters");
    }

    on(document, "keydown", function (e) {
        var t = e.target;
        if (!lettersOnly(t)) return;
        if (e.ctrlKey || e.metaKey || e.altKey) return;
        var nav = ["Backspace", "Delete", "Tab", "Escape", "Enter",
            "Home", "End", "ArrowLeft", "ArrowRight"];
        if (nav.indexOf(e.key) !== -1) return;
        if (e.key.length === 1 && !/[A-Za-z '\-]/.test(e.key)) e.preventDefault();
    });

    on(document, "input", function (e) {
        var t = e.target;
        if (!lettersOnly(t)) return;
        var next = String(t.value || "").replace(/[^A-Za-z '\-]/g, "").replace(/ {2,}/g, " ");
        if (t.value !== next) t.value = next;
    });

    // Enter inside a single-line field should not submit multi-step forms early.
    on(document, "keydown", function (e) {
        if (e.key !== "Enter") return;
        var t = e.target;
        if (t.tagName === "INPUT" && t.dataset.dcNoEnterSubmit === "true") e.preventDefault();
    });

    /* ── app shell: sidebar and notifications ───────────── */
    function initShell() {
        var sidebar = $("#doctorSidebar");
        var overlay = $("#sidebarOverlay");

        function closeSidebar() {
            sidebar && sidebar.classList.remove("is-open");
            overlay && overlay.classList.remove("is-visible");
            document.body.classList.remove("dc-nav-open");
        }

        function openSidebar() {
            sidebar && sidebar.classList.add("is-open");
            overlay && overlay.classList.add("is-visible");
            document.body.classList.add("dc-nav-open");
        }

        on($("#sidebarToggle"), "click", function () {
            sidebar && sidebar.classList.contains("is-open") ? closeSidebar() : openSidebar();
        });

        on(overlay, "click", closeSidebar);

        $$(".doctor-nav a").forEach(function (a) {
            on(a, "click", closeSidebar);
        });

        on(window, "resize", debounce(function () {
            if (window.innerWidth > 960) closeSidebar();
        }, 150));

        // Notifications popover. The badge is the unread count.
        var notifBtn = $("#notifBtn"), notifPop = $("#notifPopover");

        function applyNotifFilter() {
            if (!notifPop) return;
            var filter = ($("[data-notif-filter]", notifPop) || {}).value || "all";
            var shown = 0;
            $$("[data-notif-id]", notifPop).forEach(function (card) {
                var isRead = card.classList.contains("is-read");
                var visible = filter === "all" || (filter === "read" ? isRead : !isRead);
                card.hidden = !visible;
                if (visible) shown += 1;
            });
            var empty = $("[data-notif-filter-empty]", notifPop);
            if (empty) empty.hidden = shown !== 0 || !$("[data-notif-id]", notifPop);
        }

        if (notifBtn && notifPop) {
            applyNotifFilter();
            on($("[data-notif-filter]", notifPop), "change", applyNotifFilter);
            on(notifBtn, "click", function (e) {
                e.stopPropagation();
                var open = notifPop.classList.toggle("is-open");
                notifBtn.setAttribute("aria-expanded", open ? "true" : "false");
            });

            on(document, "click", function (e) {
                var card = e.target.closest("[data-notif-id]");
                if (card) {
                    DC.acknowledge([card]);
                    card.classList.add("is-read");
                    applyNotifFilter();
                }
                if (!notifPop.contains(e.target) && e.target !== notifBtn && !notifBtn.contains(e.target)) {
                    notifPop.classList.remove("is-open");
                    notifBtn.setAttribute("aria-expanded", "false");
                }
            });

            var countUrl = notifBtn.getAttribute("data-count-url");
            function refreshNoticeCounts() {
                if (!countUrl || document.hidden || DC.noticePending) return;
                fetch(countUrl, { headers: { "X-Requested-With": "XMLHttpRequest" }, credentials: "same-origin" })
                    .then(function (res) { return res.ok ? res.json() : null; })
                    .then(function (data) {
                        if (!data || DC.noticePending) return;
                        DC.paintNoticeCounts(data.abnormalUnread, data.abnormalUnread);
                    })
                    .catch(function () { });
            }
            if (countUrl) {
                refreshNoticeCounts();
                setInterval(refreshNoticeCounts, 15000);
                document.addEventListener("visibilitychange", refreshNoticeCounts);
            }
        }

        // Account menu.
        var acctBtn = $("#dcAccountBtn"), acctMenu = $("#dcAccountMenu");

        if (acctBtn && acctMenu) {
            on(acctBtn, "click", function (e) {
                e.stopPropagation();
                var open = acctMenu.classList.toggle("is-open");
                acctBtn.setAttribute("aria-expanded", open ? "true" : "false");
            });

            on(document, "click", function (e) {
                if (!acctMenu.contains(e.target) && !acctBtn.contains(e.target)) {
                    acctMenu.classList.remove("is-open");
                    acctBtn.setAttribute("aria-expanded", "false");
                }
            });
        }
    }

    /* ── flash messages rendered server-side ────────────── */
    function initFlash() {
        $$("[data-dc-flash]").forEach(function (n) {
            DC.toast(
                n.getAttribute("data-dc-flash"),
                n.getAttribute("data-dc-flash-tone") || "info"
            );
            n.remove();
        });
    }

    /* ── boot ───────────────────────────────────────────── */
    function boot() {
        initShell();
        initFlash();
        hydrate(document);
        openLinkedResult();
    }

    if (document.readyState === "loading") {
        on(document, "DOMContentLoaded", boot);
    } else {
        boot();
    }
})();