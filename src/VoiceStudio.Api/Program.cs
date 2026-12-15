using System.Text.Json;
using System.Text.Json.Serialization;
using VoiceStudio.Api;
using VoiceStudio.Api.Agents;
using VoiceStudio.Api.Projects;
using VoiceStudio.Api.Speech;
using VoiceStudio.Application;
using VoiceStudio.Infrastructure;
using VoiceStudio.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<VoiceoverWorker>();
builder.Services.AddAgentAccess<VoiceoverTools>("voice-studio", VoiceoverTools.Instructions);

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<LocalPagesOnly>();
app.MapDefaultEndpoints();
app.MapOpenApi();
app.MapSpeechEndpoints();
app.MapProjectEndpoints();
app.MapAgentAccess();

await app.RunAsync();
