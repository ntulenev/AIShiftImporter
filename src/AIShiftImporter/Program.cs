using AIShiftImporter.Hosting;
using AIShiftImporter.Persistence;
using AIShiftImporter.Routing;

var builder = WebApplication.CreateBuilder(args);
builder.AddImporter();
var app = builder.Build();
await app.Services.GetRequiredService<ImportStore>().InitializeAsync(app.Lifetime.ApplicationStopping);
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health", () => Results.Ok());
app.MapImports();
await app.RunAsync();

/// <summary>Exposes the application entry point to the HTTP test host.</summary>
public partial class Program;
