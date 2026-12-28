---
id: SPEC-0043
title: Testar o YouTube na TV do bar
tier: lite
type: feature
user_facing: false
security: none
status: in-progress
created: 2026-12-24
parent: SPEC-0042
depends_on: []
consumes_contract: []
touches: ["tools/teste-tv/**", "docs/piloto/teste-da-tv.md", "tests/Juker.CiTests/Pilot/**"]
adrs: [ADR-0024]
external: []
size: S
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:a344ef012eee30d4d96e2a98a0c2b6040541a186c312a10d919af2d78bfdc8b3;emendas=0
---

# SPEC-0043 — Testar o YouTube na TV do bar

## 1. Problema
O Juker depende de vídeos do YouTube tocando sozinhos na TV do bar. Três coisas só aparecem na TV de verdade: se a propaganda some com a conta Premium, se o som começa sem ninguém clicar e se o vídeo aguenta 1 h sem travar. Se alguma falhar, a escolha do YouTube é revista (ADR-0024), e é melhor saber agora, por uma hora de trabalho, do que na primeira noite.

Hoje não há roteiro, lugar para anotar o resultado nem quem cobre a resposta.

## 2. Causa Raiz
O player do YouTube roda dentro da nossa página. O login da conta só chega a ele pelos cookies de terceiros do Chrome, e o YouTube não avisa a página quando mostra propaganda. Os testes automáticos usam um player falso, sem conta e sem internet. Só uma pessoa, na frente da TV, com a conta Premium, consegue responder.

A página de teste já existe e já rodou neste computador, sem conta Premium e sem TV: `docs/specs/anexos/SPEC-0043-teste-tv.html`.

## 3. Mudança Proposta

| Arquivo | O que é |
|---|---|
| `tools/teste-tv/teste-tv.html` | cópia da página do anexo, sem mudar nada |
| `tools/teste-tv/LEIA-ME.md` | o roteiro, escrito para quem nunca abriu um terminal |
| `docs/piloto/teste-da-tv.md` | as seis perguntas, com as respostas e a decisão na última linha |
| `tests/Juker.CiTests/Pilot/` | os testes |

**Não muda:** nada em `src/`, nenhum pacote novo, nenhuma conta criada pelo agente.

**Sem dependência:** nenhuma outra spec precisa estar pronta. A pessoa faz o teste antes de ligar o piloto automático.

**Quem faz o quê**
1. O agente escreve os quatro itens e abre o PR. O IT-01 fica vermelho, porque ninguém respondeu ainda: a spec fica parada, com um impedimento do tipo `externo`, até o teste acontecer.
2. A pessoa segue o `LEIA-ME.md`. O login é digitado por ela, no site do YouTube; a senha não passa pelo chat.
3. A pessoa escreve as respostas no documento ou as conta ao agente e entrega os três registros que a página baixa. O agente copia o que ela disse e os números dos registros. Resposta que ela não deu continua vazia. Os registros não entram no repositório.

**Roteiro do `LEIA-ME.md`:** 15 min de preparo e 1 h de teste, um passo por linha, dizendo sempre o que deve aparecer na tela.

| Parte | Tempo | Passos |
|---|---|---|
| Separar | antes | o computador que vai ligado na TV, com Windows ou Linux; o Google Chrome atualizado (Chromium, Edge e janela anônima não servem); o Python 3 (no Windows, pela Microsoft Store: o "Python Install Manager" ou o "Python 3.x"; os dois dão o comando `python`); uma conta Google usada só na TV, com YouTube Premium completo (o Lite mostra propaganda); a pasta `tools/teste-tv`, que pode ir num pendrive |
| Preparar | 15 min | não deixar o computador dormir nem apagar a tela; TV por HDMI em 1920×1080; saída de som na TV ou no som do bar; abrir o servidor (comando 1) e deixar a janela aberta; abrir o perfil Premium (comando 3), entrar na conta, ver a marca Premium e, em Configurações > Privacidade e segurança > Cookies de terceiros, permitir `[*.]youtube.com`; fechar todas as janelas do Chrome |
| Rodada controle | 10 min | comando 2, sem conta; clicar em "Iniciar (clique uma vez)" e olhar a tela: **A** a cada propaganda, **S** se não houver som, **T** se travar e o placar não contar; no fim, **E** baixa o registro |
| Rodada premium | 10 min | comando 4; antes de clicar em Iniciar, abrir F12 > Rede; com o primeiro vídeo tocando, filtrar por `player`, abrir a resposta de `youtubei/v1/player`, procurar `logged_in`, clicar na coluna da direita da página e apertar **1** ou **0**, o número que estiver lá; **E** no fim |
| Rodada contínua | 40 min | reiniciar o computador, repetir o comando 1 e usar o comando 5, sem clicar em nada; contar os segundos até o som; deixar tocar como num dia de bar; depois de 40 min, **E** e Alt+F4 |
| Responder | 5 min | preencher `docs/piloto/teste-da-tv.md` e apagar a pasta `teste-tv` da pasta pessoal, que guarda o login da conta |

Comandos no Linux, letra por letra, rodados na pasta da página:

```bash
python3 -m http.server 8080 --bind 127.0.0.1
google-chrome --user-data-dir="$HOME/teste-tv/perfil-controle" "http://localhost:8080/teste-tv.html?rodada=controle&seg=45"
google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" https://www.youtube.com
google-chrome --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=premium&seg=45"
google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble --user-data-dir="$HOME/teste-tv/perfil-premium" "http://localhost:8080/teste-tv.html?rodada=continua&seg=0&auto=1&voltas=3&lista=5NNi4JIwsCo,tfhwXKd1W_o,9Lxm0iSnKNc,hFCjGiawJi4,hzScwAhJY7s,8Qqof-Re98s,fJ9rUzIMcZQ"
```

No Windows são os mesmos cinco, no Prompt de Comando (não no PowerShell), com três trocas: `python` no lugar de `python3`, `"C:\Program Files\Google\Chrome\Application\chrome.exe"` no lugar de `google-chrome` e `%USERPROFILE%\teste-tv\` no lugar de `$HOME/teste-tv/`. O `LEIA-ME.md` traz as duas listas prontas para copiar.

**Quando algo dá errado** (tabela no `LEIA-ME.md`)

| O que aparece | O que fazer |
|---|---|
| erro 153, ou "O player não respondeu em 15 s." | abrir pelo endereço do comando, nunca com dois cliques no arquivo |
| aviso vermelho de página aberta por IP | trocar o número por `localhost`; por número de IP o YouTube recusa quase todo vídeo |
| propaganda na rodada premium ou contínua, ou `logged_in` igual a 0 | conferir a conta, o plano e a permissão de cookies; repetir a rodada |
| a contínua pede um clique | havia janela do Chrome aberta: fechar todas e repetir o comando 5 |
| um vídeo da lista saiu do ar | trocar o código dele no `lista=` e repetir a rodada |
| a tecla não conta no placar | clicar na coluna da direita e apertar de novo |

O vídeo `9Lxm0iSnKNc` está na lista de propósito: o dono dele não deixa tocar fora do YouTube, e a página precisa pulá-lo sozinha.

**Perguntas de `docs/piloto/teste-da-tv.md`**, com a resposta que aprova:

| Pergunta | Aprova | Quando vale | O que anotar em "Medida" |
|---|---|---|---|
| 1. Toca com som sozinho? | sim | na contínua, com o computador recém-ligado, o som sai na TV sem clique, em até 15 s | segundos até o som |
| 2. Apareceu propaganda com a conta Premium? | não | nenhuma nas rodadas premium e contínua | propagandas em cada rodada |
| 3. A conta chegou ao player? | sim | `logged_in` igual a 1 na rodada premium, e a marca Premium no youtube.com do mesmo perfil | valor de `logged_in` |
| 4. Algum vídeo que devia tocar foi recusado? | não | os 12 permitidos tocam na rodada premium, o `9Lxm0iSnKNc` é pulado em até 5 s e não há erro 153 | quantos tocaram e os erros |
| 5. A troca de música é limpa? | sim | sem propaganda, aviso ou tela de sugestões entre duas músicas; a próxima começa em até 5 s, menos uma vez por rodada, que pode levar cerca de 6 s | trocas mais lentas que 5 s |
| 6. Tocou 1 h sem travar? | sim | nas três rodadas a tela não apagou; na contínua houve no máximo 1 travada de 3 s ou mais, e nenhuma acima de 10 s | travadas e a maior delas |

- Reprovou: corrigir a causa pela tabela de cima e repetir só aquela rodada, uma vez. Vale o segundo resultado, e a medida conta os dois.
- Zero propaganda na rodada controle não invalida o teste: `logged_in` igual a 1 e zero propaganda nas outras duas bastam.

**Formato do documento**, para uma pessoa preencher e o teste ler:

```markdown
# Teste do YouTube na TV do bar
- Data:
- TV:
- Computador e versão do Chrome:
- Internet (cabo ou Wi-Fi):

## 1. Toca com som sozinho?
Aprova com "sim": o som sai na TV sem clique, em até 15 s, com o computador recém-ligado.
Resposta:
Medida (segundos até o som):

## Observações

## Decisão
Escreva na linha de baixo só uma das duas frases: Seguir com o YouTube, ou Parar e rever o ADR-0024.
```

As perguntas 2 a 6 seguem o molde da 1. O documento está pronto quando:
- as quatro linhas do começo e as seis medidas têm texto depois dos dois-pontos;
- cada `Resposta:` é `sim` ou `não`;
- a última linha escrita é "Seguir com o YouTube" ou "Parar e rever o ADR-0024";
- "Seguir com o YouTube" só vale com as seis respostas que aprovam. "Parar e rever o ADR-0024" vale com qualquer uma.

A spec termina com qualquer das duas decisões. Com "Parar e rever o ADR-0024", a SPEC-0044 e a SPEC-0006 esperam a revisão do ADR; o resto do produto segue, porque a fonte de vídeo fica em dois lugares só.

**Padrão seguido:** `tests/Juker.CiTests/Workflows`, que lê arquivos do repositório por `RepositoryPaths` e leva `Category=Unit`.

**Rollback:** reverter o merge. Nada disto roda no produto.

**Outras ocorrências:** Nenhuma

### Casos de Abuso
N/A — a página roda só no computador da pessoa, presa a `127.0.0.1`, sem chave nem senha nos arquivos; o login é no site do YouTube.

### Propriedades
Nenhuma — são uma página pronta e um documento com seis respostas, conferidos por casos escritos.

## 4. Plano de Testes (TDD)
- Caracterização: N/A — arquivos novos; nenhum comportamento que já existe muda.
- **UT-01** — Dado o documento preenchido com as seis respostas que aprovam e "Seguir com o YouTube", quando o leitor o confere, então não há problema nenhum. Dado o mesmo documento com uma mudança por vez, então o leitor aponta a parte errada: `Data:` vazia; pergunta 3 sem resposta; pergunta 2 com `talvez`; medida da 6 vazia; pergunta 5 apagada; última linha "Seguir"; texto depois da decisão; pergunta 2 com `sim` e decisão de seguir. Com pergunta 2 `sim` e "Parar e rever o ADR-0024", não há problema.
- **UT-02** — Dado a página e o `LEIA-ME.md`, quando lidos, então todo `src` e `href` com caminho local, todo link do roteiro e todo `http://localhost:8080/<arquivo>` levam a um arquivo que existe; o único script de fora que a página pede é `https://www.youtube.com/iframe_api`; o roteiro tem os cinco comandos nas duas listas; os da contínua têm `--kiosk`, `--autoplay-policy=no-user-gesture-required` e `auto=1`; e nenhum endereço do roteiro começa por `http://127.0.0.1` ou `file:`.
- **IT-01** — Dado `docs/piloto/teste-da-tv.md` como está no repositório, quando o leitor do UT-01 o confere, então não há problema nenhum: tudo respondido e uma das duas decisões na última linha.
- E2E: N/A — a ponta a ponta é a pessoa na frente da TV; nenhuma tela do produto muda.

Os três levam `Category=Unit`: só leem arquivos.

## 5. Questões em Aberto
Nenhuma

## 6. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado".

## 7. Checklist de Implementação
**Fase 1: página, roteiro e documento em branco (agente)**
- [ ] Red: UT-01, UT-02 e IT-01 com a tag `SPEC-0043:<ID>`, falhando pelo motivo certo
- [ ] Green: UT-01 e UT-02; o IT-01 continua vermelho, listando as perguntas sem resposta
- [ ] PR aberto e impedimento `externo` registrado: falta o teste na TV

**Fase 2: teste na TV (pessoa)**
- [ ] As três rodadas feitas pelo `LEIA-ME.md`
- [ ] Respostas, medidas e decisão no documento; IT-01 verde e impedimento resolvido

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2
- [ ] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [ ] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 8. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência. -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 3/14: arquitetura exit 0 (verde: duration: 4s 179ms); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)) — baf2573 | 2026-12-28 |
| G2 Green | PENDING | | |
| G3 Arquitetura | PENDING | | |
| G4 Review | PENDING | | |
| G5 Integração & CI | PENDING | | |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 9. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|
| IMP-01 | 2026-12-28 | G2 | externo | Falta o teste de uma hora na TV do bar, que só a pessoa pode fazer pelo tools/teste-tv/LEIA-ME.md, e as respostas em docs/piloto/teste-da-tv.md. O IT-01 fica vermelho até lá. | A página, o roteiro e o documento em branco estão prontos e revisados (95fbbd3) | thomas |  |  |

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-28T17:11:57Z | review | minor | leitor-permissivo | TvTestReport.cs:42 e :76: o leitor olha só a primeira Resposta: da pergunta; resposta repetida ou pergunta duplicada passa com Seguir com o YouTube | teste:tests/Juker.CiTests/Pilot/TvTestReportTests.cs | casos de resposta repetida e pergunta duplicada: vermelhos em 5bb58ae, verdes em 4787a89; o revisor repetiu com o leitor antigo (manual) | 2027-06-26 |
| ACH-02 | 2026-12-28T17:11:58Z | review | minor | leitor-permissivo | TvTestReport.cs:77: linha Medida sem dois-pontos e sem valor é aceita | teste:tests/Juker.CiTests/Pilot/TvTestReportTests.cs | caso da medida sem dois-pontos: vermelho em 5bb58ae, verde em 4787a89; o revisor repetiu com o leitor antigo (manual) | 2027-06-26 |
| ACH-03 | 2026-12-28T17:11:58Z | review | minor | roteiro-incompleto | LEIA-ME.md:225: não diz o que fazer se um vídeo da rodada premium sair do ar |  |  |  |
| ACH-04 | 2026-12-28T17:11:59Z | review | minor | roteiro-incompleto | LEIA-ME.md:27 e :201: a pasta copiada pode ficar no mesmo lugar da pasta teste-tv dos perfis, e o passo de apagar levaria a página junto |  |  |  |
| ACH-05 | 2026-12-28T17:12:00Z | review | minor | roteiro-incompleto | LEIA-ME.md:213: a medida da pergunta 6 não diz de qual rodada |  |  |  |
| ACH-06 | 2026-12-28T17:12:01Z | review | minor | roteiro-incompleto | LEIA-ME.md:99-119: Chrome instalado só para o usuário fica em outra pasta no Windows, e a tabela de problemas não diz |  |  |  |

## 10. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Para status implemented o validate exige tudo preenchido, todo teste do plano com PASS + evidência e a Definição de Pronto marcada. -->

### O que foi entregue

### Como foi feito

### Prova de Correção
<!-- type fix: teste de regressão falhou antes (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Teste de regressão falhou antes e passa depois da correção
- [ ] Suíte completa, arquitetura e CI verdes (G2, G3, G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão existente mantido
- [ ] Disponível no ambiente-alvo via pipeline (G6)
- [ ] Documentação/CHANGELOG atualizados quando aplicável (G7)
- [ ] Outras ocorrências registradas como novas specs (ou nenhuma)
- [ ] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy

### Pendências

## 11. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
