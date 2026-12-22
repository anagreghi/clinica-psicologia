using ClinicaPsicologia;
using ClinicaPsicologia.Data;
using ClinicaPsicologia.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IOcupacaoAgenda>(new OcupacaoSimulada());
builder.Services.AddSingleton(sp => new AgendaService(
    sp.GetRequiredService<TimeProvider>(),
    sp.GetRequiredService<IOcupacaoAgenda>(),
    DadosClinica.Servicos,
    DadosClinica.Profissionais));

// com Api:Url em wwwroot/appsettings.json os agendamentos vão para a clinica-api; sem ela, agenda simulada
var urlApi = builder.Configuration["Api:Url"];
if (string.IsNullOrWhiteSpace(urlApi))
{
    builder.Services.AddSingleton<IAgendaOnline, AgendaSimulada>();
}
else
{
    builder.Services.AddSingleton<IAgendaOnline>(sp => new AgendaApi(
        new HttpClient
        {
            BaseAddress = new Uri(urlApi.TrimEnd('/') + "/"),
            // no plano gratuito do Render a primeira chamada pode levar cerca de 1 minuto
            Timeout = TimeSpan.FromSeconds(120),
        },
        sp.GetRequiredService<AgendaService>()));
}

await builder.Build().RunAsync();
