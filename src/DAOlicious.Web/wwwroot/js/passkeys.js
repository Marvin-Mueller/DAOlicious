// Passkey ceremonies for /anmelden and /einladung/… (ADR 0015).
// A form with data-passkey="get" or "create" fetches its options as JSON from
// data-options (posting the form fields, antiforgery token included), asks the browser
// for a passkey and posts the result in the hidden field "credential".
(() => {
  "use strict";

  const b64urlToBuffer = (value) => {
    const base64 = value.replace(/-/g, "+").replace(/_/g, "/");
    const binary = atob(base64 + "===".slice((base64.length + 3) % 4));
    return Uint8Array.from(binary, (c) => c.charCodeAt(0)).buffer;
  };
  const bufferToB64url = (buffer) =>
    btoa(String.fromCharCode(...new Uint8Array(buffer)))
      .replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");

  const parseCreate = (o) => window.PublicKeyCredential.parseCreationOptionsFromJSON
    ? PublicKeyCredential.parseCreationOptionsFromJSON(o)
    : {
        ...o,
        challenge: b64urlToBuffer(o.challenge),
        user: { ...o.user, id: b64urlToBuffer(o.user.id) },
        excludeCredentials: (o.excludeCredentials || []).map((c) => ({ ...c, id: b64urlToBuffer(c.id) })),
      };
  const parseGet = (o) => window.PublicKeyCredential.parseRequestOptionsFromJSON
    ? PublicKeyCredential.parseRequestOptionsFromJSON(o)
    : {
        ...o,
        challenge: b64urlToBuffer(o.challenge),
        allowCredentials: (o.allowCredentials || []).map((c) => ({ ...c, id: b64urlToBuffer(c.id) })),
      };

  const toJson = (credential) => {
    if (typeof credential.toJSON === "function") {
      return credential.toJSON();
    }
    const r = credential.response;
    const response = { clientDataJSON: bufferToB64url(r.clientDataJSON) };
    if (r.attestationObject) {
      response.attestationObject = bufferToB64url(r.attestationObject);
      response.transports = typeof r.getTransports === "function" ? r.getTransports() : [];
    } else {
      response.authenticatorData = bufferToB64url(r.authenticatorData);
      response.signature = bufferToB64url(r.signature);
      response.userHandle = r.userHandle ? bufferToB64url(r.userHandle) : null;
    }
    return {
      id: credential.id,
      rawId: bufferToB64url(credential.rawId),
      type: credential.type,
      authenticatorAttachment: credential.authenticatorAttachment || null,
      clientExtensionResults: credential.getClientExtensionResults(),
      response,
    };
  };

  const showError = (form) => {
    const error = form.querySelector("[data-passkey-error]");
    if (error) {
      error.hidden = false;
    }
    form.querySelector("button[type=submit]")?.removeAttribute("aria-busy");
  };

  document.addEventListener("submit", async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.dataset.passkey) {
      return;
    }
    const field = form.querySelector("input[name=credential]");
    if (field.value) {
      return; // second, real submit
    }
    event.preventDefault();
    if (!window.PublicKeyCredential) {
      showError(form);
      return;
    }
    form.querySelector("button[type=submit]")?.setAttribute("aria-busy", "true");
    try {
      const response = await fetch(form.dataset.options, { method: "POST", body: new FormData(form) });
      if (!response.ok) {
        throw new Error(String(response.status));
      }
      const options = await response.json();
      const credential = form.dataset.passkey === "create"
        ? await navigator.credentials.create({ publicKey: parseCreate(options) })
        : await navigator.credentials.get({ publicKey: parseGet(options) });
      field.value = JSON.stringify(toJson(credential));
      form.submit(); // plain post (fires no submit event): the sign-in cookie needs a full load
    } catch {
      showError(form);
    }
  }, true); // capture: runs before Blazor's enhanced form handling, which skips prevented submits

  // Without WebAuthn the forms cannot work: say so right away.
  if (!window.PublicKeyCredential) {
    document.querySelectorAll("[data-passkey-unsupported]").forEach((el) => { el.hidden = false; });
  }
})();
