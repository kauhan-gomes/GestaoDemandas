namespace GestaoDemandas.Domain.Tickets;

public enum StatusTicket
{
    Aberto = 1,
    EmAndamento = 2,
    EmImpedimento = 3,
    Concluido = 4,
    Cancelado = 5,
}

public enum Prioridade
{
    Baixa = 1,
    Media = 2,
    Alta = 3,
    Urgente = 4,
}

public enum Periodicidade
{
    Avulso = 0,
    Diario = 1,
    Semanal = 2,
    Mensal = 3,
}

public enum TipoEventoTicket
{
    Criado = 1,
    Editado = 2,
    Reatribuido = 3,
    Iniciado = 4,
    ImpedimentoSinalizado = 5,
    Retomado = 6,
    Finalizado = 7,
    HorariosAjustados = 8,
    Cancelado = 9,
    Reaberto = 10,
    Pausado = 11,
}
