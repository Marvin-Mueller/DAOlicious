/**
 * content-localhost.ts — deliberately empty (no-op) content script.
 *
 * Purpose: Safari only makes a host selectable under
 * "Settings → Extensions → Edit Websites" when a content script matches it.
 * Plain `host_permissions` (for the worker's background fetches to the local
 * backend) are NOT enough for Safari to list the host as a website that can
 * be allowed.
 *
 * This script does nothing. It exists only so the user can grant the
 * extension access to the backend (online app `daolicious.fly.dev` or locally
 * `localhost`) — without this permission Safari silently blocks the
 * connection to the backend.
 *
 * Chromium/Firefox do not need it, but ignore the empty script without harm.
 */
export {};
