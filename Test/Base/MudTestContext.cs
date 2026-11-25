using _0nline.Biller.Wasm.Client.DL;
using _0nline.Biller.DL.Contract.Models.db;
using _0nline.Shared.Client.Services;
using _0nline.Shared.Contract.Client.Interfaces;
using _0nline.Shared.Location;
using _0nline.Shared.Phone;
using _0nline.Shared.Location.Interfaces;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;


namespace _0nline.Biller.Test.Base
{
    public abstract class MudTestContext : BunitContext, IAsyncDisposable
    {
        protected MudTestContext()
        {
            Services.AddMudServices();
            Services.AddSingleton(TimeProvider.System);
            Services.AddBlazoredLocalStorage();
            Services.AddSingleton<IPhoneNumberService, PhoneNumberService>();
            Services.AddSingleton<ICountryCatalog>(CountryCatalog.Default);
            Services.AddSingleton<ICurrencyCatalog>(CurrencyCatalog.Default);
            Services.AddSingleton(TimeZoneCountryMap.Default);
            Services.AddSingleton<IImageUploadService<Image>, ImageServiceClient>();

            // Stub out common MudBlazor JSInterop calls
            JSInterop.SetupVoid("mudElementRef.addOnBlurEvent", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudElementRef.addOnFocusEvent", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudElementRef.addOnClickEvent", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudElementRef.removeOnBlurEvent", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudElementRef.removeOnFocusEvent", _ => true).SetVoidResult();

            JSInterop.SetupVoid("mudPointerEventsNone.listenForPointerEvents", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPointerEventsNone.cancelListener", _ => true).SetVoidResult();

            JSInterop.SetupVoid("mudPopover.initialize", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPopover.open", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPopover.close", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPopover.connect", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPopover.disconnect", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudPopover.dispose", _ => true).SetVoidResult();

            JSInterop.SetupVoid("mudResizeObserver.observe", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudResizeObserver.unobserve", _ => true).SetVoidResult();

            JSInterop.SetupVoid("mudScrollManager.scrollTo", _ => true).SetVoidResult();

            JSInterop.SetupVoid("mudKeyInterceptor.connect", _ => true).SetVoidResult();
            JSInterop.SetupVoid("mudKeyInterceptor.disconnect", _ => true).SetVoidResult();

        }

        public new async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            GC.SuppressFinalize(this);
        }
    }

}
