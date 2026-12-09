using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using UsersOrders.Api.Caching;
using UsersOrders.Api.Data;
using UsersOrders.Api.Errors;
using UsersOrders.Api.Repositories;
using UsersOrders.Api.Services;

// Must be called before anything touches Mongo
MongoContext.RegisterConventions();

var builder = WebApplication.CreateBuilder(args);

// ---------- MongoDB ----------
builder.Services.Configure<MongoSettings>(builder.Configuration.GetSection("Mongo"));
// MongoClient is thread-safe and holds the connection pool -> one per app (singleton)
builder.Services.AddSingleton<IMongoClient>(sp =>
    MongoContext.CreateClient(sp.GetRequiredService<IOptions<MongoSettings>>().Value));
builder.Services.AddSingleton<MongoContext>();

// ---------- Redis cache ----------
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis");
    options.InstanceName = "usersorders:";
});
builder.Services.AddSingleton<ICacheService, RedisCacheService>();

// ---------- App layers ----------
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IOrderService, OrderService>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

// Every response says which API instance served it (to see Nginx load balancing).
// OnStarting so the header survives error responses too.
var instanceName = builder.Configuration["INSTANCE_NAME"] ?? Environment.MachineName;
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Instance"] = instanceName;
        return Task.CompletedTask;
    });
    await next();
});

app.MapOpenApi();          // /openapi/v1.json
app.MapControllers();

app.Run();

// Lets the integration tests start the API in memory (WebApplicationFactory<Program>)
public partial class Program;
