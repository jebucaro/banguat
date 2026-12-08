using Banguat.ExchangeRates.Api.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Banguat.ExchangeRates.Api.Tests.Pipeline;

public class EndpointRegistrationTests
{
    [Fact]
    public void AddApiEndpoints_Should_RegisterEveryEndpointType()
    {
        ServiceCollection services = new();

        services.AddApiEndpoints();

        ServiceDescriptor[] descriptors = services.Where(d => d.ServiceType == typeof(IEndpoint)).ToArray();
        HashSet<Type?> registered = descriptors.Select(d => d.ImplementationType).ToHashSet();
        HashSet<Type?> expected = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(type => typeof(IEndpoint).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false })
            .ToHashSet<Type?>();

        Assert.Equal(expected, registered);
        Assert.Equal(expected.Count, descriptors.Length);
        Assert.All(descriptors, d => Assert.Equal(ServiceLifetime.Singleton, d.Lifetime));
    }
}