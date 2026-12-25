---
id: SPEC-0011
title: Bar, regras da noite e equipe
tier: full
type: feature
user_facing: false
security: [acesso, dados-usuario]
status: implemented
created: 2026-09-30
parent: SPEC-0010
depends_on: [SPEC-0009, SPEC-0034]
consumes_contract: []
contract_version: 2
touches: ["src/Modules/Venues/Juker.Modules.Venues/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**"]
adrs: [ADR-0004, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:3e375159690ae71bfe3303a857352740673edbe24d64c511823786de243db315;emendas=1
---

# SPEC-0011 — Bar, regras da noite e equipe

## 1. Visão Geral
Quem instala o Juker cria o bar com um comando: nome, números de comanda que valem e regras da noite, como três músicas por comanda e virada às seis da manhã. Outro comando dá a cada pessoa da equipe um usuário e uma senha, mostrada uma vez só. Quem esquece a senha recebe outra na hora, e quem fica chutando senha é bloqueado por um tempo.

## 2. Motivação & Escopo
**Motivação:** nenhuma tela nem regra funciona sem um bar cadastrado, e o painel precisa saber quem é da equipe. No piloto há um bar só, criado por quem instala: um comando resolve em um minuto, sem tela de cadastro.

**Objetivos (dentro do escopo):**
- Comando `venue`: cria o bar, muda as regras da noite e mostra como ficou.
- Comando `staff`: cria o usuário de uma pessoa da equipe ou gera senha nova para ela.
- `IVenuesModule` de verdade: achar o bar e ler as regras em vigor.
- `IStaffAccounts` de verdade: entrar, reconhecer a sessão e sair, com limite de tentativas erradas.
- Limpeza diária das sessões vencidas.

**Não-objetivos (fora do escopo):**
- Tela de entrada e painel: SPEC-0023. Mudar regras e senha pela tela: SPEC-0040.
- Apagar bar ou pessoa, trocar o `slug` do bar e ter níveis de acesso: no piloto, todos da equipe podem o mesmo.
- Recuperar senha por e-mail: quem instala gera outra pelo comando.

## 3. Dependências
- **Implementações necessárias:** SPEC-0009 (código de sessão, limite de tentativas e chave de rede) e SPEC-0034 (comandos, banco atualizado na subida, tarefas diárias e `RunAdminAsync`). Por elas já chegam os tipos da SPEC-0032 e o kit da SPEC-0033.
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta, chave ou serviço de fora.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O módulo Venues é uma casca: `VenuesModule.cs` não registra nada e o `.csproj` só referencia o próprio `.Contracts`. Valem o ADR-0004 (um schema e um `DbContext` por módulo) e o ADR-0022 (sessões, senha e separação entre bares).

**Decisão:** `VenuesDbContext` com três tabelas: bares, pessoas da equipe e sessões. A de bares não tem dono (não é `ITenantScoped`); as outras duas têm. Bar e regras são lidos do banco a cada consulta, sem cópia em memória. A senha é conferida pelo `PasswordHasher<T>` do ASP.NET Core; a sessão usa `SessionToken` e o limite usa `IAttemptLimiter`, os dois da SPEC-0009.

**Justificativa:** o comando roda em outro processo, ao lado do servidor no ar. Lendo sempre do banco, a mudança vale na consulta seguinte, e um bar só não dá volume que peça memória.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** ASP.NET Core Identity (tabelas e recursos que o piloto não usa, ADR-0022); senha digitada no comando (ficaria no histórico do terminal e seria fraca); guardar as regras em memória (a mudança por comando só valeria depois de reiniciar).

**ADRs:** ADR-0004 e ADR-0022.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — um bar e menos de dez pessoas na equipe; cada leitura é uma consulta por chave.
- **Segurança:** ver 6.2. O banco guarda só o hash da senha e o hash do código de sessão; senha, código e chave de rede nunca vão para o log — IT-04.
- **Privacidade e dados pessoais:** da equipe se guarda nome, usuário e hash da senha, sem e-mail, telefone ou endereço de rede — IT-04. Sessão vencida some na limpeza diária — IT-12.
- **Disponibilidade e resiliência:** repetir o mesmo `venue` dá o mesmo resultado — IT-02. Comando recusado não grava nada — IT-03 e IT-06.
- **Acessibilidade (UI):** N/A — sem tela nesta spec.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** os comandos `venue` e `staff` e a implementação de `IVenuesModule` e `IStaffAccounts`, com os tipos da SPEC-0032.
`venue` cria ou altera o bar e sempre termina mostrando as regras em vigor, o link do cliente e a equipe.
`staff` cria a pessoa ou troca a senha dela, e mostra a senha gerada uma única vez.
Entrar devolve um código de sessão que vale 30 dias; senha errada demais bloqueia o par usuário e rede, e também a rede.
O que o comando muda vale na leitura seguinte, com o Juker no ar e sem reiniciar.

```text
juker admin venue --slug rock [--name "Bar do Rock"] [--comandas 1-300] [--max-pending 1..10]
                  [--max-minutes 3..20] [--repeat-minutes 0..240] [--night-cutoff HH:mm]
juker admin staff --venue rock --user ana [--name "Ana"]
```

| Opção | Aceita | Ao criar | Texto do erro |
|---|---|---|---|
| `--slug` | 3 a 40 letras minúsculas sem acento, números e hífen | obrigatória | "Slug inválido: use de 3 a 40 letras minúsculas sem acento, números ou hífen." |
| `--name` (bar) | 2 a 60 letras, sem contar espaço nas pontas | obrigatória | "Nome inválido: use de 2 a 60 letras." |
| `--comandas` | mínimo-máximo, de 1 a 99.999, mínimo ≤ máximo | obrigatória | "Comandas inválidas: use mínimo-máximo, de 1 a 99999, como 1-300." |
| `--max-pending` | 1 a 10 músicas esperando | 3 | "--max-pending vai de 1 a 10." |
| `--max-minutes` | 3 a 20 minutos de vídeo | 10 | "--max-minutes vai de 3 a 20." |
| `--repeat-minutes` | 0 a 240 minutos | 60 | "--repeat-minutes vai de 0 a 240." |
| `--night-cutoff` | 00:00 a 11:59, com dois dígitos na hora | 06:00 | "--night-cutoff vai de 00:00 a 11:59, como 06:00." |
| `--venue` | `slug` de um bar que existe | obrigatória | "Não achei esse bar." |
| `--user` | 3 a 40 letras minúsculas sem acento, números, ponto e hífen | obrigatória | "Usuário inválido: use de 3 a 40 letras minúsculas sem acento, números, ponto ou hífen." |
| `--name` (pessoa) | 2 a 60 letras, sem contar espaço nas pontas | obrigatória | "Nome inválido: use de 2 a 60 letras." |

**Regras dos comandos**
- Recusa: o texto no stderr, nada no stdout, saída 1 e nada gravado, mesmo que as outras opções estejam certas. Com mais de um erro, aparece só um: o da primeira opção errada, na ordem da tabela. Os erros dos dois itens abaixo só são conferidos com todas as opções informadas certas. Texto no lugar de número recebe o erro da própria opção, e não o do leitor de comandos. Sem `--slug`, `--venue` ou `--user`, quem recusa é o leitor de comandos (SPEC-0034), também com saída 1.
- Bar novo sem `--name` ou sem `--comandas`: "Para criar o bar, informe --name e --comandas." Bar que já existe: muda só o que foi informado; só com `--slug`, nada muda e o comando mostra o estado.
- Usuário novo sem `--name`: "Esse usuário ainda não existe. Para criar, informe --name." O usuário é único no Juker inteiro; se é de outro bar: "Esse usuário já é de outro bar."
- Usuário que já existe ganha senha nova, todas as sessões dele acabam e, com `--name`, o nome muda também. O limite de tentativas não zera: quem estava bloqueado espera ou entra por outra rede. Para tirar o acesso de quem saiu da equipe, gere uma senha nova e não a passe adiante.
- Senha gerada: 16 símbolos sorteados com `RandomNumberGenerator` entre `abcdefghjkmnpqrstuvwxyz23456789` (sem `0 1 i l o`), mostrados em grupos de 4 com hífen.
- Links: `{Juker:PublicUrl}/b/{slug}` e `{Juker:PublicUrl}/admin/entrar`. Sem a configuração (desenvolvimento e testes), sai só o caminho: `/b/rock`.

**Saída completa**, com `Juker:PublicUrl` igual a `https://juker.exemplo`. A equipe aparece em ordem de usuário:

```text
$ juker admin venue --slug rock --name "Bar do Rock" --comandas 1-300
Bar criado: Bar do Rock (rock)

Regras da noite
  Comandas: 1 a 300
  Músicas esperando por comanda: 3
  Duração máxima do vídeo: 10 min
  Espera para repetir uma música: 60 min
  Virada da noite: 06:00

Link do cliente: https://juker.exemplo/b/rock
Equipe: ninguém ainda

$ juker admin staff --venue rock --user ana --name "Ana"
Usuário criado: ana (Ana)
Bar: Bar do Rock (rock)
Senha: k7mq-w3xe-9hdt-pz5v
Painel: https://juker.exemplo/admin/entrar

Guarde a senha agora: ela não aparece de novo.

$ juker admin venue --slug rock --comandas 1-400 --night-cutoff 05:00
Bar alterado: Bar do Rock (rock)

Regras da noite
  Comandas: 1 a 400
  Músicas esperando por comanda: 3
  Duração máxima do vídeo: 10 min
  Espera para repetir uma música: 60 min
  Virada da noite: 05:00

Link do cliente: https://juker.exemplo/b/rock
Equipe: ana (Ana), beto (Beto)

$ juker admin staff --venue rock --user ana
Senha nova: ana (Ana)
Bar: Bar do Rock (rock)
Senha: r4yb-8ncg-u6fa-s2jk
Painel: https://juker.exemplo/admin/entrar

Guarde a senha agora: ela não aparece de novo.
Quem estava no painel com esse usuário precisa entrar de novo.
```

Só com `--slug`, a primeira linha é "Bar: Bar do Rock (rock)" e o resto é igual ao de `venue`.

**`IVenuesModule`:** `FindBySlugAsync` não diferencia maiúscula e devolve o `slug` gravado. Bar que não existe: `null` nas duas buscas e `InvalidOperationException` em `GetRulesAsync`. Nenhuma das três mexe no `TenantScope`.

**`SignInAsync`**, nesta ordem:
1. Usuário: tira espaço das pontas e passa para minúsculas. Senha: passa para minúsculas e tira hífen e espaço. O hash gravado é o da senha nesse formato, e o limite conta pelo usuário nesse formato.
2. Reserva 1 tentativa na rede (regra `staff-network`, 30 em 15 min) e 1 no par usuário + rede (regra `staff-user`, 5 em 15 min), em janela deslizante. Uma das duas recusou: devolve a que tiver reservado e responde `TOO_MANY_ATTEMPTS`, sem conferir a senha.
3. Procura a pessoa em todos os bares. Se ela não existe, confere a senha contra um hash fixo, para gastar o mesmo trabalho.
4. Não conferiu: `INVALID_CREDENTIALS`, e a tentativa fica contada.
5. Conferiu: devolve as duas reservas e abre uma sessão nova de 30 dias, sem mexer nas outras da pessoa.

| Código | Tipo | Texto |
|---|---|---|
| `INVALID_CREDENTIALS` | Unauthorized | "Usuário ou senha inválidos." |
| `TOO_MANY_ATTEMPTS` | TooManyRequests | "Muitas tentativas. Tente em 15 minutos ou use os dados móveis." |

**`FindSessionAsync`** devolve a identidade antes de `ExpiresAt`; nesse instante e depois, `null`. **`SignOutAsync`** encerra só aquela sessão; código desconhecido não é erro. `IStaffAccounts` lê com `IgnoreQueryFilters(["Tenant"])` e não mexe no `TenantScope`. A tarefa diária, que também ignora esse filtro, apaga as sessões vencidas.

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`. `VenuesModule.cs` registra o `DbContext`, os dois comandos, as duas interfaces e a tarefa. O `.csproj` do módulo ganha referência a `Juker.Infrastructure` e a `Microsoft.EntityFrameworkCore.Design` (`PrivateAssets="all"`, versão já fixada). O `DbContext` precisa de uma `IDesignTimeDbContextFactory`: é por ela que o `dotnet ef` e o banco modelo dos testes acham as migrations.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Limites das opções | bordas de cada opção e texto no lugar de número | aceita dentro; fora, o texto daquela opção | UT-01 |
| Senha gerada | mil senhas | formato `xxxx-xxxx-xxxx-xxxx`, só os 31 símbolos, nenhuma repetida | UT-02 |
| Texto dos comandos | os quatro exemplos, com endereço público | igual ao da seção 6 | UT-04 |
| Criar o bar | primeiro exemplo da seção 6 | saída 0; as três leituras devolvem o bar e os padrões | IT-01 |
| Bar que não existe | `slug` "nada" e um `VenueId` desconhecido | `null`, `null` e exceção | IT-01 |
| Alterar o bar | `--comandas 1-400 --night-cutoff 05:00`, com o servidor no ar | só as duas regras mudam, já na leitura seguinte | IT-02 |
| Repetir e ver o bar | o mesmo comando de novo; depois só `--slug rock` | a mesma saída; depois o estado, sem mudar nada | IT-02 |
| Bar novo incompleto | só `--slug`; sem `--name`; sem `--comandas`; com `--max-pending 11` | "Para criar o bar, informe --name e --comandas."; no último, só o texto de `--max-pending`; saída 1 | IT-03 |
| Opção recusada em bar que existe | `--name "Outro"` com `--max-pending dez` ou com duas opções erradas | só o texto da primeira opção errada, saída 1 e o nome continua | IT-03 |
| Usuário novo | segundo exemplo da seção 6 | a senha mostrada entra, escrita de qualquer jeito | IT-04 |
| Senha nova | Ana com duas sessões abertas | as duas acabam, a senha velha é recusada e a nova entra | IT-05 |
| Recusas do `staff` | usuário novo sem nome; bar que não existe; usuário `An`; usuário de outro bar | o texto de cada uma, saída 1 e nada muda | IT-06 |
| Entrada recusada | senha errada; usuário que não existe | `INVALID_CREDENTIALS` nos dois | IT-07 |
| Erros demais no mesmo usuário | 5 erradas em 15 min, na mesma rede | `TOO_MANY_ATTEMPTS`, até a janela passar | IT-08 |
| Erros demais na rede | 30 erradas com usuários diferentes | `TOO_MANY_ATTEMPTS` para todos daquela rede | IT-09 |
| Várias sessões e saída | Ana no tablet e no celular; sai de um | o outro continua dentro | IT-11 |
| Sessão vencida | 30 dias depois da entrada | `null` | IT-11 |
| Limpeza diária | uma sessão vencida e uma em vigor | só a vencida some do banco | IT-12 |
| Dois bares | Bar do Rock com Ana e Bar do Samba com Bia | cada entrada devolve o próprio bar e cada `venue` mostra a própria equipe | IT-13 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | chutar a senha da Ana sem parar | da 6ª tentativa em 15 min em diante, `TOO_MANY_ATTEMPTS` mesmo com a senha certa; de outra rede, a senha certa entra | v5.0.0-6.3.1 | IT-08 |
| AB-02 | acesso | trocar de usuário a cada chute | a 31ª tentativa da rede é recusada; de outra rede, a senha certa entra | v5.0.0-6.3.1 | IT-09 |
| AB-03 | acesso | mandar 50 senhas ao mesmo tempo para furar a contagem | só 5 são conferidas; as outras recebem `TOO_MANY_ATTEMPTS` | v5.0.0-6.3.1 | IT-10 |
| AB-04 | acesso | descobrir pela resposta quem é da equipe | mesmo código, mesmo texto e uma conferência de hash nos dois casos; com a senha certa, entra | regra do produto | IT-07 |
| AB-05 | acesso | usar a sessão depois de sair ou de a senha ser trocada | `null`; a sessão que não foi encerrada continua | v5.0.0-7.4.1 | IT-05, IT-11 |
| AB-06 | acesso | pelo Bar do Samba, gerar senha para a Ana do Bar do Rock | "Esse usuário já é de outro bar." e a senha dela continua valendo; pelo próprio bar, a senha nova sai | v5.0.0-8.2.2 | IT-06 |
| AB-07 | dados-usuario | achar senha ou código de sessão no banco ou no log | só hashes no banco e nada no log; a senha mostrada entra | regra do produto | IT-04 |

### 6.3 Propriedades
| ID | Para toda entrada… | Origem | Entradas e bordas | Testes |
|---|---|---|---|---|
| INV-01 | a senha vale escrita de qualquer jeito, com maiúsculas, hífens e espaços em qualquer lugar, e deixa de valer com um símbolo trocado, a mais ou a menos | regra de negócio: ela é lida num papel e digitada no celular | senhas geradas; cada letra maiúscula ou não; de 0 a 10 hífens e espaços em posições sorteadas; em cada posição, outro dos 31 símbolos | UT-03 |

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — o módulo está vazio; não há comportamento entregue para prender.

### 7.2 Testes Unitários
- **UT-01** — Dado a tabela de opções da seção 6, quando entram os valores aceitos (`abc`, `bar-2` e 40 letras no `slug`; `ana.paula` e `beto-2` no usuário; `1-1`, `1-300` e `1-99999` nas comandas; 1 e 10; 3 e 20; 0 e 240; `00:00` e `11:59`; nome com 2 e com 60 letras) e os recusados (`ab`, 41 letras, `Rock`, `são`, `bar_2`; `ana_p`, `ana@bar`; `0-300`, `300-1`, `1-100000`, `300`; 0, 11 e `dez`; 2 e 21; -1 e 241; `12:00`, `6:00`, `24:00`; nome com 1 e com 61 letras), então os primeiros passam e cada um dos outros devolve o texto da própria opção.
- **UT-02** — Dado mil senhas geradas, quando conferidas uma a uma, então todas têm quatro grupos de 4 separados por hífen, usam só os 31 símbolos da seção 6 e nenhuma se repete.
- **UT-03** — Dado senhas geradas e variações feitas pelo CsCheck, quando o texto digitado passa pelo formato de comparação, então variações de maiúscula, hífen e espaço dão o mesmo texto da senha original, e um símbolo a mais, a menos ou trocado por outro dos 31 dá um texto diferente.
- **UT-04** — Dado o endereço `https://juker.exemplo` e os dados dos quatro exemplos, com as senhas dos exemplos, quando a saída é escrita, então os quatro textos são iguais aos da seção 6, linha por linha.

### 7.3 Testes de Integração
- **IT-01** — Dado o banco sem bares, quando `RunAdminAsync` recebe `venue --slug rock --name "Bar do Rock" --comandas 1-300`, então a saída é 0 com o primeiro exemplo da seção 6 (link `/b/rock`), `FindBySlugAsync` acha o bar por `rock` e por `Rock`, `FindAsync` acha pelo ID e `GetRulesAsync` traz 1 a 300, 3 músicas, 10 min, 60 min, 06:00 e `America/Sao_Paulo`; `slug` "nada" e um ID desconhecido devolvem `null`, e `GetRulesAsync` do ID desconhecido lança `InvalidOperationException`.
- **IT-02** — Dado o bar criado e as regras já lidas uma vez pelo mesmo host, quando `venue --slug rock --comandas 1-400 --night-cutoff 05:00` roda duas vezes, então as duas saídas são iguais e a leitura seguinte traz 1 a 400 e 05:00, com o resto e o ID iguais; `venue --slug rock` mostra o mesmo estado, começando por "Bar: Bar do Rock (rock)", e nada muda.
- **IT-03** — Dado só o Bar do Rock, quando `venue --slug novo` roda sem mais nada, só com `--name`, só com `--comandas` e só com `--max-pending 11`, e quando `venue --slug rock --name "Outro"` roda com `--max-pending dez` e com `--comandas 300-1 --max-pending 11`, então os seis saem com 1 e stdout vazio, e o stderr traz o texto de bar novo nos três primeiros, só o de `--max-pending` nos dois seguintes e só o de `--comandas` no último; `novo` não existe e o Bar do Rock continua com o mesmo nome e as mesmas regras.
- **IT-04** — Dado o Bar do Rock, quando `staff --venue rock --user ana --name "Ana"` roda e a senha mostrada entra por `SignInAsync`, com o usuário escrito "ANA" com um espaço em cada ponta e a senha em maiúsculas, sem hífens e com espaços, então volta uma sessão da Ana, do Bar do Rock, com validade em 2030-01-31 12:00 UTC, e `FindSessionAsync` devolve a mesma identidade; a senha (com hífen, sem hífen e como foi digitada), o código de sessão e a chave de rede não aparecem no texto de nenhuma linha das tabelas do módulo nem em nenhuma mensagem guardada por um `ILoggerProvider` do teste, com todos os níveis ligados do comando à entrada.
- **IT-05** — Dado Ana com duas sessões e Beto com uma, quando `staff --venue rock --user ana --name "Ana Paula"` roda, então as duas sessões da Ana devolvem `null`, a de Beto continua, a senha antiga dá `INVALID_CREDENTIALS` e a nova entra com o nome "Ana Paula".
- **IT-06** — Dado Ana no Bar do Rock com uma sessão aberta e o Bar do Samba sem equipe, quando `staff` roda com usuário novo sem `--name`, com `--venue nada`, com `--user An` e com `--venue samba --user ana --name "Ana"`, então os quatro saem com 1 e o texto da seção 6, e a senha e a sessão da Ana continuam valendo; `--venue rock --user ana` gera senha nova.
- **IT-07** — Dado Ana cadastrada e um `IPasswordHasher` que conta as conferências, quando entram a senha errada da Ana, um usuário que não existe e a senha certa, cada um numa rede, então os dois primeiros dão `INVALID_CREDENTIALS` com o mesmo texto, o terceiro entra e cada tentativa custou exatamente uma conferência.
- **IT-08** — Dado Ana, quando ela entra dez vezes seguidas com a senha certa e depois erra cinco às 12:00, escrevendo `ana`, `Ana` e `ANA`, então as dez entram, as cinco dão `INVALID_CREDENTIALS` e a sexta, com a senha certa, dá `TOO_MANY_ATTEMPTS`; no mesmo instante, de outra rede, ela entra; na primeira rede, às 12:14 ainda é recusada e às 12:16 entra.
- **IT-09** — Dado Ana e 30 tentativas erradas na mesma rede, cada uma com um usuário diferente, quando Ana entra com a senha certa por essa rede e por outra, então a primeira dá `TOO_MANY_ATTEMPTS` e a segunda entra.
- **IT-10** — Dado Ana e o `IPasswordHasher` que conta, quando 50 `SignInAsync` com senha errada saem ao mesmo tempo da mesma rede, cada um no próprio escopo de DI, então 5 dão `INVALID_CREDENTIALS`, 45 dão `TOO_MANY_ATTEMPTS` e houve 5 conferências.
- **IT-11** — Dado Ana com duas sessões abertas às 12:00 de 2030-01-01, quando uma sai por `SignOutAsync` e um código inventado também "sai", então a primeira devolve `null` e a outra continua; ela ainda vale em 2030-01-31 às 11:59 UTC e devolve `null` às 12:00.
- **IT-12** — Dado uma sessão aberta em 2030-01-01 e outra em 2030-01-20, quando o relógio vai a 2030-02-05 e `RunDailyJobsAsync` roda duas vezes, então a tabela de sessões tem só a segunda, que continua valendo.
- **IT-13** — Dado o Bar do Rock com Ana e o Bar do Samba com Bia, quando as duas entram e `venue` roda para cada bar, então cada sessão traz o `VenueId` do próprio bar e cada saída lista só a própria equipe.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0023, em que o bar e a equipe nascem por estes comandos.

### 7.6 Outros
- N/A — sem requisito de carga ou acessibilidade.

**Dublês e dados de teste:** nenhum dublê de módulo; não use `AddJukerFakes()`, que trocaria também o módulo testado. O módulo recebe `IPasswordHasher<T>` por injeção; o que conta embrulha o verdadeiro e entra por `ConfigureServices`. As redes são textos quaisquer, como `rede-a`.

**Ambiente de execução:** local com Docker (Testcontainers) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** primeira migration do módulo, com três tabelas novas: `dotnet ef migrations add Initial --project src/Modules/Venues/Juker.Modules.Venues --output-dir Infrastructure/Persistence/Migrations`.
- **Compatibilidade:** N/A — primeira implementação das duas interfaces; ninguém as usa ainda.
- **Observabilidade:** N/A — o comando mostra o resultado na hora e a recusa de entrada aparece na tela da SPEC-0023.
- **Rollback:** reverter o merge; a migration só acrescenta e pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: regras puras**
- [x] Red: UT-01 a UT-04 com a tag `SPEC-0011:<ID>`, falhando pelo motivo certo
- [x] Green: limites das opções, senha gerada, formato de comparação da senha e texto das saídas
- [x] Refactor e validação (G2/G3)

**Fase 2: bar**
- [x] Red: IT-01 a IT-03
- [x] Green: `VenuesDbContext`, migration `Initial`, comando `venue` e `IVenuesModule`
- [x] Refactor e validação (G2/G3)

**Fase 3: equipe e sessões**
- [x] Red: IT-04 a IT-13
- [x] Green: comando `staff`, `IStaffAccounts` e a tarefa diária
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 2s 065ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)) — d405054 | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:37.11); suítes afetadas 4/14: unit_venues exit 0 (duration: 2s 433ms); it_produto exit 0 (duration: 5s 028ms); arquitetura exit 0 (duration: 2s 232ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 10 aviso(s)); lint exit 0 () — a4ec25c | 2026-12-25 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 067ms) — a4ec25c | 2026-12-25 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em a4ec25c (1 major e 3 minor da primeira revisão resolvidos) — a4ec25c | 2026-12-25 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:38.48); test exit 0 (duration: 2m 27s 689ms); test_integration exit 0 (duration: 2m 19s 672ms); test_e2e exit 0 (duration: 33s 368ms); arch_test exit 0 (duration: 2s 093ms); security_scan exit 0 ([90m2:19PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 66f2abb | 2026-12-25 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-25 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-25 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 1defda5 (árvore suja) | 2026-12-25 |

### Histórico de reprovações
- G4 FAIL 2026-12-25 — Reviewer independente: CHANGES_REQUESTED em 81b54a2 (0 blocker, 1 major, 3 minor); o major é teste que falta, ACH-01 — 21e1115
- G4 PASS 2026-12-25 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-25T17:03:14Z | review | major | comportamento-sem-teste | nenhum teste prova que a entrada certa devolve a reserva da rede (SignInHandler.cs:47): sem essa linha, 30 entradas certas em 15 min bloqueariam a rede do bar e a suíte passaria | teste:tests/Juker.IntegrationTests/Venues/StaffSignInTests.cs | 31 entradas certas na mesma rede; sem o Release da rede, falha na 31ª (00be5fb) (manual) | 2027-06-23 |
| ACH-02 | 2026-12-25T17:03:14Z | review | minor | memoria-sem-limite | o usuário digitado entra inteiro na chave do limite (SignInHandler.cs:32-34): mil tentativas com 60 mil letras prenderam 114 MB. Ainda não há rota que chegue ali | teste:tests/Juker.IntegrationTests/Venues/StaffSignInTests.cs | chave de até 256 caracteres com usuário de 60 mil letras; falhava em 00be5fb e passa em 70595c8 (manual) | 2027-06-23 |
| ACH-03 | 2026-12-25T17:03:15Z | review | minor | reserva-nao-devolvida | se a busca da pessoa falha ou é cancelada, as duas reservas ficam gastas sem conferir senha (SignInHandler.cs:39) | teste:tests/Juker.IntegrationTests/Venues/StaffSignInTests.cs | entradas canceladas e com falha do banco antes da conferência não gastam o limite; falhava em 00be5fb e passa em 70595c8 (manual) | 2027-06-23 |
| ACH-04 | 2026-12-25T17:03:15Z | review | minor | dependencia-invertida | SaveStaff, SaveVenue e ListStaff dependem de Cli/, que é a borda; os próximos módulos copiariam isso |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Quem cuida do servidor cadastra o bar, as regras da noite e a equipe com `juker admin venue` e `juker admin staff`, e a mudança vale na hora, sem reiniciar. A senha é gerada pelo Juker e aparece uma vez só. A equipe já pode entrar e sair com sessões de 30 dias, e quem erra a senha demais fica bloqueado por 15 minutos.

### Como foi feito
Testes em `0272aff` (esqueleto), `e615155`, `49f8978`, `d405054` e `00be5fb`, mais `7f30738` e `b940515`, escritos junto com o código; código em `ba39a4d`, `d68b48e`, `81b54a2`, `70595c8` e `a4ec25c`.

- Primeiro módulo de verdade: classes finas para os contratos, um handler por caso de uso e um `DbContext` com três tabelas.
- Comandos simultâneos esperam uns pelos outros por uma trava do Postgres, em vez de esbarrar na restrição única.
- Cada sessão guarda o identificador da senha com que foi aberta: trocar a senha encerra todas na hora, até a que estava abrindo. As linhas somem na limpeza diária.
- A primeira revisão pediu mudanças: faltava o teste da devolução da reserva da rede, o usuário digitado ia inteiro para a chave do limite, uma falha do banco gastava tentativas e os casos de uso dependiam da pasta dos comandos. Tudo corrigido e revisado de novo.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Os primeiros passam e cada um dos outros devolve o texto da própria opção | PASS | `OptionLimitsTests.cs`; CI 51820929531 do PR 30 |
| UT-02 | Todas têm quatro grupos de 4 separados por hífen, usam só os 31 símbolos da seção 6 e nenhuma se repete | PASS | `StaffPasswordTests.cs`; CI 51820929531 do PR 30 |
| UT-03 | Variações de maiúscula, hífen e espaço dão o mesmo texto da senha original, e um símbolo a mais, a menos ou trocado por outro dos 31 dá um texto diferente | PASS | `StaffPasswordTests.cs`; CI 51820929531 do PR 30 |
| UT-04 | Os quatro textos são iguais aos da seção 6, linha por linha | PASS | `CommandOutputTests.cs`; CI 51820929531 do PR 30 |
| IT-01 | A saída é 0 com o primeiro exemplo da seção 6 (link `/b/rock`), `FindBySlugAsync` acha o bar por `rock` e por `Rock`, `FindAsync` acha pelo ID e `GetRulesAsync` traz… | PASS | `VenueCommandTests.cs`; CI 51820929531 do PR 30 |
| IT-02 | As duas saídas são iguais e a leitura seguinte traz 1 a 400 e 05:00, com o resto e o ID iguais; `venue --slug rock` mostra o mesmo estado, começando por "Bar: Bar do… | PASS | `VenueCommandTests.cs`; CI 51820929531 do PR 30 |
| IT-03 | Os seis saem com 1 e stdout vazio, e o stderr traz o texto de bar novo nos três primeiros, só o de `--max-pending` nos dois seguintes e só o de `--comandas` no… | PASS | `VenueCommandTests.cs`; CI 51820929531 do PR 30 |
| IT-04 | Volta uma sessão da Ana, do Bar do Rock, com validade em 2030-01-31 12:00 UTC, e `FindSessionAsync` devolve a mesma identidade; a senha (com hífen, sem hífen e como… | PASS | `StaffPrivacyTests.cs`; CI 51820929531 do PR 30 |
| IT-05 | As duas sessões da Ana devolvem `null`, a de Beto continua, a senha antiga dá `INVALID_CREDENTIALS` e a nova entra com o nome "Ana Paula" | PASS | `StaffCommandTests.cs`; CI 51820929531 do PR 30 |
| IT-06 | Os quatro saem com 1 e o texto da seção 6, e a senha e a sessão da Ana continuam valendo; `--venue rock --user ana` gera senha nova | PASS | `StaffCommandTests.cs`; CI 51820929531 do PR 30 |
| IT-07 | Os dois primeiros dão `INVALID_CREDENTIALS` com o mesmo texto, o terceiro entra e cada tentativa custou exatamente uma conferência | PASS | `StaffSignInTests.cs`; CI 51820929531 do PR 30 |
| IT-08 | As dez entram, as cinco dão `INVALID_CREDENTIALS` e a sexta, com a senha certa, dá `TOO_MANY_ATTEMPTS`; no mesmo instante, de outra rede, ela entra; na primeira rede,… | PASS | `StaffSignInTests.cs`; CI 51820929531 do PR 30 |
| IT-09 | A primeira dá `TOO_MANY_ATTEMPTS` e a segunda entra | PASS | `StaffSignInTests.cs`; CI 51820929531 do PR 30 |
| IT-10 | 5 dão `INVALID_CREDENTIALS`, 45 dão `TOO_MANY_ATTEMPTS` e houve 5 conferências | PASS | `StaffSignInTests.cs`; CI 51820929531 do PR 30 |
| IT-11 | A primeira devolve `null` e a outra continua; ela ainda vale em 2030-01-31 às 11:59 UTC e devolve `null` às 12:00 | PASS | `StaffSessionTests.cs`; CI 51820929531 do PR 30 |
| IT-12 | A tabela de sessões tem só a segunda, que continua valendo | PASS | `StaffSessionTests.cs`; CI 51820929531 do PR 30 |
| IT-13 | Cada sessão traz o `VenueId` do próprio bar e cada saída lista só a própria equipe | PASS | `StaffCommandTests.cs`; CI 51820929531 do PR 30 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — banco só com hashes e nada de senha, código ou rede no log (IT-04); 50 entradas juntas dão 5 conferências (IT-10); chave do limite com tamanho máximo (IT-08)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Fica registrado: o comentário do `Directory.Packages.props` sobre o `EntityFrameworkCore.Design` ficou velho; corrigir no fechamento do épico.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 30, com merge commit.

### Pendências
Nenhuma spec nova. Fica registrado: o comentário do `Directory.Packages.props` sobre o `EntityFrameworkCore.Design` ficou velho; corrigir no fechamento do épico.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| 2 | 2026-12-24 | Saem ajustes por tela, termos, avisos da TV, chave da jukebox e o evento de mudança (as telas vão para a SPEC-0040 e os termos para a SPEC-0047). Entram os comandos venue e staff, senha gerada, sessão de 30 dias no banco, limite de tentativas e limpeza diária. | No piloto há um bar só: comando é mais simples que tela, e sessão no banco permite encerrar o acesso na hora (ADR-0022). | SPEC-0021, SPEC-0023, SPEC-0024 | thomas, 2026-12-24 |
