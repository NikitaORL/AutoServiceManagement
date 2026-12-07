// ORLrepair appointment calendar: server remains the source of truth for availability.
(function () {
    const dateInput = document.getElementById("BookingDate");
    const serviceInput = document.getElementById("Service");
    const specialistHint = document.getElementById("specialistHint");
    const slotInput = document.getElementById("RequestedAt");
    const status = document.getElementById("slotStatus");
    const grid = document.getElementById("slotGrid");
    const ranges = document.getElementById("busyRanges");
    if (!dateInput || !serviceInput || !slotInput || !status || !grid || !ranges) return;

    const url = slotInput.dataset.availabilityUrl;
    let selected = slotInput.dataset.selected || "";
    let requestId = 0;

    function clearSlots(message) {
        slotInput.replaceChildren(new Option(message, ""));
        slotInput.disabled = true;
        grid.replaceChildren();
        ranges.replaceChildren();
    }

    function selectSlot(value) {
        selected = value;
        slotInput.value = value;
        for (const button of grid.querySelectorAll(".booking-slot")) {
            const active = button.dataset.value === value;
            button.classList.toggle("selected", active);
            button.setAttribute("aria-pressed", active ? "true" : "false");
        }
    }

    function addBusyRanges(periods) {
        ranges.replaceChildren();
        if (!periods.length) return;
        const label = document.createElement("strong");
        label.textContent = "Hõivatud ajavahemikud:";
        ranges.append(label);
        for (const period of periods) {
            const item = document.createElement("span");
            item.className = "busy-range";
            item.textContent = period.end ? period.start + "–" + period.end : period.start + " (lõppaeg määramata)";
            ranges.append(item);
        }
    }

    async function refreshSlots() {
        const id = ++requestId;
        clearSlots("Laadin vabu aegu…");
        status.textContent = "Kontrollin vabu aegu…";
        if (!dateInput.value || !serviceInput.value) {
            status.textContent = "Vali kõigepealt teenus ja kuupäev.";
            return;
        }

        try {
            const response = await fetch(url + "?date=" + encodeURIComponent(dateInput.value) +
                "&service=" + encodeURIComponent(serviceInput.value),
                { headers: { "Accept": "application/json" }, cache: "no-store" });
            const payload = await response.json();
            if (id !== requestId) return;
            if (!response.ok) throw new Error(payload.message || "Kalendrit ei saanud laadida.");

            if (specialistHint)
                specialistHint.innerHTML = '<span class="specialist-dot"></span><span>Teie mehaanik: <strong></strong></span>';
            if (specialistHint)
                specialistHint.querySelector("strong").textContent = payload.mechanicName || "Määramata";

            const freeSlots = payload.availableSlots || [];
            const slots = payload.slots || [];
            slotInput.replaceChildren(new Option(
                freeSlots.length ? "Vali alguskellaaeg" : "Vabu aegu pole", ""));
            for (const slot of freeSlots) {
                slotInput.add(new Option(slot.label, slot.value));
            }

            grid.replaceChildren();
            for (const slot of slots) {
                const state = ["free", "busy", "past"].includes(slot.state)
                    ? slot.state : "past";
                const button = document.createElement("button");
                button.type = "button";
                button.className = "booking-slot booking-slot--" + state;
                button.dataset.value = slot.value;
                button.disabled = state !== "free";
                button.setAttribute("aria-pressed", "false");
                button.textContent = slot.label;

                const stateName = state === "free" ? "Vaba"
                    : state === "busy" ? "Hõivatud" : "Pole saadaval";
                button.setAttribute("aria-label", slot.label + " — " + stateName);
                if (state === "free")
                    button.addEventListener("click", () => selectSlot(slot.value));
                grid.append(button);
            }

            addBusyRanges(payload.busyRanges || []);

            if (freeSlots.length) {
                slotInput.disabled = false;
                if (freeSlots.some(s => s.value === selected)) selectSlot(selected);
                else selectSlot("");
                status.textContent = "Vali roheline vaba algusaeg. Punased ajad on hõivatud.";
            } else {
                status.textContent = payload.message ||
                    "Selleks päevaks vabu aegu pole. Vali teine kuupäev.";
            }
        } catch (error) {
            if (id !== requestId) return;
            clearSlots("Aegu ei saanud laadida");
            status.textContent = error.message || "Kalender ei ole saadaval.";
        }
    }

    dateInput.addEventListener("change", () => { selected = ""; refreshSlots(); });
    serviceInput.addEventListener("change", () => {
        selected = "";
        if (specialistHint)
            specialistHint.textContent = "Kontrollin mehaaniku kalendrit…";
        refreshSlots();
    });
    slotInput.addEventListener("change", () => selectSlot(slotInput.value));
    refreshSlots();
})();
