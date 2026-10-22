/* Keep in step with Utilities/StatusPills.cs */
window.nmbPillTone = function (label) {
    var key = String(label || "").trim().toLowerCase();
    var ok = ["active", "released", "completed", "complete", "normal", "verified", "mild", "login", "success", "granted"];
    var muted = ["inactive", "archived", "routine", "muted"];
    var warn = ["submitted", "pending", "urgent", "moderate", "warning", "logout"];
    var danger = ["cancelled", "canceled", "critical", "severe", "high", "h", "abnormal", "stat", "delete", "deleted", "deactivate", "deactivated", "rejected", "danger", "none"];
    var info = ["in progress", "samples received", "low", "l", "chronic", "info", "create", "update", "selected"];
    if (ok.indexOf(key) >= 0) return "ok";
    if (muted.indexOf(key) >= 0) return "muted";
    if (warn.indexOf(key) >= 0) return "warn";
    if (danger.indexOf(key) >= 0) return "danger";
    if (info.indexOf(key) >= 0) return "info";
    return "accent";
};

window.nmbPill = function (safeHtml, rawLabel) {
    return '<span class="nmb-pill nmb-pill--' + window.nmbPillTone(rawLabel) + '">' + safeHtml + '</span>';
};
