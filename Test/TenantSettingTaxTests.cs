using _0nline.Biller.DL.Contract.Enums;
using _0nline.Biller.DL.Contract.Models.db;
using _0nline.Biller.DL.Providers;

namespace _0nline.Biller.Test;

/// <summary>
/// The tenant default tax scheme is a column, not a view: the model and the
/// generated provider both have to carry it or a Settings/wizard save silently
/// drops the value.
/// </summary>
public class TenantSettingTaxTests
{
    [Fact]
    public void TheModelExposesTheSchemeAsBothIdAndEnum()
    {
        var setting = new TenantSetting { TaxSchemeID = (short)TaxScheme.Vat };

        Assert.Equal(TaxScheme.Vat, setting.theTaxScheme);
    }

    [Fact]
    public void TheGeneratedProviderWritesTheScheme()
    {
        var descriptor = new TenantSettingSqlQueryProvider().Descriptor;

        Assert.Contains("TaxSchemeID", descriptor.EditableColumns);
    }
}
