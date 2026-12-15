using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace SAED.Web.Extensions
{
    public static class SecurityHeadersExtensions
    {
        // Política compatível com o front-end atual:
        // - 'unsafe-inline' em script-src: as views usam muitos <script> inline, handlers onclick/onchange
        //   e links "javascript:"; o fallback do _ValidationScriptsPartial também é inline.
        // - 'unsafe-eval': o Vue 3 (build global do unpkg) compila templates escritos no DOM em tempo de execução.
        // - 'unsafe-inline' em style-src: atributos style="" e blocos <style> nas views, e estilos injetados
        //   por UIkit/Pace/Quill.
        // Para remover 'unsafe-inline'/'unsafe-eval' é preciso mover os scripts inline para arquivos .js,
        // trocar os handlers por addEventListener e pré-compilar os templates Vue (ver descrição do PR).
        private const string ContentSecurityPolicy =
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline' 'unsafe-eval' https://unpkg.com https://ajax.aspnetcdn.com; " +
            "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
            "font-src 'self' data: https://fonts.gstatic.com; " +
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
