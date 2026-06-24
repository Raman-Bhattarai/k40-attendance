using Microsoft.AspNetCore.HttpOverrides;
using Serilog;
using Services;
using Services.Interface;
using Services.Service;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
// This generates log file that helps to find if the device has actually connected to the server.
// Controller generates log for ever success or fail after connection.
// After the system has been properly generated then logging can be commented out or disabled.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(
        path: "Logs/log-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        shared: true)
    .CreateLogger();

builder.Host.UseSerilog();

// Only useful when hosting inside IIS not for Nginx
//builder.Services.Configure<IISServerOptions>(options =>
//{
//    options.AutomaticAuthentication = true;
//});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});


builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;

        options.JsonSerializerOptions.DefaultIgnoreCondition =
            System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressModelStateInvalidFilter = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddMemoryCache();

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<IK40DeviceInterface, K40DeviceService>();
builder.Services.AddScoped<IK40CommandInterface, K40CommandService>();
builder.Services.AddScoped<IK40CommandResultInterface, K40CommandResultService>();
builder.Services.AddScoped<IK40CommandRepository, K40CommandRepository>();

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Comment this line before build. This is for local connection not for server connection.
builder.WebHost.UseUrls("http://0.0.0.0:5055");

//builder.WebHost.UseUrls("http://*:7744");

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllOrigins", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseForwardedHeaders();

app.UseCors("AllowAllOrigins");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthorization();
app.MapControllers();

app.MapGet("/", (ILogger<Program> logger, HttpContext context) =>
{
    logger.LogInformation(
        "Connection from {Ip}",
        context.Connection.RemoteIpAddress);

    return Results.Text("OK", "text/plain");
});

app.Run();