(() => {
    "use strict";
    const clean = value => value.toUpperCase().replaceAll("İ", "I").replace(/[^A-Z0-9]/g, "");
    const plate = value => {
        const text = clean(value);
        const parts = /^(\d{1,2})([A-Z]{0,3})(\d{0,5})$/.exec(text);
        return parts ? parts.slice(1).filter(Boolean).join(" ") : text;
    };
    const phone = value => {
        const digits = value.replace(/\D/g, "").replace(/^0(?=5)/, "").slice(0, 10);
        return [digits.slice(0, 3), digits.slice(3, 6), digits.slice(6, 8), digits.slice(8)].filter(Boolean).join(" ");
    };
    function bindFormat(input, format) {
        input.addEventListener("input", () => {
            const value = input.value;
            const caret = input.selectionStart ?? value.length;
            const before = value.slice(0, caret).replace(/\s/g, "").length;
            input.value = format(value);
            let pos = 0, count = 0;
            while (pos < input.value.length && count < before) {
                if (input.value[pos] !== " ") count++;
                pos++;
            }
            input.setSelectionRange(pos, pos);
        });
    }
    document.querySelectorAll("[data-plate]").forEach(input => bindFormat(input, plate));
    document.querySelectorAll("[data-phone]").forEach(input => bindFormat(input, phone));
    const random = n => Math.floor(Math.random() * n);
    document.querySelectorAll("[data-generate-plate]").forEach(button => {
        button.addEventListener("click", () => {
            const letters = "ABCDEFGHIJKLMNOPRSTUVYZ";
            const input = document.getElementById(button.dataset.generatePlate);
            const code = String(1 + random(81)).padStart(2, "0");
            input.value = plate(code + letters[random(letters.length)] + letters[random(letters.length)] + (100 + random(900)));
            input.focus();
        });
    });
    document.querySelectorAll("[data-generate-phone]").forEach(button => {
        button.addEventListener("click", () => {
            const input = document.getElementById(button.dataset.generatePhone);
            input.value = phone("555" + String(random(10000000)).padStart(7, "0"));
            input.focus();
        });
    });

    const checkout = document.getElementById("checkout");
    if (checkout && typeof checkout.showModal === "function") {
        checkout.close();
        checkout.showModal();
    }
    document.querySelectorAll("[data-plate-list]").forEach(list => {
        const search = list.querySelector("[data-list-search]");
        const empty = list.querySelector("[data-list-empty]");
        const entries = Array.from(list.querySelectorAll("tr[data-reg]"));
        search.addEventListener("input", () => {
            const query = clean(search.value);
            for (const row of entries) {
                row.hidden = !row.dataset.reg.includes(query);
            }
            empty.hidden = entries.some(row => !row.hidden);
        });
    });

    const vehicles = document.getElementById("vehicles");
    if (!vehicles) return;
    const rows = Array.from(vehicles.querySelectorAll("tr[data-reg]"));
    const formatter = new Intl.NumberFormat("tr-TR");
    const money = value => formatter.format(value) + " TL";
    const gross = document.getElementById("gross");
    const clock = Number(vehicles.dataset.clock);
    const start = performance.now();
    function updateFees() {
        const now = clock + performance.now() - start;
        let pending = 0;
        for (const row of rows) {
            const hours = Math.max(1, Math.ceil((now - Number(row.dataset.start)) / 3600000));
            const fee = hours * Number(row.dataset.rate);
            const cell = row.querySelector("[data-fee]");
            if (cell.textContent !== money(fee)) cell.textContent = money(fee);
            pending += fee;
        }
        document.getElementById("pending").textContent = money(pending);
        gross.textContent = money(Number(gross.dataset.paid) + pending);
    }
    if (rows.length) setInterval(updateFees, 1000);
})();
