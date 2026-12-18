using System;

namespace SAED.Web.Extensions
{
    public static class HorarioExtensions
    {
        // Juazeiro-BA: UTC-3 o ano todo (a Bahia não tem horário de verão desde 2012). Se a imagem
        // não tiver a base de fusos (tzdata), usa o deslocamento fixo.
        private static readonly TimeZoneInfo Fuso = Carregar();

        public static DateTime ParaHorarioLocal(this DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);

        // Data do calendário local (filtro "até 15/12") para o instante UTC de início desse dia.
        public static DateTime InicioDoDiaEmUtc(this DateOnly dia) =>
            TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Fuso);

        private static TimeZoneInfo Carregar()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("America/Bahia");
            }
            catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("America/Bahia", TimeSpan.FromHours(-3), "Bahia", "Bahia");
            }
        }
    }
}
