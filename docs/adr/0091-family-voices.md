# 0091. Family recipes: recordings are household files, speech stays on the device

- Status: accepted
- Date: 2026-12-24
- Extends: [ADR 0012](0012-own-details-and-search.md) (own photos and videos as household extras),
  [ADR 0036](0036-households-as-tenants.md) (one folder per household)

Behaviour: [features/family-voices.md](../features/family-voices.md).

## Context
A relative tells their recipe aloud; the app keeps the voice with the recipe and later writes
the recipe down. A voice is personal data and, unlike a photo of a dish, cannot be made again
once the person is gone. The machine has 512 MB of memory and a 1 GB volume, and the app has
no speech service.

## Decision
1. **Files in the household's folder.** Recordings and the tellers' photos lie in
   `recipe-voices/` of each household, named by a random id; `recipe-extras.json` points to
   them (`RecipeExtras.Voices`). Only that household's sign-in reaches them. Sharing a recipe
   with another household does not copy them.
2. **In every backup**, not only the one with images: photos are left to the volume snapshots,
   but a lost voice cannot be replaced. The limit of 100 MB per household keeps the archive small.
3. **The browser records** (`MediaRecorder`, 64 kbit/s, at most 30 minutes), the server only
   checks the first bytes and stores the file. No conversion on the machine. The parts recorded
   so far stay in IndexedDB on the device until the server has the file.
4. **The microphone is allowed for our own pages** (`Permissions-Policy: microphone=(self)`);
   the browser still asks the person. Embedded pages get none.
5. **Speech becomes text on the device only.** No recording goes to a speech service. The
   Claude API takes no audio, and a speech model does not fit into the machine's memory.
   The browser runs Whisper small (WebAssembly, one thread). Library and model are pinned by
   checksum, fetched when the image is built and served by the app, so no device asks a third party.

## Alternatives
- **A cloud speech service**: a new account and running cost, and a relative's voice would
  leave the household.
- **Speech recognition on the server**: a model needs more memory than the machine has free.
- **The browser's speech recognition**: Safari has no way to demand recognition on the device.

## Consequences
- The daily backup grows by up to 100 MB for each household.
- All households share one volume, so their limits together can exceed it. A recording is refused
  once less than 200 MB would stay free (`RecipeVoiceStore.KeepFreeBytes`).
- A device downloads about 270 MB once, after a tap that names the size, and the image grows by as much.
  An image build needs huggingface.co and registry.npmjs.org to answer.
- Swiss German is not written down reliably; typing along is always there.
