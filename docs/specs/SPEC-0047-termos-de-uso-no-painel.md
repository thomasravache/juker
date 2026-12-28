---
id: SPEC-0047
title: Termos de uso no painel
tier: full
type: feature
user_facing: true
security: [acesso, dados-usuario]
status: implemented
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0040]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "tests/Juker.IntegrationTests/Sessions/**", "tests/Juker.IntegrationTests/Alerts/**", "tests/Juker.IntegrationTests/Queue/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**", "tests/Juker.Fakes/FakeVenues.cs", "tests/Juker.Fakes/FakeStaffAccounts.cs", "tests/Juker.IntegrationTests/Contracts/**", "tests/Juker.IntegrationTests/Security/**", "tests/Juker.E2ETests/Rehearsal/**"]
adrs: [ADR-0020, ADR-0022, ADR-0024]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:19a998c65fadaa4d7755a50a38b26662ea3f71b86569a460766308bc45a70e22;emendas=0
---

# SPEC-0047 — Termos de uso no painel

## 1. Visão Geral
Na primeira vez que o painel abre, alguém da equipe lê e aceita, em nome do bar, o que é responsabilidade do bar: ECAD, conta do YouTube Premium, regras do YouTube e não cobrar pela fila. Sem o aceite o painel não abre, mas a TV, a fila e o celular do cliente continuam.

## 2. Motivação & Escopo
**Motivação:** o bar precisa saber, por escrito e antes de usar, o que é dele. Sem isso, uma cobrança do ECAD ou uma conta do YouTube cortada vira discussão com quem instalou o Juker.

**Objetivos (dentro do escopo):**
- Página "Antes de começar", com o texto inteiro, a caixa de aceite e o botão.
- Trava que manda o painel inteiro para essa página enquanto o bar não aceitar a versão em vigor.
- Registro de quem aceitou, quando e qual versão, com um aceite só por bar.

**Não-objetivos (fora do escopo):**
- Contrato assinado, cobrança e nota fiscal.
- Aceite do cliente: a tela Entrar já traz a frase dele (SPEC-0024).
- Mudar o texto pelo painel: ele fica no código, com número de versão.

## 3. Dependências
- **Implementações necessárias:** SPEC-0040 (página "Ajustes", que ganha o link dos termos). Por ela chegam o painel (SPEC-0023), a equipe e o bar (SPEC-0011) e a TV (SPEC-0021).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta nem serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Segue as páginas do painel da SPEC-0023: endpoint em `src/Web/Juker.Web/Admin`, componente que recebe o modelo pronto, formulário comum, 303 quando dá certo e 422 quando a regra recusa.

**Decisão:** a trava vale para o grupo de rotas do painel inteiro, e não página por página. O bar vem sempre da sessão. O texto e a versão ficam no código: mudou o texto, a versão sobe e cada bar aceita de novo.

**Justificativa:** uma rota nova do painel já nasce fechada até o aceite, e o aceite guardado aponta sempre para um texto que o Git mostra.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** aceite no comando de instalação (quem aceita é o bar, não quem instala); trava também na TV e no celular do cliente (o bar ficaria mudo no meio da noite por causa de um formulário); aceite por pessoa da equipe (o garçom novo não decide pelo bar).

**ADRs:** ADR-0020 (telas), ADR-0022 (sessões) e ADR-0024 (o que o bar assume com o YouTube).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** a trava custa no máximo uma consulta por requisição do painel, que pergunta a cada 3 s; aceite dado não volta atrás e pode ficar em memória.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** o aceite guarda o nome de quem aceitou, a hora e a versão, enquanto o bar usar o Juker, porque é a prova dele. Nenhum dado do cliente.
- **Disponibilidade e resiliência:** sem aceite, a TV, a fila e as páginas do cliente continuam — IT-01.
- **Acessibilidade (UI):** título, lista e caixa com rótulo; toque de 44×44 px; página sem violação do axe — UT-01 e E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** o painel ganha a página `/admin/termos`, com a política Staff, em GET e POST.
Enquanto o bar não aceitar a versão em vigor, o painel só mostra essa página.
Um aceite vale para a equipe inteira do bar; o primeiro fica guardado.
A TV, a fila e o celular do cliente nunca esperam o aceite.
Os textos entre aspas e o texto da versão 1 são finais.

Membros acrescentados a `Juker.Modules.Venues.Contracts` (o dublê de `tests/Juker.Fakes` ganha os mesmos):

```csharp
// Os termos em vigor e o aceite deste bar para esta versão, se houver.
public sealed record VenueTerms(int Version, string? AcceptedBy, DateTimeOffset? AcceptedAt)
{
    public const int CurrentVersion = 1;
    public bool Accepted => AcceptedAt is not null;
}
// IVenuesModule
Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken);
//   Falha: TERMS_OUTDATED se a versão não é a em vigor. Já aceito: sucesso, e vale o primeiro aceite.
Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken);
```

```text
GET  /admin/termos                       a página "Antes de começar"
POST /admin/termos (versao, aceito=1)    → 303 /admin | 422
```

**Trava.** Sem aceite da versão em vigor, toda rota de `/admin` e `/admin/**` com a política Staff, menos `/admin/termos` e `/admin/sair`, responde 303 `/admin/termos` sem executar nada. Conectar a TV e as páginas do cliente não pedem aceite.

**Depois do aceite,** `/admin/termos` mostra o texto e "Aceito por Ana em 01/01/2030, às 09h00.", na hora do bar e sem formulário, e o pé de "Ajustes" tem o link "Termos de uso". Mudou o texto, `CurrentVersion` sobe e o bar aceita de novo.

**Texto da versão 1,** inteiro:

> **Antes de começar**
>
> O Juker organiza a fila. Quem toca os vídeos é o YouTube, na conta do bar. Para abrir o painel, alguém da equipe precisa concordar com isto em nome do bar:
>
> - **Direitos autorais.** Tocar música em público no Brasil depende de autorização do ECAD. Quem contrata e paga é o bar.
> - **Conta do YouTube.** A TV usa uma conta do YouTube Premium que é do bar. O Juker não pede nem guarda a senha dela.
> - **Regras do YouTube.** Os Termos do YouTube são para uso pessoal, e tocar num bar fica fora deles. O YouTube pode limitar ou cortar a conta, e o bar aceita esse risco.
> - **Cobrança.** O bar não cobra do cliente para ver, pedir ou passar música na frente.
> - **Falhas.** Um vídeo pode sair do ar ou não tocar. O Juker não promete que toda música toca.
> - **Este aceite.** Guardamos o nome de quem aceitou, a data e a hora.

Abaixo do texto: link "Termos do YouTube" (`https://www.youtube.com/t/terms?gl=BR&hl=pt-BR`), a caixa "Li e aceito em nome do bar.", o botão "Aceitar e abrir o painel" e "Sair". Sem marcar a caixa: 422 "Marque a caixa para continuar."

Erro: `TERMS_OUTDATED` (Conflict) "O texto mudou. Leia de novo antes de aceitar."

**Design:** uma coluna no celular (390×844) e no tablet (1280×800), com os componentes `Field`, `Button` e `Notice` e os tokens de `juker.css`; texto em 16 px, largura de leitura de até 640 px.

**Arquivos/módulos afetados:** ver `touches`.
- Os testes que já existem entram no painel com os termos aceitos: `FakeVenues` nasce com eles aceitos, o preparo dos testes de integração de `tests/Juker.IntegrationTests/Web` chama `AcceptTermsAsync` e o page object de entrada em `tests/Juker.E2ETests/Pages/Admin` aceita a página quando ela aparece.
- As classes de teste de outras specs que implementam `IVenuesModule` (SPEC-0008, SPEC-0013 e SPEC-0018) ganham os membros novos, que só repassam a chamada.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Painel sem aceite | bar novo, qualquer rota do painel | 303 `/admin/termos`, sem executar; TV e cliente funcionam | IT-01, E2E-01 |
| Aceitar | caixa marcada e versão 1 | 303 `/admin`; ficam guardados Ana, a hora e a versão; o colega entra direto | IT-02, E2E-01 |
| Caixa desmarcada | formulário sem `aceito` | 422 "Marque a caixa para continuar."; nada gravado | IT-02, E2E-01 |
| Versão velha | `versao=0`; `versao=abc` | 422 com o texto de `TERMS_OUTDATED`; nada gravado | IT-02 |
| Aceitar duas vezes | Beto aceita depois da Ana | sucesso; continua valendo o aceite da Ana | IT-02 |
| Texto dos termos | versão 1, antes e depois do aceite | o texto inteiro da seção 6; depois, "Aceito por Ana em …" sem formulário | UT-01 |
| Link em Ajustes | bar com aceite | "Termos de uso" no pé da página, que abre `/admin/termos` | IT-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir e enviar `/admin/termos` sem ter entrado | 303 `/admin/entrar` e nada gravado; com a sessão da equipe, funciona | v5.0.0-8.2.1 | IT-02 |
| AB-02 | acesso | fugir dos termos chamando POST `/admin/pular` direto | 303 `/admin/termos` e a música continua; depois do aceite, pula | regra do produto | IT-01 |
| AB-03 | dados-usuario | aceitar por outro bar, com `venueId` do Bar do Samba e `nome` de outra pessoa no formulário | os campos são ignorados: vale o bar e o nome da sessão, e o Samba continua sem aceite | v5.0.0-15.3.3 | IT-02 |

### 6.3 Propriedades
Nenhuma — a regra é uma pergunta de sim ou não, com todos os casos no IT-01 e no IT-02.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — as rotas do painel já são presas pelos testes da SPEC-0023 e da SPEC-0040, que continuam verdes com os termos aceitos no preparo.

### 7.2 Testes Unitários
- **UT-01** — Dado a página dos termos (bUnit), quando desenhada sem aceite, então traz o texto da versão 1 palavra por palavra, o link dos Termos do YouTube, a caixa, os botões e `versao=1`; quando aceita por Ana em 01/01/2030 09:00 de São Paulo, então mostra "Aceito por Ana em 01/01/2030, às 09h00." e nenhum formulário.

### 7.3 Testes de Integração
- **IT-01** — Dado um bar sem aceite, com TV conectada, música tocando e um cliente dentro, quando Ana chama cada rota de `/admin` e `/admin/**` com a política Staff (tiradas da lista de rotas do host, menos `/admin/termos` e `/admin/sair`), então todas respondem 303 `/admin/termos` e nada muda; a batida da TV e um pedido do cliente funcionam, e outra TV se conecta; depois do aceite, POST `/admin/pular` pula a música.
- **IT-02** — Dado Ana e Beto no Bar do Rock e o Bar do Samba sem aceite, quando `/admin/termos` é aberta e enviada sem sessão, então as duas respostas são 303 `/admin/entrar` e nada é gravado. Quando Ana manda o formulário sem a caixa, com `versao=0`, com `versao=abc` e depois certo, este com `venueId` do Samba e `nome=Outro`, e Beto aceita em seguida, então os três primeiros dão 422 com o texto de cada caso, o certo dá 303 `/admin`, `GetTermsAsync` guarda Ana, a hora e a versão 1 mesmo depois do Beto, "Ajustes" traz o link "Termos de uso" e o Samba continua sem aceite.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando, sem aceite, com a TV tocando, quando Ana entra no celular (390×844), então vê "Antes de começar"; tocando em "Aceitar e abrir o painel" sem marcar a caixa, vê "Marque a caixa para continuar."; marcando, chega ao painel, e Beto, no tablet, entra direto. A TV não para em nenhum momento, e a página dos termos passa no axe.

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos de verdade, porque a spec depende de todos; Bar do Rock e Bar do Samba, equipe Ana e Beto criados por comando; relógio falso.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** uma migration aditiva no módulo Venues, para o aceite.
- **Compatibilidade:** depois desta versão, cada bar vê os termos na próxima vez que abrir o painel; a TV e a fila não param.
- **Observabilidade:** uma linha de log por aceite, com o bar, o identificador de quem aceitou e a versão.
- **Rollback:** reverter o merge; a tabela do aceite pode ficar.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: aceite e trava**
- [x] Red: IT-01 e IT-02 com a tag `SPEC-0047:<ID>`, falhando porque a rota e a trava não existem
- [x] Green: migration, `GetTermsAsync`, `AcceptTermsAsync`, a trava no grupo de rotas do painel, as rotas com o formulário e o link em "Ajustes"; os testes que já existem, inclusive os E2E, entram com os termos aceitos
- [x] Refactor e validação (G2/G3)

**Fase 2: página e jornada**
- [x] Red: UT-01 e E2E-01 falhando pelo motivo certo
- [x] Green: texto inteiro da página, o aviso de quem aceitou e page object, sem violação do axe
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
| G1 Red | PASS | verify G1: PASS; suítes afetadas 6/14: unit_venues exit 0 (verde: duration: 2s 422ms); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 025ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)) — cb384a4 | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:01:00.16); suítes afetadas 6/14: unit_venues exit 0 (duration: 2s 373ms); web exit 0 (duration: 11s 188ms); it_produto exit 0 (duration: 4s 789ms); e2e exit 0 (duration: 7m 22s 241ms); arquitetura exit 0 (duration: 4s 091ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 19 aviso(s)); lint exit 0 () — 873c5a2 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 154ms) — 873c5a2 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em d10a382 e b92edbd (ACH-01, minor, melhoria sem mudança no código) — 873c5a2 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:59.72); test exit 0 (duration: 7m 53s 529ms); test_integration exit 0 (duration: 7m 31s 151ms); test_e2e exit 0 (duration: 7m 23s 032ms); arch_test exit 0 (duration: 3s 838ms); security_scan exit 0 ([90m8:34PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 75ba962 | 2026-12-27 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-27 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-27 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 419f27d (árvore suja) | 2026-12-27 |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T22:44:35Z | review | minor | sem-volta | Depois do aceite, /admin/termos não tem link de volta para Ajustes: quem chega por lá só sai pelo voltar do navegador. A seção 6 não pede o link; é melhoria |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O painel só abre depois que alguém da equipe aceita os termos de uso do Juker. A página `/admin/termos` mostra o texto da versão 1, a caixa e o botão de aceitar; depois do aceite, mostra quem aceitou e quando. Um aceite vale para o bar inteiro, e uma versão nova do texto pede outro. A TV, a fila e o celular do cliente funcionam sem o aceite. Ajustes tem no pé o link "Termos de uso".

### Como foi feito
Testes em `1b6ddd8` (preparo dos testes antigos) e `cb384a4`, `5ec13cf` e `b92edbd`; esqueleto em `a77ef2d`; código em `5a615d2`, `aeba5da` e `d10a382`.

- A trava fica num lugar só: o grupo de rotas do painel. Rota nova já nasce fechada. Ficam de fora apenas entrar, sair e a página dos termos.
- Custa uma consulta pela chave primária por requisição do painel.
- Uma tabela nova, por migration aditiva: `venues.terms_acceptances`, com bar, versão, nome de quem aceitou e hora. Com dois aceites ao mesmo tempo, fica o primeiro e ninguém recebe erro.
- Cada aceite deixa uma linha de log com o bar, o identificador de quem aceitou e a versão, sem o nome.
- Painel que já estava aberto vai sozinho para a página dos termos se faltar o aceite.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Traz o texto da versão 1 palavra por palavra, o link dos Termos do YouTube, a caixa, os botões e `versao=1`; quando aceita por Ana em 01/01/2030 09:00 de São Paulo,… | PASS | `TermsPageTests.cs`; CI 52188917177 do PR 53 |
| IT-01 | Todas respondem 303 `/admin/termos` e nada muda; a batida da TV e um pedido do cliente funcionam, e outra TV se conecta; depois do aceite, POST `/admin/pular` pula a… | PASS | `VenueTermsTests.cs`, `FragmentCostTests.cs`, `TermsGateTests.cs`; CI 52188917177 do PR 53 |
| IT-02 | As duas respostas são 303 `/admin/entrar` e nada é gravado. Quando Ana manda o formulário sem a caixa, com `versao=0`, com `versao=abc` e depois certo, este com… | PASS | `FakeTermsTests.cs`, `VenueTermsTests.cs`, `TermsTests.cs`; CI 52188917177 do PR 53 |
| E2E-01 | Vê "Antes de começar"; tocando em "Aceitar e abrir o painel" sem marcar a caixa, vê "Marque a caixa para continuar."; marcando, chega ao painel, e Beto, no tablet,… | PASS | `TermsTests.cs`; CI 52188917177 do PR 53 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — A trava faz no máximo uma consulta por requisição, além da leitura da sessão (IT-01); sem rolagem lateral em 320, 390 e 1280 px (conferência do Implementer) e axe sem violação (E2E-01)
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Depois do aceite, a página dos termos não tem link de volta para Ajustes: quem chega por lá volta pelo botão do navegador. O contrato não prevê o link. Numa aba antiga de um bar que já aceitou, o envio recusado mostra quem aceitou, sem dizer o motivo da recusa.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [x] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 53, com merge commit.

### Pendências
Depois do aceite, a página dos termos não tem link de volta para Ajustes: quem chega por lá volta pelo botão do navegador. O contrato não prevê o link. Numa aba antiga de um bar que já aceitou, o envio recusado mostra quem aceitou, sem dizer o motivo da recusa.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
