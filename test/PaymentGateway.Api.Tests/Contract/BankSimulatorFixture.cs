using System.Net;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace PaymentGateway.Api.Tests.Contract;

public sealed class BankSimulatorFixture : IAsyncLifetime
{
    private const int ImposterPort = 8080;

    private readonly IContainer _container = new ContainerBuilder("bbyars/mountebank:2.8.1")
        .WithResourceMapping(DirectoryPath.Of(FindImpostersDirectory()), DirectoryPath.Of("/imposters/"))
        .WithCommand("--configfile", "/imposters/bank_simulator.ejs", "--allowInjection")
        .WithPortBinding(ImposterPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request
            .ForPort(ImposterPort)
            .ForPath("/")
            .ForStatusCode(HttpStatusCode.BadRequest)))
        .Build();

    public Uri BaseUrl => new($"http://{_container.Hostname}:{_container.GetMappedPublicPort(ImposterPort)}/");

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private static string FindImpostersDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string imposters = Path.Combine(directory.FullName, "imposters");
            if (File.Exists(Path.Combine(imposters, "bank_simulator.ejs")))
            {
                return imposters;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the imposters folder containing bank_simulator.ejs.");
    }
}
