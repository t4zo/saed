using PdfSharp.Fonts;
using System;
using System.IO;
using System.Threading;

namespace SAED.Web.Services.Exportacao
{
    // A imagem Docker de execução não tem fontes instaladas, então o PDF usa a Liberation Sans
    // embutida no assembly (licença SIL OFL 1.1, em Fonts/OFL.txt) para qualquer família pedida.
    public sealed class FonteEmbutida : IFontResolver
    {
        public const string Familia = "Liberation Sans";
        private const string Regular = "LiberationSans-Regular";
        private const string Negrito = "LiberationSans-Bold";

        private static int _registrada;

        // O PDFsharp só aceita definir o resolvedor uma vez por processo.
        public static void Registrar()
        {
            if (Interlocked.Exchange(ref _registrada, 1) == 0)
            {
                GlobalFontSettings.FontResolver = new FonteEmbutida();
            }
        }

        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) =>
            new(bold ? Negrito : Regular, false, italic);

        public byte[] GetFont(string faceName)
        {
            var nome = faceName == Negrito ? Negrito : Regular;
            using var recurso = typeof(FonteEmbutida).Assembly.GetManifestResourceStream($"SAED.Web.Fonts.{nome}.ttf")
                ?? throw new InvalidOperationException($"Fonte {nome} não embutida.");
            using var memoria = new MemoryStream();
            recurso.CopyTo(memoria);
            return memoria.ToArray();
        }
    }
}
