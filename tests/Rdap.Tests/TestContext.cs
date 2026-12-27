using Rdap.Bootstrap;

namespace Rdap.Tests;

/// <summary>
/// A client wired to a <see cref="FakeServer"/> with the test bootstrap files.
/// </summary>
public sealed class TestContext : IDisposable
{
    public TestContext(Action<RdapClientOptions>? configure = null, IBootstrapStore? store = null, bool withBootstrap = true)
    {
        Server = new FakeServer();
        if (withBootstrap)
        {
            Server.WithBootstrap();
        }

        Http = new HttpClient(Server);
        Time = new ManualTimeProvider();
        Bootstrap = new RdapBootstrap(store, Time);
        var options = new RdapClientOptions { BootstrapBaseUri = new Uri(FakeServer.BootstrapBase) };
        configure?.Invoke(options);
        Client = new RdapClient(Http, options, Bootstrap);
    }

    public FakeServer Server { get; }

    public HttpClient Http { get; }

    public ManualTimeProvider Time { get; }

    public RdapBootstrap Bootstrap { get; }

    public RdapClient Client { get; }

    public void Dispose()
    {
        Client.Dispose();
        Http.Dispose();
    }
}
