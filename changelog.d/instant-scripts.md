---
kind: technical
---

## en
Pages load one script instead of about 40: the server joins `wwwroot/js` once at startup and serves it compressed under a content-hashed path, and the product scanner and the market map load only on their pages.
