// ORLrepair booking availability: progressive client-side enhancement.
(function () {
    const dateInput = document.getElementById("BookingDate");
    const slotInput = document.getElementById("RequestedAt");
    const status = document.getElementById("slotStatus");
    if (!dateInput || !slotInput || !status) return;

    const url = slotInput.dataset.availabilityUrl;
    let selected = slotInput.dataset.selected || "";
    let requestId = 0;

    async function refreshSlots() {
        const id = ++requestId;
        slotInput.replaceChildren(new Option("Laadin vabu aegu…", ""));
        slotInput.disabled = true;
        status.textContent = "Kontrollin vabu aegu…";
        if (!dateInput.value) {
            status.textContent = "Vali kõigepealt kuupäev.";
            return;
        }

        try {
            const response = await fetch(url + "?date=" + encodeURIComponent(dateInput.value),
                { headers: { "Accept": "application/json" }, cache: "no-store" });
            const payload = await response.json();
            if (id !== requestId) return;
            if (!response.ok) throw new Error(payload.message || "Kalendrit ei saanud laadida.");

            const slots = payload.availableSlots || [];
            slotInput.replaceChildren(new Option(
                slots.length ? "Vali vaba kellaaeg" : "Vabu aegu pole", ""));
            for (const slot of slots) {
                slotInput.add(new Option(slot.label, slot.value));
            }
            if (slots.length) {
                slotInput.disabled = false;
                if (slots.some(s => s.value === selected)) slotInput.value = selected;
                else slotInput.value = "";
                status.textContent = "Saadaval " + slots.length +
                    " aega. Iga broneering algab 30-minutilise sammuga ja kestab esialgu 1 tunni.";
            } else {
                status.textContent = payload.message ||
                    "Selleks päevaks vabu aegu pole. Vali teine kuupäev.";
            }
        } catch (error) {
            if (id !== requestId) return;
            slotInput.replaceChildren(new Option("Aegu ei saanud laadida", ""));
            slotInput.disabled = true;
            status.textContent = error.message || "Kalender ei ole saadaval.";
        }
    }

    dateInput.addEventListener("change", () => { selected = ""; refreshSlots(); });
    slotInput.addEventListener("change", () => { selected = slotInput.value; });
    refreshSlots();
})();
