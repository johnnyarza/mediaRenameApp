// Small page helpers that Blazor doesn't do itself: the scroll position per page, and the "back to top" button.
(() => {
    const key = () => "scroll:" + location.pathname;
    let timer;

    // Remember where each page is scrolled to, so coming back to it can scroll there again.
    addEventListener("scroll", () => {
        document.documentElement.classList.toggle("scrolled", scrollY > 600);
        clearTimeout(timer);
        timer = setTimeout(() => {
            try { sessionStorage.setItem(key(), String(Math.round(scrollY))); } catch { /* storage off: nothing kept */ }
        }, 120);
    }, { passive: true });

    // Back to top (the button is in MainLayout, so on every page).
    addEventListener("click", e => {
        if (e.target instanceof Element && e.target.closest(".to-top")) {
            scrollTo({ top: 0, behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
        }
    });

    window.tracker = {
        // Called by a page once its list is drawn: back where it was on this tab's last visit.
        restoreScroll() {
            let y = 0;
            try { y = Number(sessionStorage.getItem(key())) || 0; } catch { /* storage off */ }
            if (y > 0) {
                requestAnimationFrame(() => scrollTo({ top: y, behavior: "auto" }));
            }
        },
    };
})();
