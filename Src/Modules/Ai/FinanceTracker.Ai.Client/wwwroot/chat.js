// Enter asks the question and Shift+Enter starts a line, where there's a keyboard. On a touch screen Enter starts a
// line, there the button asks.
export function sendOnEnter(root) {
    root?.addEventListener("keydown", event => {
        const typing = event.target instanceof HTMLTextAreaElement;
        const touch = window.matchMedia("(pointer: coarse)").matches;
        if (!typing || touch || event.key !== "Enter" || event.shiftKey || event.isComposing) {
            return;
        }

        event.preventDefault();
        root.querySelector(".ai-composer__send:not(:disabled)")?.click();
    });
}

// Follows the answer down the page, unless the user has scrolled up to read
const nearEnd = 160;

export function isAtEnd() {
    const page = document.documentElement;
    return page.scrollHeight - page.scrollTop - page.clientHeight < nearEnd;
}

export function goToEnd() {
    window.scrollTo({ top: document.documentElement.scrollHeight });
}
