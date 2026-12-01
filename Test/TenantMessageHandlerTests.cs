using System.Net;
using _0nline.Biller.Wasm.Client.Auth;
using _0nline.Shared.Client.Services;

namespace _0nline.Biller.Test;

/// <summary>
/// The tenant guard answers "which workspace is this?" — not "are you signed in?".
/// A session expiry clears the session first, so TenantId is 0 when the other
/// in-flight requests reach the guard; that is not a registration problem and must
/// not raise the registration prompt next to the session-expired message.
/// </summary>
public class TenantMessageHandlerTests
{
    private const string Prompt = "Please complete the registration process to continue.";

    [Fact]
    public async Task AnExpiredSessionDoesNotAskTheUserToRegister()
    {
        var session = new UserSession();
        session.Initialize(7, "biller", 19);

        var prompts = 0;
        session.OnTenantRequired += _ => prompts++;

        session.RaiseSessionExpired("Your session has expired.");

        var transport = new CountingHandler(HttpStatusCode.Unauthorized);
        using var client = Client(session, transport);

        var response = await client.GetAsync("https://localhost/api/biller/invoice");

        Assert.Equal(0, prompts);
        Assert.Equal(1, transport.Calls);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ASignedInUserWithoutATenantIsStillAskedToRegister()
    {
        var session = new UserSession();
        session.Initialize(7, "biller");   // registered, but no tenantId claim yet

        var message = string.Empty;
        session.OnTenantRequired += m => message = m;

        var transport = new CountingHandler(HttpStatusCode.OK);
        using var client = Client(session, transport);

        var response = await client.GetAsync("https://localhost/api/biller/invoice");

        Assert.Equal(Prompt, message);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, transport.Calls);
    }

    [Fact]
    public void AnExpiredSessionIsAnnouncedOnlyOnce()
    {
        var session = new UserSession();
        session.Initialize(7, "biller", 19);

        var announcements = 0;
        session.OnSessionExpired += _ => announcements++;

        session.RaiseSessionExpired("Your session has expired.");
        session.RaiseSessionExpired("Your session has expired.");

        Assert.Equal(1, announcements);
    }

    private static HttpClient Client(UserSession session, HttpMessageHandler transport)
        => new(new TenantMessageHandler(session) { InnerHandler = transport });

    private sealed class CountingHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;

        public CountingHandler(HttpStatusCode status) => _status = status;

        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(_status));
        }
    }
}
