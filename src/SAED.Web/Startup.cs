using AutoMapper;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SAED.Persistence.Data;
using SAED.Persistence.Identity;
using SAED.Web.Authorization;
using SAED.Web.Extensions;
using SAED.Web.Options;
using SAED.Web.Services;
using System;
using System.Linq;
using System.Net;

namespace SAED.Web
{
    public class Startup
    {
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _configuration;

        public Startup(IConfiguration configuration, IWebHostEnvironment env)
        {
            _env = env;
            _configuration = configuration;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IAuthorizationPolicyProvider, PermissionAuthorizationPolicyProvider>();
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

            services.AddHttpContextAccessor();

            services.AddScoped<UserService>();

            //services.Configure<AppOptions>(Configuration.GetSection(nameof(AppOptions)));
            services.AddOptions<AppOptions>().Bind(_configuration.GetSection(nameof(AppOptions)));

            services.AddDbContext<ApplicationDbContext>();

            services.AddHealthChecks();

            services.AddDefaultIdentity<ApplicationUser>(configureOptions =>
                {
                    configureOptions.Password.RequireDigit = false;
                    configureOptions.Password.RequireLowercase = false;
                    configureOptions.Password.RequireNonAlphanumeric = false;
                    configureOptions.Password.RequireUppercase = false;
                    // Política mínima de comprimento. As senhas atuais continuam valendo; a regra se
                    // aplica ao criar ou trocar senha. (A conta do aluno usa o CPF, com 11 dígitos.)
                    configureOptions.Password.RequiredLength = 10;
                    configureOptions.Password.RequiredUniqueChars = 1;

                    // Bloqueio contra força bruta: 10 erros seguidos bloqueiam a conta por 15 minutos.
                    // Contas existentes passam a ter LockoutEnabled = true pela migration EnableLockoutAndDataProtectionKeys.
                    configureOptions.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                    configureOptions.Lockout.MaxFailedAccessAttempts = 10;
                    configureOptions.Lockout.AllowedForNewUsers = true;

                    configureOptions.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                    configureOptions.User.RequireUniqueEmail = false;
                })
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
            
            // As chaves que protegem os cookies de login, de sessão e do antiforgery ficam no
            // PostgreSQL (tabela DataProtectionKeys). Assim elas sobrevivem a deploys e reinícios do
            // container: antes, cada deploy gerava chaves novas e deslogava todo mundo.
            services.AddDataProtection()
                .SetApplicationName("saed")
                .PersistKeysToDbContext<ApplicationDbContext>();
            
            services.AddSession(options =>
            {
                options.Cookie.IsEssential = true;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

                options.IdleTimeout = TimeSpan.FromHours(12);
            });

            services.ConfigureApplicationCookie(options =>
            {
                options.Cookie.Name = "SAEDCookie";
                options.Cookie.HttpOnly = true;

                options.LoginPath = "/";
                options.AccessDeniedPath = "/Identity/Account/AccessDenied";
                options.ExpireTimeSpan = TimeSpan.FromHours(1);
                options.SlidingExpiration = false;

                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

                options.ReturnUrlParameter = CookieAuthenticationDefaults.ReturnUrlParameter;
            });

            services.AddAntiforgery(options =>
            {
                // Com Always, o antiforgery lança exceção em requisições que não são HTTPS. Em produção
                // toda requisição chega via Traefik com X-Forwarded-Proto: https. Em Development
                // (http://localhost) usa SameAsRequest para não quebrar os formulários; o cookie
                // continua saindo com Secure por causa do CookiePolicyOptions abaixo.
                options.Cookie.SecurePolicy = _env.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
            });

            services.Configure<CookieTempDataProviderOptions>(options =>
            {
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            });

            // Garante a flag Secure em qualquer cookie emitido depois de UseCookiePolicy().
            services.Configure<CookiePolicyOptions>(options =>
            {
                options.Secure = CookieSecurePolicy.Always;
            });

            // O Traefik (Dokploy) termina o TLS e repassa por HTTP; só confia nos
            // X-Forwarded-* vindos da rede dokploy-network (10.0.1.0/24). Pode ser trocada sem
            // nova imagem pela variável ForwardedHeaders__KnownNetworks (CIDRs separados por vírgula).
            var knownNetworks = _configuration["ForwardedHeaders:KnownNetworks"] ?? "10.0.1.0/24";
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                foreach (var cidr in knownNetworks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var parts = cidr.Split('/');
                    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(
                        IPAddress.Parse(parts[0]), int.Parse(parts[1])));
                }
            });

            services.AddHsts(options =>
            {
                options.MaxAge = TimeSpan.FromDays(730);
                options.IncludeSubDomains = true;
            });

            services.AddRouting(options => options.LowercaseUrls = true);

            // services.AddResponseCaching();
            // services.AddResponseCompression();

            services.AddDatabaseDeveloperPageExceptionFilter();

            services.AddAutoMapper(typeof(Startup));

            // Valida o token antiforgery em todo POST/PUT/PATCH/DELETE dos controllers MVC
            // (as Razor Pages já fazem isso por padrão).
            services.AddControllersWithViews(options =>
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

            services.AddRazorPages();
        }

        

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // Precisa ser o primeiro middleware: HSTS, cookies Secure e autenticação dependem
            // de Request.Scheme/RemoteIpAddress já corrigidos pelo X-Forwarded-*.
            app.UseForwardedHeaders();

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // HSTS: 730 dias + includeSubDomains (configurado em ConfigureServices).
                app.UseHsts();
            }

            app.UseSecurityHeaders();

            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            app.SeedDatabaseAsync().GetAwaiter().GetResult();

            string[] supportedCultures = { "pt-BR" };
            var localizationOptions = new RequestLocalizationOptions()
                .SetDefaultCulture(supportedCultures[0])
                .AddSupportedCultures(supportedCultures)
                .AddSupportedUICultures(supportedCultures);
            
            //app.UseHttpsRedirection();
            app.UseStaticFiles();
            app.UseCookiePolicy();

            app.UseRouting();
            // app.UseRequestLocalization();

            app.UseAuthentication();
            app.UseAuthorization();
            app.UseSession();
            // app.UseResponseCaching();
            // app.UseResponseCompression();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapAreaControllerRoute(
                    "administrador",
                    "Administrador",
                    "{area=Administrador}/{controller=Home}/{action=Index}/{id?}"
                ).RequireAuthorization();

                endpoints.MapAreaControllerRoute(
                    "aplicador",
                    "Aplicador",
                    "{area=Aplicador}/{controller=Home}/{action=Index}/{id?}"
                ).RequireAuthorization();

                endpoints.MapAreaControllerRoute(
                    "api",
                    "Api",
                    "{area=Api}/{controller=Home}/{action=Index}/{id?}"
                ).RequireAuthorization();

                endpoints.MapControllerRoute(
                    "default",
                    "{controller=Home}/{action=Index}/{id?}");

                endpoints.MapHealthChecks("/health");

                endpoints.MapRazorPages();
            });
        }
    }
}