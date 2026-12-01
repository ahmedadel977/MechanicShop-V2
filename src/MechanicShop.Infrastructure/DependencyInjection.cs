using MechanicShop.Application.Common.Interfaces;

using MechanicShop.Infrastructure.Date;
using MechanicShop.Infrastructure.Date.Interceptors;
using MechanicShop.Infrastructure.identity;
using MechanicShop.Infrastructure.identity.policies;
using MechanicShop.Infrastructure.Realtime;
using MechanicShop.Infrastructure.Services;
using MechanicShop.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Security.Claims;
using MechanicShop.Infrastructure.BackgroundJobs;
using StackExchange.Redis;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailSettings>(
        configuration.GetSection("EmailSettings"));






        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentBranchContext, CurrentBranchContext>();
        services.AddScoped<ICurrentEmployeeAccess, CurrentEmployeeAccessService>();
        services.AddScoped<IEmployeeAccountService, EmployeeAccountService>();

        var connectionString = configuration.GetConnectionString("DefaultConnection");


        ArgumentNullException.ThrowIfNull(connectionString);
        

        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();


        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());
            options.UseSqlServer(connectionString);
        });
        services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        name: "sqlserver",
        tags: ["database", "ready"]);

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());


        var jwtSettingsSection = configuration.GetSection("JwtSettings");
        services.AddOptions<JwtSettings>()
            .Bind(jwtSettingsSection)
            .Validate(settings => settings.IsValid,
                "JwtSettings requires a signing key of at least 32 UTF-8 bytes, a non-empty issuer and audience, and a token lifetime from 1 to 1440 minutes.")
            .ValidateOnStart();

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer(options =>
            {
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"].ToString();
                        if (!string.IsNullOrEmpty(accessToken)
                            && context.HttpContext.Request.Path.StartsWithSegments("/hubs/workorders"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<Microsoft.Extensions.Options.IOptions<JwtSettings>>((options, jwtOptions) =>
                {
                    var jwtSettings = jwtOptions.Value;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.Zero,
                        ValidateIssuerSigningKey = true,
                        RequireSignedTokens = true,
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        ValidIssuer = jwtSettings.Issuer,
                        ValidAudience = jwtSettings.Audience,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                        NameClaimType = ClaimTypes.NameIdentifier,
                        RoleClaimType = ClaimTypes.Role
                    };
                });

            services
            .AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequiredUniqueChars = 1;
                options.SignIn.RequireConfirmedAccount = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders(); ;
        // SCOPE AUZ

        services.AddScoped<IAuthorizationHandler, LaborAssignedHandler>();
        services.AddScoped<IAuthorizationHandler, ActiveBranchAccessHandler>();


        services.AddAuthorizationBuilder()
              .AddPolicy("ManagerOnly", policy => policy.RequireRole("Manager"))
              .AddPolicy("SelfScopedWorkOrderAccess", policy =>
                policy.Requirements.Add(new LaborAssignedRequirement()))
               .AddPolicy("CompanyOnly", policy =>
               {
                   policy.RequireRole("Manager");
                   policy.RequireClaim("access_scope", "Company");
               })
              .AddPolicy("ActiveBranchAccess", policy =>
                policy.Requirements.Add(new ActiveBranchAccessRequirement()));

        services.AddTransient<IIdentityService, IdentityService>();

        var redisConnectionString = configuration.GetConnectionString("Redis");
        ArgumentNullException.ThrowIfNull(redisConnectionString, "ConnectionStrings:Redis");
        var normalizedRedisConnectionString = NormalizeRedisConnectionString(redisConnectionString);

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = normalizedRedisConnectionString;
            // برنامج Redis يحتاج إلى اسم فريد لتحديد مثيل التخزين المؤقت، يمكنك تغييره حسب الحاجة
            options.InstanceName = "M02";
        });

        services.AddHealthChecks()
         .AddRedis(
        redisConnectionString:
            normalizedRedisConnectionString,
        name: "redis",
        tags: ["cache", "ready"]);


        services.AddHybridCache(options => options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(10), // L2, L3
                LocalCacheExpiration = TimeSpan.FromSeconds(30), // L1
            });
           // ادخال داتا
            services.AddScoped<ApplicationDbContextInitialiser>();
            services.AddScoped<CompanyManagerBootstrapper>();
            services.AddScoped<IWorkOrderPolicy, WorkOrderPolicy>();

            services.AddScoped<ITokenProvider, TokenProvider>();

            services.AddScoped<IInvoicePdfGenerator, InvoicePdfGenerator>();

            services.AddScoped<INotificationService, NotificationService>();

            services.AddScoped<IWorkOrderNotifier, SignalRWorkOrderNotifier>();
            // backGOUND
            services.AddHostedService<OverdueBookingCleanupService>();

        return services;
        }

    /// <summary>
    /// Accepts both the StackExchange.Redis key/value form and the
    /// redis:// or rediss:// URI form used by managed Redis providers.
    /// </summary>
    private static string NormalizeRedisConnectionString(string connectionString)
    {
        if (!Uri.TryCreate(connectionString, UriKind.Absolute, out var uri)
            || (uri.Scheme != "redis" && uri.Scheme != "rediss"))
        {
            return connectionString;
        }

        var options = new ConfigurationOptions
        {
            AbortOnConnectFail = false,
            Ssl = uri.Scheme == "rediss"
        };
        options.EndPoints.Add(uri.Host, uri.Port > 0 ? uri.Port : 6379);

        if (!string.IsNullOrWhiteSpace(uri.UserInfo))
        {
            var parts = uri.UserInfo.Split(':', 2);
            if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
            {
                options.User = Uri.UnescapeDataString(parts[0]);
            }

            if (parts.Length > 1)
            {
                options.Password = Uri.UnescapeDataString(parts[1]);
            }
        }

        return options.ToString();
    }

    }
