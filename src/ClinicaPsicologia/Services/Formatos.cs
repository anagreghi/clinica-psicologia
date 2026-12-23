using System.Globalization;

namespace ClinicaPsicologia.Services;

/// <summary>
/// Formatação em português sem depender dos dados de cultura do navegador
/// (o app usa globalização invariante para baixar menos arquivos).
/// </summary>
public static class Formatos
{
    private static readonly string[] DiasCurtos = ["dom", "seg", "ter", "qua", "qui", "sex", "sáb"];
    private static readonly string[] DiasLongos =
        ["domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado"];
    private static readonly string[] Meses =
        ["janeiro", "fevereiro", "março", "abril", "maio", "junho",
         "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

    private static readonly NumberFormatInfo Numero = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
    };

    public static string Moeda(decimal valor) => "R$ " + valor.ToString("#,##0.00", Numero);

    public static string DiaSemanaCurto(DateOnly data) => DiasCurtos[(int)data.DayOfWeek];

    public static string DiaMes(DateOnly data) => $"{data.Day:00}/{data.Month:00}";

    public static string Hora(TimeOnly hora) => $"{hora.Hour:00}:{hora.Minute:00}";

    /// <summary>Ex.: "sáb 02/01 a dom 10/01 · dia inteiro" ou "qua 13/01 · 14:00 às 18:00".</summary>
    public static string Periodo(DateOnly de, DateOnly ate, TimeOnly? horaInicio, TimeOnly? horaFim)
    {
        var dias = $"{DiaSemanaCurto(de)} {DiaMes(de)}" + (ate == de ? "" : $" a {DiaSemanaCurto(ate)} {DiaMes(ate)}");
        return horaInicio is { } i && horaFim is { } f ? $"{dias} · {Hora(i)} às {Hora(f)}" : $"{dias} · dia inteiro";
    }

    /// <summary>Ex.: "quinta-feira, 17 de dezembro às 14:00".</summary>
    public static string DataHoraLonga(DateTime momento) =>
        $"{DataLonga(DateOnly.FromDateTime(momento))} às {Hora(TimeOnly.FromDateTime(momento))}";

    /// <summary>Ex.: "quinta-feira, 17 de dezembro".</summary>
    public static string DataLonga(DateOnly data) =>
        $"{DiasLongos[(int)data.DayOfWeek]}, {data.Day} de {Meses[data.Month - 1]}";
}
