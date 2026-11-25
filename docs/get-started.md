# Get Started wizard

The wizard at `/get-started` captures what a new workspace needs before it can
invoice. It replaces the old combined "Get Started" form on `/tenant`; that page
is now the profile editor.

## What triggers it

A first login creates the tenant before any form is shown (`POST
api/biller/tenant/ensure`). The wizard condition is therefore **not** "no tenant":

```
Tenant.ContactID is null || Tenant.CompanyID is null
```

`IOnboardingState` resolves the tenant, adopts the refreshed token, and exposes
that answer. Login, the wizard and the dashboard all read it.

If the user leaves before both rows are attached, the dashboard shows the
"Oops! We seem to be missing some essentials" card with **Get Started** and
**Help!** (`/support`). The card is not shown when the tenant load failed — that
is an error with a retry, not an empty profile.

Login also routes an account whose tenant exists but whose profile is incomplete
straight to the wizard, so a returning account does not have to see the card
first. The card remains the fallback for anyone who navigates to the dashboard
without finishing.

## Steps

The current step is in the URL (`/get-started?step=4`) so a refresh resumes.

| Step | Captures | Saved as |
|---|---|---|
| 1. Contact | `ContactCapture`, location/time zone when the profile lacks one, tax type and default rate | `Contact`, `TenantSetting`, `UserProfile.PreferredCountryIso` / `PreferredTimeZoneId` |
| 2. Business | `CompanyForm` (logo, address, tax registration) | `Company`, then `Tenant.CompanyID` |
| 3. Banking | `BankAccountForm`; the first account is the default | `BankAccount` |
| 4. Client | `CompanyForm` + billing contact | `Company` + `Contact` |
| 5. Rate | `TenantRateForm` | `TenantRate` (rates are captured, not edited) |
| 6. Invoice | Client, rate, description, quantity, date | Draft `Invoice` + one `InvoiceLine`; opens the invoice preview |

Each step saves on **Next**, and steps 1-2 attach their row to the tenant
immediately. `Finish later` is offered from step 3 onward; `Skip for now` is
offered on steps 3-5. Skipping or leaving never deletes a row that was already
saved.

The client and rate ids are kept in local storage
(`biller.getStarted.clientId`, `biller.getStarted.clientContactId`,
`biller.getStarted.rateId`) so returning to the wizard can prefill the invoice
without creating a duplicate. The keys are cleared on finish.

## Country, tax and currency

- `UserProfile.PreferredCountryIso` / `PreferredTimeZoneId` are the user's
  location preference. They are written only when the location is captured or
  changed.
- `TenantSetting.TimeZoneId` is the business time zone used for invoice dates.
- The **business country** on step 2 is authoritative for tax and currency. If it
  changes, the wizard re-infers the currency and (unless the user edited it on
  step 1) the default tax rate.
- `TenantSetting.TaxSchemeID` is the tenant's default scheme (migration
  `docs/migrations/2026-11-19-tenant-setting-tax-scheme.sql`). It is a default
  and a preselect; `Company.TaxSchemeID` remains the legal registration and is
  still what invoice tax reads. Turning tax registration on in step 2 preselects
  the tenant default, and the scheme chosen there is copied back to settings.
- `TenantSetting.DefaultTaxRate` is seeded from the country catalogue
  (`CountryInfo.StandardVatRate`) and can be changed in Settings.

## Dashboard

Once the essentials are attached the dashboard shows:

- client count (`CompanyService.ListClientsAsync` excludes the tenant's own
  company);
- invoice counts by status, from `GET api/biller/invoice/summary`;
- standard rates (no client/contact scope), grouped by rate type;
- the next invoice number from `PeekInvoiceNumberAsync`, falling back to the
  stored format and counter;
- a banking reminder when no active account exists.

Links go to `/admin/clients`, `/admin/rates`, `/invoices` and `/settings`.
**Overdue is deliberately not shown yet:** invoices have no due date or payment
terms. When those are added, the outstanding count (Issued + Viewed) already
exists in `InvoiceSummary.Outstanding`.
