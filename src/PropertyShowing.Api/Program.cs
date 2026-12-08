using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using PropertyShowing.Api;
using PropertyShowing.Api.Errors;
using PropertyShowing.Infrastructure;
using PropertyShowing.Infrastructure.Persistence;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, services, logger) =>
{
    var configuration = logger.MinimumLevel.Information().Enrich.FromLogContext();
    var sink = services.GetService<Serilog.Core.ILogEventSink>();
    if (sink is null)
    {
        configuration.WriteTo.Console();
    }
    else
    {
        configuration.WriteTo.Sink(sink);
    }
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddApplication();
var databasePath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "property-showing.db");
builder.Services.AddInfrastructure(databasePath);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
    await database.Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging(options =>
{
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        diagnosticContext.Set("TraceId", Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier);
});
app.UseExceptionHandler();
app.UseHttpsRedirection();

app.MapControllers();

app.Run();

public partial class Program { }
