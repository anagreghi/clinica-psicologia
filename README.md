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
Cada profissional entra com **passkey** (ou, como alternativa, usuário e senha), vê só a sua agenda e marca as
datas e horários em que não atende, que somem da tela de agendamento; a administração vê todas e filtra por
profissional. As senhas ficam na API, que também aplica a restrição. A tela se atualiza sozinha a cada 15 segundos.

A origem do site precisa estar liberada no CORS da API (`Cors:Origens`) e nas passkeys da API
(`Passkeys:RpId` e `Passkeys:Origens`). Quem muda `Api:Url` precisa mudar também o `connect-src` da CSP no
`index.html` (um teste confere que os dois batem).

## Segurança

O que o site aplica, item a item do padrão de segurança dos projetos (OWASP Top 10:2025, ASVS 5.0 nível 2,
NIST SP 800-63B-4 e LGPD). As regras de acesso valem na API; o site é a tela.

**1. Login no painel**
- **"Entrar com passkey" é o botão principal**: o navegador oferece as passkeys deste site e a pessoa confirma
  com biometria, PIN ou bloqueio de tela, sem digitar usuário nem senha. A ponte com o WebAuthn do navegador fica
  em `wwwroot/js/passkeys.js` (módulo carregado pelo C#, sem script inline).
- Usuário e senha ficam como alternativa, com a dica "15 caracteres ou mais"; o campo aceita até 128.
- Na área logada, **Acesso e segurança**: cadastrar uma passkey neste aparelho, ver e remover as minhas, e
  **sair de todos os aparelhos**.

**2. Acesso mínimo**
- A tela só mostra o que a API devolve; quem vê o quê (cada profissional a própria agenda, a administração todas)
  é decidido na API, em cada pedido.

**3. Sessão**
- O token da API fica **só na memória** do app (`PainelApi`), nunca em `localStorage`, `sessionStorage` ou cookie:
  recarregar a página ou fechar a aba pede para entrar de novo. Um teste procura uso de armazenamento no código.
- **Sai sozinho com 15 minutos sem uso** do painel (teclado, mouse, toque), com aviso um minuto antes e uma
  mensagem depois. A contagem é do site porque a agenda se atualiza sozinha e manteria a sessão viva na API.
- Quando a API pede **confirmação de identidade** antes de uma ação sensível (cancelar sessão, liberar horário,
  cadastrar ou remover passkey, sair de todos), aparece o diálogo "Confirme que é você" com passkey ou senha;
  confirmado, a ação é repetida sozinha. Cancelado, nada é feito e a sessão continua.
- "Sair" encerra a sessão na API, não só na tela.

**4. Transporte**
- O GitHub Pages só entrega por HTTPS, e o domínio `github.io` está na lista de HSTS pré-carregada dos navegadores.
  A API também é HTTPS.

**6. Código e dependências**
- Versões de pacotes fixas no `.csproj`; actions do GitHub travadas pelo commit.
- No workflow de publicação: testes, `dotnet list package --vulnerable --include-transitive` (falha com qualquer
  pacote vulnerável) e **gitleaks** no histórico inteiro; a publicação só acontece se tudo passar. **Dependabot**
  para NuGet e GitHub Actions.

**7. Configuração**
- **CSP por `<meta http-equiv>`** no `index.html` (o GitHub Pages não deixa configurar cabeçalhos):
  `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' data:;
  connect-src 'self'` + a origem da API; `object-src 'none'; base-uri 'self'; form-action 'self'`.
  - `'wasm-unsafe-eval'` é o mínimo que o navegador exige para compilar o WebAssembly do .NET; não libera `eval`
    de JavaScript.
  - **Sem `'unsafe-inline'`**: o script que estava dentro do `index.html` foi para `wwwroot/js/site.js`, e o
    `importmap` inline do Blazor saiu (com `WasmFingerprintAssets` desligado, os arquivos do .NET têm nome fixo e
    não precisam dele). Nenhum componente usa `style=` nem evento inline; um teste confere.
  - O endereço local da API (`http://localhost:5190`) só existe no `index.html` de desenvolvimento: a publicação
    o retira e falha se ele sobrar.
- `<meta name="referrer" content="no-referrer">`: nenhum endereço do site vai para outros sites.
- O `404.html` (que o GitHub Pages usa para as rotas do Blazor) é cópia do `index.html`, com a mesma CSP.

**8 e 9. LGPD**
- O painel mostra dados de pacientes só para quem entrou e não guarda nada no navegador: a agenda fica na memória
  da página e some ao sair.

### Configuração

| Onde | O quê |
| --- | --- |
| `src/ClinicaPsicologia/wwwroot/appsettings.json` | `Api:Url`: endereço da clinica-api (já existia) |
| `src/ClinicaPsicologia/wwwroot/index.html` | `connect-src` da CSP: a mesma origem de `Api:Url` |
| clinica-api, no Render → Environment | `Passkeys__RpId` = `anagreghi.github.io` e `Passkeys__Origens__0` = `https://anagreghi.github.io` |

### Limites

- **Passkey depende da API**: o site é só arquivos estáticos; o desafio, a conferência da assinatura e as passkeys
  cadastradas ficam na clinica-api. No plano gratuito do Render o banco da API é apagado ao reiniciar, então a
  passkey precisa ser cadastrada de novo (entrando com a senha).
- **Sem cabeçalhos HTTP próprios**: o GitHub Pages não permite configurá-los. A CSP em `<meta>` não aceita
  `frame-ancestors`, então não há como impedir que outro site mostre este dentro de um quadro; o painel não tem
  ação de um clique só (as sensíveis pedem confirmação de identidade), o que reduz o risco.
- **TLS** é controlado pelo GitHub Pages (site) e pelo Render (API).
- A saída por inatividade é da página: com a aba fechada, quem encerra a sessão é a própria API (15 minutos sem
  uso, 12 horas no total).
- **Sem pentest nem DAST**: a cobertura vem dos testes automatizados.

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
  Services/PainelApi.cs                painel da equipe: login, passkeys, confirmação de identidade
  Services/PasskeysDoNavegador.cs      ponte com o WebAuthn do navegador (wwwroot/js/passkeys.js)
  Services/Inatividade.cs              saída automática com 15 minutos sem uso
  Pages/Painel.razor                   painel da equipe em /painel
  Services/OcupacaoAgenda.cs           ocupação da agenda simulada
  Models/                              serviço, profissional, solicitação com validações
  Data/DadosClinica.cs                 conteúdo da clínica
tests/ClinicaPsicologia.Tests/         testes das regras, do cliente da API e da CSP (xUnit)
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

A cada push na `main`, o GitHub Actions (`.github/workflows/deploy.yml`) roda os testes, a varredura de
pacotes vulneráveis e o gitleaks, publica o app e envia para o GitHub Pages. No repositório, em **Settings → Pages**, escolha **Source: GitHub Actions**.
