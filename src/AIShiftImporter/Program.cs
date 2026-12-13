using AIShiftImporter.Hosting;
using AIShiftImporter.Persistence;
using AIShiftImporter.Routing;

var builder = WebApplication.CreateBuilder(args);
builder.AddImporter();
var app = builder.Build();
await app.Services.GetRequiredService<IDatabaseInitializer>().InitializeAsync(app.Lifetime.ApplicationStopping);
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health", () => Results.Ok());
app.MapImports();
app.MapSchedule();
app.MapBilling();
app.MapSettings();
await app.RunAsync();
