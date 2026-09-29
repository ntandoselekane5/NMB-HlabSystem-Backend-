/* Shared application shell behaviour: sidebar, profile menu, logout modal and
   the confirm/alert dialogs used for form validation across every portal. */
(function () {
    "use strict";

    var root = document.documentElement;
    var narrow = window.matchMedia("(max-width: 991.98px)");
    var STORAGE_KEY = "appSidebarCollapsed";

    function $(id) { return document.getElementById(id); }

    // Bootstrap modals rendered inside the sticky top bar would be trapped in its
    // stacking context (under the backdrop), so they are re-parented to <body>.
    document.querySelectorAll(".app-topnav .modal").forEach(function (m) { document.body.appendChild(m); });

    // ── Sidebar ─────────────────────────────────────────────
    if (localStorage.getItem(STORAGE_KEY) === "true") root.classList.add("app-shell-collapsed");

    function closeDrawer() { root.classList.remove("app-shell-open"); }

    $("appCollapseBtn") && $("appCollapseBtn").addEventListener("click", function () {
        var collapsed = root.classList.toggle("app-shell-collapsed");
        localStorage.setItem(STORAGE_KEY, collapsed ? "true" : "false");
    });

    $("appMenuBtn") && $("appMenuBtn").addEventListener("click", function () {
        root.classList.toggle("app-shell-open");
    });

    $("appBackdrop") && $("appBackdrop").addEventListener("click", closeDrawer);

    $("appSidebar") && $("appSidebar").addEventListener("click", function (e) {
        if (narrow.matches && e.target.closest("a")) closeDrawer();
    });

    narrow.addEventListener && narrow.addEventListener("change", closeDrawer);

    // ── Profile dropdown ────────────────────────────────────
    var profileBtn = $("appProfileBtn"), profileMenu = $("appProfileMenu");

    function closeMenu() {
        if (!profileMenu) return;
        profileMenu.classList.remove("is-open");
        profileBtn.setAttribute("aria-expanded", "false");
    }

    if (profileBtn && profileMenu) {
        profileBtn.addEventListener("click", function (e) {
            e.stopPropagation();
            var open = profileMenu.classList.toggle("is-open");
            profileBtn.setAttribute("aria-expanded", open ? "true" : "false");
        });
        document.addEventListener("click", function (e) {
            if (!profileMenu.contains(e.target)) closeMenu();
        });
    }

    // ── Modals ──────────────────────────────────────────────
    var lastFocus = null;

    function openModal(el) {
        if (!el) return;
        lastFocus = document.activeElement;
        el.classList.add("is-open");
        var focusable = el.querySelector(".app-modal-btn.is-primary, .app-modal-btn");
        focusable && focusable.focus();
    }

    function closeModal(el) {
        if (!el) return;
        el.classList.remove("is-open");
        lastFocus && lastFocus.focus && lastFocus.focus();
    }

    document.addEventListener("click", function (e) {
        var logout = e.target.closest("[data-app-logout]");
        if (logout) {
            e.preventDefault();
            closeMenu();
            closeDrawer();
            openModal($("appLogoutModal"));
            return;
        }
        var closer = e.target.closest("[data-app-modal-close]");
        if (closer) closeModal(closer.closest(".app-modal"));
        if (e.target.classList && e.target.classList.contains("app-modal") && e.target.id === "appLogoutModal")
            closeModal(e.target);
    });

    document.addEventListener("keydown", function (e) {
        if (e.key !== "Escape") return;
        closeMenu();
        closeDrawer();
        closeModal($("appLogoutModal"));
        if ($("appDialog") && $("appDialog").classList.contains("is-open")) $("appDialogCancel").click();
    });

    // ── Dialog API ──────────────────────────────────────────
    var TONES = {
        confirm: { icon: "bi-question-lg", cls: "" },
        success: { icon: "bi-check-lg", cls: "is-success" },
        error: { icon: "bi-x-lg", cls: "is-error" },
        warning: { icon: "bi-exclamation-lg", cls: "is-warning" }
    };

    function dialog(opts) {
        var el = $("appDialog");
        if (!el) return Promise.resolve(window.confirm(opts.text || opts.title));

        var tone = TONES[opts.tone] || TONES.confirm;
        var icon = $("appDialogIcon");
        icon.className = "app-modal-icon " + tone.cls;
        icon.innerHTML = '<i class="bi ' + tone.icon + '"></i>';

        $("appDialogTitle").textContent = opts.title || "Please confirm";
        $("appDialogText").textContent = opts.text || "";
        $("appDialogText").style.display = opts.text ? "" : "none";

        var list = $("appDialogList");
        list.innerHTML = "";
        (opts.items || []).forEach(function (item) {
            var li = document.createElement("li");
            li.textContent = item;
            list.appendChild(li);
        });

        var ok = $("appDialogOk"), cancel = $("appDialogCancel");
        ok.textContent = opts.okText || "OK";
        ok.className = "app-modal-btn " + (opts.danger ? "is-danger" : "is-primary");
        cancel.style.display = opts.cancelText === null ? "none" : "";
        cancel.textContent = opts.cancelText || "Cancel";

        return new Promise(function (resolve) {
            function done(result) {
                ok.onclick = cancel.onclick = el.onclick = null;
                closeModal(el);
                resolve(result);
            }
            ok.onclick = function () { done(true); };
            cancel.onclick = function () { done(false); };
            el.onclick = function (e) { if (e.target === el) done(false); };
            openModal(el);
        });
    }

    window.AppShell = {
        confirm: function (opts) {
            return dialog(Object.assign({ tone: "confirm", okText: "Confirm", cancelText: "Cancel" }, opts));
        },
        alert: function (opts) {
            return dialog(Object.assign({ tone: "error", okText: "OK", cancelText: null }, opts));
        },
        openLogout: function () { openModal($("appLogoutModal")); }
    };

    // One-off notice carried across a redirect (e.g. after a forced password change).
    var notice = document.querySelector("[data-app-notice]");
    if (notice) {
        var tone = notice.getAttribute("data-app-notice-tone") || "success";
        window.AppShell.alert({
            tone: tone,
            title: notice.getAttribute("data-app-notice-title") || (tone === "success" ? "Done" : "Something went wrong"),
            text: notice.getAttribute("data-app-notice")
        });
    }
})();
