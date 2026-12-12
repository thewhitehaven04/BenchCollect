# Application/Products

The product block shared by both read models: what the CPU behind a value is, as one
record.

Surface: `Product` (`Kind`, `Model`, `VendorTerm`, `IsaCode`).

No port and no handler: a shared record only.

`Kind` is a boundary literal, not a table. Adding a second product kind is a schema change,
not a new enum value, so the record stays a plain string at this edge rather than modelling
a hierarchy no query needs. D43.
