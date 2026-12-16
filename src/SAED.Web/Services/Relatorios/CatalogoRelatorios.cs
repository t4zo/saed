using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using System.Collections.Generic;
using System.Linq;

namespace SAED.Web.Services.Relatorios
{
    public sealed record DefinicaoRelatorio(string Codigo, string Titulo, MedidaRelatorio Medida, AgrupamentoRelatorio Agrupamento);

    // Os relatórios R100 a R305: cada um é só uma combinação de medida e agrupamento.
    public static class CatalogoRelatorios
    {
        private const string Municipio = "Consolidado do Município";
        private const string PorEtapa = "Consolidado por Etapa";
        private const string PorDistrito = "Consolidado por Distrito";
        private const string PorDistritoEtapa = "Consolidado por Distrito > Etapa";
        private const string PorEscola = "Consolidado por Escola";
        private const string PorEscolaEtapa = "Consolidado por Escola > Etapa";
        private const string PorAluno = "Consolidado por Aluno";

        public static IReadOnlyList<DefinicaoRelatorio> Todos { get; } = new[]
        {
            new DefinicaoRelatorio("100", Municipio, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Municipio),
            new DefinicaoRelatorio("101", PorEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Etapa),
            new DefinicaoRelatorio("102", PorDistrito, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Distrito),
            new DefinicaoRelatorio("103", PorDistritoEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.DistritoEtapa),
            new DefinicaoRelatorio("104", PorEscola, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.Escola),
            new DefinicaoRelatorio("105", PorEscolaEtapa, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaEtapa),
            new DefinicaoRelatorio("106", PorAluno, MedidaRelatorio.Disciplina, AgrupamentoRelatorio.EscolaAluno),

            new DefinicaoRelatorio("200", Municipio, MedidaRelatorio.Tema, AgrupamentoRelatorio.Municipio),
            new DefinicaoRelatorio("201", PorEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.Etapa),
            new DefinicaoRelatorio("202", PorDistrito, MedidaRelatorio.Tema, AgrupamentoRelatorio.Distrito),
            new DefinicaoRelatorio("203", PorDistritoEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.DistritoEtapa),
            new DefinicaoRelatorio("204", PorEscola, MedidaRelatorio.Tema, AgrupamentoRelatorio.Escola),
            new DefinicaoRelatorio("205", PorEscolaEtapa, MedidaRelatorio.Tema, AgrupamentoRelatorio.EscolaEtapa),

            new DefinicaoRelatorio("300", Municipio, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Municipio),
            new DefinicaoRelatorio("301", PorEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Etapa),
            new DefinicaoRelatorio("302", PorDistrito, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Distrito),
            new DefinicaoRelatorio("303", PorDistritoEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.DistritoEtapa),
            new DefinicaoRelatorio("304", PorEscola, MedidaRelatorio.Descritor, AgrupamentoRelatorio.Escola),
            new DefinicaoRelatorio("305", PorEscolaEtapa, MedidaRelatorio.Descritor, AgrupamentoRelatorio.EscolaEtapa),
        };

        private static readonly Dictionary<string, DefinicaoRelatorio> PorCodigo = Todos.ToDictionary(x => x.Codigo);

        public static DefinicaoRelatorio? Buscar(string codigo) => PorCodigo.GetValueOrDefault(codigo);
    }
}
