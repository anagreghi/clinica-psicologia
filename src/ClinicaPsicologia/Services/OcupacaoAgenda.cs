namespace ClinicaPsicologia.Services;

/// <summary>Informa quais horários já estão ocupados e registra novas reservas.</summary>
public interface IOcupacaoAgenda
{
    bool EstaOcupado(string profissionalId, DateTime inicio);
    void Reservar(string profissionalId, DateTime inicio);
}

/// <summary>
/// Agenda de demonstração: sem banco de dados, parte dos horários aparece ocupada de forma
/// determinística (sempre os mesmos para o mesmo dia) e as reservas ficam só na memória.
/// </summary>
public sealed class OcupacaoSimulada(int percentualOcupado = 35) : IOcupacaoAgenda
{
    private readonly HashSet<(string, DateTime)> _reservas = [];

    public bool EstaOcupado(string profissionalId, DateTime inicio) =>
        _reservas.Contains((profissionalId, inicio)) ||
        HashEstavel($"{profissionalId}|{inicio:yyyyMMddHHmm}") % 100 < percentualOcupado;

    public void Reservar(string profissionalId, DateTime inicio) => _reservas.Add((profissionalId, inicio));

    // string.GetHashCode muda a cada execução; FNV-1a dá sempre o mesmo resultado.
    private static uint HashEstavel(string texto)
    {
        var hash = 2166136261u;
        foreach (var c in texto)
            hash = (hash ^ c) * 16777619u;
        return hash;
    }
}
