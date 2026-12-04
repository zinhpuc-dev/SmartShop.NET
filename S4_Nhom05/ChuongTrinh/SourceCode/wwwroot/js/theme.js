(() => {
    const storageKey = "smartshop-theme";
    const root = document.documentElement;

    let theme = "dark";
    try {
        theme = localStorage.getItem(storageKey) === "light" ? "light" : "dark";
    } catch { }

    function applyTheme(value) {
        theme = value === "light" ? "light" : "dark";
        root.dataset.theme = theme;
        document.querySelectorAll("[data-theme-toggle]").forEach(button => {
            const isDark = theme === "dark";
            button.textContent = isDark ? "☾" : "☀";
            button.setAttribute("aria-pressed", String(isDark));
            button.setAttribute("aria-label", isDark ? "Chuyển sang giao diện sáng" : "Chuyển sang giao diện tối");
            button.title = isDark ? "Chuyển sang giao diện sáng" : "Chuyển sang giao diện tối";
        });
        const themeColor = document.querySelector('meta[name="theme-color"]');
        if (themeColor) themeColor.content = theme === "light" ? "#f5f7fb" : "#080c12";
    }

    applyTheme(theme);
    document.addEventListener("click", event => {
        const button = event.target.closest("[data-theme-toggle]");
        if (!button) return;
        const nextTheme = theme === "dark" ? "light" : "dark";
        applyTheme(nextTheme);
        try { localStorage.setItem(storageKey, nextTheme); } catch { }
    });
})();
