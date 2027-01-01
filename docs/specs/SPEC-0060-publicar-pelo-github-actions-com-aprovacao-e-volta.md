---
id: SPEC-0060
title: Publicar pelo GitHub Actions com aprovação e volta
tier: full
type: foundation
user_facing: false
security: [acesso, integracao]
status: proposed
created: 2027-01-01
parent: SPEC-0042
depends_on: [SPEC-0059]
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: [".github/workflows/**", "deploy/**", "docs/operations.md", "docs/ci.md", "tests/Juker.CiTests/**", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0016, ADR-0025, ADR-0028]
external: []
size: M
approved_by:
approved_at:
---

# SPEC-0060 — Publicar pelo GitHub Actions com aprovação e volta

## 1. Visão Geral
Quando uma mudança entra na `main` com a CI verde, o GitHub prepara a publicação e espera o **Approve** de Thomas. Aprovada, a versão vai para o servidor, que copia o banco, troca a versão e volta sozinho para a anterior se a nova falhar. Voltar também é um botão.

## 2. Motivação & Escopo
**Motivação:** Thomas pediu a publicação pelo GitHub Actions. Hoje ela depende de rodar scripts numa máquina só, com uma conta que manda no servidor inteiro.

**Objetivos (dentro do escopo):**
- Workflow `publicar.yml`, com aprovação obrigatória.
- Imagem no registro do GitHub (GHCR), só depois da CI verde.
- Porteiro no servidor: a chave do GitHub só pede "publicar este commit da `main`", "voltar" ou "situação".
- Limpeza das imagens antigas do Juker a cada publicação.

**Não-objetivos (fora do escopo):**
- Publicar sem aprovação, ambiente de teste no ar e troca sem nenhuma pausa: a pausa medida foi de 1,8 s.
- Publicar os outros apps do servidor.
- Guardar no GitHub qualquer segredo do Juker.

## 3. Dependências
- **Implementações necessárias:** SPEC-0059 — conta `publicador`, pasta `/srv/apps/juker` e entrada.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar, a pessoa faz no GitHub, com o roteiro: ambiente `producao` com ela como aprovadora, só para a `main` e sem passagem livre de administrador; os segredos da chave; a variável `PUBLISH_IMAGE`; e a proteção da `main`.

## 4. Decisão Arquitetural
**Contexto:** ADR-0028. O job `image` do `ci.yml` já publica no GHCR quando `PUBLISH_IMAGE` é `true`, e só roda depois de todos os outros. O `atualizar.sh` já copia, troca e volta.

**Decisão:** o GitHub manda só o código do commit. O servidor confere no GitHub que ele está na `main`, tira dali os arquivos do pacote, baixa a imagem feita pela CI e chama o `atualizar.sh`.

**Justificativa:** com a chave roubada, dá no máximo para pôr no ar uma versão que já passou por PR e CI. O servidor não precisa de credencial do GitHub, porque o repositório e a imagem são públicos.

**Desvio do padrão existente:** o ADR-0025 proibia publicar pela CI e usar registro de imagens. O ADR-0028 muda as duas regras.

**Alternativas descartadas:** mandar a imagem e o `compose.yaml` pela conexão (quem tivesse a chave mandaria no servidor); um executor do GitHub dentro do servidor (o GitHub desaconselha em repositório público); o servidor buscar versões sozinho (ninguém vê na hora se deu errado).

**ADRs:** ADR-0016, ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** da aprovação ao site no ar, até 5 minutos; voltar, até 2.
- **Segurança:** ver 6.2. Toda Action fixada pelo código do commit.
- **Privacidade e dados pessoais:** o registro do Actions é público neste repositório. O porteiro só devolve as frases da tabela; o detalhe fica no servidor, em `/var/log/juker-publicar`, por 30 dias.
- **Disponibilidade e resiliência:** uma publicação por vez, com trava no servidor. Conexão que cai no meio não interrompe a troca. Com menos de 5 GB livres, recusa antes de começar.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** zero: Actions e GHCR são grátis para repositório e pacote públicos (páginas do GitHub lidas em 2027-01-01).

## 6. Artefato A — Contrato
**Interface:** `.github/workflows/publicar.yml` e o porteiro `juker-publicar` no servidor

```text
publicar.yml
  quando: CI terminou bem num push da main | à mão, com ação = publicar (commit, vazio = o da main) ou voltar
  job pedido     cancela as publicações antigas que ainda esperam aprovação;
                 termina sem pedir nada se, desde a última no ar, só mudaram docs/, tests/ ou *.md
  job publicar   ambiente `producao` (espera o Approve); uma por vez, sem cancelar a que já começou
                 um comando por SSH, e depois a conferência de fora:
                 / e /privacidade dão 200; /health/ready dá 404
  segredos do ambiente: PUBLICAR_CHAVE, PUBLICAR_SERVIDOR (conta, endereço e porta), PUBLICAR_KNOWN_HOSTS

no servidor, a linha da chave do `publicador`:
  restrict,command="/usr/local/bin/juker-porteiro publicar" ssh-ed25519 ...
o porteiro lê o pedido, e só estes passam para `sudo /usr/local/sbin/juker-publicar`:
  publicar <40 letras hexadecimais> | voltar | situacao

juker-publicar publicar <commit>
  1. espaço e trava                       2. commit está em origin/main de um repositório fixo no arquivo
  3. baixa a imagem ghcr.io/thomasravache/juker:<commit>
  4. troca os arquivos do pacote pelos de deploy/ desse commit; .env, copias/ e compose.override.yaml nunca são tocados
  5. atualizar.sh <imagem>; se falhar, voltam também os arquivos do passo 4
  6. recarrega o site na entrada          7. guarda a imagem no ar e a anterior, e apaga as outras do Juker
saída: 0 = feito | 1 = recusado ou falhou, e nada mudou | 3 = a nova falhou e a anterior voltou
```

| Resultado | Frase |
|---|---|
| no ar | `Versão <7 letras> no ar.` |
| já estava | `A versão <7 letras> já está no ar.` |
| pedido estranho | `Pedido recusado.` |
| commit fora da main | `Esse commit não está na main.` |
| imagem não existe | `A imagem dessa versão não existe. A CI terminou verde?` |
| pouco espaço | `Menos de 5 GB livres. Nada mudou.` |
| outra em andamento | `Já há uma publicação em andamento.` |
| nova falhou | `A versão nova não ficou pronta. A anterior voltou.` |
| nenhuma ficou pronta | `Nenhuma versão ficou pronta. Entre no servidor.` |
| voltar sem anterior | `Não há versão anterior.` |

Os dois programas do porteiro são postos pelo `preparar-servidor.sh` e nunca mudam por uma publicação. Sem GitHub, a pessoa roda `sudo juker-publicar voltar` no servidor. O `publicar.sh` da SPEC-0006 sai, para existir um caminho só.

`docs/operations.md` ganha "Ligar a publicação". A pessoa cria a chave na máquina dela e a manda direto ao GitHub com `gh secret set`, sem mostrar na tela, e apaga o arquivo. O texto lembra: só aprovar com o bar fechado.

**Design:** N/A — sem interface

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Publicar | commit da `main` com imagem | no ar; dados e `.env` iguais; só ficam a imagem atual e a anterior | IT-01 |
| Versão que não fica pronta | imagem que nunca responde | a anterior volta com os arquivos dela; saída 3 | IT-02 |
| Voltar | depois de duas publicações; sem anterior | a anterior no ar; a frase da tabela | IT-02 |
| Commit ruim | fora da `main`; sem imagem | recusado, nada muda | IT-03 |
| Duas ao mesmo tempo, pouco espaço | segunda durante a primeira; 4 GB livres | recusadas | IT-03 |
| Conexão cai no meio | SSH cortado no passo 5 | a troca termina | IT-02 |
| Gatilhos e permissões | o arquivo do workflow | só `main` verde ou à mão; aprovação; permissões mínimas | UT-01 |
| Só documentação | mudança em `docs/` | não pede aprovação | UT-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | com a chave do GitHub, pedir terminal, túnel, sftp ou `publicar x; id` | recusado sem executar nada; o pedido certo passa | v5.0.0-1.2.5 | UT-03, IT-04 |
| AB-02 | acesso | com a chave, publicar um commit de outro ramo ou de um fork | `Esse commit não está na main.` | ADR-0028 | IT-03 |
| AB-03 | integracao | PR de um estranho tenta ler os segredos ou publicar | o workflow não roda em PR, e os segredos só existem no ambiente da `main` | ADR-0016 | UT-01 |
| AB-04 | integracao | achar segredo, endereço ou registro do Juker no Actions, que é público | só as frases da tabela, mesmo quando falha | v5.0.0-16.2.5 | IT-02 |
| AB-05 | acesso | uma publicação troca o porteiro ou o `.env` | os dois ficam fora da pasta trocada | ADR-0028 | IT-01 |

### 6.3 Propriedades
Nenhuma — o porteiro aceita três formas de pedido, e as recusas estão escritas no UT-03.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — `InterruptedScriptsTests` e `RunningPackageTests` já prendem o `atualizar.sh`. Os testes do `publicar.sh` saem junto com ele.

### 7.2 Testes Unitários
- **UT-01** — Dado o `publicar.yml`, quando lido, então só dispara por `workflow_run` da CI com sucesso num push da `main` deste repositório, ou à mão; o job `publicar` usa o ambiente `producao` e `concurrency` sem cancelar; as permissões são as mínimas; toda Action tem código de 40 letras; e os segredos só aparecem no passo do SSH.
- **UT-02** — Dadas listas de arquivos mudados, quando o filtro decide, então só `docs/`, `tests/` e `*.md` não pedem publicação.
- **UT-03** — Dados pedidos certos e adulterados (`;`, `$()`, quebra de linha, commit com 39 letras, palavra a mais, vazio), quando o porteiro os lê, então só os três certos passam.

### 7.3 Testes de Integração
- **IT-01** — Dado o pacote no ar na versão A, um repositório e um registro de imagens locais, quando `publicar <B>` roda, então B responde, uma linha gravada antes continua lá, `.env` e porteiro têm os mesmos bytes e só as imagens de A e B ficam.
- **IT-02** — Dada A no ar, quando chega uma versão que nunca fica pronta, então A volta com os arquivos dela, a saída é 3 e a resposta é só a frase da tabela; com a conexão cortada no meio de uma boa, a troca termina; `voltar` põe a anterior no ar e, sem ela, recusa.
- **IT-03** — Dados um commit de outro ramo, um sem imagem, pouco espaço e uma segunda publicação durante a primeira, quando pedidos, então cada um é recusado com a frase dele e a versão no ar não reinicia.
- **IT-04** — Dado um SSH de verdade num contêiner com a linha de chave que o `preparar-servidor.sh` escreve, quando a chave pede terminal, `-L`, `-R`, sftp e outro comando, então tudo é recusado; `situacao` funciona.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda; depois de publicar, o workflow confere o site de fora.

### 7.6 Outros
- `actionlint` e `shellcheck` sem aviso, pelos comandos de `tools/ci`.
- **No servidor de verdade (G6):** publicar, publicar outra, voltar e publicar de novo, tudo pelo GitHub; e o smoke de `JUKER_E2E_BASE_URL`.

**Dublês e dados de teste:** repositório git local e registro de imagens local no lugar do GitHub; o endereço deles entra por variável que só existe no teste.

**Ambiente de execução:** local com Docker e CI. Nenhum teste toca o GitHub nem o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** o workflow nasce desligado, pela variável `PUBLICAR_LIGADO`. A pessoa liga depois de criar o ambiente e a chave.
- **Dados/schema:** N/A — o Juker aplica as próprias migrations ao subir, sempre compatíveis com a versão anterior.
- **Compatibilidade:** N/A
- **Observabilidade:** cada publicação fica no histórico de implantações do GitHub e no servidor.
- **Rollback:** botão "voltar", ou `sudo juker-publicar voltar`. Desligar tudo: apagar a linha da chave no servidor.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
<!-- Preenchido na fase PLAN, após a aprovação. Cada fase começa pelos testes. -->

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — d6d8ce7 | 2027-01-01 |
| G1 Red | PENDING | | |
| G2 Green | PENDING | | |
| G3 Arquitetura | PENDING | | |
| G4 Review | PENDING | | |
| G5 Integração & CI | PENDING | | |
| H2 Integração aprovada | PENDING | | |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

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

### Deploy
<!-- ambiente(s), versão/tag, data, estratégia, estado da feature flag, execução do pipeline -->

### Pendências
<!-- specs criadas para o que ficou de fora, ou "Nenhuma" -->

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0060`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
