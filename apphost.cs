#!/usr/bin/env dotnet
#:package Aspire.Hosting.AppHost@17.0.1
#:package Aspire.Hosting.Dotnet@17.0.1
#:package Aspire.Hosting.Foundry@17.0.1-preview.1.26602.2
#:package Aspire.Hosting.JavaScript@17.0.1
#:package Aspire.Hosting.PostgreSQL@17.0.1
#:package Aspire.Hosting.Python@17.0.1
#:package Aspire.Hosting.RabbitMQ@17.0.1
#:package Aspire.Hosting.Redis@17.0.1
#:property AspireUseCliBundle=true
#:property UserSecretsId=aspireland-metroops-local
#:property TreatProjectReferencesAsResources=false
#:project src/MetroOps.Contracts/MetroOps.Contracts.csproj
#:include apphost.shared.cs

var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
{
    Args = args,
    DashboardApplicationName = "Aspireland MetroOps"
});
MetroOpsAppHost.Configure(builder);
builder.Build().Run();
