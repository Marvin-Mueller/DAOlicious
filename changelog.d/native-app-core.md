---
kind: technical
---

## en
The read models of stored recipes, the evaluation of stored flags for a party, portions, the shopping-list and week-plan logic moved from `DAOlicious.Data` into the new pure library `DAOlicious.Runtime` (ADR 0072), so the native app can rate on the device with the same code as the server; no behaviour changes.
