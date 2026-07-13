using System.Text.Json;
using System.Text.Json.Serialization;
using Loanbook.Api.Common;
using Loanbook.Api.Features.Facilities;
using Loanbook.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddDbContext<LoanbookDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Loanbook")));

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Loanbook API v1");
    });
}

app.MapGet("/", () => "Hello World!");
app.MapFacilities();

app.Run();

public partial class Program { }
