using Aspire.Hosting.Azure;
using Aspire.Hosting.Dotnet;
using Azure.Provisioning.AppContainers;
using Azure.Provisioning.OperationalInsights;

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

// The resource group and registry belong to azure-org, so we only point at them. Names live in user secrets to
// keep the tenant out of git, and aspire run ignores them.
IResourceBuilder<ParameterResource> acrName = builder.AddParameter("acrName");
IResourceBuilder<ParameterResource> acrResourceGroup = builder.AddParameter("acrResourceGroup");

IResourceBuilder<AzureContainerRegistryResource> acr = builder.AddAzureContainerRegistry("acr")
    .PublishAsExisting(acrName, acrResourceGroup);

builder.AddAzureContainerAppEnvironment("aca")
    .WithAzureContainerRegistry(acr)
    .ConfigureInfrastructure(infra =>
    {
        // An uncapped workspace is the easiest way to blow the budget, so this matches the org's cap.
        OperationalInsightsWorkspace logs = infra.GetProvisionableResources().OfType<OperationalInsightsWorkspace>()
            .Single();
        logs.RetentionInDays = 30;
        logs.WorkspaceCapping = new OperationalInsightsWorkspaceCapping { DailyQuotaInGB = 0.1 };
    });

// TCP ingress can't wake Valkey from zero, so it's pinned to one replica. A second would just be
// another empty cache.
IResourceBuilder<ValkeyResource> cache = builder.AddValkey("cache")
    .PublishAsAzureContainerApp((_, app) => Size(app, 1, 1));

// These scale to zero, so hit them once before the demo or the first request drags.
IResourceBuilder<DotnetProjectResource> mcpserver = builder.AddDotnetProject(
        "mcpserver", "../Banguat.ExchangeRates.McpServer/Banguat.ExchangeRates.McpServer.csproj")
    .WithReference(cache)
    .PublishAsAzureContainerApp((_, app) => Size(app, 0));

IResourceBuilder<DotnetProjectResource> api = builder.AddDotnetProject(
        "api", "../Banguat.ExchangeRates.Api/Banguat.ExchangeRates.Api.csproj")
    .WithReference(cache)
    .PublishAsAzureContainerApp((_, app) => Size(app, 0));

IResourceBuilder<DotnetProjectResource> gateway = builder.AddDotnetProject(
        "gateway", "../Banguat.ExchangeRates.Gateway/Banguat.ExchangeRates.Gateway.csproj")
    .WithReference(api)
    .WithReference(mcpserver)
    .WithExternalHttpEndpoints()
    .PublishAsAzureContainerApp((_, app) => Size(app, 0));

// Deployed, every connection comes from the Container Apps ingress. The gateway rate limits per client, so it has to
// take the client address from X-Forwarded-For. Not locally, where no proxy sets it and anyone could fake it.
if (builder.ExecutionContext.IsPublishMode)
{
    gateway.WithEnvironment("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true");
}

// Passed through so a changed limit is part of the deployment and survives the next one. Unset, the gateway keeps its
// default.
string? permitsPerMinute = builder.Configuration["RateLimiting:PermitsPerMinute"];
if (permitsPerMinute is not null)
{
    gateway.WithEnvironment("RateLimiting__PermitsPerMinute", permitsPerMinute);
}

await builder.Build().RunAsync();

// Aspire's defaults land around $40 a month here; this keeps it near the free grant.
static void Size(ContainerApp app, int minReplicas, int maxReplicas = 2)
{
    app.Template.Scale.MinReplicas = minReplicas;
    app.Template.Scale.MaxReplicas = maxReplicas;

    ContainerAppContainer container = app.Template.Containers.Single().Value!;
    container.Resources.Cpu = 0.25;
    container.Resources.Memory = "0.5Gi";
}