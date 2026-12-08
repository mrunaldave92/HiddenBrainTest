using Microsoft.EntityFrameworkCore;
using PropertyShowing.Api;
using PropertyShowing.Infrastructure;
using PropertyShowing.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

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

app.UseHttpsRedirection();

app.MapControllers();

app.Run();

public partial class Program { }
