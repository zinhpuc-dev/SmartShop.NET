(() => {
    const digitLimit = 15;

    function groupDigits(value) {
        const digits = value.replace(/\D/g, "").slice(0, digitLimit);
        return digits.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
    }

    function syncField(display, preserveCaret) {
        const raw = display.value.replace(/\D/g, "").slice(0, digitLimit);
        const caret = preserveCaret ? display.selectionStart : null;
        const digitsBeforeCaret = caret === null ? 0 : display.value.slice(0, caret).replace(/\D/g, "").length;
        display.value = groupDigits(raw);

        const hidden = display.parentElement.querySelector("[data-price-value]");
        if (hidden) hidden.value = raw;

        if (caret !== null && document.activeElement === display) {
            let position = 0;
            let seenDigits = 0;
            while (position < display.value.length && seenDigits < digitsBeforeCaret) {
                if (/\d/.test(display.value[position])) seenDigits++;
                position++;
            }
            display.setSelectionRange(position, position);
        }
    }

    document.querySelectorAll("[data-price-display]").forEach(display => {
        syncField(display, false);
        display.addEventListener("input", () => syncField(display, true));
        display.addEventListener("blur", () => syncField(display, false));
    });
})();
