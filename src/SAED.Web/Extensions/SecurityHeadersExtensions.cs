using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace SAED.Web.Extensions
{
    public static class SecurityHeadersExtensions
    {
        // Todo o JavaScript vem de arquivos do próprio app (wwwroot/dist, gerado por "npm run build"):
        // nenhuma view tem <script> inline, atributos on* ou links "javascript:", e nada vem de CDN.
        // - 'unsafe-inline' em style-src continua porque UIkit, Quill e simple-datatables gravam
        //   atributos style="" no HTML que geram (alinhamento de texto, larguras de coluna). Estilo
        //   inline não executa código; o risco é bem menor que o de script inline.
        private const string ContentSecurityPolicy =
            "default-src 'self'; " +
            "script-src 'self'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "font-src 'self'; " +
            "img-src 'self' data: blob:; " +
            "connect-src 'self'; " +
            "object-src 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'; " +
            "frame-ancestors 'none'";

        public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        {
            return app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;

                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                // O app não usa iframes próprios. Definido antes do MVC, então o antiforgery
                // não sobrescreve com SAMEORIGIN.
                headers["X-Frame-Options"] = "DENY";
                headers["Content-Security-Policy"] = context.Request.IsHttps
                    ? ContentSecurityPolicy + "; upgrade-insecure-requests"
                    : ContentSecurityPolicy;

                await next();
            });
        }
    }
}
