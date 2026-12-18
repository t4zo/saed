using System;

namespace SAED.Web.Services.Relatorios
{
    // A conta de todos os relatórios: respostas corretas ÷ respostas dadas, em %, com uma casa.
    // Sem respostas no recorte não há taxa (a tela mostra "–"), e não 0%.
    public static class TaxaDeAcerto
    {
        public static double? Calcular(int corretas, int respostas) =>
            respostas == 0 ? null : Math.Round(100.0 * corretas / respostas, 1);
    }
}
