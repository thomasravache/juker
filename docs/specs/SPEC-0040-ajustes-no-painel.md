---
id: SPEC-0040
title: Ajustes no painel
tier: full
type: feature
user_facing: true
security: [acesso, dados-usuario]
status: in-progress
created: 2026-12-24
parent: SPEC-0037
depends_on: [SPEC-0019]
consumes_contract: []
contract_version: 1
touches: ["src/Modules/Venues/Juker.Modules.Venues/**", "src/Modules/Venues/Juker.Modules.Venues.Contracts/**", "tests/Juker.Modules.Venues.UnitTests/**", "tests/Juker.IntegrationTests/Venues/**", "src/Modules/Catalog/Juker.Modules.Catalog/**", "src/Modules/Catalog/Juker.Modules.Catalog.Contracts/**", "tests/Juker.IntegrationTests/Catalog/**", "src/Modules/Playback/Juker.Modules.Playback/**", "src/Modules/Playback/Juker.Modules.Playback.Contracts/**", "tests/Juker.IntegrationTests/Playback/**", "tests/Juker.IntegrationTests/Sessions/**", "tests/Juker.IntegrationTests/Alerts/**", "tests/Juker.IntegrationTests/Queue/**", "src/Web/Juker.Web/Admin/**", "src/Web/Juker.Web/wwwroot/js/admin/**", "src/Web/Juker.Web/wwwroot/css/admin.css", "tests/Juker.Web.UnitTests/Admin/**", "tests/Juker.IntegrationTests/Web/Admin/**", "tests/Juker.IntegrationTests/Web/Tv/**", "tests/Juker.E2ETests/Admin/**", "tests/Juker.E2ETests/Pages/Admin/**", "tests/Juker.Fakes/FakeVenues.cs", "tests/Juker.Fakes/FakeStaffAccounts.cs", "tests/Juker.Fakes/FakeCatalog.cs", "tests/Juker.Fakes/FakePlayback.cs", "tests/Juker.IntegrationTests/Contracts/**"]
adrs: [ADR-0020, ADR-0022]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:e9085f2d97af561923a6519ea2506d84910fae5aa0aa28119a3c3333082fcc80;emendas=0
---

# SPEC-0040 — Ajustes no painel

## 1. Visão Geral
O gerente muda as regras da noite no próprio painel, sem chamar ninguém: faixa de comandas, quantas músicas cada uma pede, duração, repetição, votos e buscas. Na mesma página ele devolve uma música vetada, troca a senha e desconecta a TV.

## 2. Motivação & Escopo
**Motivação:** até aqui as regras só mudam por comando, por quem tem acesso ao servidor. Numa sexta cheia, baixar de 3 para 2 músicas por comanda precisa levar segundos.

**Objetivos (dentro do escopo):**
- Página "Ajustes" com as sete regras do bar, com erro em cada campo e efeito imediato.
- Lista das músicas vetadas, com "Voltar a tocar".
- Senha nova, sorteada pelo Juker, e botão "Desconectar a TV".

**Não-objetivos (fora do escopo):**
- Hora em que a noite vira: escolhe-se uma vez, na instalação, e mudar no meio da festa zera a fila. Continua só no comando `venue --night-cutoff`.
- Termos de uso: SPEC-0047.
- Criar pessoas da equipe ou recuperar senha esquecida: continua no comando `staff`.
- Acessos diferentes dentro da equipe: todos do bar podem o mesmo.
- Mudar o endereço (`slug`) ou o fuso do bar, e guardar histórico de mudanças.

## 3. Dependências
- **Implementações necessárias:** SPEC-0019, que traz votos e, antes dela, tudo o que esta página usa: comando `venue` e gerador de senha (SPEC-0011), buscas no YouTube (SPEC-0014), TV (SPEC-0020), painel (SPEC-0023) e resumo da noite (SPEC-0039).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** N/A — sem conta nem serviço.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. Segue as páginas do painel da SPEC-0023: endpoint em `src/Web/Juker.Web/Admin`, componente que recebe o modelo pronto, formulário comum, 303 quando dá certo e 422 quando a regra recusa.

**Decisão:** os limites ficam num lugar só, em `VenueSettings.FindErrors()`: a página, `UpdateAsync` e o comando `venue` usam a mesma conferência. O bar vem sempre da sessão. A senha nova é sorteada pelo mesmo gerador do comando `staff`; a pessoa não escolhe.

**Justificativa:** uma tabela de limites não diverge entre tela e comando. Senha sorteada não se adivinha; escolhida, viraria "bardorock2026", e o painel abre de qualquer lugar da internet.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** salvar cada campo por JavaScript (o painel funciona sem ele, ADR-0020); senha escolhida com lista de senhas proibidas (mais regra para explicar no balcão); acesso de "dono" separado do gerente (mais cadastro para uma equipe de três pessoas).

**ADRs:** ADR-0020 (telas) e ADR-0022 (sessões e senha).

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** N/A — página aberta poucas vezes por noite, sem trecho ao vivo.
- **Segurança:** ver 6.2. A senha nova aparece uma vez, numa resposta que o navegador não guarda, e nenhuma senha entra em log — IT-05.
- **Privacidade e dados pessoais:** nenhum dado novo do cliente nem da equipe.
- **Disponibilidade e resiliência:** regra salva vale na requisição seguinte, sem reiniciar nada — IT-02.
- **Acessibilidade (UI):** cada campo com rótulo e erro ligado por `aria-describedby`; toque de 44×44 px; página sem violação do axe — UT-02 e E2E-01.
- **Custo:** N/A — sem serviço pago.

## 6. Artefato A — Contrato
**Interface:** o painel ganha a página `/admin/ajustes` e quatro ações, todas com a política Staff.
Qualquer pessoa da equipe muda as regras do próprio bar, e a requisição seguinte de qualquer tela já usa a regra nova.
Os limites são os do comando `venue`, conferidos no servidor, com um texto de erro para cada campo.
Trocar a senha sorteia uma nova, mostra uma vez só e encerra as outras sessões da pessoa.
Desconectar a TV vale na batida seguinte dela. Os textos entre aspas são finais.

Membros acrescentados aos `.Contracts` (os dublês de `tests/Juker.Fakes` ganham os mesmos):

```csharp
// ===== Juker.Modules.Venues.Contracts =====
// O que a equipe muda em Ajustes.
public sealed record VenueSettings
{
    public required string Name { get; init; }
    public required int ComandaMin { get; init; }
    public required int ComandaMax { get; init; }
    public required int MaxPendingPerComanda { get; init; }
    public required int MaxVideoMinutes { get; init; }
    public required int RepeatMinutes { get; init; }
    public required int VotesToRemove { get; init; }
    public required int ExternalSearchesPerComanda { get; init; }
    // Nome da propriedade → texto do erro (a faixa de comandas usa a chave ComandaMin). Vazio: tudo vale.
    public IReadOnlyDictionary<string, string[]> FindErrors();
}
// IVenuesModule
//   Falha: SETTINGS_INVALID, com os textos por campo em Error.Details. Nada é gravado pela metade.
Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken);
// IStaffAccounts
//   Sorteia a senha nova e a devolve. Encerra as sessões da pessoa, menos a de keepToken. Falhas: TOO_MANY_ATTEMPTS, PASSWORD_WRONG.
Task<Result<string>> ChangePasswordAsync(StaffIdentity staff, string current, string keepToken, CancellationToken cancellationToken);
// ===== Juker.Modules.Catalog.Contracts, ICatalogModule =====
//   As músicas vetadas neste bar, em ordem de título. Música de fora que a limpeza já apagou (SPEC-0014) não aparece, e o veto dela continua.
Task<IReadOnlyList<MediaItem>> ListBannedAsync(VenueId venue, CancellationToken cancellationToken);
// ===== Juker.Modules.Playback.Contracts, IPlaybackModule =====
//   A TV conectada deixa de valer. Sem TV, não faz nada. A música atual fica guardada para a próxima TV.
Task DisconnectTvAsync(VenueId venue, CancellationToken cancellationToken);
```

```text
GET  /admin/ajustes?feito=…              a página "Ajustes"; link "Ajustes" no topo do painel
POST /admin/ajustes (nome, comandaDe, comandaAte, porComanda, minutosMusica, minutosRepetir, votosTirar, buscas)
                                         → 303 /admin/ajustes?feito=ajustes | 422
POST /admin/ajustes/voltar-a-tocar (mediaId)   → 303 /admin/ajustes?feito=musica
POST /admin/ajustes/senha (atual)              → 200, a página com a senha nova | 422 | 429
POST /admin/ajustes/tv/desconectar             → 303 /admin/ajustes?feito=tv
```

**Regras do bar** (os mesmos limites das opções do comando `venue`; as mensagens do comando não mudam):

| Campo | Rótulo | Ajuda | Aceita | Texto do erro |
|---|---|---|---|---|
| `nome` | "Nome do bar" | "Aparece na TV e no celular. O endereço da página não muda." | 2 a 60 letras; o espaço nas pontas sai | "Escreva o nome do bar, de 2 a 60 letras." |
| `comandaDe`, `comandaAte` | "Comandas de" e "até" | "Os números que o bar usa." | 1 a 99.999, o primeiro menor ou igual ao segundo | "Use números de 1 a 99.999, o menor primeiro." |
| `porComanda` | "Músicas esperando por comanda" | — | 1 a 10 | "Use um número de 1 a 10." |
| `minutosMusica` | "Duração máxima da música, em minutos" | — | 3 a 20 | "Use um número de 3 a 20." |
| `minutosRepetir` | "Minutos até a mesma música poder ser pedida de novo" | "0 deixa repetir logo." | 0 a 240 | "Use um número de 0 a 240." |
| `votosTirar` | "Votos contra que tiram a música da fila" | "0 desliga." | 0 a 50 | "Use um número de 0 a 50." |
| `buscas` | "Buscas no YouTube por comanda, por noite" | "0 desliga." | 0 a 50 | "Use um número de 0 a 50." |

- Campo vazio, com letras ou com número quebrado recebe o texto de erro dele. Com erro, a página volta com 422, "Confira os campos marcados." no topo e o que foi digitado em cada campo; nada é gravado.
- O que já foi aceito não é desfeito: pedidos que esperam continuam, e quem já entrou com uma comanda fora da faixa nova fica até o fim da noite.
- **Músicas que não tocam aqui:** título, artista e "Voltar a tocar"; repetir não é erro. Sem nenhuma: "Nenhuma música vetada."
- **TV:** "TV conectada." com o botão "Desconectar a TV", que abre o diálogo "Desconectar a TV? A música para até alguém conectar uma TV de novo.", com "Desconectar a TV" e "Cancelar"; sem TV, "Nenhuma TV conectada." e nenhum botão.
- **Trocar senha:** campo "Senha atual", caixa "Mostrar senha" e botão "Gerar senha nova". Deu certo: 200 com `Cache-Control: no-store`, "Sua senha nova: k7mq-w3xe-9hdt-pz5v. Anote agora: ela não aparece de novo.", "Os outros aparelhos com o seu usuário saíram do painel." e o link "Voltar aos ajustes". Recarregar essa página manda a senha antiga de novo e só mostra "A senha atual não confere.".
- `ChangePasswordAsync` confere primeiro o limite, de 5 senhas atuais erradas por pessoa em 15 min (regra `staff-password` do `IAttemptLimiter`), e depois a senha, do jeito da entrada: sem maiúscula, espaço e hífen. Senha certa devolve a tentativa.
- Aviso de sucesso, escolhido por `feito`: `ajustes` "Ajustes salvos. Já estão valendo." · `musica` "A música voltou a tocar aqui." · `tv` "TV desconectada." Outro valor não mostra nada.

Erros: `SETTINGS_INVALID` (Validation) "Confira os campos marcados." · `PASSWORD_WRONG` (Unauthorized) "A senha atual não confere." · `TOO_MANY_ATTEMPTS` (TooManyRequests) "Muitas tentativas. Tente de novo em 15 minutos."

**Design:** uma coluna no celular (390×844) e no tablet (1280×800), com os componentes `Field`, `Button`, `Notice` e `Dialog` e os tokens de `juker.css`; uma seção por assunto, cada uma com o próprio formulário.

**Arquivos/módulos afetados:** ver `touches`. As classes de teste de outras specs que implementam `IVenuesModule` ou `IStaffAccounts` (SPEC-0008, SPEC-0013, SPEC-0018 e SPEC-0021) ganham os membros novos, que só repassam a chamada.

**Liberdade de implementação:** nomes internos, tabelas, índices, SQL, arranjo de pastas dentro de `touches` e classes privadas.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Limites nas bordas | cada campo no mínimo, no máximo, um abaixo e um acima | aceita dentro; fora, o texto daquele campo | UT-01 |
| Tela e comando iguais | os mesmos valores por `UpdateAsync` e por `venue` | a mesma decisão nos dois; a recusa é `SETTINGS_INVALID`, com o texto do campo em `Details` | IT-01 |
| Ver os ajustes | GET `/admin/ajustes` | os valores em vigor, os vetos e a TV | UT-02, IT-02 |
| Salvar vale na hora | de 3 para 2 músicas, com a comanda 12 já com 2 esperando | "Ajustes salvos. Já estão valendo."; o próximo pedido dela é recusado e os 2 continuam na fila | IT-02, E2E-01 |
| Faixa menor | de 1–300 para 1–200, com a comanda 250 já dentro | ela segue até o fim da noite; entrar de novo com 250 é recusado | IT-02 |
| Campo inválido | nome vazio, comandas de 300 a 1, `porComanda=abc` | 422, um texto por campo, o digitado preservado, nada gravado | UT-02, IT-03 |
| Voltar a tocar | duas músicas vetadas; devolver uma delas duas vezes | lista em ordem de título; a devolvida volta à busca; a repetição dá 303 | IT-04 |
| Veto de música apagada | música de fora vetada, já tirada pela limpeza de 30 dias | não aparece na lista, e a página abre | IT-04 |
| Sem veto e sem TV | bar sem nenhum dos dois | "Nenhuma música vetada." e "Nenhuma TV conectada.", sem botão | UT-02 |
| Trocar senha | senha atual certa | senha nova na tela, uma vez; outras sessões encerradas, a atual segue; só a nova entra | IT-05, E2E-02 |
| Senha recusada | senha atual errada | 422 "A senha atual não confere."; a senha não muda | IT-05 |
| Desconectar a TV | TV tocando; depois, de novo, já sem TV | 303 nas duas; a batida seguinte recebe 401 e a música atual continua guardada | IT-06, E2E-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | chamar as cinco rotas novas sem ter entrado | 303 `/admin/entrar` e nada muda; com a sessão da equipe, cada uma funciona | v5.0.0-8.2.1 | IT-07 |
| AB-02 | acesso | a equipe do Bar do Rock manda `venueId` e `slug` do Bar do Samba, e `virada=01:00`, junto com os ajustes | os campos são ignorados: só o nome do Rock muda; a virada e o Samba ficam iguais | v5.0.0-15.3.3 | IT-07 |
| AB-03 | acesso | mandar `porComanda=999` direto ao servidor, sem a tela | 422 e o limite continua 3; com 10, grava | v5.0.0-2.2.1 | IT-03 |
| AB-04 | acesso | com o painel do Beto aberto no balcão, adivinhar a senha atual dele | a 6ª tentativa em 15 min dá 429, mesmo certa; Ana troca a dela normalmente | v5.0.0-6.3.1 | IT-05 |
| AB-05 | acesso | continuar no painel com a sessão antiga depois da troca de senha | 303 `/admin/entrar` nos outros aparelhos; o que trocou continua | v5.0.0-7.4.1 | IT-05 |
| AB-06 | acesso | achar a senha nova no log ou no que o navegador guarda | não está no log; a resposta sai com `no-store`; quem trocou a vê | v5.0.0-14.3.2 | IT-05 |
| AB-07 | dados-usuario | nome do bar `<script>alert(1)</script>` | aparece como texto na página do cliente e no painel; "Bar do Zé & Cia" aparece certo | v5.0.0-1.2.1 | IT-07 |

### 6.3 Propriedades
Nenhuma — os limites são faixas fixas, provadas nas bordas por tabela, e o gerador de senha já tem os testes dele na SPEC-0011.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — o comando `venue` e o painel já são presos pelos testes da SPEC-0011 e da SPEC-0023, que continuam verdes sem mudar o que conferem.

### 7.2 Testes Unitários
- **UT-01** — Dado `VenueSettings` válido, quando cada campo recebe o mínimo, o máximo, um abaixo e um acima (nome com 1, 2, 60 e 61 letras; comandas 0–300, 1–99.999, 1–100.000 e 300–1; 0, 1, 10 e 11 músicas; 2, 3, 20 e 21 min; −1, 0, 240 e 241 min; −1, 0, 50 e 51 votos e buscas), então `FindErrors` devolve vazio dentro e só a chave e o texto daquele campo fora.
- **UT-02** — Dado a página de ajustes (bUnit), quando desenhada com erro em `nome` e `porComanda`, com vetos e sem vetos, com TV e sem TV, com a senha nova e sem ela, e com cada valor de `feito`, então cada campo tem rótulo, o erro está ligado ao campo por `aria-describedby`, o digitado aparece, "Senha atual" está vazia e os textos são os da seção 6.

### 7.3 Testes de Integração
- **IT-01** — Dado o Bar do Rock e uma tabela com um valor bom e um ruim por opção, quando os mesmos valores passam por `UpdateAsync` e por `RunAdminAsync("venue", …)`, então os dois aceitam ou recusam juntos, a recusa de `UpdateAsync` é `SETTINGS_INVALID` com o campo em `Details`, e o aceito aparece igual em `FindAsync` e `GetRulesAsync`, com o mesmo `slug` e a mesma virada.
- **IT-02** — Dado a comanda 12 com 2 pedidos esperando, a comanda 250 dentro, limite 3 e faixa 1–300, quando Ana abre os ajustes e salva `porComanda=2` e `comandaAte=200`, então recebe 303 para `/admin/ajustes?feito=ajustes`; o terceiro pedido da 12 responde 422 com um texto que começa por "Sua comanda já tem 2 músicas esperando."; os 2 pedidos continuam na fila; a 250 ainda abre a fila, e outro aparelho não entra com ela.
- **IT-03** — Dado as regras padrão, quando Ana manda nome vazio, comandas de 300 a 1 e `porComanda=abc`, e depois só `porComanda=999`, então as duas respostas são 422 com o texto de cada campo e o digitado, e `GetRulesAsync` não mudou; com `porComanda=10`, grava.
- **IT-04** — Dado "Zombie" e "Anna Júlia" vetadas no Bar do Rock, outra vetada no Bar do Samba e uma música de fora vetada no Rock, já apagada pela limpeza de 30 dias, quando Ana abre os ajustes e devolve "Zombie" duas vezes, então a lista tinha só as duas primeiras, em ordem de título, as duas respostas são 303, "Zombie" volta à busca do Rock e "Anna Júlia" segue vetada.
- **IT-05** — Dado Ana com duas sessões e Beto com uma, quando Ana erra a senha atual e depois acerta pela primeira sessão, então recebe 422 e 200 com `Cache-Control: no-store`; a página traz uma senha no formato da SPEC-0011, diferente da antiga; a segunda sessão dela é mandada para `/admin/entrar`, a primeira e a do Beto continuam, e só a senha nova abre o painel, mesmo digitada com maiúsculas e sem hífen. Quando Beto erra 5 vezes a atual, então a 6ª dá 429 mesmo certa, Ana ainda troca a dela, e 15 min depois Beto consegue. O log, capturado em todos os níveis, não tem nenhuma das senhas, com ou sem hífen.
- **IT-06** — Dado a TV do Rock tocando e a do Samba conectada, quando Ana desconecta a TV duas vezes, então as duas respostas são 303, a batida da TV do Rock recebe 401, `GetStatusAsync` diz `Connected = false`, a música atual não muda e a TV do Samba continua.
- **IT-07** — Dado os bares Rock e Samba, quando alguém sem sessão chama as cinco rotas, então recebe 303 `/admin/entrar` e nada muda; com a sessão da Ana, as cinco respondem 200 ou 303 e fazem o que dizem; quando Ana salva mandando também `venueId` e `slug` do Samba e `virada=01:00`, então só o nome do Rock muda; quando o nome vira `<script>alert(1)</script>` e depois "Bar do Zé & Cia", então a página do cliente e o painel mostram os dois como texto.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- **E2E-01** — Dado um bar criado por comando, com a comanda 12 com 2 pedidos esperando, quando Ana entra no celular (390×844), abre "Ajustes", troca "Músicas esperando por comanda" de 3 para 2 e salva, então vê "Ajustes salvos. Já estão valendo.", o pedido seguinte da comanda 12 é recusado no celular do cliente, e a página de ajustes passa no axe.
- **E2E-02** — Dado Ana com o painel aberto no tablet (1280×800) e no celular, e a página da TV conectada, quando ela gera a senha nova no tablet e confirma "Desconectar a TV", então o celular cai na tela de entrada sozinho, a senha que o tablet mostrou abre o painel nele e a TV volta para "Conectar esta TV".

### 7.6 Outros
- N/A — sem requisito de carga; a acessibilidade está no E2E-01.

**Dublês e dados de teste:** módulos de verdade, porque a spec depende de todos; Bar do Rock e Bar do Samba, equipe Ana e Beto criados por comando; relógio falso. A música de fora do IT-04 vem do servidor falso que a SPEC-0014 deixou em `tests/Juker.IntegrationTests/Catalog/` e some na limpeza dela, com `RunDailyJobsAsync()` depois de adiantar o relógio. Os testes que abrem o painel (IT-02 a IT-07) ficam em `tests/Juker.IntegrationTests/Web/Admin/`.

**Ambiente de execução:** local com Docker (Testcontainers e Aspire) e CI.

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — as regras já têm coluna.
- **Compatibilidade:** o comando `venue` continua igual.
- **Observabilidade:** uma linha de log por ajuste salvo (só os nomes dos campos mudados), senha trocada e TV desconectada, com o bar e o identificador de quem fez.
- **Rollback:** reverter o merge.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: limites e contrato**
- [ ] Red: UT-01 e IT-01 com a tag `SPEC-0040:<ID>`, falhando pelo motivo certo (o esqueleto ainda não confere nada)
- [ ] Green: `VenueSettings`, `UpdateAsync` e o comando `venue` com a mesma conferência
- [ ] Refactor e validação (G2/G3)

**Fase 2: página de ajustes**
- [ ] Red: UT-02, IT-02, IT-03 e IT-04 falhando pelo motivo certo
- [ ] Green: página, erros por campo e lista de vetos
- [ ] Refactor e validação (G2/G3)

**Fase 3: senha, TV, abuso e jornadas**
- [ ] Red: IT-05, IT-06 e IT-07 e, depois, E2E-01 e E2E-02, com page objects em `tests/Juker.E2ETests/Pages/Admin`
- [ ] Green: `ChangePasswordAsync`, `DisconnectTvAsync` e as rotas delas; as duas jornadas passando, sem violação do axe
- [ ] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2
- [ ] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [ ] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 8/14: unit_venues exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); unit_catalog exit 0 (verde: duration: 2s 287ms); unit_playback exit 0 (verde: duration: 2s 292ms); web exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 140ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 18 aviso(s)) — a1fde1c | 2026-12-27 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:58.22); suítes afetadas 8/14: unit_venues exit 0 (duration: 2s 391ms); unit_catalog exit 0 (duration: 2s 404ms); unit_playback exit 0 (duration: 2s 211ms); web exit 0 (duration: 11s 820ms); it_produto exit 0 (duration: 4s 705ms); e2e exit 0 (duration: 7m 11s 626ms); arquitetura exit 0 (duration: 3s 939ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 17 aviso(s)); lint exit 0 () — 210c933 | 2026-12-27 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 009ms) — 210c933 | 2026-12-27 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em bc81d7f e 52829cc (ACH-05 corrigido em d8e2db5; os outros, minor, registrados) — 210c933 | 2026-12-27 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:55.13); test exit 0 (duration: 7m 42s 465ms); test_integration exit 0 (duration: 7m 49s 057ms); test_e2e exit 0 (duration: 7m 12s 578ms); arch_test exit 0 (duration: 4s 052ms); security_scan exit 0 ([90m3:40PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — a3607f9 | 2026-12-27 |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-27T17:42:12Z | review | minor | perda-de-atualizacao | Salvar ajustes manda os oito campos: quem abriu a página antes de outra pessoa mudar uma regra desfaz a mudança dela sem aviso. O código segue a seção 6; avisar ou recusar pede emenda |  |  |  |
| ACH-02 | 2026-12-27T17:42:12Z | review | minor | formulario-malformado | FormReading trata multipart sem boundary e mais de 1.024 campos como formulário vazio (303 ou 422), e a regra do projeto é 400. Antes dava 500 |  |  |  |
| ACH-03 | 2026-12-27T17:42:12Z | review | minor | digitado-perdido | Com caractere nulo no nome, os oito campos voltam em branco, e a seção 6 pede o que foi digitado. O ASP.NET não consegue ler esse formulário; quase impossível pelo teclado |  |  |  |
| ACH-04 | 2026-12-27T17:42:12Z | review | minor | log-impreciso | Repetir Desconectar a TV, ou pedir num bar sem TV, grava no log que a TV foi desconectada sem ter desconectado nada |  |  |  |
| ACH-05 | 2026-12-27T17:42:12Z | review | minor | segredo-em-tostring | ChangePasswordCommand e SettingsModel mostram senha e código de sessão no ToString padrão de record; SignInCommand, de antes, também. Hoje nada os escreve no log | teste:tests/Juker.Modules.Venues.UnitTests/SecretsInTextTests.cs | 8d855bc: 3 testes falham sem o ToString próprio e passam em d8e2db5; releitura APPROVED (manual) | 2027-06-25 |
| ACH-06 | 2026-12-27T18:15:20Z | review | minor | sem-teste | StaffSession, SavedStaff, FindStaffSessionQuery e SignOutCommand ganharam o ToString sem segredo, mas sem teste que segure isso |  |  |  |
| ACH-07 | 2026-12-27T18:15:20Z | review | minor | segredo-em-tostring | TvSession, GuestSession, VenuePin e EntryAttempt, de antes desta spec, mostram código de sessão, código da TV ou passe do QR no ToString padrão. Nenhuma linha de log os escreve hoje; cabe numa spec lite |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
<!-- comportamento entregue do ponto de vista do usuário/sistema -->

### Como foi feito
<!-- decisões de implementação, módulos/arquivos principais, desvios e emendas (com versão), dívidas assumidas -->

### Prova de Correção
<!-- type fix: o teste de regressão falhou antes da correção (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
<!-- Uma linha por teste do plano (todos os IDs da seção 7). Resultado: PASS. Evidência: execução de CI, commit ou relatório. -->
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Todos os testes do plano passando e listados na Verificação
- [ ] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [ ] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [ ] Requisitos não-funcionais medidos com evidência (ou N/A justificado)
- [ ] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6)
- [ ] Observabilidade e rollback prontos conforme o Plano de Rollout
- [ ] Documentação raiz e CHANGELOG atualizados (G7)
- [ ] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7)
- [ ] Pendências registradas como novas specs (ou nenhuma)
- [ ] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)
- [ ] Tokens visuais vindos do design system do Stitch (projeto 8904741919458823023), sem cores/fontes avulsas

### Deploy
<!-- ambiente(s), versão/tag, data, estratégia, estado da feature flag, execução do pipeline -->

### Pendências
<!-- specs criadas para o que ficou de fora, ou "Nenhuma" -->

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
