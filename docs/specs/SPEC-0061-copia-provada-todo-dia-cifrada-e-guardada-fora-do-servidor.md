---
id: SPEC-0061
title: Cópia provada todo dia, cifrada e guardada fora do servidor
tier: full
type: foundation
user_facing: false
security: [acesso, dados-usuario, integracao]
status: in-progress
created: 2027-01-01
parent: SPEC-0042
depends_on: [SPEC-0059]
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: ["deploy/**", "docs/operations.md", "src/Web/Juker.Web/Guest/PrivacyPage.razor", "tests/Juker.CiTests/Server/**", "tests/Juker.IntegrationTests/Package/**", "tests/Juker.IntegrationTests/Web/Guest/PrivacyPageTests.cs"]
adrs: [ADR-0018, ADR-0025, ADR-0028]
external: []
size: M
approved_by: thomas
approved_at: 2027-01-01
approved_via: chat
approved_contract: sha256:7f67cb651f055e39409dbec6eb1b74f9650fe8298c995db6d722aed036d89df5;emendas=0
---

# SPEC-0061 — Cópia provada todo dia, cifrada e guardada fora do servidor

## 1. Visão Geral
Toda madrugada o servidor copia o banco, prova que a cópia abre, cifra e manda para fora. O computador de Thomas busca essas cópias sozinho, todo dia. Se um dia a cópia não acontecer, chega um aviso.

## 2. Motivação & Escopo
**Motivação:** hoje a cópia só sai do servidor se alguém lembrar de baixar, uma vez por semana. Se o servidor sumir, pode se perder uma semana, e o ADR-0018 promete 24 horas. Também só se sabe se uma cópia serve ao restaurá-la à mão, a cada 3 meses.

**Objetivos (dentro do escopo):**
- Cópia diária restaurada num banco descartável antes de valer.
- Cópia cifrada no servidor, com uma chave que só fecha, e guardada no Backblaze B2 com trava contra apagar.
- Busca diária e automática pelo computador da pessoa.
- Aviso de fora quando a cópia ou a busca não acontece.
- Uma frase no aviso de privacidade dizendo onde as cópias ficam.

**Não-objetivos (fora do escopo):**
- Cópias mensais ou anuais: o aviso de privacidade promete que tudo some das cópias em até 30 dias.
- Perder menos de 24 horas de dados.
- Copiar o registro de acesso de 6 meses, que fica só no servidor.
- Avisos do site e da máquina (SPEC-0062).

## 3. Dependências
- **Implementações necessárias:** SPEC-0059 — pastas, horário da cópia e `preparar-servidor.sh`, que ganha o `age`.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar: contas grátis no Backblaze B2 e no Healthchecks.io, criadas pela pessoa, com limite de gasto zero no B2, e o `age` instalado no computador dela.

## 4. Decisão Arquitetural
**Contexto:** ADR-0018 e ADR-0028. Segue `copia.sh`, `copia-diaria.sh` e `baixar-copia.sh`.

**Decisão:** o servidor cifra com uma chave pública e envia com uma chave do B2 que só grava. O computador busca do B2 com outra chave, que só lê. O relógio do sistema chama os scripts nos dois lados. A conversa com o B2 é por `curl`, na API oficial.

As duas chaves são criadas pelo `instalar`, porque a tela do B2 não deixa escolher cada poder.

**Justificativa:** quem invadir o servidor não consegue ler, apagar nem encurtar a guarda das cópias de fora. O B2 guarda bytes que não abre. Com o computador desligado, a cópia do dia já está a salvo.

**Desvio do padrão existente:** Nenhum. O ADR-0018 já previa a cópia num armazenamento de fora.

**Alternativas descartadas:** só o computador buscando do servidor (desligado, ninguém guarda a cópia do dia); Google Drive (a chave do servidor poderia apagar); guardar no GitHub (o repositório é público); um programa de cópia pronto, como o restic (mais uma peça, e a limpeza dele pede uma chave que apaga).

**ADRs:** ADR-0018, ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** copiar, provar, cifrar e enviar em até 10 minutos. O banco da prova tem teto de 512 MB.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** a cópia tem nomes e senhas embaralhadas da equipe e os pedidos por comanda. O que sai do servidor sai cifrado. Aberta no computador, só enquanto a pessoa restaura, e o roteiro manda apagar depois. O prazo de 30 dias do aviso de privacidade vale em todos os lugares. Os serviços de aviso recebem só o nome do passo que falhou.
- **Disponibilidade e resiliência:** perda máxima de 24 horas, mesmo se o servidor sumir. Com a internet fora na hora do envio, tenta de novo por 30 minutos e então avisa. Computador desligado busca ao ligar.
- **Acessibilidade (UI):** N/A — só muda o texto de uma página.
- **Custo:** zero: os primeiros 10 GB do B2 e a trava são grátis, e o plano grátis do Healthchecks.io tem 20 verificações; aqui se usam duas por app (páginas lidas em 2027-01-01).

## 6. Artefato A — Contrato
**Interface:** `copia-diaria.sh` no servidor, `buscar-copias.sh` no computador e uma frase no aviso de privacidade

```text
servidor, 04:30        copia-diaria.sh
  1. copia    copia.sh, como hoje
  2. prova    restaura num Postgres descartável, sem rede, e compara: migrations aplicadas,
              número de bares e de pessoas da equipe
  3. cifra    com age, só com a chave pública
  4. envia    ao B2
  5. sinal    chama COPIA_SINAL_URL; se um passo falhar, COPIA_SINAL_URL/fail com o nome do passo

computador             buscar-copias.sh
  instalar [segunda via]
                       cria a chave que abre as cópias, com senha; pede uma vez a chave mestra do B2, que não fica guardada,
                       e cria com ela um balde privado só do app, com trava de 14 dias que ninguém encurta e limpeza com 22,
                       uma chave que só grava e outra que só lê; pergunta os dois endereços de sinal; agenda a busca diária;
                       grava num arquivo só da pessoa as linhas que vão para o .env do servidor
                       num computador novo, com a segunda via que está no cofre: usa o mesmo balde e troca as duas chaves do B2
  buscar               traz as que faltam para ~/juker-copias e apaga dali as antigas; só dá sinal bom se a mais nova daqui
                       tiver até 2 dias e nenhuma das que chegaram for recusada; senão, sinal de falha com o motivo
  abrir <cópia> <arquivo.dump>      pede a senha e decifra, para usar no restaurar.sh

no B2                  juker-AAAA-MM-DD-HHMM-<SHA-256 dos bytes cifrados>.dump.age

.env do servidor       COPIA_CHAVE_PUBLICA, COPIA_B2_BALDE, COPIA_B2_CHAVE_ID, COPIA_B2_CHAVE, COPIA_SINAL_URL
```

| Onde fica | Forma | Quem consegue ler | Some |
|---|---|---|---|
| servidor | aberta, pasta 700 | root | fora das 14 mais novas |
| B2 | cifrada, com trava de 14 dias | só a chave do computador e a conta da pessoa baixam; ninguém abre sem a senha | regra do B2, com 22 dias |
| computador | cifrada, pasta 700 | a pessoa, com a senha | com 21 dias |

- Cópia que não abre não é enviada, e o aviso sai na hora: pelo sinal, se ele estiver ligado; senão, como na SPEC-0006.
- O banco descartável tem nome fixo. Ele e os dados dele são apagados no fim e no começo da vez seguinte.
- A mais nova não some sozinha do servidor nem do computador. Se a cópia parar, a revisão do mês manda consertar e apagar a que for passar de 30 dias.
- `buscar` só aceita a cópia com os bytes do nome e com a data do nome a até 1 dia da data do envio, que é o B2 quem marca. Ele olha todas as versões guardadas, e por isso acha também uma que alguém escondeu.
- As chaves do B2 e os endereços de sinal são segredos: não aparecem em registro, na tela nem na lista de processos.
- Healthchecks.io avisa se a cópia não der sinal em 26 horas, e a busca em 3 dias.
- `buscar-copias.sh` toma o lugar do `baixar-copia.sh`.

`docs/operations.md` ganha "Ligar as cópias" e "Perdi o computador", e troca "Cópias e restauração" e "Perdi o servidor". A chave que abre as cópias e a da assinatura (SPEC-0060) têm a segunda via no cofre de senhas, e é dela que o computador novo parte; se o antigo foi roubado, a pessoa cria outra assinatura, troca a linha em `assinantes` no servidor e troca as chaves do GitHub e do B2. A chave mestra digitada no `instalar` é trocada por outra no site do B2 logo depois. A restauração de 3 em 3 meses passa a partir da cópia do B2, e o arquivo aberto é apagado no fim. Depois de uma invasão, restaura-se uma cópia de antes dela. Quem desligar o Juker de vez apaga as cópias que sobrarem, porque a mais nova não some sozinha.

No aviso de privacidade, "Por quanto tempo" ganha: "As cópias que saem do servidor ficam cifradas num serviço de armazenamento fora do Brasil, e só o responsável pelo Juker consegue abrir."

**Design:** N/A — só um parágrafo novo, no estilo da página.

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Cópia boa | 04:30 | provada, cifrada e enviada; sinal bom; o banco da prova some | IT-01 |
| Cópia ruim | arquivo estragado; banco fora | não é enviada; um aviso só | IT-01 |
| Interrompida | o script morto no meio | a vez seguinte limpa o que sobrou e funciona | IT-01 |
| Envio ainda não ligado | `.env` sem as chaves do B2 | copia e prova, e diz o que falta para enviar | IT-01 |
| Horário perdido | servidor ou computador desligado na hora | roda ao ligar | UT-04 |
| B2 fora, lento ou recusando | erro na hora do envio | tenta de novo por 30 minutos; depois avisa `envia` | IT-01 |
| Buscar | nova; repetida; várias atrasadas; estragada no caminho; nome estranho; B2 fora | traz; não faz nada; traz todas; recusa e avisa; recusa e avisa; não dá sinal e tenta no dia seguinte | UT-03, IT-02 |
| Cópia nova não chega | a mais nova daqui tem 3 dias | sinal de falha, mesmo sem nenhum erro | IT-02 |
| Computador novo | `instalar` com a segunda via | mesmo balde, chaves do B2 trocadas, e uma cópia antiga abre | IT-02 |
| Abrir | senha certa; senha errada; destino que já existe | o mesmo arquivo de antes; recusa; recusa | IT-02 |
| Instalar | chave mestra certa; errada; já instalado | balde, regras e as duas chaves certas; para e diz; não troca nada | IT-02 |
| Prazo no computador | cópias de 1 a 40 dias, com a mais nova velha | só saem as de mais de 21 dias, e a mais nova fica | UT-01 |
| Sinais | cada passo que falha | o nome do passo, e cada nome tem uma linha no roteiro | UT-02, IT-03 |
| Aviso de privacidade | página aberta | a frase nova aparece | IT-04 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | quem invade o servidor usa a chave do B2 para ler, apagar ou encurtar a trava | a chave nasce só com o poder de gravar, e o B2 recusa o resto; no B2 de verdade, provado na lista da SPEC-0006 | ADR-0028 | IT-01, IT-02 |
| AB-02 | dados-usuario | quem pega o arquivo no B2 tenta abrir, mesmo com a chave pública e as do B2 na mão | só a chave do computador abre | v5.0.0-14.2.4 | IT-01 |
| AB-03 | dados-usuario | com a chave do servidor, esconder a cópia, gravar outra com o mesmo nome ou forjar uma com data antiga ou futura | os bytes ou a data do envio não batem com o nome, a verdadeira é achada entre as versões, e a recusa vira aviso | ADR-0028 | IT-02 |
| AB-04 | acesso | com a chave do servidor, mandar um nome como `../../.bashrc`, para o computador gravar fora da pasta | só nome no formato certo vira arquivo, e sempre dentro da pasta | v5.0.0-5.3.2 | UT-03 |
| AB-05 | integracao | saber algo do bar pelos serviços de fora, ou achar uma chave num registro | só nomes de passo; nenhuma chave em nenhuma saída | v5.0.0-14.2.3 | IT-03 |

### 6.3 Propriedades
Nenhuma — os prazos são poucos e estão escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — `DailyBackupLockTests`, `DownloadBackupTests` e `ServerPackageTests` já prendem a cópia e a busca; os do `baixar-copia.sh` passam para o script novo.

### 7.2 Testes Unitários
- **UT-01** — Dadas cópias de várias idades no computador, quando o prazo é aplicado, então sobram as de até 21 dias e sempre a mais nova.
- **UT-02** — Dados os nomes de passo que os dois scripts podem mandar, quando comparados com `docs/operations.md`, então cada um tem uma linha com o que fazer.
- **UT-03** — Dados nomes de arquivo certos, com `../`, sem o código e com data impossível, quando `buscar` os lê do B2, então só os certos viram arquivo.
- **UT-04** — Dados os horários que `preparar-servidor.sh` e `instalar` gravam, quando lidos, então rodam uma vez por dia e recuperam a hora perdida com a máquina desligada.

### 7.3 Testes de Integração
- **IT-01** — Dados o pacote com um bar e uma pessoa da equipe e um B2 falso que só aceita gravar, quando `copia-diaria.sh` roda, então chega um arquivo que só a chave do computador abre, com o nome certo, e o banco da prova não sobra; com o arquivo estragado, o Postgres parado e o B2 recusando, nada é enviado e sai um aviso só; morto no meio, a vez seguinte limpa o que sobrou e funciona; e sem as chaves do B2 ele copia, prova e diz o que falta.
- **IT-02** — Dado um B2 falso vazio, quando `instalar` recebe a chave mestra, então ele cria o balde privado com a trava e a limpeza, uma chave que só tem `writeFiles` e outra que só tem `listFiles` e `readFiles`, a chave mestra não fica em arquivo nenhum, e instalar de novo não troca nada. Com cópias novas, antigas, uma escondida, uma regravada com outros bytes, uma de 2099 e uma com data de um mês antes do envio, `buscar` traz só as verdadeiras, com permissão 600, e na segunda vez não traz nada; com uma recusada, ou com a mais nova de 3 dias atrás, o sinal é de falha; `abrir` devolve os bytes de antes com a senha certa e recusa a errada; e, noutra pasta pessoal, `instalar` com a segunda via usa o mesmo balde, troca as duas chaves do B2 e abre uma cópia antiga.
- **IT-03** — Dado um serviço de sinal falso, quando cada passo falha e depois dá certo, então ele recebe o nome do passo e depois o sinal bom, sem endereço, número nem texto do bar; nenhuma chave nem endereço aparece nas saídas ou nos argumentos dos programas.
- **IT-04** — Dado o Juker no ar, quando o aviso de privacidade é aberto, então a parte "Por quanto tempo" diz que as cópias que saem do servidor ficam cifradas fora do Brasil, e os prazos continuam os mesmos.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda.

### 7.6 Outros
- `shellcheck` sem aviso nos scripts.
- **No servidor de verdade, com a pessoa (lista da SPEC-0006):** uma cópia provada, enviada e buscada; o arquivo enviado aparece com a trava de 14 dias; com a chave do servidor, listar, baixar, apagar e mudar a trava são recusados pelo B2; gravar por cima deixa a antiga guardada; a cópia do B2 restaurada nesta máquina, com o tempo anotado; um dia sem cópia gera aviso.

**Dublês e dados de teste:** servidor HTTP falso do próprio teste no lugar do B2 e do Healthchecks.io, com as respostas da documentação do B2; chaves sorteadas a cada teste; a data do envio é a que o B2 falso responde.

**Ambiente de execução:** local com Docker e CI. Nenhum teste toca o servidor de verdade nem a internet.

## 8. Plano de Rollout
- **Estratégia:** entra antes de abrir num bar. A pessoa cria as contas, roda `buscar-copias.sh instalar` e leva para o `.env` do servidor as linhas que ele gravou. Sem isso, a cópia no servidor continua como hoje, e o script diz que falta ligar o envio.
- **Dados/schema:** N/A — não muda o banco.
- **Compatibilidade:** cópias antigas continuam restauráveis.
- **Observabilidade:** os dois sinais do Healthchecks.io.
- **Rollback:** desligar os dois relógios volta à cópia à mão. As cópias no B2 somem sozinhas no prazo.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: servidor**
- [ ] Red: IT-01, UT-02 e IT-03, com a tag `SPEC-0061:<ID>`, falhando pelo motivo certo
- [ ] Green: `copia-diaria.sh` com prova, cifra, envio e sinal
- [ ] Refactor e validação (G2/G3)

**Fase 2: computador**
- [ ] Red: UT-01, UT-03, UT-04 e IT-02, com a tag `SPEC-0061:<ID>`, falhando pelo motivo certo
- [ ] Green: `buscar-copias.sh`, no lugar do `baixar-copia.sh`
- [ ] Refactor e validação (G2/G3)

**Fase 3: aviso de privacidade e roteiro**
- [ ] Red: IT-04 e o `OperationsGuideTests`, com a tag `SPEC-0061:<ID>`, falhando pelo motivo certo
- [ ] Green: `PrivacyPage.razor` e `docs/operations.md`
- [ ] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2
- [ ] G6: N/A, a conferência no servidor de verdade é da SPEC-0006, com a pessoa
- [ ] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 8fccdf9 | 2027-01-01 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: it_produto exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 148ms); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 25 aviso(s)) — 01bc8ca | 2027-01-02 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:59.82); suítes afetadas 7/14: web exit 0 (duration: 10s 990ms); it_produto exit 0 (duration: 4s 787ms); pacote exit 0 (duration: 20m 42s 545ms); e2e exit 0 (duration: 7m 43s 841ms); arquitetura exit 0 (duration: 3s 880ms); ci exit 0 (duration: 1m 31s 711ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 24 aviso(s)); lint exit 0 () — e14c43f | 2027-01-02 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 190ms) — e14c43f | 2027-01-02 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em dac4711, na segunda rodada, e confirmado em e14c43f; ACH-01 a ACH-12 e ACH-15 a ACH-17 fechados; ACH-13, ACH-14 e ACH-18, minor, vão para a pessoa como proposta — e14c43f | 2027-01-02 |
| G5 Integração & CI | FAIL | a bateria local passou em 66097fb, mas a CI do PR 73 reprovou o job integration (84 de 1460): BackupTimerTests exigia tela vazia do systemd-analyze, e JukerSchema lia os assemblies que DiscoveredTests carrega por um instante; defeitos dos testes, não do produto | 2027-01-02 |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

### Histórico de reprovações
- G4 FAIL 2027-01-02 — revisor independente: CHANGES_REQUESTED em bbed149, primeira rodada; 1 major (ACH-01) e 13 minor — 6fb9f1f
- G2 FAIL 2027-01-02 — build exit 0 (Time Elapsed 00:01:03.79); suítes afetadas 7/14: web exit 0 (duration: 11s 398ms); it_produto exit 0 (duration: 4s 796ms); pacote exit 2 (Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); e2e exit 0 (duration: 7m 44s 755ms); arquitetura exit 0 (duration: 3s 978ms); ci exit 0 (duration: 1m 28s 598ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 24 aviso(s)); lint exit 0 () — dac4711
- G2 PASS 2027-01-02 — depois de 1 reprovação(ões)
- G4 PASS 2027-01-02 — depois de 1 reprovação(ões)
- G5 FAIL 2027-01-02 — a bateria local passou em 66097fb, mas a CI do PR 73 reprovou o job integration (84 de 1460): BackupTimerTests exigia tela vazia do systemd-analyze, e JukerSchema lia os assemblies que DiscoveredTests carrega por um instante; defeitos dos testes, não do produto — 66097fb

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-02T09:20:00Z | review | major | prazo-de-dados | buscar-copias.sh: a limpeza das cópias com mais de 21 dias só roda quando a conversa com o B2 dá certo; com a chave recusada por dias, elas passam dos 30 dias prometidos | teste:tests/Juker.IntegrationTests/Package/BackupUpkeepTests.cs | vermelho em b66898c, verde em ab0415c; fechado pelo revisor repetindo a falha com o programa de verdade e um B2 dele (manual) | 2027-07-01 |
| ACH-02 | 2027-01-02T09:20:00Z | review | minor | roteiro-incompleto | docs/operations.md: o Healthchecks.io avisa uma vez quando o estado muda, e o roteiro diz que o aviso se repete todo dia | teste:tests/Juker.CiTests/Server/OperationsGuideTests.cs | vermelho em b66898c, verde em c6a5d1c; conferido pelo revisor na documentação (manual) | 2027-07-01 |
| ACH-03 | 2027-01-02T09:20:00Z | review | minor | falso-ok | com a chave pública errada no .env, os dois sinais saem bons para uma cópia que ninguém abre, e o roteiro não manda abrir uma para conferir | teste:tests/Juker.CiTests/Server/OperationsGuideTests.cs | vermelho em b66898c, verde em c6a5d1c; o revisor rodou o passo do roteiro (manual) | 2027-07-01 |
| ACH-04 | 2027-01-02T09:20:01Z | review | minor | falso-ok | buscar-copias.sh: a cópia que já está no computador nunca é conferida de novo; uma estragada aqui continua dando sinal bom | teste:tests/Juker.IntegrationTests/Package/BackupUpkeepTests.cs | vermelho em b66898c, verde em ab0415c; fechado pelo revisor repetindo a falha (manual) | 2027-07-01 |
| ACH-05 | 2027-01-02T09:20:02Z | review | minor | falso-ok | um endereço de sinal que não existe mais também responde 200, e os dois scripts não leem a resposta | teste:tests/Juker.IntegrationTests/Package/BackupSignalTests.cs | vermelho em b66898c e 5254c04, verde em ab0415c e 7bd8658; conferido pelo revisor nos dois lados (manual) | 2027-07-01 |
| ACH-06 | 2027-01-02T09:20:02Z | review | minor | roteiro-incompleto | docs/operations.md: a ordem dos passos para computador roubado manda fazer antes o que já foi feito |  |  |  |
| ACH-07 | 2027-01-02T09:20:03Z | review | minor | roteiro-incompleto | docs/operations.md: um limite da conta do B2 manda trocar as chaves, o que não resolve | teste:tests/Juker.CiTests/Server/OperationsGuideTests.cs | vermelho em b66898c, verde em c6a5d1c; conferido pelo revisor (manual) | 2027-07-01 |
| ACH-08 | 2027-01-02T09:20:04Z | review | minor | roteiro-incompleto | docs/operations.md: Perdi o computador não diz como instalar o que falta, e não há o caso de perder o servidor e o computador juntos |  |  |  |
| ACH-09 | 2027-01-02T09:20:05Z | review | minor | roteiro-incompleto | docs/operations.md: as cópias abertas que o baixar-copia.sh deixou no computador não vencem mais, e o roteiro não manda apagar |  |  |  |
| ACH-10 | 2027-01-02T09:20:05Z | review | minor | regra-sem-teste | buscar-copias.sh: nenhum teste segura o endereço https do B2 e os tempos de espera | teste:tests/Juker.CiTests/Server/ServerScriptsTests.cs | falha com o defeito plantado e passa sem ele; repetido pelo revisor em dac4711 (manual) | 2027-07-01 |
| ACH-11 | 2027-01-02T09:20:06Z | review | minor | regra-sem-teste | buscar-copias.sh: os prazos de 2 e de 21 dias podem mudar em um dia sem nenhum teste falhar | teste:tests/Juker.IntegrationTests/Package/BackupUpkeepTests.cs | falha com o defeito plantado e passa sem ele; repetido pelo revisor em dac4711 (manual) | 2027-07-01 |
| ACH-12 | 2027-01-02T09:20:06Z | review | minor | comportamento-sem-teste | espera pelo Postgres ao ligar, reserva contra duas vezes ao mesmo tempo, limpeza dos nomes de segredo e conferência da trava não têm teste | teste:tests/Juker.IntegrationTests/Package/BackupProofTests.cs | falha com o defeito plantado e passa sem ele, nos dois lados; repetido pelo revisor em dac4711 (manual) | 2027-07-01 |
| ACH-13 | 2027-01-02T09:20:06Z | review | minor | spec-lacuna | a chave que só grava pode esconder uma cópia no B2 e encurtar a guarda de 22 para cerca de 15 dias, nunca abaixo da trava de 14; a seção 4 diz que não pode encurtar |  |  |  |
| ACH-14 | 2027-01-02T09:20:06Z | review | minor | mensagem-imprecisa | copia-diaria.sh: com o banco no ar sem nenhum bar, a cópia sai como provada, porque zero é igual a zero |  |  |  |
| ACH-15 | 2027-01-02T10:58:31Z | review | minor | roteiro-incompleto | docs/operations.md: com uma cópia aberta nas mãos do ladrão, o roteiro não manda trocar as senhas da equipe nem diz que ela também está na cópia |  |  |  |
| ACH-16 | 2027-01-02T10:58:32Z | review | minor | roteiro-incompleto | docs/operations.md: um passo prometido para o celular pede atalhos com Ctrl, que o teclado do celular não tem |  |  |  |
| ACH-17 | 2027-01-02T10:58:33Z | review | minor | roteiro-incompleto | docs/operations.md: com roubo e servidor perdido juntos, faltam o aviso sobre os dados, as verificações novas do sinal e a nota sobre a assinatura nova |  |  |  |
| ACH-18 | 2027-01-02T11:36:37Z | review | minor | roteiro-incompleto | docs/operations.md: no computador roubado, uma sessão SSH que o ladrão já tenha aberta continua valendo |  |  |  |
| ACH-19 | 2027-01-02T12:41:45Z | ci | major | teste-depende-da-maquina | BackupTimerTests lia também as unidades do systemd da máquina, e JukerSchema os assemblies que outro teste carrega por um instante: 84 testes vermelhos na CI | teste:tests/Juker.IntegrationTests/Package/BackupTimerTests.cs | 4761012 roda o systemd-analyze no Ubuntu do servidor, sem rede, e cobra que uma linha errada nossa apareça; 9a7cee2 parte do Juker.Host: com Juker.ArchitectureTests carregado à parte, o erro da CI se repetiu antes e sumiu depois (manual) | 2027-07-01 |
| ACH-20 | 2027-01-02T12:41:46Z | ci | minor | teste-depende-da-maquina | tests/Juker.TestKit/DbContextDiscovery.cs percorre tudo o que está no processo, e os testes que o usam podem cair do mesmo jeito (fora dos touches desta spec) |  |  |  |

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
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0061`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
