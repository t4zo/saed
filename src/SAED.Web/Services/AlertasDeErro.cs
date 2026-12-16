using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace SAED.Web.Services
{
    public class AlertasOptions
    {
        // Webhook que recebe um POST JSON {"text": ..., "content": ...}: formato aceito por
        // Slack, Mattermost, Rocket.Chat, Google Chat e Discord. Vazio desliga os alertas.
        // É um segredo: defina pela variável Alertas__WebhookUrl, nunca no appsettings.
        public string? WebhookUrl { get; set; }
        // O mesmo erro (categoria + tipo da exceção) só gera um alerta a cada intervalo.
        public int IntervaloMinutos { get; set; } = 15;

        // Teto de alertas por hora, para uma pane não virar uma enxurrada.
        public int MaximoPorHora { get; set; } = 20;
    }

    public record AlertaDeErro(DateTimeOffset Data, string Categoria, string Tipo, string Mensagem);

    // Fila entre o logger (síncrono, chamado em qualquer thread) e o envio (assíncrono).
    public class FilaDeAlertas
    {
        private readonly Channel<AlertaDeErro> _canal = Channel.CreateBounded<AlertaDeErro>(
            new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite });

        public bool Enfileirar(AlertaDeErro alerta) => _canal.Writer.TryWrite(alerta);

        public ChannelReader<AlertaDeErro> Leitor => _canal.Reader;
    }

    // Logger que transforma logs de Error e Critical em alertas. Fica registrado só quando há
    // webhook configurado.
    public sealed class AlertasLoggerProvider : ILoggerProvider
    {
        private readonly FilaDeAlertas _fila;

        public AlertasLoggerProvider(FilaDeAlertas fila)
        {
            _fila = fila;
        }

        public ILogger CreateLogger(string categoryName) => new AlertasLogger(categoryName, _fila);

        public void Dispose()
        {
        }

        private sealed class AlertasLogger : ILogger
        {
            private readonly string _categoria;
            private readonly FilaDeAlertas _fila;

            public AlertasLogger(string categoria, FilaDeAlertas fila)
            {
                _categoria = categoria;
                _fila = fila;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            // O próprio envio (HttpClient e este serviço) não pode gerar alertas: viraria um laço.
            public bool IsEnabled(LogLevel logLevel) =>
                logLevel >= LogLevel.Error
                && !_categoria.StartsWith("System.Net.Http", StringComparison.Ordinal)
                && !_categoria.StartsWith(typeof(EnvioDeAlertas).FullName!, StringComparison.Ordinal);

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                {
                    return;
                }

                // Só o tipo e a mensagem da exceção (ou do log): sem stack trace nem parâmetros
                // da requisição, que podem ter dados pessoais.
                var mensagem = exception?.Message ?? formatter(state, exception);
                _fila.Enfileirar(new AlertaDeErro(
                    DateTimeOffset.UtcNow,
                    _categoria,
                    exception?.GetType().FullName ?? logLevel.ToString(),
                    mensagem.Length > 300 ? mensagem[..300] + "…" : mensagem));
            }
        }
    }

    // Lê a fila, aplica os limites e envia ao webhook.
    public class EnvioDeAlertas : BackgroundService
    {
        private readonly FilaDeAlertas _fila;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly AlertasOptions _opcoes;
        private readonly IHostEnvironment _ambiente;
        private readonly ILogger<EnvioDeAlertas> _logger;
        private readonly ConcurrentDictionary<string, DateTimeOffset> _ultimoEnvio = new();
        private DateTimeOffset _inicioDaHora = DateTimeOffset.MinValue;
        private int _enviadosNaHora;

        public EnvioDeAlertas(FilaDeAlertas fila, IHttpClientFactory httpClientFactory, IOptions<AlertasOptions> opcoes,
            IHostEnvironment ambiente, ILogger<EnvioDeAlertas> logger)
        {
            _fila = fila;
            _httpClientFactory = httpClientFactory;
            _opcoes = opcoes.Value;
            _ambiente = ambiente;
            _logger = logger;
        }

        public const string NomeCliente = "alertas";

        // Decide se o alerta sai agora: público para os testes.
        public bool DeveEnviar(AlertaDeErro alerta)
        {
            if (alerta.Data - _inicioDaHora >= TimeSpan.FromHours(1))
            {
                _inicioDaHora = alerta.Data;
                _enviadosNaHora = 0;
            }

            var chave = $"{alerta.Categoria}|{alerta.Tipo}";
            if (_ultimoEnvio.TryGetValue(chave, out var ultimo)
                && alerta.Data - ultimo < TimeSpan.FromMinutes(_opcoes.IntervaloMinutos))
            {
                return false;
            }

            if (_enviadosNaHora >= _opcoes.MaximoPorHora)
            {
                return false;
            }

            _ultimoEnvio[chave] = alerta.Data;
            _enviadosNaHora++;
            return true;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var alerta in _fila.Leitor.ReadAllAsync(stoppingToken))
            {
                if (!DeveEnviar(alerta))
                {
                    continue;
                }

                var texto = $"[SAED {_ambiente.EnvironmentName}] Erro em {alerta.Categoria} às {alerta.Data:yyyy-MM-dd HH:mm:ss} UTC\n{alerta.Tipo}: {alerta.Mensagem}";
                try
                {
                    var cliente = _httpClientFactory.CreateClient(NomeCliente);
                    using var resposta = await cliente.PostAsJsonAsync(_opcoes.WebhookUrl, new { text = texto, content = texto }, stoppingToken);
                    if (!resposta.IsSuccessStatusCode)
                    {
                        _logger.LogWarning("Webhook de alertas respondeu {Status}.", (int)resposta.StatusCode);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Falha ao enviar alerta de erro.");
                }
            }
        }
    }

    public static class AlertasExtensions
    {
        public static IServiceCollection AddAlertasDeErro(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<AlertasOptions>(configuration.GetSection("Alertas"));

            if (string.IsNullOrWhiteSpace(configuration["Alertas:WebhookUrl"]))
            {
                return services;
            }

            services.AddSingleton<FilaDeAlertas>();
            services.AddSingleton<ILoggerProvider, AlertasLoggerProvider>();
            services.AddHttpClient(EnvioDeAlertas.NomeCliente, cliente => cliente.Timeout = TimeSpan.FromSeconds(10));
            services.AddHostedService<EnvioDeAlertas>();
            return services;
        }
    }
}
