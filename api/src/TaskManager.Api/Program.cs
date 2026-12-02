using Scalar.AspNetCore;
using TaskManager.Api;
using TaskManager.Application;
using TaskManager.Infrastructure;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

// Composition root: the only place where all layers are wired together.
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddPresentation(builder.Configuration);

var app = builder.Build();

// First, so that everything after it (logging, the activity log) sees the real client address.
app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    // Demo convenience: create the schema and the seeded demo user on first run.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync();

    // Same idea for the photo storage: create the bucket in the local emulator when it is missing.
    await scope.ServiceProvider.GetRequiredService<StorageInitializer>().EnsureCreatedAsync();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Exposed so the integration tests can host the API in memory.
public partial class Program;
