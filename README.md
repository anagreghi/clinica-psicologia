# Acolher · Clínica de Psicologia

**Ver online:** https://anagreghi.github.io/clinica-psicologia/ · API de agendamento: [clinica-api](https://github.com/anagreghi/clinica-api)

Site *one page* de uma clínica de psicologia **fictícia**, feito em **C# com Blazor WebAssembly (.NET 10)**.
O C# roda direto no navegador, então o site é publicado como arquivos estáticos no GitHub Pages, sem servidor.

## Funcionalidades

- Página única com atendimentos, equipe, como funciona, perguntas frequentes e contato
- **Agendamento online em etapas**: serviço → profissional e modalidade → dia e horário → dados
  - horários gerados a partir do expediente de cada profissional, da duração do serviço e do intervalo entre sessões
  - antecedência mínima de 12 horas e agenda aberta até 21 dias à frente
  - **feriados nacionais**, inclusive os móveis (Carnaval, Sexta-feira Santa e Corpus Christi, calculados a partir da Páscoa)
  - serviços que são somente presenciais bloqueiam a opção online
  - validação do formulário com DataAnnotations (telefone com DDD, e-mail, consentimento LGPD)
  - protocolo de confirmação; o horário reservado sai da agenda
- "Próximo horário disponível" em cada atendimento
- Layout responsivo e acessível (navegação por teclado, `aria-*`, respeita "reduzir movimento")

## Integração com a API

O site lê os horários e grava os agendamentos na [clinica-api](https://github.com/anagreghi/clinica-api)
quando `Api:Url` está preenchido em `src/ClinicaPsicologia/wwwroot/appsettings.json`:

```json
{ "Api": { "Url": "https://endereco-da-api" } }
```

- **Com a URL:** a reserva vai para o banco da API e o paciente recebe protocolo e código de acesso.
  Se a API falhar, o site avisa e permite tentar de novo; nunca finge que agendou.
- **Sem a URL:** agenda simulada. Parte dos horários aparece ocupada e nenhum dado sai do navegador.

Com a API ligada, a equipe da clínica usa o **painel** em `/painel`: vê as sessões por dia e cancela.
Cada profissional entra com usuário e senha, vê só a sua agenda e marca as datas e horários em que não atende,
que somem da tela de agendamento; a administração vê todas e filtra por
profissional. As senhas ficam na API, que também aplica a restrição. A tela se atualiza sozinha a cada 15 segundos.

A origem do site precisa estar liberada no CORS da API (`Cors:Origens`).

## Tecnologias

C# · .NET 10 · Blazor WebAssembly · xUnit · HTML · CSS · GitHub Actions · GitHub Pages

## Estrutura

```
src/ClinicaPsicologia/
  Pages/Home.razor                     página única
  Components/FormularioAgendamento.razor
  Services/AgendaService.cs            regras de horários e agendamento
  Services/Feriados.cs                 feriados fixos e móveis
  Services/AgendaOnline.cs             contrato da agenda e versão simulada
  Services/AgendaApi.cs                agenda real, via clinica-api
  Services/OcupacaoAgenda.cs           ocupação da agenda simulada
  Models/                              serviço, profissional, solicitação com validações
  Data/DadosClinica.cs                 conteúdo da clínica
tests/ClinicaPsicologia.Tests/         testes das regras (xUnit)
```

`AgendaService` recebe o relógio (`TimeProvider`) e a agenda (`IOcupacaoAgenda`) por injeção de
dependência, o que permite testar as regras com data fixa.

## Rodar localmente

Requer o [.NET SDK 10](https://dotnet.microsoft.com/download).

```bash
dotnet test                              # testes
dotnet run --project src/ClinicaPsicologia   # http://localhost:5288
```

Em desenvolvimento o site usa a API em `http://localhost:5190` (`appsettings.Development.json`), então
suba a clinica-api antes. Para usar a agenda simulada, deixe `Api:Url` vazio nesse arquivo.

## Publicação

A cada push na `main`, o GitHub Actions (`.github/workflows/deploy.yml`) roda os testes, publica o
app e envia para o GitHub Pages. No repositório, em **Settings → Pages**, escolha **Source: GitHub Actions**.
