using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TaskManager.Api.Infrastructure;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddClientInfo(configuration);

        services.AddJwtAuthentication();
        services.AddFrontendCors(configuration);

        return services;
    }

    private static void AddClientInfo(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ClientInfoOptions>(configuration.GetSection(ClientInfoOptions.SectionName));
        services.AddScoped<IRequestContext, HttpRequestContext>();

        // Behind a proxy the connection comes from the proxy, not from the user. The middleware swaps
        // in the address the proxy reports, but only for the proxies listed in the configuration.
        // (The machine itself is always trusted, which is what a proxy on the same host needs.)
        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ClientInfoOptions>>((forwarded, clientInfoOptions) =>
            {
                var clientInfo = clientInfoOptions.Value;

                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                forwarded.ForwardLimit = clientInfo.ForwardLimit;

                foreach (var proxy in clientInfo.KnownProxies)
                {
                    forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
                }

                foreach (var network in clientInfo.KnownNetworks)
                {
                    forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                }
            });
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorization();

        // Configured from JwtOptions so tokens are validated with exactly the settings used to issue them.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep the original claim names ("sub", "email") instead of the legacy XML-style ones.
                bearer.MapInboundClaims = false;
                bearer.Events = new JwtBearerEvents { OnTokenValidated = AccountStateValidator.ValidateAsync };
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RoleClaimType = JwtTokenGenerator.RoleClaimType,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });
    }

    private static void AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()));
    }
}
