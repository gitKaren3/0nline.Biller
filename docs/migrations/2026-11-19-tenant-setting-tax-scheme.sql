-- Tenant-level default tax scheme.
--
-- "TenantSetting" gains a default tax scheme so onboarding can infer VAT/GST/
-- Sales Tax from the business country and Settings can expose it. The legal
-- registration remains "Company"."TaxSchemeID": a tenant can be unregistered
-- while still keeping a default for later, and invoice tax is still driven by
-- the issuer company.
--
-- Nullable: absence means "no default chosen", not "not registered".

BEGIN;

ALTER TABLE "TenantSetting" ADD COLUMN IF NOT EXISTS "TaxSchemeID" smallint;

DO $$
BEGIN
  IF NOT EXISTS (
    SELECT 1 FROM information_schema.table_constraints
    WHERE constraint_name = 'FK_TenantSetting_TaxScheme'
      AND table_name = 'TenantSetting'
  ) THEN
    ALTER TABLE "TenantSetting"
      ADD CONSTRAINT "FK_TenantSetting_TaxScheme"
      FOREIGN KEY ("TaxSchemeID") REFERENCES "TaxScheme" ("ID");
  END IF;
END $$;

-- Existing workspaces: adopt the issuer company's scheme when it has one.
UPDATE "TenantSetting" ts
   SET "TaxSchemeID" = c."TaxSchemeID"
  FROM "Tenant" t
  JOIN "Company" c ON c."ID" = t."CompanyID"
 WHERE ts."TenantID" = t."ID"
   AND ts."TaxSchemeID" IS NULL
   AND c."TaxSchemeID" IS NOT NULL;

COMMIT;
