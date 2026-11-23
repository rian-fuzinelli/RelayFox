using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using RelayFox.Api.Modules.Collections;
using RelayFox.Api.Modules.Environments;
using RelayFox.Api.Modules.Identity;
using RelayFox.Api.Modules.Mocks;
using RelayFox.Api.Modules.Replay;
using RelayFox.Api.Modules.Timeline;
using RelayFox.Api.Modules.Requests;
using RelayFox.Api.Modules.Webhooks;
using RelayFox.Api.Modules.Workspaces;
using RelayFox.Api.Shared.Hosting;
using RelayFox.Api.Shared.Messaging;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Retention;
using RelayFox.Api.Shared.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IIntegrationEventPublisher, InProcessEventPublisher>();
builder.Services.AddPersistence();
builder.Services.AddDataProtection()
    .SetApplicationName("RelayFox")
    .PersistKeysToDbContext<RelayFoxDbContext>();
builder.Services.AddWebhooksModule(builder.Configuration);
builder.Services.AddIdentityModule();
builder.Services.AddWorkspacesModule();
builder.Services.AddEnvironmentsModule();
builder.Services.AddRequestsModule();
builder.Services.AddCollectionsModule();
builder.Services.AddMocksModule();
builder.Services.AddReplayModule();
builder.Services.AddTimelineModule();
builder.Services.AddRelayFoxForwardedHeaders(builder.Configuration);
builder.Services.AddRelayFoxHealthChecks();
builder.Services.AddRetention(builder.Configuration);

builder.Services.AddSecurityHardening(builder.Configuration);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseSecurityHardening();
app.UseAuthentication();
app.UseAuthorization();
app.UseWorkspaceCredentials();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.ApplyMigrationsAsync();
}

app.MapRelayFoxHealthChecks();

app.MapWebhooksModule();
app.MapIdentityModule();
app.MapWorkspacesModule();
app.MapEnvironmentsModule();
app.MapRequestsModule();
app.MapCollectionsModule();
app.MapMocksModule();
app.MapReplayModule();
app.MapTimelineModule();

await app.RunAsync();

public partial class Program;
