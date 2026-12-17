using System.Text.Json;
using System.Text.Json.Serialization;
using VoiceStudio.Application.Cloning;
using VoiceStudio.Infrastructure.Cloning;
using VoiceStudio.Lab.Api;
using VoiceStudio.Lab.Api.Agents;
using VoiceStudio.Lab.Api.Cloning;
using VoiceStudio.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(
    new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
builder.Services.AddCloning();
builder.Services.AddCloningInfrastructure(builder.Configuration);
builder.Services.AddHostedService<CloneWorker>();
builder.Services.AddOpenApi();
builder.Services.AddAgentAccess<CloningTools>("voice-lab", CloningTools.Instructions);

var app = builder.Build();

app.UseMiddleware<LocalPagesOnly>();
app.UseMiddleware<LabErrors>();
app.MapDefaultEndpoints();
app.MapOpenApi();
app.MapLabEndpoints();
app.MapAgentAccess();

await app.RunAsync();
