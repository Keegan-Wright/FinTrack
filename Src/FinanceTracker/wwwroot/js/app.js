// Shows a password field's text for a few seconds, the eye icon on the sign in pages' password fields
// (MudStaticTextField's AdornmentClickFunction).
const ftPasswordTimeouts = new WeakMap();

function ftTogglePassword(input) {
    if (!input) {
        return;
    }

    clearTimeout(ftPasswordTimeouts.get(input));
    if (input.type === "password") {
        input.type = "text";
        ftPasswordTimeouts.set(input, setTimeout(() => {
            input.type = "password";
            ftPasswordTimeouts.delete(input);
        }, 5000));
    } else {
        input.type = "password";
        ftPasswordTimeouts.delete(input);
    }
}

// Saves a file the app has fetched, e.g. an export (FinanceTracker.Client.Extensions.FileDownloadExtensions). The
// stream arrives from .NET as a DotNetStreamReference, a link to it is clicked, then let go of.
async function ftDownloadFile(fileName, contentType, streamReference) {
    const buffer = await streamReference.arrayBuffer();
    const url = URL.createObjectURL(new Blob([buffer], {type: contentType}));
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
}

// Gives a file the app has fetched, e.g. a document's photo, an address an image can show it from
// (FinanceTracker.Client.Common.Extensions.ObjectUrlExtensions). Let go of with ftRevokeObjectUrl when it's not shown.
async function ftCreateObjectUrl(contentType, streamReference) {
    const buffer = await streamReference.arrayBuffer();
    return URL.createObjectURL(new Blob([buffer], {type: contentType}));
}

function ftRevokeObjectUrl(url) {
    URL.revokeObjectURL(url);
}

// Scrolls the element matching the selector back to its start, e.g. the transactions grid for new filters, which
// otherwise stays scrolled down a list that's changed under it (YourTransactions.razor).
function ftScrollToTop(selector) {
    document.querySelector(selector)?.scrollTo({top: 0});
}

// Says which rows of the transactions grid are in view, 1,201–1,214 of 12,345, under it, in place of a pager's page
// numbers (YourTransactions.razor). Each row carries its position among every match as --ft-row. Worked out here as the
// grid scrolls, as asking .NET would redraw the grid each time. Kept as it was while only loading rows are in view.
function ftShowGridPosition() {
    const output = document.querySelector(".ft-transaction-position");
    if (!output) {
        return;
    }

    const total = Number(output.dataset.total);
    const grid = document.querySelector(".ft-transactions-grid .mud-table-container");
    if (!grid || !total) {
        output.textContent = "";
        return;
    }

    const view = grid.getBoundingClientRect();
    const headings = grid.querySelector("thead")?.getBoundingClientRect().height ?? 0;
    let first = null;
    let last = null;
    for (const row of grid.querySelectorAll("tbody tr")) {
        const position = row.style.getPropertyValue("--ft-row");
        const box = row.getBoundingClientRect();
        if (position === "" || box.bottom <= view.top + headings || box.top >= view.bottom) {
            continue;
        }

        const index = Number(position);
        first = first === null ? index : Math.min(first, index);
        last = last === null ? index : Math.max(last, index);
    }

    if (first === null) {
        return;
    }

    const number = new Intl.NumberFormat(output.dataset.culture || undefined);
    output.textContent = `${number.format(first + 1)}–${number.format(last + 1)} of ${number.format(total)}`;
}

// Supports the sticky page header (PageHeader.razor, PageHeader.razor.css):
// - marks the page as scrolled so the header can tighten, see .ft-scrolled. The gap between the two thresholds stops
//   it flickering when the header's change in height moves the page.
// - measures where the header ends as --ft-header-bottom, so tables can fill the space under it, see .ft-grid.
// - keeps the transactions grid's line saying which rows are in view up to date, see ftShowGridPosition.
(() => {
    const root = document.documentElement;
    let queued = false;
    let observed = null;

    const measure = () => {
        const header = document.querySelector(".ft-page-header");
        if (!header) {
            root.style.removeProperty("--ft-header-bottom");
            return;
        }

        const appBar = parseFloat(getComputedStyle(root).getPropertyValue("--mud-appbar-height")) || 64;
        const margin = parseFloat(getComputedStyle(header).marginBottom) || 0;
        root.style.setProperty("--ft-header-bottom", `${appBar + header.offsetHeight + margin}px`);
    };

    const resizeObserver = new ResizeObserver(measure);

    const update = () => {
        queued = false;
        const y = window.scrollY;
        if (y > 48) {
            root.classList.add("ft-scrolled");
        } else if (y < 8) {
            root.classList.remove("ft-scrolled");
        }

        // Blazor swaps the header out on navigation, follow the current one
        const header = document.querySelector(".ft-page-header");
        if (header !== observed) {
            if (observed) {
                resizeObserver.unobserve(observed);
            }
            observed = header;
            if (header) {
                resizeObserver.observe(header);
            }
            measure();
        }

        ftShowGridPosition();
    };

    const queue = () => {
        if (!queued) {
            queued = true;
            requestAnimationFrame(update);
        }
    };

    window.addEventListener("scroll", queue, {passive: true});
    // Elements' own scrolling too, e.g. the transactions grid's, which doesn't reach the window
    document.addEventListener("scroll", queue, {passive: true, capture: true});
    new MutationObserver(queue).observe(document.body, {childList: true, subtree: true});
    update();
})();

// Whether the browser can make and use passkeys from the server's JSON options (WebAuthn level 3), for hiding the
// passkey buttons where it can't.
function ftPasskeysSupported() {
    return typeof PublicKeyCredential !== "undefined"
        && typeof PublicKeyCredential.parseCreationOptionsFromJSON === "function"
        && typeof PublicKeyCredential.parseRequestOptionsFromJSON === "function";
}

// Makes a passkey from the server's creation options, for Your profile's Passkeys section (PasskeysSection.razor).
// The browser or phone asks for a fingerprint, face or PIN. Gives back the new credential as JSON for the server to
// check and keep, or null when the person cancels.
async function ftCreatePasskey(optionsJson) {
    const publicKey = PublicKeyCredential.parseCreationOptionsFromJSON(JSON.parse(optionsJson));
    try {
        const credential = await navigator.credentials.create({publicKey});
        return JSON.stringify(credential);
    } catch (error) {
        if (error.name === "NotAllowedError" || error.name === "AbortError") {
            return null;
        }
        throw error;
    }
}

// The sign in page's passkey sign in (Login.razor). Its button asks the browser for a passkey, and while the page is
// open the browser also offers saved passkeys in the username field. Either way the passkey is put in the element's
// form and posted. A custom element, so it starts again when Blazor's enhanced navigation brings the page back. It
// hides itself where the browser can't use passkeys, rather than starting hidden, as enhanced navigation puts the
// server's attributes back.
customElements.define("ft-passkey-sign-in", class extends HTMLElement {
    connectedCallback() {
        if (!ftPasskeysSupported()) {
            this.hidden = true;
            return;
        }

        this.querySelector("button")?.addEventListener("click", () => this.signIn("optional"));
        this.offerInUsernameField();
    }

    disconnectedCallback() {
        this.pending?.abort();
    }

    // Lets the browser offer passkeys in the username field, where it supports that
    async offerInUsernameField() {
        if (await PublicKeyCredential.isConditionalMediationAvailable?.()) {
            this.signIn("conditional");
        }
    }

    // Asks the server for options, the browser for a passkey, and posts it. Only one request at a time, so the
    // button's replaces the username field's
    async signIn(mediation) {
        this.pending?.abort();
        const pending = new AbortController();
        this.pending = pending;

        const form = this.closest("form");
        const token = form.querySelector("input[name='__RequestVerificationToken']")?.value ?? "";
        try {
            const response = await fetch(this.getAttribute("options-url"), {
                method: "POST",
                headers: {"RequestVerificationToken": token},
                credentials: "same-origin",
                signal: pending.signal
            });
            if (!response.ok) {
                return;
            }

            const publicKey = PublicKeyCredential.parseRequestOptionsFromJSON(await response.json());
            const credential = await navigator.credentials.get({publicKey, mediation, signal: pending.signal});
            form.querySelector("input[name='PasskeyInput.CredentialJson']").value = JSON.stringify(credential);
            form.requestSubmit();
        } catch (error) {
            // Offering them in the username field is a nicety some browsers and devices can't do. Cancelled, or
            // replaced by another request, leaves the page as it was
            const quiet = mediation === "conditional" || error.name === "NotAllowedError" || error.name === "AbortError";
            if (!quiet) {
                throw error;
            }
        }
    }
});

// Push notifications, for Notification settings' Push tab (PushSection.razor). The service worker (service-worker.js)
// is only registered when someone turns push on, and only shows pushes, it never caches anything.

// Whether this browser can get push notifications. "supported", "needs-install" for an iPhone or iPad where FinTrack
// isn't on the Home Screen yet, which is the only way Safari takes them, or "unsupported"
function ftPushSupport() {
    if ("serviceWorker" in navigator && "PushManager" in window && "Notification" in window) {
        return "supported";
    }

    const appleTouch = /iPhone|iPad|iPod/.test(navigator.userAgent)
        || (navigator.userAgent.includes("Macintosh") && navigator.maxTouchPoints > 1);
    return appleTouch && !navigator.standalone ? "needs-install" : "unsupported";
}

// Whether the browser lets FinTrack show notifications. "granted", "denied", or "default" when it hasn't asked.
// From the Permissions API where there is one, which "prompt" means hasn't asked
async function ftPushPermission() {
    if (!("Notification" in window)) {
        return "denied";
    }

    try {
        const status = await navigator.permissions.query({name: "notifications"});
        return status.state === "prompt" ? "default" : status.state;
    } catch {
        return Notification.permission;
    }
}

// Asks to show notifications, then subscribes with the server's VAPID public key (base64url). Gives back what the
// server needs to push to this browser, or null when the person says no. An old subscription made with another key
// is replaced
async function ftPushSubscribe(publicKey) {
    if (await Notification.requestPermission() !== "granted") {
        return null;
    }

    const registration = await navigator.serviceWorker.register("service-worker.js", {scope: "./"});
    await navigator.serviceWorker.ready;

    const key = ftBase64UrlBytes(publicKey);
    let subscription = await registration.pushManager.getSubscription();
    if (subscription && !ftSameBytes(subscription.options.applicationServerKey, key)) {
        await subscription.unsubscribe();
        subscription = null;
    }

    subscription ??= await registration.pushManager.subscribe({userVisibleOnly: true, applicationServerKey: key});
    const json = subscription.toJSON();
    return {endpoint: json.endpoint, publicKey: json.keys.p256dh, authSecret: json.keys.auth, name: ftDeviceName()};
}

// Stops this browser's subscription, when this device is removed
async function ftPushUnsubscribe() {
    const registration = await navigator.serviceWorker?.getRegistration();
    const subscription = await registration?.pushManager.getSubscription();
    await subscription?.unsubscribe();
}

// The id the server gave this browser's device, kept so the Push tab can say which device is this one. Null when it
// has none, or the browser keeps nothing
function ftPushDeviceId() {
    try {
        return localStorage.getItem("ft-push-device");
    } catch {
        return null;
    }
}

function ftRememberPushDevice(id) {
    try {
        if (id) {
            localStorage.setItem("ft-push-device", id);
        } else {
            localStorage.removeItem("ft-push-device");
        }
    } catch {
        // Not kept, the Push tab just can't tell which device is this one
    }
}

// The browser and what it runs on, e.g. "Chrome on Android", so people can tell their devices apart
function ftDeviceName() {
    const agent = navigator.userAgent;
    const browsers = [["Edge", /Edg\//], ["Samsung Internet", /SamsungBrowser/], ["Opera", /OPR\//],
        ["Firefox", /Firefox|FxiOS/], ["Chrome", /Chrome|CriOS/], ["Safari", /Safari/]];
    const systems = [["Android", /Android/], ["iPhone", /iPhone/], ["iPad", /iPad/], ["ChromeOS", /CrOS/],
        ["Windows", /Windows/], ["Mac", /Macintosh/], ["Linux", /Linux/]];
    const browser = browsers.find(([, pattern]) => pattern.test(agent))?.[0] ?? "Browser";
    const system = systems.find(([, pattern]) => pattern.test(agent))?.[0];
    return system ? `${browser} on ${system}` : browser;
}

function ftBase64UrlBytes(text) {
    const base64 = text.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(text.length / 4) * 4, "=");
    return Uint8Array.from(atob(base64), x => x.charCodeAt(0));
}

function ftSameBytes(buffer, bytes) {
    const other = new Uint8Array(buffer ?? []);
    return other.length === bytes.length && other.every((x, i) => x === bytes[i]);
}

// A tapped notification asks an open FinTrack to go to its page, see service-worker.js. Through Blazor's navigation,
// so the tab moves to it like following a link rather than reloading
if ("serviceWorker" in navigator) {
    navigator.serviceWorker.addEventListener("message", event => {
        if (event.data?.type === "ft-open" && typeof event.data.url === "string") {
            Blazor.navigateTo(event.data.url);
        }
    });
    navigator.serviceWorker.startMessages();
}

// The menu sections the user has closed, by heading. Empty when none are, or the browser keeps nothing
function ftClosedNavSections() {
    try {
        return JSON.parse(localStorage.getItem("ft-nav-closed") ?? "[]");
    } catch {
        return [];
    }
}

function ftRememberClosedNavSections(sections) {
    try {
        localStorage.setItem("ft-nav-closed", JSON.stringify(sections));
    } catch {
        // Not kept, the sections open again when the app next loads
    }
}

// Opens search on Ctrl+K, or Cmd+K on a Mac, from anywhere in the app. Called again, it replaces the earlier listener
let ftSearchKeyListener = null;

function ftListenForSearchKey(dotNet) {
    ftStopListeningForSearchKey();
    ftSearchKeyListener = event => {
        const modifier = event.ctrlKey || event.metaKey;
        if (modifier && !event.altKey && !event.shiftKey && event.key.toLowerCase() === "k") {
            event.preventDefault();
            dotNet.invokeMethodAsync("OpenSearchAsync");
        }
    };
    document.addEventListener("keydown", ftSearchKeyListener);
}

function ftStopListeningForSearchKey() {
    if (ftSearchKeyListener) {
        document.removeEventListener("keydown", ftSearchKeyListener);
        ftSearchKeyListener = null;
    }
}

// Up and down move through search's results, rather than the caret to either end of the box
function ftKeepArrowsForResults(inputId) {
    const input = document.getElementById(inputId);
    if (!input || input.dataset.ftArrows) {
        return;
    }

    input.dataset.ftArrows = "true";
    input.addEventListener("keydown", event => {
        if (event.key === "ArrowDown" || event.key === "ArrowUp") {
            event.preventDefault();
        }
    });
}

// Puts the cursor in the box once the dialog it's in has opened. MudBlazor's dialog takes focus as it opens, after
// the box would have taken it itself
function ftFocusWhenOpen(inputId) {
    requestAnimationFrame(() => document.getElementById(inputId)?.focus());
}

// Keeps the chosen result in view as the arrows move through a long list
function ftScrollIntoView(id) {
    document.getElementById(id)?.scrollIntoView({ block: "nearest" });
}
