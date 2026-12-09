---
kind: technical
---

## en
Accessibility in CI now covers every page on the phone, in light and dark: the new group form, editing a recipe, a new recipe draft, the menu draft, "At home", sign-in, offline and not-found, the guest form and the invitation (valid and no longer valid links). The shared axe rules live in `e2e/tests/axe.ts`. The offline page no longer asks the server for the device's recipe index when no service worker controls it yet (a 404 in the console on a first visit).
