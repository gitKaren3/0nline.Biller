using _0nline.Biller.DL.Contract.Interfaces;
using _0nline.Biller.DL.Contract.Models;
using _0nline.Biller.DL.Contract.Models.db;
using _0nline.Biller.Wasm.Client.Auth;
using _0nline.Shared.Client.Services;
using _0nline.Shared.Contract;
using _0nline.Shared.Contract.Models;
using Microsoft.AspNetCore.Components.Authorization;

namespace _0nline.Biller.Wasm.Client.State
{
    /// <summary>
    /// The tenant the signed-in user is working in, and whether its profile is
    /// complete. Onboarding and the dashboard both need that answer, and it must be
    /// the same answer: a first login creates the tenant before any form is shown,
    /// so "no tenant" is not the onboarding condition.
    /// </summary>
    public interface IOnboardingState
    {
        Tenant? Tenant { get; }
        TenantSetting? Settings { get; }

        bool IsAuthenticated { get; }

        /// <summary>Both the tenant's own contact and company are attached.</summary>
        bool IsComplete { get; }

        /// <summary>The last load reached an answer (even if it was an error).</summary>
        bool Loaded { get; }

        string? Error { get; }

        /// <summary>
        /// Resolves the tenant, creating it on first login, and adopts the refreshed
        /// token before any tenant-scoped call is made.
        /// </summary>
        Task<bool> EnsureLoadedAsync(bool force = false);

        /// <summary>Drops the cached answer so the next call re-reads it.</summary>
        void Reset();
    }

    public sealed class OnboardingState : IOnboardingState
    {
        private readonly AuthenticationStateProvider _authState;
        private readonly ITenantService _tenants;
        private readonly ITenantSettingService _settings;
        private readonly TenantSettingState _settingsState;
        private readonly UserSession _session;

        private Task<bool>? _loading;

        public OnboardingState(
            AuthenticationStateProvider authState,
            ITenantService tenants,
            ITenantSettingService settings,
            TenantSettingState settingsState,
            UserSession session)
        {
            _authState = authState;
            _tenants = tenants;
            _settings = settings;
            _settingsState = settingsState;
            _session = session;
        }

        public Tenant? Tenant { get; private set; }
        public TenantSetting? Settings { get; private set; }
        public bool IsAuthenticated { get; private set; }
        public bool Loaded { get; private set; }
        public string? Error { get; private set; }

        public bool IsComplete => Tenant is { ContactID: not null, CompanyID: not null };

        public async Task<bool> EnsureLoadedAsync(bool force = false)
        {
            if (force)
                Reset();

            if (Loaded)
                return Error is null;

            if (_loading is not null)
                return await _loading;

            _loading = LoadAsync();

            try
            {
                return await _loading;
            }
            finally
            {
                _loading = null;
            }
        }

        public void Reset()
        {
            Tenant = null;
            Settings = null;
            Error = null;
            Loaded = false;
            _settingsState.Clear();
        }

        private async Task<bool> LoadAsync()
        {
            var auth = await _authState.GetAuthenticationStateAsync();
            IsAuthenticated = auth.User.Identity?.IsAuthenticated == true;

            if (!IsAuthenticated)
            {
                Loaded = true;
                return false;
            }

            try
            {
                if (_session.TenantId <= 0)
                {
                    if (!await EnsureTenantAsync())
                        return false;
                }
                else if (!await LoadTenantAsync(_session.TenantId))
                {
                    // The token may point at a workspace that was closed or purged.
                    // Clear it and let ensure create or recover one.
                    _session.UpdateTenant(0);

                    if (!await EnsureTenantAsync())
                        return false;
                }

                await LoadSettingsAsync();
                Loaded = true;

                return Error is null;
            }
            catch (Exception ex)
            {
                Error = $"We could not load your workspace. ({ex.Message})";
                Loaded = true;
                return false;
            }
        }

        private async Task<bool> EnsureTenantAsync()
        {
            bool needsToken = _session.TenantId <= 0;
            var result = await _tenants.EnsureAsync();

            if (!result.Successful || result.Value is not TenantRegistrationResult registration)
            {
                Error = Describe(result, "Your workspace could not be prepared. Please try again.");
                Loaded = true;
                return false;
            }

            if (!string.IsNullOrEmpty(registration.Token))
            {
                if (_authState is JwtAuthStateProvider jwt)
                    await jwt.NotifyUserAuthenticationAsync(registration.Token);
                else
                    _session.UpdateTenant(registration.Tenant.ID);
            }
            else if (needsToken)
            {
                // A form whose writes would be rejected for a missing tenantId
                // claim is worse than an explicit retry.
                Error = "Your session could not be linked to a workspace. Please sign in again.";
                Loaded = true;
                return false;
            }

            Tenant = registration.Tenant;

            // Re-read with the adopted token so logo/image augmentation runs.
            var loaded = await _tenants.GetOneAsync(_session.TenantId);
            if (loaded.Successful && loaded.Value is Tenant augmented)
                Tenant = augmented;

            return true;
        }

        private async Task<bool> LoadTenantAsync(int tenantId)
        {
            var result = await _tenants.GetOneAsync(tenantId);

            if (result.Successful && result.Value is Tenant tenant)
            {
                Tenant = tenant;
                return true;
            }

            if (result.IsNone || result.ErrorCode == ErrorCode.Unauthorized)
                return false;

            Error = Describe(result, "We could not load your workspace. Please try again.");
            Loaded = true;
            return false;
        }

        private async Task LoadSettingsAsync()
        {
            try
            {
                var result = await _settings.GetForTenantAsync();
                if (result.Successful && result.Value is TenantSetting settings)
                {
                    Settings = settings;
                    _settingsState.Set(settings);
                }
            }
            catch
            {
                // Settings are a dashboard detail, not a reason to fail onboarding.
            }
        }

        private static string Describe(Result result, string fallback)
            => result.Errors.FirstOrDefault()
                ?? (!string.IsNullOrWhiteSpace(result.Message) ? result.Message : fallback);
    }
}
