using System.Reflection;
using System.Security.Claims;
using _0nline.Biller.DL.Contract.Interfaces;
using _0nline.Biller.DL.Contract.Models;
using _0nline.Biller.DL.Contract.Models.db;
using _0nline.Biller.Wasm.Client.State;
using _0nline.Biller.Wasm.Pages;
using _0nline.Shared.Auth.Contract;
using _0nline.Shared.Client.Services;
using _0nline.Shared.Contract.Models;
using _0nline.Shared.Location.Interfaces;
using _0nline.Shared.Location.Models;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace _0nline.Biller.Test;

/// <summary>
/// A first-run smoke test: the page must reach step 1 with a profile that has no
/// location, without calling a save path. It is the one route a new user lands on.
/// </summary>
public class GetStartedPageTests : Base.MudTestContext, IAsyncLifetime
{
    private readonly TenantSetting _settings = new()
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

    public GetStartedPageTests()
    {
        Services.AddAuthorizationCore();
        Services.AddSingleton<IAuthorizationService, AllowAllAuthorizationService>();
        Services.AddSingleton<AuthenticationStateProvider>(new SignedInAuthStateProvider());
        Services.AddSingleton<IOnboardingState>(new FakeOnboardingState(_settings));
        Services.AddSingleton<ITenantService>(new UnusedTenantService());
        Services.AddSingleton<ITenantSettingService>(new UnusedTenantSettingService(_settings));
        Services.AddSingleton<IContactService>(new UnusedContactService());
        Services.AddSingleton<ICompanyService>(new UnusedCompanyService());
        Services.AddSingleton<IBankAccountService>(new UnusedBankAccountService());
        Services.AddSingleton<ITenantRateService>(new UnusedTenantRateService());
        Services.AddSingleton<IRateTypeService>(new UnusedRateTypeService());
        Services.AddSingleton<IInvoiceService>(new UnusedInvoiceService());
        Services.AddSingleton<IAuthenticationService>(new FakeAuthService());
        Services.AddSingleton<ILocationService>(new UnknownLocationService());
        Services.AddSingleton<IImageService>(new NoopImageService());
        Services.AddSingleton<TenantSettingState>();

        var session = new UserSession();
        session.Initialize(7, "biller", 19);
        Services.AddSingleton(session);

        // The wizard reads its resume ids; an empty storage answer is a fresh run.
        JSInterop.Setup<string?>("localStorage.getItem", _ => true).SetResult(null);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync() => await base.DisposeAsync();

    [Fact]
    public void AFirstRunUsesTheTenantSettingLocationWhenTheProfileHasNone()
    {
        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<GetStarted_Page>());

        cut.WaitForAssertion(() => Assert.Contains("Tax type", cut.Markup));

        Assert.Contains("Tax type", cut.Markup);
        Assert.Contains("Johannesburg", cut.Markup);
        Assert.DoesNotContain("Time zone", cut.Markup);
        Assert.DoesNotContain("_timeZoneId", cut.Markup);
        Assert.DoesNotContain("_countryIso", cut.Markup);
        Assert.Contains("Continue", cut.Markup);
        Assert.DoesNotContain("Banking details", cut.Markup);
    }

    [Fact]
    public void AFirstRunWithoutAnyLocationShowsTheZoneField()
    {
        var settings = new TenantSetting
        {
            ID = _settings.ID,
            TenantID = _settings.TenantID,
            CurrencyCode = _settings.CurrencyCode,
            CurrencyMinorUnits = _settings.CurrencyMinorUnits,
            TimeZoneId = string.Empty,
            DefaultTaxRate = _settings.DefaultTaxRate,
            TaxSchemeID = _settings.TaxSchemeID,
            InvoiceNumberFormat = _settings.InvoiceNumberFormat,
            NextInvoiceNumber = _settings.NextInvoiceNumber
        };

        Services.AddSingleton<IOnboardingState>(new FakeOnboardingState(settings));

        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<GetStarted_Page>());

        cut.WaitForAssertion(() => Assert.Contains("Tax type", cut.Markup));

        Assert.Contains("Time zone", cut.Markup);
        Assert.DoesNotContain("_timeZoneId", cut.Markup);
        Assert.DoesNotContain("_countryIso", cut.Markup);
    }

    [Fact]
    public void StepTwoBecomesReachableOnceTheContactHasBeenSaved()
    {
        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<GetStarted_Page>());

        cut.WaitForAssertion(() => Assert.Contains("Tax type", cut.Markup));

        var page = cut.FindComponent<GetStarted_Page>().Instance;

        var canVisit = typeof(GetStarted_Page)
            .GetMethod("CanVisit", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(canVisit);
        Assert.False((bool)canVisit!.Invoke(page, new object[] { 2 })!);

        var contactField = typeof(GetStarted_Page)
            .GetField("_contact", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(contactField);
        var contact = (Contact)contactField!.GetValue(page)!;
        contact.ID = 26;

        Assert.True((bool)canVisit.Invoke(page, new object[] { 2 })!);
    }

    [Fact]
    public void BusinessPhoneIsPrefilledFromTheContactWithoutOverwritingADifferentNumber()
    {
        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<GetStarted_Page>());

        cut.WaitForAssertion(() => Assert.Contains("Tax type", cut.Markup));

        var page = cut.FindComponent<GetStarted_Page>().Instance;

        var contactField = typeof(GetStarted_Page)
            .GetField("_contact", BindingFlags.Instance | BindingFlags.NonPublic);
        var companyField = typeof(GetStarted_Page)
            .GetField("_company", BindingFlags.Instance | BindingFlags.NonPublic);
        var prefill = typeof(GetStarted_Page)
            .GetMethod("PrefillCompanyPhoneFromContact", BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(contactField);
        Assert.NotNull(companyField);
        Assert.NotNull(prefill);

        var contact = (Contact)contactField!.GetValue(page)!;
        var company = (Company)companyField!.GetValue(page)!;

        contact.CellPhone = 27791234567;
        company.Phone = null;

        prefill!.Invoke(page, null);
        Assert.Equal(27791234567, company.Phone);

        // The contact number changed while the business number is still the
        // prefilled one, so it follows.
        contact.CellPhone = 27821234567;
        prefill.Invoke(page, null);
        Assert.Equal(27821234567, company.Phone);

        // A deliberately different business number is left alone.
        company.Phone = 27110000000;
        contact.CellPhone = 27831234567;
        prefill.Invoke(page, null);
        Assert.Equal(27110000000, company.Phone);
    }

    [Fact]
    public void SkippingBankingMovesToTheClientStepWithoutValidatingTheForm()
    {
        var tenant = new Tenant
        {
            ID = 19,
            UserId = 7,
            TierID = 1,
            ContactID = 32,
            CompanyID = 19,
            Contact = new Contact
            {
                ID = 32,
                TenantID = 39,
                UserId = 7,
                FirstName = "Karen",
                Surname = "Jacobs",
                Email = "karen@0nline.co.za",
                CellPhone = 27674097045
            },
            Company = new Company
            {
                ID = 19,
                TenantID = 39,
                Name = "Solutions Engineer",
                Address = "1 Main Road",
                AddressCity = "Cape Town",
                CountryCode = "ZA"
            }
        };

        Services.AddSingleton<IOnboardingState>(new FakeOnboardingState(_settings, tenant));

        var cut = Render<CascadingAuthenticationState>(parameters =>
            parameters.AddChildContent<GetStarted_Page>());

        cut.WaitForAssertion(() => Assert.Contains("Banking", cut.Markup));

        var skip = cut.FindAll("button").Single(button => button.TextContent.Trim() == "Skip");
        skip.Click();

        cut.WaitForAssertion(() => Assert.Contains("Client", cut.Markup));
        Assert.DoesNotContain("Account Holder", cut.Markup);
    }

    private sealed class FakeOnboardingState : IOnboardingState
    {
        public FakeOnboardingState(TenantSetting settings, Tenant? tenant = null)
        {
            Settings = settings;
            Tenant = tenant ?? new() { ID = 19, UserId = 7, TierID = 1 };
        }

        public Tenant? Tenant { get; }
        public TenantSetting? Settings { get; }
        public bool IsAuthenticated => true;
        public bool IsComplete => Tenant is { ContactID: not null, CompanyID: not null };
        public bool Loaded => true;
        public string? Error => null;

        public Task<bool> EnsureLoadedAsync(bool force = false) => Task.FromResult(true);
        public void Reset() { }
    }

    private sealed class FakeAuthService : IAuthenticationService
    {
        public Task<Result<UserProfile>> GetUserProfileAsync(string userId)
            => Task.FromResult(Result<UserProfile>.Success(new UserProfile
            {
                UserId = userId,
                Username = "tester",
                Email = "tester@example.com"
            }));

        public Task<Result<UserProfile>> GetUserProfileAsync(ClaimsPrincipal user)
            => GetUserProfileAsync("7");

        public Task<Result<AuthResult>> RegisterAsync(RegisterRequest request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ValidateLoginAsync(LoginRequest request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> UpdateUserProfileAsync(UserProfile userprofile) => throw new NotSupportedException();
        public Task<Result<AuthResult>> SendEmailConfirmationRequestAsync(EmailVerificationRequestSent request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ConfirmEmailAsync(string userId, string token) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ConfirmPhoneNumberAsync(string userId, string token) => throw new NotSupportedException();
        public Task<Result<AuthResult>> SendPasswordResetEmailAsync(PasswordResetRequest request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ChangePasswordAsync(UpdatePasswordRequest request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> SendChangeEmailConfirmationRequestAsync(EmailVerificationRequestSent request) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ChangeEmailAsync(string userId, string token) => throw new NotSupportedException();
        public Task<Result<AuthResult>> AddUserSubscriptionAsync(string userId, string appId, int tenantId, int? tierId, int subscriptionStatusId = 1) => throw new NotSupportedException();
        public Task<Result> RemoveUserSubscriptionAsync(string userId, string appId) => throw new NotSupportedException();
        public Task<Result<string[]>> GetRolesAsync(string userId) => throw new NotSupportedException();
        public Task<bool> IsInRoleAsync(string userId, string role) => throw new NotSupportedException();
        public Task<Result<AuthResult>> AddToRoleAsync(string userId, string rolename) => throw new NotSupportedException();
        public Task<Result<AuthResult>> RemoveFromRoleAsync(string userId, string rolename) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ParseEmailConfirmationTokenAsync(string token) => throw new NotSupportedException();
        public Task<Result<AuthResult>> ParseResetTokenAsync(string token) => throw new NotSupportedException();
        public Result<AuthResult> ParseEmailConfirmationToken(string token) => throw new NotSupportedException();
        public Result<AuthResult> ParseResetToken(string token) => throw new NotSupportedException();
        public Task<Result<AuthResult>> RenewTokenAsync(string currentToken) => throw new NotSupportedException();
    }

    private sealed class UnknownLocationService : ILocationService
    {
        public ValueTask<UserLocation> GetLocationAsync(CancellationToken cancellationToken = default)
            => ValueTask.FromResult(UserLocation.Unknown);
    }

    private sealed class UnusedTenantService : ITenantService
    {
        public Task<Result<Tenant>> AttachProfileAsync(int? contactId, int? companyId) => throw new NotSupportedException();
        public Task<Result<TenantRegistrationResult>> RegisterAsync(Tenant entity) => throw new NotSupportedException();
        public Task<Result<TenantRegistrationResult>> EnsureAsync(string? currentToken = null) => throw new NotSupportedException();
        public Task<Result<Tenant>> CreateOrUpdateAsync(Tenant entity) => throw new NotSupportedException();
        public Task<Result<Tenant?>> GetTenantByUserIdAsync(long userId) => throw new NotSupportedException();
        public Task<Result> CloseAsync(int tenantId) => throw new NotSupportedException();
        public Task<Result> PurgeAsync(int tenantId) => throw new NotSupportedException();
        public Task<Result<Tenant?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Tenant>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Tenant>> CreateAsync(Tenant entity) => throw new NotSupportedException();
        public Task<Result<Tenant>> UpdateAsync(Tenant entity) => throw new NotSupportedException();
        public Task<Result<Tenant?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class UnusedTenantSettingService : ITenantSettingService
    {
        private readonly TenantSetting _settings;

        public UnusedTenantSettingService(TenantSetting settings) => _settings = settings;

        public Task<Result<TenantSetting>> GetForTenantAsync()
            => Task.FromResult(Result<TenantSetting>.Success(_settings));

        public Task<Result<TenantSetting>> EnsureForTenantAsync(int tenantId, long? userId)
            => Task.FromResult(Result<TenantSetting>.Success(_settings));

        public Task<Result<TenantSetting>> SaveAsync(TenantSetting setting) => throw new NotSupportedException();
        public Task<Result<TenantSetting?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<TenantSetting>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
    }

    private sealed class UnusedContactService : IContactService
    {
        public Task<Result<Contact>> CreateAsync(Contact entity) => throw new NotSupportedException();
        public Task<Result<Contact>> UpdateAsync(Contact entity) => throw new NotSupportedException();
        public Task<Result<Contact?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
        public Task<Result<Contact?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Contact>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Contact[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
    }

    private sealed class UnusedCompanyService : ICompanyService
    {
        public Task<Result<Company[]>> ListClientsAsync() => throw new NotSupportedException();
        public Task<Result<Company?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Company>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Company[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<Company>> CreateAsync(Company entity) => throw new NotSupportedException();
        public Task<Result<Company>> UpdateAsync(Company entity) => throw new NotSupportedException();
        public Task<Result<Company?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class UnusedBankAccountService : IBankAccountService
    {
        public Task<Result<BankAccount[]>> GetAllAsync()
            => Task.FromResult(Result<BankAccount[]>.Success(Array.Empty<BankAccount>()));

        public Task<Result<BankAccount?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<BankAccount>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<BankAccount>> CreateAsync(BankAccount entity) => throw new NotSupportedException();
        public Task<Result<BankAccount>> UpdateAsync(BankAccount entity) => throw new NotSupportedException();
        public Task<Result<BankAccount?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class UnusedTenantRateService : ITenantRateService
    {
        public Task<Result<TenantRate[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<TenantRate?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<TenantRate>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<TenantRate>> CreateAsync(TenantRate entity) => throw new NotSupportedException();
        public Task<Result<TenantRate>> UpdateAsync(TenantRate entity) => throw new NotSupportedException();
        public Task<Result<TenantRate?>> DeleteOrDeactivateAsync(int id) => throw new NotSupportedException();
    }

    private sealed class UnusedRateTypeService : IRateTypeService
    {
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync()
            => Task.FromResult(Result<IReadOnlyDictionary<int, string>>.Success(
                new Dictionary<int, string>()));

        public Task<Result<RateType?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<RateType>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<RateType[]>> GetAllAsync() => throw new NotSupportedException();
    }

    private sealed class UnusedInvoiceService : IInvoiceService
    {
        public Task<Result<PageOf<Invoice>>> GetRecentPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<PageOf<Invoice>>> SearchPageAsync(InvoiceSearch search, int page, int pageSize) => throw new NotSupportedException();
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
        public Task<Result<InvoiceNumberPreview>> PeekInvoiceNumberAsync() => throw new NotSupportedException();
        public Task<Result<bool>> InvoiceNumberExistsAsync(string? number, int excludeInvoiceId = 0) => throw new NotSupportedException();
        public Task<Result<decimal?>> LastQuantityAsync(int contactId, int? companyId, short rateTypeId, int excludeInvoiceId = 0) => throw new NotSupportedException();
    }

    private sealed class NoopImageService : IImageService
    {
        public Task<Result<Image?>> DeleteOrDeactivateAsync(int id)
            => Task.FromResult(Result<Image?>.Success());

        public Task<Result<Image>> UploadAndRegisterImageAsync(
            IFormFile file, string category, string caption, bool ispublic)
            => throw new NotSupportedException();

        public Task<Result> RemoveAndDeRegisterImageAsync(int imageId)
            => Task.FromResult(Result.Success());

        public Task<Result<Image?>> GetOneAsync(int id) => throw new NotSupportedException();
        public Task<Result<PageOf<Image>>> GetPageAsync(int page, int pageSize) => throw new NotSupportedException();
        public Task<Result<Image[]>> GetAllAsync() => throw new NotSupportedException();
        public Task<Result<IReadOnlyDictionary<int, string>>> GetLookupAsync() => throw new NotSupportedException();
        public Task<Result<Image>> CreateAsync(Image entity) => throw new NotSupportedException();
        public Task<Result<Image>> UpdateAsync(Image entity) => throw new NotSupportedException();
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
                new[] { new Claim(ClaimTypes.Name, "tester@example.com") }, "test")));

        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(SignedIn);
    }
}
