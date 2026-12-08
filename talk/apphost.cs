#!/usr/bin/env dotnet
#:package Aspire.Hosting.AppHost@17.0.0
#:package Aspire.Hosting.Dotnet@17.0.0
#:package Aspire.Hosting.Foundry@17.0.0-preview.1.26567.5
#:package Aspire.Hosting.JavaScript@17.0.0
#:package Aspire.Hosting.PostgreSQL@17.0.0
#:package Aspire.Hosting.Python@17.0.0
#:package Aspire.Hosting.RabbitMQ@17.0.0
#:package Aspire.Hosting.Redis@17.0.0
#:property AspireUseCliBundle=true
#:property UserSecretsId=aspireland-metroops-talk-local
#:property TreatProjectReferencesAsResources=false
#:project ../src/MetroOps.Contracts/MetroOps.Contracts.csproj
#:include ../apphost.shared.cs

var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
{
    Args = args,
    DashboardApplicationName = "Aspireland MetroOps"
});
MetroOpsAppHost.Configure(builder);
builder.Build().Run();

// TODO: Remove this temporary host when https://github.com/microsoft/aspire/pull/20950 is available
// in the Aspire version this repository supports, and select these resources with launch groups.
