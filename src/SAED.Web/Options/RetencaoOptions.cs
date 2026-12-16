namespace SAED.Web.Options
{
    // Por quanto tempo guardar dados que só servem por um período (LGPD: necessidade).
    // Seção "Retencao" da configuração; 0 desliga a limpeza daquele item.
    public class RetencaoOptions
    {
        // Histórico de alterações (tela de auditoria).
        public int AuditoriaDias { get; set; } = 730;

        // Provas começadas e nunca concluídas.
        public int ProvasEmAndamentoDias { get; set; } = 30;

        // Códigos de acesso vencidos.
        public int CodigosVencidosDias { get; set; } = 1;
    }
}
