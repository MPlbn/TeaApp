using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Net;
using TeaApp.Api.Data;
using TeaApp.Api.Models;
using TeaApp.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography.X509Certificates;
using TeaApp.Api.Services.Requests;
using TeaApp.Api.Services.Requests.Handlers;
using TeaApp.Api.Services.Requests.Mappers;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

const int LOGIN_LIMIT = 10;
const int REGISTER_LIMIT = 5;
const int REFRESH_LIMIT = 30;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

if (builder.Environment.IsProduction()) {
    builder.Services
        .Configure<ForwardedHeadersOptions>(options => {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardedForHeaderName = "CF-Connecting-IP";
            options.ForwardLimit = 1;

            var proxyIp = builder.Configuration["Cloudflare:ProxyIp"]
            ?? throw new InvalidOperationException("Cloudflare:ProxyIp is not configured");

            options.KnownProxies.Add(IPAddress.Parse(proxyIp));
        });
}

if (!builder.Environment.IsEnvironment("Testing")) {

    builder.Services.AddRateLimiter(options => {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        options.AddPolicy("LoginPolicy", context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions {
                    PermitLimit = LOGIN_LIMIT,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }
            )
        );

        options.AddPolicy("RegisterPolicy", context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions {
                    PermitLimit = REGISTER_LIMIT,
                    Window = TimeSpan.FromHours(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }
            )
        );

        options.AddPolicy("RefreshPolicy", context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions {
                    PermitLimit = REFRESH_LIMIT,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }
            )
        );
    });
}


builder.Services.AddControllers();

builder.Services.AddScoped<TokenService>();

//Here all Request handlers to be added
builder.Services.AddScoped<IRequestHandler, PublishRequestHandler>();
builder.Services.AddScoped<IRequestCreationHandler, PublishRequestCreationHandler>();

//Here all Request mappers to be added
builder.Services.AddScoped<IRequestResponseMapper, PublishRequestResponseMapper>();
builder.Services.AddScoped<RequestService>();

//Hosted services
builder.Services.AddHostedService<RefreshTokenCleanupService>();

builder.Services.AddHostedService<RequestCleanupService>();

builder.Services.AddDbContext<TeaDbContext>
(options => options.UseNpgsql(
    builder.Configuration.GetConnectionString("TeaDatabase")
));

builder.Services
    .AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<TeaDbContext>();

builder.Services
    .AddAuthentication(options => {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options => {
        options.TokenValidationParameters = new TokenValidationParameters {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options => {
    options.AddPolicy("TeaAppPolicy", policy => {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});


if (builder.Environment.IsEnvironment("Testing")) {
    builder.Services.AddDataProtection().SetApplicationName("TeaApp.Tests");
}
else {
    var certificatePassword = builder.Configuration["DP_CERT_PASSWORD"]
        ?? throw new InvalidOperationException("DP_CERT_PASSWORD is not configured.");

    var certificatePath = builder.Configuration["DP_CERT_PATH"]
    ?? throw new InvalidOperationException("DP_CERT_PATH is not configured.");

    var certificate = X509CertificateLoader.LoadPkcs12FromFile(
        certificatePath,
        certificatePassword,
        X509KeyStorageFlags.EphemeralKeySet
    );

    builder.Services
        .AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo("/app/DataProtection-Keys"))
        .ProtectKeysWithCertificate(certificate)
        .SetApplicationName("TeaApp");
}

var app = builder.Build();

if (app.Environment.IsEnvironment("Testing")) {
    using var scope = app.Services.CreateScope();

    var dbContext = scope.ServiceProvider.GetRequiredService<TeaDbContext>();
    await dbContext.Database.MigrateAsync();
}

using (var scope = app.Services.CreateScope()) {
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    string[] roles = ["User", "Admin"];

    foreach (var role in roles) {
        if (!await roleManager.RoleExistsAsync(role)) {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }
}

if (app.Environment.IsDevelopment()) {
    app.MapOpenApi();

    app.UseSwaggerUI(options => {
        options.SwaggerEndpoint("/openapi/v1.json", "TeaApp API v1");
    });
}
if (app.Environment.IsProduction()) {
    app.UseForwardedHeaders();
}

app.UseExceptionHandler(errorApp => {
    errorApp.Run(async context => {
        var exceptionFeature = context.Features.Get<IExceptionHandlerPathFeature>();

        var logger = context.RequestServices
            .GetRequiredService<ILogger<Program>>();

        logger.LogError(
            exceptionFeature?.Error,
            "Unhandled exception occurred while processing request {Method} {Path}. TraceId: {TraceId}",
            context.Request.Method,
            context.Request.Path,
            context.TraceIdentifier
        );

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            new ProblemDetails {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = $"An error occurred while processing your request. Reference: {context.TraceIdentifier}"
            }
        );
    });
});

app.UseHttpsRedirection();

app.UseRouting();

app.UseCors("TeaAppPolicy");

app.UseAuthentication();

if (!app.Environment.IsEnvironment("Testing")) {
    app.UseRateLimiter();
}

app.UseAuthorization();

app.MapControllers();

if (app.Environment.IsEnvironment("Testing")) {
    app.MapGet("/test/throw", () => {
        throw new InvalidOperationException("Sensitive exception details");
    });
}

app.Run();

public partial class Program { }