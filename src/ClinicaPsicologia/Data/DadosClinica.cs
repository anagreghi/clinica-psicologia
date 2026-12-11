using ClinicaPsicologia.Models;

namespace ClinicaPsicologia.Data;

/// <summary>Conteúdo da clínica fictícia usada nesta demonstração.</summary>
public static class DadosClinica
{
    public const string Nome = "Acolher";
    public const string Subtitulo = "Clínica de Psicologia";
    public const string Endereco = "Rua das Palmeiras, 123 — sala 4 · Centro, Londrina/PR";
    public const string Telefone = "(43) 3000-0000";
    public const string WhatsApp = "(43) 90000-0000";
    public const string Email = "contato@acolher.exemplo";
    public const string Horario = "Segunda a sexta, 8h às 20h · Sábado, 8h às 12h";

    public static readonly IReadOnlyList<Servico> Servicos =
    [
        new("individual", "Psicoterapia individual",
            "Espaço seguro para falar sobre ansiedade, autoestima, luto, relações e momentos de mudança.",
            "🌿", 50, 180m, PermiteOnline: true),
        new("casal", "Terapia de casal",
            "Ajuda para o casal melhorar a comunicação, lidar com conflitos e reconstruir acordos.",
            "🤝", 80, 260m, PermiteOnline: true),
        new("infantil", "Psicologia infantil",
            "Atendimento lúdico para crianças de 4 a 12 anos, com orientação contínua aos responsáveis.",
            "🧸", 50, 190m, PermiteOnline: false),
        new("avaliacao", "Avaliação psicológica",
            "Entrevista inicial do processo de avaliação, com testes padronizados e laudo ao final.",
            "📋", 90, 320m, PermiteOnline: false),
    ];

    private static IReadOnlyList<JanelaAtendimento> Semana(DayOfWeek[] dias, int deHora, int ateHora) =>
        dias.Select(d => new JanelaAtendimento(d, new TimeOnly(deHora, 0), new TimeOnly(ateHora, 0))).ToList();

    public static readonly IReadOnlyList<Profissional> Profissionais =
    [
        new("marina", "Marina Costa", "CRP 08/00001", "Terapia Cognitivo-Comportamental",
            "Atende adultos e casais. Trabalha principalmente com ansiedade, estresse e relacionamentos.",
            ["individual", "casal"],
            [
                ..Semana([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 8, 12),
                ..Semana([DayOfWeek.Monday, DayOfWeek.Wednesday], 14, 18),
            ]),
        new("rafael", "Rafael Lima", "CRP 08/00002", "Psicanálise",
            "Atende adultos e adolescentes, em processos de autoconhecimento, luto e questões de identidade.",
            ["individual", "avaliacao"],
            [
                ..Semana([DayOfWeek.Tuesday, DayOfWeek.Thursday], 13, 20),
                ..Semana([DayOfWeek.Saturday], 8, 12),
            ]),
        new("beatriz", "Beatriz Nogueira", "CRP 08/00003", "Psicologia Infantil e Análise do Comportamento",
            "Atende crianças e orienta famílias em questões de desenvolvimento, escola e comportamento.",
            ["infantil", "avaliacao", "individual"],
            [
                ..Semana([DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday], 8, 12),
                ..Semana([DayOfWeek.Friday], 14, 19),
            ]),
    ];

    public static readonly IReadOnlyList<(string Pergunta, string Resposta)> Perguntas =
    [
        ("Como funciona a primeira sessão?",
         "É uma conversa para entender o que trouxe você até aqui, explicar como funciona o acompanhamento e combinar a frequência dos encontros."),
        ("O atendimento online funciona tão bem quanto o presencial?",
         "Para a maioria das demandas, sim. As sessões online são feitas por videochamada em plataforma segura, e você só precisa de um lugar reservado e boa conexão."),
        ("Vocês atendem por convênio?",
         "Os atendimentos são particulares. Emitimos recibo para você solicitar reembolso ao seu plano de saúde."),
        ("O que é dito na sessão é sigiloso?",
         "Sim. O sigilo é um dever ético do psicólogo, previsto no Código de Ética Profissional."),
        ("Posso remarcar ou cancelar?",
         "Pode, sem custo, com pelo menos 24 horas de antecedência, pelo telefone ou WhatsApp."),
    ];
}
