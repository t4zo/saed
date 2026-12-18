using SAED.Core.Interfaces;
using System;
using System.Linq;

namespace SAED.Core.Entities
{
    public class Cpf : ValueObject
    {
        public string? Codigo { get; set; }

        public Cpf()
        {
        }

        public Cpf(string? codigo)
        {
            Codigo = codigo;
        }

        // Para listagens: mostra só os dígitos do meio (ex.: ***.371.400-**), como recomenda a LGPD
        // para exibição de CPF. O valor completo continua acessível na tela de edição.
        public string Masked()
        {
            var digits = new string((Codigo ?? string.Empty).Where(char.IsDigit).ToArray());
            return digits.Length == 11 ? $"***.{digits.Substring(3, 3)}.{digits.Substring(6, 3)}-**" : "***";
        }

        public bool IsValid() => IsValid(Codigo);

        // Valida os dois dígitos verificadores. Aceita com ou sem pontuação (000.000.000-00).
        public static bool IsValid(string? codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return false;

            var digits = codigo.Trim().Replace(".", "").Replace("-", "");
            if (digits.Length != 11 || !digits.All(char.IsAsciiDigit)) return false;

            // 000.000.000-00, 111.111.111-11 etc. passam na conta mas não são CPFs válidos.
            if (digits.Distinct().Count() == 1) return false;

            return DigitoVerificador(digits, 9) == digits[9] - '0'
                && DigitoVerificador(digits, 10) == digits[10] - '0';
        }

        private static int DigitoVerificador(string digits, int length)
        {
            var soma = 0;
            for (var i = 0; i < length; i++)
            {
                soma += (digits[i] - '0') * (length + 1 - i);
            }

            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }

        private static Cpf Parse(string codigo)
        {
            if (IsValid(codigo))
            {
                return new Cpf(codigo);
            }

            throw new ArgumentException("CPF Inválido");
        }

        public string Normalize()
        {
            return (Codigo ?? string.Empty).Replace(".", string.Empty).Replace("-", string.Empty);
        }

        public override string ToString()
        {
            return Codigo ?? string.Empty;
        }

        public static implicit operator Cpf(string codigo)
        {
            return Parse(codigo);
        }
    }
}