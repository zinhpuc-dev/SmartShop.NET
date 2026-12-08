(() => {
    const storageKey = "smartshop-theme";
    const validThemes = new Set(["light", "dark"]);

    function applyTheme(theme) {
        const resolved = validThemes.has(theme) ? theme : "dark";
        document.documentElement.dataset.theme = resolved;
        document.querySelectorAll("[data-theme-toggle]").forEach(button => {
            const nextTheme = resolved === "dark" ? "sáng" : "tối";
            button.setAttribute("aria-label", `Chuyển sang giao diện ${nextTheme}`);
            button.setAttribute("title", `Chuyển sang giao diện ${nextTheme}`);
        });
    }

    let savedTheme = "dark";
    try { savedTheme = localStorage.getItem(storageKey) || "dark"; } catch { }
    applyTheme(savedTheme);

    document.addEventListener("click", event => {
        if (!(event.target instanceof Element)) return;
        const button = event.target.closest("[data-theme-toggle]");
        if (!button) return;
        const nextTheme = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
        applyTheme(nextTheme);
        try { localStorage.setItem(storageKey, nextTheme); } catch { }
    });
    document.addEventListener("DOMContentLoaded", () => applyTheme(document.documentElement.dataset.theme));
})();
