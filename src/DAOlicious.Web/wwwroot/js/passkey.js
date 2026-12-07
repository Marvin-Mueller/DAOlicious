// Passkeys (ADR 0015): sign in and create passkeys with WebAuthn.
// A form with data-passkey="get" or "create" first fetches the options from
// data-passkey-options, then runs the browser's passkey dialog (Face ID, fingerprint,
// device PIN) and submits itself with the credential in the hidden field "credential".
// That second submit is a normal enhanced form post with antiforgery, like every form.
(() => {
  const toBuffer = (s) => {
    const b64 = s.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - (s.length % 4)) % 4);
    return Uint8Array.from(atob(b64), (c) => c.charCodeAt(0)).buffer;
  };
  const toText = (buffer) => {
    let binary = '';
    for (const byte of new Uint8Array(buffer)) binary += String.fromCharCode(byte);
    return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  };
  const withIds = (list) => (list || []).map((c) => ({ ...c, id: toBuffer(c.id) }));

  // Older Safari/Chrome lack the JSON helpers; decode the few binary fields by hand.
  const creationOptions = (o) => PublicKeyCredential.parseCreationOptionsFromJSON
    ? PublicKeyCredential.parseCreationOptionsFromJSON(o)
    : { ...o, challenge: toBuffer(o.challenge), user: { ...o.user, id: toBuffer(o.user.id) }, excludeCredentials: withIds(o.excludeCredentials) };
  const requestOptions = (o) => PublicKeyCredential.parseRequestOptionsFromJSON
    ? PublicKeyCredential.parseRequestOptionsFromJSON(o)
    : { ...o, challenge: toBuffer(o.challenge), allowCredentials: withIds(o.allowCredentials) };

  // JSON.stringify uses credential.toJSON (WebAuthn level 3). Older browsers lack it and some
  // password managers implement it wrongly: build the JSON by hand then.
  const manualJson = (credential) => {
    const r = credential.response;
    const response = { clientDataJSON: toText(r.clientDataJSON) };
    if (r.attestationObject) {
      response.attestationObject = toText(r.attestationObject);
      if (r.getAuthenticatorData) response.authenticatorData = toText(r.getAuthenticatorData());
      const publicKey = r.getPublicKey ? r.getPublicKey() : null;
      if (publicKey) response.publicKey = toText(publicKey);
      if (r.getPublicKeyAlgorithm) response.publicKeyAlgorithm = r.getPublicKeyAlgorithm();
      response.transports = r.getTransports ? r.getTransports() : [];
    } else {
      response.authenticatorData = toText(r.authenticatorData);
      response.signature = toText(r.signature);
      response.userHandle = r.userHandle ? toText(r.userHandle) : null;
    }
    return JSON.stringify({
      id: credential.id,
      rawId: toText(credential.rawId),
      type: credential.type,
      authenticatorAttachment: credential.authenticatorAttachment ?? null,
      clientExtensionResults: credential.getClientExtensionResults ? credential.getClientExtensionResults() : {},
      response,
    });
  };
  const credentialJson = (credential) => {
    if (typeof credential.toJSON === 'function') {
      try {
        const json = JSON.stringify(credential);
        if (JSON.parse(json).id) return json;
      } catch {
        // fall through to the manual path
      }
    }
    return manualJson(credential);
  };

  const showStatus = (form, text) => {
    const el = form.querySelector('[data-passkey-status]');
    if (!el) return;
    el.textContent = text || '';
    el.hidden = !text;
  };

  // Capture on window: runs before Blazor's enhanced-form handler, which then sends the
  // second submit (with the credential) without reloading the page.
  window.addEventListener('submit', async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.dataset.passkey) return;
    if (form.dataset.passkeyReady === '1') {
      delete form.dataset.passkeyReady;
      return;
    }

    event.preventDefault();
    event.stopImmediatePropagation();
    showStatus(form, '');
    if (!window.PublicKeyCredential || !navigator.credentials) {
      showStatus(form, form.dataset.textUnsupported);
      return;
    }

    const button = event.submitter || form.querySelector('[type=submit]');
    if (button) button.disabled = true;
    try {
      const answer = await fetch(form.dataset.passkeyOptions, { method: 'POST', body: new FormData(form), credentials: 'same-origin' });
      if (!answer.ok) throw new Error('options ' + answer.status);
      const options = await answer.json();
      const credential = form.dataset.passkey === 'create'
        ? await navigator.credentials.create({ publicKey: creationOptions(options) })
        : await navigator.credentials.get({ publicKey: requestOptions(options) });
      form.elements.namedItem('credential').value = credentialJson(credential);
      form.dataset.passkeyReady = '1';
      form.requestSubmit();
    } catch (error) {
      const cancelled = error && (error.name === 'NotAllowedError' || error.name === 'AbortError');
      showStatus(form, cancelled ? form.dataset.textCancelled : form.dataset.textFailed);
    } finally {
      if (button) button.disabled = false;
    }
  }, true);
})();
