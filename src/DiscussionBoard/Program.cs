using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using DiscussionBoard.Data;
using DiscussionBoard.Authorization;
using Microsoft.AspNetCore.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Serilog;
using Serilog.Formatting.Compact;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace DiscussionBoard
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Keeps the log file inside the app's Logs folder.
            string logPath = Path.Combine(
                builder.Environment.ContentRootPath,
                "Logs",
                "discussionboard-.json");

            builder.Services.AddScoped<VotingService>();

            builder.Configuration["Serilog:WriteTo:1:Args:configure:0:Args:path"] = logPath;

            builder.Services.AddSerilog((services, configuration) => configuration
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services));

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ??
                                   throw new InvalidOperationException(
                                       "Connection string 'DefaultConnection' not found.");

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(connectionString));

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
                    options.SignIn.RequireConfirmedAccount = !builder.Environment.IsDevelopment())
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.AddAuthorization(options =>
                options.AddPolicy(
                    ApplicationAuthorizationPolicies.IsOwnerOrAdmin,
                    policy => policy.Requirements.Add(new IsOwnerOrAdminRequirement())));

            builder.Services.AddSingleton<IAuthorizationHandler, IsOwnerOrAdminHandler>();
            builder.Services.AddScoped<IApplicationAuthorizationService, ApplicationAuthorizationService>();

            builder.Services.AddRazorPages(options =>
            {
                options.Conventions.AuthorizeFolder("/Forums");
                options.Conventions.AuthorizeFolder("/Discussions");
                options.Conventions.AuthorizePage("/MyProfile");
            });

            builder.Services.AddScoped<IUserProfileService, UserProfileService>();
            builder.Services.AddScoped<ForumService>();
            builder.Services.AddScoped<DiscussionThreadService>();
            builder.Services.AddScoped<PostService>();
            builder.Services.AddSingleton<ILogReader, JsonLogReader>();

            string knownProxy =
                builder.Configuration.GetValue<string?>("KnownProxy")
                ?? "172.30.50.10";

            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor |
                    ForwardedHeaders.XForwardedProto;

                options.KnownProxies.Add(IPAddress.Parse(knownProxy));
                options.ForwardLimit = 1;
            });

            var app = builder.Build();

            // Apply database migrations at startup.
            using (var scope = app.Services.CreateScope())
            {
                try
                {
                    var db = scope.ServiceProvider
                        .GetRequiredService<ApplicationDbContext>();

                    db.Database.Migrate();

                    app.Logger.LogInformation("Database migrations applied");
                }
                catch (Exception ex)
                {
                    app.Logger.LogCritical(ex, "Database migration failed");
                    throw;
                }

                // Tests create their own roles and users, so skip only this seed step in tests.
                if (!app.Configuration.GetValue<bool>("SkipStartupAdminSeeding"))
                {
                    // Ensure the Admin role exists.
                    try
                    {
                        var roles = scope.ServiceProvider
                            .GetRequiredService<RoleManager<IdentityRole>>();

                        if (!roles.RoleExistsAsync(ApplicationRoles.Admin)
                                .GetAwaiter().GetResult())
                        {
                            var result = roles.CreateAsync(
                                    new IdentityRole(ApplicationRoles.Admin))
                                .GetAwaiter().GetResult();

                            if (!result.Succeeded)
                            {
                                throw new InvalidOperationException(
                                    "Failed to create Admin role");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(ex, "Failed to initialize Admin role");
                        throw;
                    }

                    // Create the configured Admin account if it does not already exist.
                    try
                    {
                        var email = app.Configuration["AdminAccount:Email"];
                        var password = app.Configuration["AdminAccount:Password"];

                        if (email is not null || password is not null)
                        {
                            if (string.IsNullOrWhiteSpace(email) ||
                                string.IsNullOrWhiteSpace(password) ||
                                !new System.ComponentModel.DataAnnotations
                                    .EmailAddressAttribute().IsValid(email))
                            {
                                throw new InvalidOperationException(
                                    "Invalid admin config");
                            }

                            var users = scope.ServiceProvider
                                .GetRequiredService<UserManager<ApplicationUser>>();

                            var admin = users.FindByEmailAsync(email)
                                .GetAwaiter().GetResult();

                            if (admin is null)
                            {
                                admin = new ApplicationUser
                                {
                                    UserName = email,
                                    Email = email,
                                    EmailConfirmed = true
                                };

                                var created = users.CreateAsync(admin, password)
                                    .GetAwaiter().GetResult();

                                if (!created.Succeeded)
                                {
                                    throw new InvalidOperationException(
                                        "Admin Create failed");
                                }

                                var assigned = users.AddToRoleAsync(
                                        admin, ApplicationRoles.Admin)
                                    .GetAwaiter().GetResult();

                                if (!assigned.Succeeded)
                                {
                                    var removed = users.DeleteAsync(admin)
                                        .GetAwaiter().GetResult();

                                    if (!removed.Succeeded)
                                    {
                                        throw new InvalidOperationException(
                                            "Admin cleanup failed - Check Credentials");
                                    }

                                    throw new InvalidOperationException(
                                        "Admin role assignment failed");
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(ex, "Administrator seed failed");
                        throw;
                    }
                }
            }

            // Prevent the application from being embedded in another site's frame, prevents clickjacking
            app.Use(async (context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.XFrameOptions = "DENY";
                    context.Response.Headers["Content-Security-Policy"] =
                        "default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self' data:";
                    return Task.CompletedTask;
                });

                await next();
            });

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
                DevelopmentSeedService.SeedAsync(app.Services).GetAwaiter().GetResult();
            }
            else
            {
                app.UseExceptionHandler("/Error");
            }

            // Process proxy headers before routing and authenticating
            app.UseForwardedHeaders();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapRazorPages()
                .WithStaticAssets();

            app.Run();
        }
    }
}
