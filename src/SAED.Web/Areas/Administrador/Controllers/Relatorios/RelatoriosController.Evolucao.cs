using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SAED.Core.Entities;
using SAED.Web.Areas.Administrador.ViewModels.Relatorios;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SAED.Web.Areas.Administrador.Controllers
{
    // Evolução entre avaliações. Mesma conta dos relatórios R100 a R305 (respostas corretas ÷
    // respostas dadas), feita no banco por avaliação e por disciplina, tema ou descritor, no
    // recorte escolhido: município, escola, turma ou aluno.
    public partial class RelatoriosController
    {
        public async Task<IActionResult> Evolucao(EvolucaoViewModel filtros, string? formato = null)
        {
            var modelo = new EvolucaoViewModel
            {
                Medida = Enum.IsDefined(filtros.Medida) ? filtros.Medida : MedidaRelatorio.Disciplina,
                EscopoRestrito = await _escopo.EscolasAsync() is not null,
            };

            var avaliacoes = await _context.Avaliacoes
                .AsNoTracking()
                .Where(x => _context.RespostaAlunos.Any(r => r.AvaliacaoId == x.Id))
                .OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Codigo })
                .ToListAsync();

            // Sem escolha, compara todas as avaliações que já têm respostas.
            var escolhidas = filtros.AvaliacaoIds.Where(id => avaliacoes.Any(x => x.Id == id)).ToHashSet();
            if (escolhidas.Count == 0)
            {
                escolhidas = avaliacoes.Select(x => x.Id).ToHashSet();
            }

            modelo.AvaliacaoIds = avaliacoes.Where(x => escolhidas.Contains(x.Id)).Select(x => x.Id).ToList();
            modelo.Avaliacoes = avaliacoes
                .Select(x => new SelectListItem(x.Codigo, x.Id.ToString(CultureInfo.InvariantCulture), escolhidas.Contains(x.Id)))
                .ToList();

            await MontarRecorteAsync(modelo, filtros);

            var respostas = await _escopo.FiltrarAsync(_context.RespostaAlunos.AsNoTracking()
                .Where(x => modelo.AvaliacaoIds.Contains(x.AvaliacaoId)));

            if (modelo.AlunoId.HasValue)
            {
                respostas = respostas.Where(x => x.AlunoId == modelo.AlunoId);
            }
            else if (modelo.TurmaId.HasValue)
            {
                respostas = respostas.Where(x => x.Aluno.TurmaId == modelo.TurmaId);
            }
            else if (modelo.EscolaId.HasValue)
            {
                respostas = respostas.Where(x => x.Aluno.Turma.Sala.EscolaId == modelo.EscolaId);
            }

            var contagens = await ContarPorItem(respostas, modelo.Medida).ToListAsync();

            var alunosPorAvaliacao = await respostas
                .GroupBy(x => x.AvaliacaoId)
                .Select(g => new { AvaliacaoId = g.Key, Alunos = g.Select(x => x.AlunoId).Distinct().Count() })
                .ToDictionaryAsync(x => x.AvaliacaoId, x => x.Alunos);

            modelo.NomeMedida = modelo.Medida switch
            {
                MedidaRelatorio.Disciplina => "Disciplina",
                MedidaRelatorio.Tema => "Tema",
                _ => "Descritor",
            };

            modelo.Colunas = avaliacoes
                .Where(x => escolhidas.Contains(x.Id))
                .Select(x => new ColunaEvolucao(x.Id, x.Codigo, alunosPorAvaliacao.GetValueOrDefault(x.Id)))
                .ToList();

            var porItemEAvaliacao = contagens.ToDictionary(x => (x.ItemId, x.AvaliacaoId));
            var itens = await ItensAsync(modelo.Medida, contagens.Select(x => x.ItemId).Distinct().ToList());

            modelo.Linhas = itens.Select(item =>
            {
                var taxas = modelo.Colunas
                    .Select(coluna => porItemEAvaliacao.TryGetValue((item.Id, coluna.AvaliacaoId), out var contagem) && contagem.Respostas > 0
                        ? Math.Round(100.0 * contagem.Corretas / contagem.Respostas, 1)
                        : (double?)null)
                    .ToList();

                var conhecidas = taxas.OfType<double>().ToList();
                return new LinhaEvolucao
                {
                    Grupo = item.Grupo,
                    Nome = item.Nome,
                    Taxas = taxas,
                    Variacao = conhecidas.Count >= 2 ? Math.Round(conhecidas[^1] - conhecidas[0], 1) : null,
                };
            }).ToList();

            if (!string.IsNullOrEmpty(formato))
            {
                return Exportar(modelo.ParaExportacao(), formato);
            }

            return View(modelo);
        }

        // Escola, turma e aluno escolhidos (cada um só vale se pertencer ao anterior e ao escopo
        // do usuário) e as opções dos três campos.
        private async Task MontarRecorteAsync(EvolucaoViewModel modelo, EvolucaoViewModel filtros)
        {
            var escolas = await (await _escopo.FiltrarAsync(_context.Escolas.AsNoTracking()))
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();

            modelo.EscolaId = escolas.Any(x => x.Id == filtros.EscolaId) ? filtros.EscolaId : null;
            modelo.Escolas = escolas.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.EscolaId)).ToList();
            modelo.Recorte = modelo.EscopoRestrito ? "Escolas vinculadas ao seu usuário" : "Município";

            if (modelo.EscolaId is null)
            {
                return;
            }

            modelo.Recorte = escolas.First(x => x.Id == modelo.EscolaId).Nome;

            var turmas = await _context.Turmas
                .AsNoTracking()
                .Where(x => x.Sala.EscolaId == modelo.EscolaId)
                .OrderBy(x => x.Etapa.Nome)
                .ThenBy(x => x.Nome)
                .Select(x => new { x.Id, Nome = x.Etapa.Nome + " – " + x.Nome })
                .ToListAsync();

            modelo.TurmaId = turmas.Any(x => x.Id == filtros.TurmaId) ? filtros.TurmaId : null;
            modelo.Turmas = turmas.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.TurmaId)).ToList();

            if (modelo.TurmaId is null)
            {
                return;
            }

            modelo.Recorte += " › " + turmas.First(x => x.Id == modelo.TurmaId).Nome;

            var alunos = await _context.Alunos
                .AsNoTracking()
                .Where(x => x.TurmaId == modelo.TurmaId)
                .OrderBy(x => x.Nome)
                .Select(x => new { x.Id, x.Nome })
                .ToListAsync();

            modelo.AlunoId = alunos.Any(x => x.Id == filtros.AlunoId) ? filtros.AlunoId : null;
            modelo.Alunos = alunos.Select(x => new SelectListItem(x.Nome, x.Id.ToString(CultureInfo.InvariantCulture), x.Id == modelo.AlunoId)).ToList();

            if (modelo.AlunoId is not null)
            {
                modelo.Recorte += " › " + alunos.First(x => x.Id == modelo.AlunoId).Nome;
            }
        }

        private static IQueryable<ContagemEvolucao> ContarPorItem(IQueryable<RespostaAluno> respostas, MedidaRelatorio medida) => medida switch
        {
            MedidaRelatorio.Disciplina => respostas
                .GroupBy(x => new { x.AvaliacaoId, ItemId = x.Alternativa.Questao.Descritor.Tema.DisciplinaId })
                .Select(g => new ContagemEvolucao { AvaliacaoId = g.Key.AvaliacaoId, ItemId = g.Key.ItemId, Respostas = g.Count(), Corretas = g.Count(x => x.Alternativa.Correta) }),
            MedidaRelatorio.Tema => respostas
                .GroupBy(x => new { x.AvaliacaoId, ItemId = x.Alternativa.Questao.Descritor.TemaId })
                .Select(g => new ContagemEvolucao { AvaliacaoId = g.Key.AvaliacaoId, ItemId = g.Key.ItemId, Respostas = g.Count(), Corretas = g.Count(x => x.Alternativa.Correta) }),
            _ => respostas
                .GroupBy(x => new { x.AvaliacaoId, ItemId = x.Alternativa.Questao.DescritorId })
                .Select(g => new ContagemEvolucao { AvaliacaoId = g.Key.AvaliacaoId, ItemId = g.Key.ItemId, Respostas = g.Count(), Corretas = g.Count(x => x.Alternativa.Correta) }),
        };

        // Nomes dos itens, na mesma ordem dos relatórios: disciplina, tema e descritor por id.
        private async Task<List<(int Id, string? Grupo, string Nome)>> ItensAsync(MedidaRelatorio medida, List<int> ids)
        {
            switch (medida)
            {
                case MedidaRelatorio.Disciplina:
                    return (await _context.Disciplinas.AsNoTracking()
                        .Where(x => ids.Contains(x.Id))
                        .OrderBy(x => x.Id)
                        .Select(x => new { x.Id, x.Nome })
                        .ToListAsync())
                        .Select(x => (x.Id, (string?)null, x.Nome)).ToList();
                case MedidaRelatorio.Tema:
                    return (await _context.Temas.AsNoTracking()
                        .Where(x => ids.Contains(x.Id))
                        .OrderBy(x => x.DisciplinaId).ThenBy(x => x.Id)
                        .Select(x => new { x.Id, Grupo = x.Disciplina.Nome, x.Nome })
                        .ToListAsync())
                        .Select(x => (x.Id, (string?)x.Grupo, x.Nome)).ToList();
                default:
                    return (await _context.Descritores.AsNoTracking()
                        .Where(x => ids.Contains(x.Id))
                        .OrderBy(x => x.Tema.DisciplinaId).ThenBy(x => x.TemaId).ThenBy(x => x.Id)
                        .Select(x => new { x.Id, Grupo = x.Tema.Disciplina.Nome, x.Nome })
                        .ToListAsync())
                        .Select(x => (x.Id, (string?)x.Grupo, x.Nome)).ToList();
            }
        }

        private sealed class ContagemEvolucao
        {
            public int AvaliacaoId { get; init; }
            public int ItemId { get; init; }
            public int Respostas { get; init; }
            public int Corretas { get; init; }
        }
    }
}
