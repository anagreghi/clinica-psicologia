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

await builder.Build().RunAsync();
