using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SAED.Persistence.Data;
using SAED.Persistence.i18n;
using SAED.Persistence.Identity;
using SAED.Core.Constants;
using SAED.Web.Authorization;
using SAED.Web.Extensions;
using SAED.Web.Filters;
using SAED.Web.Options;
using SAED.Web.Services;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Net;

namespace SAED.Web
{
    public class Startup
    {
        private static readonly string[] TagsProntidao = { "ready" };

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
            services.AddScoped<ImportadorAlunos>();
            services.AddScoped<EscopoEscolas>();
            services.AddScoped<AvaliacaoSelecionada>();
            services.AddScoped<CadastroDeAlunos>();
            services.AddScoped<SAED.Web.Services.Relatorios.ServicoDeRelatorios>();
            services.AddScoped<CodigosDeAcesso>();
            services.AddScoped<AplicacaoDeProvas>();
            services.AddOptions<RetencaoOptions>().Bind(_configuration.GetSection("Retencao"));
            services.AddHostedService<LimpezaDeDados>();

            // Monitoramento: OpenTelemetry (se houver coletor OTLP) e alertas de erro (se houver webhook).
            services.AddObservabilidade(_configuration);
            services.AddAlertasDeErro(_configuration);

            // A cada revalidação do carimbo de segurança o Identity remonta o usuário do cookie;
            // sem isto, a sessão do aluno perderia o aluno e a avaliação a que está presa.
            services.Configure<SecurityStampValidatorOptions>(options =>
                options.OnRefreshingPrincipal = context =>
                {
                    var preservadas = context.CurrentPrincipal?.Claims
                        .Where(x => x.Type is AuthorizationConstants.CustomClaimTypes.AlunoDaSessao or AuthorizationConstants.CustomClaimTypes.AvaliacaoDaSessao)
                        .ToList();
                    if (preservadas is { Count: > 0 } && context.NewPrincipal?.Identity is ClaimsIdentity identidade)
                    {
                        identidade.AddClaims(preservadas.Select(x => new Claim(x.Type, x.Value)));
                    }
                    return Task.CompletedTask;
                });

            //services.Configure<AppOptions>(Configuration.GetSection(nameof(AppOptions)));
            services.AddOptions<AppOptions>().Bind(_configuration.GetSection(nameof(AppOptions)));

            services.AddDbContext<ApplicationDbContext>();

            // /health/live: o processo responde. /health/ready (e /health): também alcança o banco.
            services.AddHealthChecks()
                .AddDbContextCheck<ApplicationDbContext>("database", tags: TagsProntidao);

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
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddErrorDescriber<PortugueseIdentityErrorDescriber>();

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

                // Alinhado ao cookie de login (2 h deslizantes): a sessão guarda a avaliação escolhida
                // e as respostas em andamento, e cada requisição renova os dois prazos.
                options.IdleTimeout = TimeSpan.FromHours(2);
            });

            services.ConfigureApplicationCookie(options =>
            {
                options.Cookie.Name = "SAEDCookie";
                options.Cookie.HttpOnly = true;

                options.LoginPath = "/";
                options.AccessDeniedPath = "/Identity/Account/AccessDenied";
                // Antes: 1 hora fixa, que derrubava o aplicador no meio da prova. Agora 2 horas,
                // renovadas enquanto houver uso.
                options.ExpireTimeSpan = TimeSpan.FromHours(2);
                options.SlidingExpiration = true;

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
                    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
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

            // Valida o token antiforgery em todo POST/PUT/PATCH/DELETE dos controllers MVC
            // (as Razor Pages já fazem isso por padrão).
            services.AddControllersWithViews(options =>
            {
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
                // A sessão aberta pelo aluno com o código só alcança a própria prova.
                options.Filters.Add<SessaoDeAlunoFilter>();
                // Com Nullable ligado, o MVC trataria toda propriedade não anulável como [Required],
                // inclusive as navegações das entidades usadas nos formulários (Aluno.Turma...).
                // A validação continua só com os [Required] explícitos, como antes (vale também para as Razor Pages).
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            });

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
                app.UseStatusCodePagesWithReExecute("/Error/{0}");
                // HSTS: 730 dias + includeSubDomains (configurado em ConfigureServices).
                app.UseHsts();
            }

            app.UseSecurityHeaders();

            string[] supportedCultures = { "pt-BR" };
            var localizationOptions = new RequestLocalizationOptions()
                .SetDefaultCulture(supportedCultures[0])
                .AddSupportedCultures(supportedCultures)
                .AddSupportedUICultures(supportedCultures);

            //app.UseHttpsRedirection();
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = context =>
                {
                    var headers = context.Context.Response.Headers;
                    var path = context.Context.Request.Path;

                    if (path.Equals("/dist/sw.js"))
                    {
                        // Service worker da aplicação sem internet: controla /aplicador/offline/ e o
                        // navegador precisa ver logo a versão nova.
                        headers["Service-Worker-Allowed"] = "/aplicador/offline/";
                        headers.CacheControl = "no-cache";
                    }
                    else if (path.Equals("/version.txt"))
                    {
                        // Lido pelo CI/CD para confirmar o deploy: nunca deve vir de cache.
                        headers.CacheControl = "no-store";
                    }
                    else if (context.Context.Request.Query.ContainsKey("v"))
                    {
                        // URL com hash do conteúdo (asp-append-version): pode ficar em cache por 1 ano.
                        headers.CacheControl = "public, max-age=31536000, immutable";
                    }
                    else if (path.StartsWithSegments("/dist/assets"))
                    {
                        // Fontes e imagens do build do front-end: o nome já tem o hash do conteúdo.
                        headers.CacheControl = "public, max-age=31536000, immutable";
                    }
                    else
                    {
                        headers.CacheControl = "public, max-age=3600";
                    }
                }
            });
            app.UseCookiePolicy();

            app.UseRouting();
            // Datas e números em pt-BR em todas as requisições (o navegador não escolhe a cultura).
            app.UseRequestLocalization(localizationOptions);

            app.UseAuthentication();
            app.UseAuthorization();
            app.UseSession();
            // app.UseResponseCaching();
            // app.UseResponseCompression();

            app.UseEndpoints(endpoints =>
            {
                // A avaliação em uso vai no endereço; os links gerados dentro dela a mantêm.
                endpoints.MapAreaControllerRoute(
                    "administrador-avaliacao",
                    "Administrador",
                    "administrador/avaliacao/{avaliacaoId:int}/{controller=Dashboard}/{action=Index}/{id?}");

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

                endpoints.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
                endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
                endpoints.MapHealthChecks("/health", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

                endpoints.MapRazorPages();
            });
        }
    }
}