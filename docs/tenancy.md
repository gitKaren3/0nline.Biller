# Tenancy in Biller

Biller's instantiation of the shared mechanism. Read `Workspace/docs/tenancy.md` first —
this file only records what would change if Biller changed. The shared child-collection
loader is described there under
[Child collections](../../Workspace/docs/tenancy.md#child-collections).

## Scoped tables

Tenant scoping is per entity: a table is isolated when its generated model implements
`IDbTenant` (the root) or `IDbTenantScoped` (a row with a foreign key to it). The two
markers come from `"TenantTable": "Tenant"` in `DL/DBModelGenerator.json`; the store
composes the predicate, so the providers no longer carry one. In `DL.Contract/Models/db/Generated/`:

| Table | Marker | Exposed as |
|---|---|---|
| `Invoice` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/invoice` |
| `Contact` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/contact` |
| `Company` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/company` |
| `Image` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/image` |
| `TenantRate` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/tenantrate` |
| `BankAccount` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/bankaccount` |
| `TenantSetting` | `IDbTenantScoped` (FK `TenantID`) | `api/biller/tenantsetting` (get/save one row) |
| `File` | `IDbTenantScoped` (FK `TenantID`) | no controller yet |
| `Tenant` | `IDbTenant` (scope = `ID`) | `api/biller/tenant` |
| `Tier` | — | `api/biller/tier` |
| `TaxScheme` | — | no controller — generated enum |
| `RateType` | — | no controller |
| `InvoiceStatus` | — | `api/biller/invoicestatus` |
| `InvoiceLine` | — (reached through invoice) | read through invoice detail (no controller) |
| `InvoiceSnapshot` | — (reached through invoice or token) | `api/biller/invoicesnapshot` (hand-written; public PDF by token) |
| `CompanyContactLink` | — (reached through company) | no controller |
| `test` | — | no controller — stray |

`Tier` and `RateType` are global by design: a lookup table that is the same for every
tenant is not a leak. `TierController` is anonymous because it is public, read-only
data: `ITierService` is `IDLReadableService<Tier>` only, so the generator emits
`GetAll`/`GetLookup` (plus the inherited `GetById`) and no write actions. `Tenant` is
filtered by `ID` once a claim exists; the bootstrap rule about *which* row lives in the
service (`GetTenantByUserIdAsync`, `WHERE "UserId" = @UserId`) and in `TenantController`
(the caller's `sub` must equal `Tenant.UserId`).

## The tenant's own contact and company

`Tenant.ContactID` and `Tenant.CompanyID` are **not** redundant with
`Contact.TenantID` / `Company.TenantID`.

- `Company.TenantID` means "owned by this tenant". It includes the tenant's clients.
- `Tenant.CompanyID` means "this is the tenant's own company record" — the one shown on
  the profile. The same holds for `ContactID`.

A tenant can have many client contacts and companies; exactly one of each is its own.
The pointers are the differentiator, so they stay. They are nullable because the tenant
is created at first login before the profile is captured.

The `Contact` and `Company` lookups are **client** lists, so they exclude the row the
tenant points at: `DL/SqlQueryGenerator.json` declares that under `LookupFilters`
(`"ID" IS DISTINCT FROM (SELECT ... FROM "Tenant" WHERE "ID" = @TenantId)`). The profile
rows keep their `TenantID`; only the picker query hides them. `IS DISTINCT FROM` rather
than `<>` matters because the pointer can be NULL while the profile is being captured,
and `"ID" <> NULL` would hide every row.

## The tenant's bank accounts

`BankAccount` is the payee detail an invoice prints: account holder, bank, account
number, branch code, account type and an optional SWIFT code. It is a tenant-owned
table with a `TenantID`, so the generated provider scopes all five queries and a
generated controller cannot read another tenant's accounts.

The domain rule is that a tenant with an active account always has exactly one
default, which is the account payment instructions use. `BankAccountService` enforces
it: demote the others *before* promoting (the partial unique index
`UX_BankAccount_Default` is checked per statement), and re-promote the first active
account after a delete or a failed write. The database enforces it too — a second
default for the same tenant is rejected.

An invoice snapshots the payee details when it is issued rather than pointing at
the current row: a tenant that changes banks must not rewrite the instructions on
invoices already sent. `InvoiceSnapshot` is where that copy lives (see below).

See [`banking.md`](banking.md) for the table, API and UI.

## First login: ensure

The tenant is created immediately after login, before the Get Started form is shown:

1. `POST api/biller/tenant/ensure` resolves the user from the token (`sub`), finds the
   tenant by `UserId`, and creates a bare tenant with the lowest-rank active `Tier` if
   there is none. `Tenant.UserId` has a unique index, so a user cannot end up with two.
2. `EnsureAsync` creates the free-tier subscription in Membership and returns a refreshed
   token. `TenancyMiddleware` resolves the tenant from the `tenantId` claim, so the client
   must adopt that token before saving the profile.
3. "Get Started" now means `ContactID is null || CompanyID is null`, not "no tenant".
   The wizard lives at `/get-started` (see [`get-started.md`](get-started.md)); `/tenant`
   is the profile editor and redirects to the wizard while the profile is incomplete.
4. The form creates/updates its own `Contact` and `Company` (both are tenant rows), then
   calls `POST api/biller/tenant/attach` with their ids. The service verifies each row
   carries this tenant's `TenantID` before setting the pointers.
5. The ensure step also creates the tenant's `TenantSetting` row (currency, time zone,
   default tax rate and default tax scheme) from the account's preferred country and
   zone. It is best-effort: the settings read repairs a missing row, and first login
   must not be stranded by it.

`register`, `createorupdate` and `foruser/{userid}` remain for compatibility, but the
body `UserId`/`ID` is ignored, `register` is just `ensure`, and `foruser` only answers for
the caller's own `sub`. The client no longer uses any of them.

## Writes

`BillerBaseService` needs no tenancy switch: the generated models carry the markers, and
`DbStore` applies them.

- On insert, the declared foreign key is stamped from the token and any body value is
  overwritten. This covers `Contact` and `Company` as well as the tables `ImageService`
  used to stamp explicitly.
- On update, the `SET` and the `WHERE` both use the token's tenant id. A row owned by
  another tenant matches nothing, and a zero-row update becomes `KeyNotFoundException`,
  so it cannot be reported as saved.
- On deactivate, the tenant predicate is composed by the store; the provider does not
  include one.

The invariant is `TenantID IS NOT NULL` for rows that belong to a tenant. The
`docs/migrations/2026-10-26-tenant-ownership.sql` migration backfills the tenant's own
`Contact`/`Company` (which were created before the tenant id was known) and adds the
unique `Tenant.UserId` index; `docs/migrations/2026-10-26-tenant-not-null.sql` then makes
`TenantID` `NOT NULL` on every scoped table. Do not reintroduce a nullable tenant id as a
normal state.

Writes to `Tenant` itself cannot use a `TenantID` predicate: the row has no such column.
The store scopes a `Tenant` read or delete by `ID` once a claim exists, but an update
before the claim does is still guarded by `Tenant.UserId = @sub` in `TenantService`.
The nested `Contact`/`Company` navigation properties are stripped before the update —
otherwise `SaveNavigationPropertiesAsync` would persist a client-supplied graph. The
store also strips any navigation whose type is a tenant root, for every entity.

## The child tables

`InvoiceLine` and `CompanyContactLink` have no `TenantID`, so nothing can filter them.
They are safe only while they are reached through their parent: a line is loaded because
an invoice was loaded, and the invoice was filtered first.

The rule: **never expose a child table by its own key.** `GetOneAsync(lineId)` would
return another tenant's line if the id were guessed. Neither table has a controller.

`InvoiceLine` is surfaced through the invoice detail instead: `InvoiceService.SingleAugment`
calls `IInvoiceLineService.GetByParentAsync(invoice)`, which is implemented by
`BillerChildBaseService` over `ChildDbService`. That base derives from `DbStore`, not
`DbService`, so the by-id read, delete and deactivate operations do not exist on the
service at all, and `AddDbServices` does not register an `IDbService<InvoiceLine,int>`.

The interface is declared as `IDLChildService<InvoiceLine, Invoice>`, and the controller
and HTTP generators skip any interface with that base. The skip is positive: it recognises
the contract, rather than relying on the absence of an `IDL*Service` base or on the file
living in an `Internal/` folder.

`CompanyContactLink` follows the same rule through `ICompanyContactLinkService`
(`IDLLinkService<CompanyContactLink, Company, Contact>`): it is addressed by the company
and the contact, never by a key, and `CompanyService.SingleAugment` populates
`Company.Contacts` from it. Linking checks that the target contact belongs to the current
tenant, because the foreign key alone would happily point at another tenant's row.

## Invoice snapshots and public links

An invoice is rendered from a snapshot, never from the live rows:

- `InvoiceSnapshot` stores the render model as JSON (`Snapshot`), a `LayoutVersion` and
  an unguessable `Token`. It has no `TenantID`: like `InvoiceLine` it is a child of
  `Invoice`, reached through the tenant-filtered invoice or, anonymously, by token.
- The PDF is **not** stored. `GET api/biller/invoicesnapshot/{token}/pdf` is
  `[AllowAnonymous]` and regenerates it from the snapshot. That is why the model must be
  self-contained — issuer, customer, bank details and lines are copied in at issue time,
  not looked up when the link is opened.
- `POST api/biller/invoicesnapshot/invoice/{id}` is the signed-in issue step and returns
  the link. It reuses the live snapshot unless `regenerate=true`, so re-sending a link
  does not invalidate the one already in the customer's inbox. The read that loads the
  invoice is tenant-scoped, which is the ownership check. A draft or cancelled invoice
  is refused; a finalized one moves to `Issued`.
- `POST api/biller/invoicesnapshot/{id}/revoke` sets `RevokedAt`. Ownership is proved
  through the invoice, because the child row has no tenant column.
- `InvoiceSnapshot` also carries `FirstAccessedAt`, `LastAccessedAt` and `AccessCount`.
  A successful anonymous render updates them; a signed-in preview does not. `AccessCount`
  only moves outside a 30-minute window, because one PDF open can issue many range
  requests. Read this as **"the link was opened"**, not "the invoice was read" — a mail
  scanner or link previewer can fetch it too.
- `GET api/biller/invoicesnapshot/invoice/{id}/activity` returns that evidence for the
  live snapshot (or the newest revoked one). Delivery telemetry is deliberately not part
  of `InvoiceStatus`: an invoice can be paid without being opened, or opened without being
  accepted.
- `Invoice.Token` is not used by this flow. The capability belongs to the snapshot, so
  revoking a link or issuing a second one never touches the invoice.

Do not add a by-id public read: the id is enumerable and the token is not. Deleting an
invoice removes its lines and snapshots through the foreign-key cascade (see
`docs/migrations/2026-11-09-invoice-line-cascade.sql`), so `TenantService.PurgeAsync`
needs no extra step.

## Closing and purging

Because `Tenant` and `Company`/`Contact` point at each other, a hard delete has to break
one edge first. The sequence is in `TenantService.PurgeAsync`:

1. `Tenant.ContactID`/`CompanyID` are set to `NULL` (the cycle break). The migration gives
   those FKs `ON DELETE SET NULL`, so a profile row can also be removed independently.
2. `CompanyContactLink`, then `InvoiceLine`, then `Invoice`, then `TenantRate` and
   `BankAccount`. Lines reference both invoices and rates, and invoices reference contacts.
3. `Company` before `Contact` (`BillingContactID`) and `Image` (`LogoImageID`).
4. `Contact`, `Image`, `File`, then `Tenant`.
5. After commit, the image/file files are removed from disk and the membership
   subscription is deleted.

`CloseAsync` is the normal removal action (not exposed in the UI yet): it sets `Active = FALSE`,
sets `UserId = NULL` and removes the subscription. The tenant and its invoices remain for
retention, and the next login's `ensure` creates a new workspace. That replaces the old
"delete a subscription and leave `Tenant.UserId` behind" gotcha — the user id is now
actually cleared.

Purge is destructive and has no HTTP route. The ordered implementation lives in
`TenantService.PurgeAsync` for a privileged back-office job; do not expose it to a tenant
or an autonomous agent without a separate policy and an audit trail.

A token issued before a close keeps its `tenantId` claim until it expires (60 minutes, no
`jti`). Closing removes the subscription so the next login cannot mint another, but
immediate revocation still needs a denylist or a token version check.

## Known gaps

- `TenantController.GetById`/`foruser` are owner-checked, but the generated controllers for
  other entities still accept cookie auth as well as bearer.
- `ImageController` accepts arbitrary files into the public uploads directory.
- A tenant-scoped row can still *reference* another tenant's row by foreign key
  (`Company.BillingContactID`, `Company.LogoImageID`, `Invoice.CompanyID`/`ContactID`,
  `TenantRate.*`). The write gate scopes the row, not the ids in it, and navigation
  loading then reads the referenced row by id. Validate referenced ids on write before
  exposing these endpoints to an agent.
- API errors still surface `ex.Message` in some paths.
