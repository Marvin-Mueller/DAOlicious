---
kind: technical
---

## en
Pages load one stylesheet instead of 125: the server joins all of `wwwroot/css` once at startup, in the usual order, and serves it compressed under a content-hashed path (CSS/JS requests per page 167 to 43).
