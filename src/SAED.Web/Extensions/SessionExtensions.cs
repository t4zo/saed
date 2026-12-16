using Microsoft.AspNetCore.Http;
using System;
using System.Text.Json;

namespace SAED.Web.Extensions
{
    public static class SessionExtensions
    {
        public static void Set<T>(this ISession session, string key, T value)
        {
            session.SetString(key, JsonSerializer.Serialize(value));
        }

        public static T? Get<T>(this ISession session, string key)
        {
            var value = session.GetString(key);
            return value is null ? default : JsonSerializer.Deserialize<T>(value);
        }

        // Para ações protegidas por [RequerSelecao], em que o valor sempre está na sessão.
        public static T Obter<T>(this ISession session, string key) =>
            session.Get<T>(key) ?? throw new InvalidOperationException($"Sessão sem \"{key}\": a ação precisa de [RequerSelecao].");
    }
}