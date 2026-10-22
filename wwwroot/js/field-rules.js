// Keeps typed values in the shape the field expects. Server checks are the real gate.
(function () {
    function kindOf(el) {
        if (!el || el.dataset.kind || el.dataset.fieldRule === "off") return "";
        if (el.hasAttribute("data-dc-letters") || el.hasAttribute("data-dc-digits")) return "";
        var type = (el.type || "").toLowerCase();
        if (type === "hidden" || type === "email" || type === "password" || type === "checkbox" ||
            type === "radio" || type === "file" || type === "date" || type === "number" || type === "search")
            return "";
        var key = ((el.id || "") + " " + (el.getAttribute("name") || "")).toLowerCase();
        if (/(firstname|surname|emergencycontactname|emergencyname|psfirstname|pssurname|medicalaidprovider|specialization|department)/.test(key) &&
            key.indexOf("qualification") < 0)
            return "person";
        if (/(phone|cellphone|contactnumber)/.test(key)) return "phone";
        if (/(idnumber|saidnumber|southafricanid)/.test(key)) return "digits13";
        if (/hpcsa/.test(key)) return "hpcsa";
        if (/employeenumber/.test(key)) return "employee";
        if (/(resultdata|newresultdata)/.test(key)) return "decimal";
        if (/(clinicalnotes|techniciannotes|newtechniciannotes|validationnotes|cancellationreason)/.test(key))
            return "notes";
        return "";
    }

    function paint(el) {
        var kind = kindOf(el);
        if (!kind) return;
        var next = el.value || "";
        if (kind === "person") next = next.replace(/[^\p{L} '\-]/gu, "").replace(/ {2,}/g, " ");
        else if (kind === "phone") next = next.replace(/\D/g, "").slice(0, 10);
        else if (kind === "digits13") next = next.replace(/\D/g, "").slice(0, 13);
        else if (kind === "hpcsa") next = next.replace(/[^A-Za-z0-9]/g, "").slice(0, 10);
        else if (kind === "employee") next = next.replace(/[^A-Za-z0-9\-]/g, "").slice(0, 30);
        else if (kind === "decimal") {
            next = next.replace(/[^\d.,\-]/g, "");
            next = next.replace(/(?!^)-/g, "");
            var sep = next.search(/[.,]/);
            if (sep >= 0) next = next.slice(0, sep + 1) + next.slice(sep + 1).replace(/[.,]/g, "");
        } else if (kind === "notes") {
            if (!el.maxLength || el.maxLength < 0 || el.maxLength > 500) el.maxLength = 500;
            return;
        }
        if (next !== el.value) {
            var pos = el.selectionStart;
            el.value = next;
            if (pos != null && el.setSelectionRange) el.setSelectionRange(Math.min(pos, next.length), Math.min(pos, next.length));
        }
    }

    document.addEventListener("input", function (event) {
        paint(event.target);
    });
})();
