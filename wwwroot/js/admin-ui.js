(function () {
    var stack = document.getElementById("adminToastStack");

    window.showAdminToast = function (message) {
        if (!stack || !message) return;
        var toast = document.createElement("div");
        toast.className = "admin-toast";
        toast.setAttribute("role", "status");
        var icon = document.createElement("i");
        icon.className = "bi bi-check-circle-fill";
        icon.setAttribute("aria-hidden", "true");
        var text = document.createElement("span");
        text.textContent = message;
        toast.appendChild(icon);
        toast.appendChild(text);
        stack.appendChild(toast);
        requestAnimationFrame(function () { toast.classList.add("show"); });
        setTimeout(function () {
            toast.classList.remove("show");
            setTimeout(function () { toast.remove(); }, 250);
        }, 2500);
    };

    document.querySelectorAll("[data-admin-toast]").forEach(function (node) {
        var message = node.getAttribute("data-admin-toast") || node.textContent;
        if (message && message.trim()) window.showAdminToast(message.trim());
    });

    document.querySelectorAll("textarea[data-char-count]").forEach(function (area) {
        var max = parseInt(area.getAttribute("maxlength"), 10) || 200;
        var note = document.createElement("div");
        note.className = "admin-char-note";
        area.insertAdjacentElement("afterend", note);
        function paint() {
            note.textContent = area.value.length + " / " + max;
            note.classList.toggle("is-full", area.value.length >= max);
        }
        area.addEventListener("input", paint);
        paint();
    });

    var live = document.getElementById("adminLive");
    if (!live) return;
    var stamp = live.getAttribute("data-stamp");
    var url = live.getAttribute("data-url");
    var reloading = false;

    function modalOpen() {
        return !!document.querySelector(".allergy-overlay.open, .cond-overlay.open, .modal-overlay-users.open, .app-modal.is-open");
    }

    async function check() {
        if (reloading || document.hidden || modalOpen()) return;
        var active = document.activeElement;
        if (active && /^(INPUT|TEXTAREA|SELECT)$/.test(active.tagName)) return;
        try {
            var response = await fetch(url, { headers: { "Accept": "application/json" }, cache: "no-store" });
            if (!response.ok) return;
            var data = await response.json();
            if (data.stamp && data.stamp !== stamp) {
                reloading = true;
                location.reload();
            }
        } catch (e) { /* leave the current page in place if the check fails */ }
    }

    setInterval(check, 8000);
    document.addEventListener("visibilitychange", function () {
        if (!document.hidden) check();
    });
})();
