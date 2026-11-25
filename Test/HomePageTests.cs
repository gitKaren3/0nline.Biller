using System.Security.Claims;
using _0nline.Biller.DL.Contract.Interfaces;
using _0nline.Biller.DL.Contract.Models;
using _0nline.Biller.DL.Contract.Models.db;
using _0nline.Biller.Wasm.Client.State;
using _0nline.Biller.Wasm.Pages;
using _0nline.Shared.Contract.Models;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace _0nline.Biller.Test;

/// <summary>
/// The dashboard has one job before the profile exists: point the user at the
/// wizard. After it exists, it must show the tenant's real figures.
/// </summary>
public class HomePageTests : Base.MudTestContext, IAsyncLifetime
{
    private readonly FakeInvoiceService _invoices = new();
    private readonly FakeCompanyService _companies = new();
    private readonly FakeTenantRateService _rates = new();
    private readonly FakeRateTypeService _rateTypes = new();
    private readonly FakeBankAccountService _banks = new();

    public HomePageTests()
    {
        Services.AddAuthorizationCore();
        Services.AddSingleton<IAuthorizationService, AllowAllAuthorizationService>();
        Services.AddSingleton<AuthenticationStateProvider>(new SignedInAuthStateProvider());
        Services.AddSingleton<ICompanyService>(_companies);
        Services.AddSingleton<IInvoiceService>(_invoices);
        Services.AddSingleton<ITenantRateService>(_rates);
        Services.AddSingleton<IRateTypeService>(_rateTypes);
        Services.AddSingleton<IBankAccountService>(_banks);
        Services.AddSingleton<TenantSettingState>();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync() => await base.DisposeAsync();

    [Fact]
    public void AnIncompleteProfileShowsTheOopsBannerAndTheWizardActions()
    {
        Services.AddSingleton<IOnboardingState>(new FakeOnboardingState
        {
            Tenant = new Tenant { ID = 19, UserId = 7, TierID = 1 },
            Settings = Settings()
        });

        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<Home>());

        cut.WaitForAssertion(() =>
            Assert.Contains("Oops! We seem to be missing some essentials", cut.Markup));

        Assert.Contains("Get Started", cut.Markup);
        Assert.Contains("Help!", cut.Markup);
        Assert.DoesNotContain("Standard rates", cut.Markup);
    }

    [Fact]
    public void ACompleteProfileShowsTheRealFigures()
    {
        Services.AddSingleton<IOnboardingState>(new FakeOnboardingState
        {
            Tenant = new Tenant
            {
                ID = 19,
                UserId = 7,
                TierID = 1,
                ContactID = 26,
                CompanyID = 16
            },
            Settings = Settings()
        });

        _invoices.Summary = new InvoiceSummary
        {
            Total = 7,
            Draft = 2,
            Finalized = 1,
            Issued = 1,
            Viewed = 1,
            Paid = 1,
            Cancelled = 1
        };
        _invoices.NextNumber = "#00042";

        _companies.Clients = new[]
        {
            new Company { ID = 16, Name = "Acme" },
            new Company { ID = 17, Name = "Beta" }
        };

        _rates.Rates = new[]
        {
            new TenantRate
            {
                ID = 3,
                RateTypeID = 1,
                RateIncl = 500m,
                Active = true,
                CapturedOn = DateTime.UtcNow
            }
        };

        _rateTypes.Types = new Dictionary<int, string> { [1] = "Hourly" };
        _banks.Accounts = new[] { new BankAccount { ID = 4, Active = true, IsDefault = true } };

        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<Home>());

        cut.WaitForAssertion(() => Assert.Contains("#00042", cut.Markup));

        Assert.Contains("Awaiting payment", cut.Markup);
        Assert.Contains("Hourly", cut.Markup);
        Assert.Contains("R500.00", cut.Markup);
        Assert.DoesNotContain("Oops!", cut.Markup);
        Assert.DoesNotContain("Add banking details", cut.Markup);
    }

    private static TenantSetting Settings() => new()
    {
        ID = 1,
        TenantID = 19,
        CurrencyCode = "ZAR",
        CurrencyMinorUnits = 2,
        TimeZoneId = "Africa/Johannesburg",
        DefaultTaxRate = 15m,
        TaxSchemeID = 1,
        InvoiceNumberFormat = "#{n:00000}",
        NextInvoiceNumber = 42
    };

    private sealed class FakeOnboardingState : IOnboardingState
    {
        public Tenant? Tenant { get; init; }
        public TenantSetting? Settings { get; init; }
        public bool IsAuthenticated => true;
        public bool IsComplete => Tenant is { ContactID: not null, CompanyID: not null };
        public bool Loaded => true;
        public string? Error => null;

        public Task<bool> EnsureLoadedAsync(bool force = false) => Task.FromResult(true);
        public void Reset() { }
    }

    private sealed class FakeInvoiceService : IInvoiceService
    {
        public InvoiceSummary Summary { get; set; } = new();
        public string? NextNumber { get; set; }

        public Task<Result<InvoiceSummary>> GetSummaryAsync()
            => Task.FromResult(Result<InvoiceSummary>.Success(Summary));

        public Task<Result<InvoiceNumberPreview>> PeekInvoiceNumberAsync()
            => Task.FromResult(Result<InvoiceNumberPreview>.Success(
                new InvoiceNumberPreview { Number = NextNumber ?? string.Empty }));

        public Task<Result<PageOf<Invoice>>> GetRecentPageAsync(int page, int pageSize)
            => throw new NotSupportedException();
        public Task<Result<PageOf<Invoice>>> SearchPageAsync(InvoiceSearch search, int page, int pageSize)
            => throw new NotSupportedException();
        public Task<Result<Invoice?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Invoice>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Invoice[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<Invoice>> CreateAsync(Invoice entity) => throw new NotSupportedException();
        public Task<Result<Invoice>> UpdateAsync(Invoice entity) => throw new NotSupportedException();
        public Task<Result<Invoice?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
        public Task<Result<Invoice>> FinalizeAsync(int id) => throw new NotSupportedException();
        public Task<Result<byte[]>> PreviewAsync(int id) => throw new NotSupportedException();
        public Task<Result<byte[]>> PreviewDraftAsync(Invoice invoice) => throw new NotSupportedException();
        public Task<Result<bool>> InvoiceNumberExistsAsync(string? number, int excludeInvoiceId = 0)
            => throw new NotSupportedException();
        public Task<Result<decimal?>> LastQuantityAsync(int contactId, int? companyId, short rateTypeId, int excludeInvoiceId = 0)
            => throw new NotSupportedException();
    }

    private sealed class FakeCompanyService : ICompanyService
    {
        public Company[] Clients { get; set; } = Array.Empty<Company>();

        public Task<Result<Company[]>> ListClientsAsync()
            => Task.FromResult(Result<Company[]>.Success(Clients));

        public Task<Result<Company?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Company>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Company[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<Company>> CreateAsync(Company entity) => throw new NotSupportedException();
        public Task<Result<Company>> UpdateAsync(Company entity) => throw new NotSupportedException();
        public Task<Result<Company?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class FakeTenantRateService : ITenantRateService
    {
        public TenantRate[] Rates { get; set; } = Array.Empty<TenantRate>();

        public Task<Result<TenantRate[]>> GetAllAsync()
            => Task.FromResult(Result<TenantRate[]>.Success(Rates));

        public Task<Result<TenantRate?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<TenantRate>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<TenantRate>> CreateAsync(TenantRate entity) => throw new NotSupportedException();
        public Task<Result<TenantRate>> UpdateAsync(TenantRate entity) => throw new NotSupportedException();
        public Task<Result<TenantRate?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class FakeRateTypeService : IRateTypeService
    {
        public IReadOnlyDictionary<int, string> Types { get; set; } = new Dictionary<int, string>();

        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync()
            => Task.FromResult(Result<IReadOnlyDictionary<int, string>>.Success(Types));

        public Task<Result<RateType?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<RateType>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<RateType[]>> GetAllAsync() => throw new NotSupportedException();
    }

    private sealed class FakeBankAccountService : IBankAccountService
    {
        public BankAccount[] Accounts { get; set; } = Array.Empty<BankAccount>();

        public Task<Result<BankAccount[]>> GetAllAsync()
            => Task.FromResult(Result<BankAccount[]>.Success(Accounts));

        public Task<Result<BankAccount?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<BankAccount>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<BankAccount>> CreateAsync(BankAccount entity) => throw new NotSupportedException();
        public Task<Result<BankAccount>> UpdateAsync(BankAccount entity) => throw new NotSupportedException();
        public Task<Result<BankAccount?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class AllowAllAuthorizationService : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            IEnumerable<IAuthorizationRequirement> requirements)
            => Task.FromResult(AuthorizationResult.Success());

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user,
            object? resource,
            string policyName)
            => Task.FromResult(AuthorizationResult.Success());
    }

    private sealed class SignedInAuthStateProvider : AuthenticationStateProvider
    {
        private static readonly AuthenticationState SignedIn = new(
            new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "tester") }, "test")));

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(SignedIn);
    }
}
