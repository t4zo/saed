// Paginação, ordenação e busca das listagens (<table id="dataTable">).
// A busca usa o campo do cabeçalho da página (partial Table/_Header), não o da biblioteca.
import { DataTable } from "simple-datatables";

export function iniciarTabelas() {
    const tabela = document.querySelector("#dataTable");
    if (!tabela || tabela.tBodies[0]?.rows.length === 0) return;

    const dataTable = new DataTable(tabela, {
        searchable: true,
        perPage: 10,
        perPageSelect: [10, 25, 50, 100],
        template: (opcoes) => `
            <div class="${opcoes.classes.container}"></div>
            <div class="${opcoes.classes.bottom} uk-flex uk-flex-between uk-flex-middle uk-flex-wrap uk-margin-small-top">
                <div class="${opcoes.classes.dropdown}">
                    <label><select class="${opcoes.classes.selector} uk-select uk-form-small uk-form-width-xsmall" name="per-page"></select> ${opcoes.labels.perPage}</label>
                </div>
                <div class="${opcoes.classes.info}" aria-live="polite"></div>
                <nav class="${opcoes.classes.pagination}" aria-label="Páginas"></nav>
            </div>`,
        labels: {
            placeholder: "Pesquisar",
            searchTitle: "Pesquisar na tabela",
            searchLabel: "Pesquisar",
            perPage: "registros por página",
            pageTitle: "Página {page}",
            noRows: "Nenhum registro",
            noResults: "Nenhum registro encontrado",
            info: "{start} a {end} de {rows} registros",
            sortHint: "Ative para ordenar",
        },
    });

    // As reticências da paginação vêm como link oculto para leitores de tela, mas focável.
    const ajustarPaginacao = () => {
        for (const reticencias of tabela.closest(".datatable-wrapper")?.querySelectorAll(".datatable-ellipsis a, .datatable-ellipsis button") ?? []) {
            reticencias.tabIndex = -1;
        }
    };
    ajustarPaginacao();
    for (const evento of ["datatable.update", "datatable.page", "datatable.search", "datatable.sort", "datatable.perpage"]) {
        dataTable.on(evento, ajustarPaginacao);
    }

    for (const busca of document.querySelectorAll("[data-busca-tabela]")) {
        busca.addEventListener("input", () => {
            // Os dois campos (tela larga e estreita) mostram o mesmo termo.
            for (const outro of document.querySelectorAll("[data-busca-tabela]")) {
                if (outro !== busca) outro.value = busca.value;
            }
            dataTable.search(busca.value);
        });
        busca.closest("form")?.addEventListener("submit", (e) => e.preventDefault());
    }
}
