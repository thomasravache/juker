---
id: SPEC-0059
title: Servidor dividido, protegido e com uma entrada só
tier: full
type: foundation
user_facing: false
security: [acesso]
status: proposed
created: 2027-01-01
parent: SPEC-0042
depends_on: []
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: ["deploy/**", "docs/operations.md", "docs/ci.md", "tests/Juker.CiTests/Server/**", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0025, ADR-0028]
external: []
size: M
approved_by:
approved_at:
---

# SPEC-0059 — Servidor dividido, protegido e com uma entrada só

## 1. Visão Geral
O servidor que Thomas já paga passa a receber vários apps. Um Caddy só atende a internet, e cada app tem a própria pasta e a própria rede. Um comando prepara o servidor, e outro só confere e diz o que está fora das regras.

## 2. Motivação & Escopo
**Motivação:** o `cloud-init.yaml` da SPEC-0006 só serve para servidor novo. Um servidor que já existe precisa chegar às mesmas regras sem derrubar o que está nele, e alguém precisa conferir se elas continuam valendo.

**Objetivos (dentro do escopo):**
- `deploy/servidor/preparar-servidor.sh`, para servidor novo ou já em uso.
- `deploy/servidor/conferir-servidor.sh`, que só lê.
- `deploy/entrada/`, o Caddy comum, com um arquivo por site.
- Juker e Postgres com menos poderes e com teto de memória.
- Em `docs/operations.md`, como proteger o acesso e trocar o Ubuntu, um passo por vez.

**Não-objetivos (fora do escopo):**
- Publicar uma versão (SPEC-0060); copiar e vigiar (SPEC-0061).
- Apagar arquivo, conta, volume ou app que já está no servidor: isso é feito com a pessoa, item por item.
- Mudar ou publicar os outros apps do servidor.
- Comprar domínio.

## 3. Dependências
- **Implementações necessárias:** N/A — o pacote das SPEC-0035 e SPEC-0006 já está na `main`.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar: o nome grátis apontado para o servidor e o console do provedor à mão, para o caso de perder o acesso.

## 4. Decisão Arquitetural
**Contexto:** ADR-0028. Segue os scripts de `deploy/` (Bash, `comum.bash`, textos em português) e o desenho já aprovado para outro app de Thomas, para os dois usarem o mesmo padrão. O Caddy comum foi ensaiado nesta máquina em 01/01/2027, com 150 celulares e nenhum erro.

**Decisão:** `preparar-servidor.sh` só acrescenta. O que tira acesso de alguém fica no roteiro, com uma segunda conexão aberta. A entrada usa o endereço público do servidor; um app que só atende em `127.0.0.1` continua como está.

**Justificativa:** um script que tira acessos sozinho pode trancar a pessoa do lado de fora.

**Desvio do padrão existente:** o Caddy do pacote deixa de atender a internet no servidor, e a pasta passa de `/opt/juker/deploy` para `/srv/apps/juker`. Aprovado pelo ADR-0028.

**Alternativas descartadas:** reinstalar o servidor (apaga tudo, pode ter taxa e não traz um Ubuntu mais novo); Ansible (mais uma ferramenta para um servidor só); o Caddy do Juker direto nas portas públicas (o segundo app não teria como entrar).

**ADRs:** ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** Juker e Postgres com até 512 MB cada um. No ensaio de 01/01/2027, com esse teto, 150 celulares não tiveram erro.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** nenhum script mostra segredo. O registro de acesso de 6 meses continua no volume do Juker.
- **Disponibilidade e resiliência:** rodar de novo não muda o que já está certo. Os outros apps não reiniciam.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** zero.

## 6. Artefato A — Contrato
**Interface:** dois scripts em `deploy/servidor/`, a pasta `deploy/entrada/` e o `compose.yaml` do pacote

```text
sudo ./preparar-servidor.sh          mostra a lista e só faz depois de "PREPARAR"; outra resposta: "Nada foi mudado."
  1. Docker 27 ou mais e Compose v2: instala se não houver; se houver um mais antigo, para e diz
  2. conta `publicador`: sem senha, sem sudo geral e fora do grupo docker
  3. /srv/apps, /srv/apps/juker e /srv/apps/entrada: do root, 750
  4. firewall: libera a porta do SSH que está em uso, 80 e 443 em TCP, e só depois liga
  5. correções de segurança automáticas, com reinício às 07:00; fuso America/Sao_Paulo
  6. a rede `entrada` e o Caddy comum, em JUKER_IPV4:80 e JUKER_IPV4:443
  saída: 0 = feito | 1 = recusado ou falhou, com o passo

sudo ./conferir-servidor.sh          só lê; uma linha por item: ok | aviso | grave, e o que fazer
  saída: 0 = tudo certo | 1 = há aviso | 2 = há grave

deploy/entrada/   compose.yaml, Caddyfile e sites/*.caddy (um por app)
deploy/site.caddy o bloco do site do Juker, usado pelo Caddyfile do pacote e pela entrada, para existir num lugar só
```

| `conferir-servidor.sh` olha | Nível |
|---|---|
| entrada por senha no SSH; root entrando por SSH | grave |
| alguém no grupo `docker`, ou `sudo` sem senha além do que as SPEC-0060 e SPEC-0061 declaram | grave |
| contêiner privilegiado ou com `docker.sock` | grave |
| firewall desligado | grave |
| porta pública além da do SSH, 80 e 443 | grave |
| reinício pendente; correções automáticas desligadas | aviso |
| Ubuntu a menos de 6 meses do fim do suporte padrão | aviso |
| menos de 10 GB de disco livre | aviso |

| Parte do pacote | Passa a ter |
|---|---|
| `juker` | `cap_drop: ALL`, `no-new-privileges`, raiz só de leitura com `/tmp` em memória, `mem_limit: 512m` |
| `postgres` | `no-new-privileges`, `mem_limit: 512m` |

O `.env` do servidor usa `JUKER_DOMAIN=localhost`, `JUKER_PUBLIC_URL` com o endereço de verdade e as portas do Caddy do pacote em `127.0.0.1`. O endereço da entrada é `JUKER_SITE`, no `.env` da pasta `entrada`. Serve qualquer nome apontado para o servidor, como um do DuckDNS. `nip.io` e `sslip.io` são recusados, porque quem os mantém pede para não usar em produção.

O `cloud-init.yaml` sai: `preparar-servidor.sh` serve também para um servidor novo.

`docs/operations.md` ganha "Proteger o acesso" (senha para `thomas`, fim do `sudo` sem senha, saída do grupo `docker`, fim da entrada como root) e "Trocar o Ubuntu" (22.04 para 24.04, antes da primeira publicação). Cada passo tem a conferência e a volta. O agente só entra no servidor quando a pessoa pede, a cada vez, e nunca lê o `.env`.

**Design:** N/A — sem interface

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Servidor limpo | Ubuntu 24.04, resposta `PREPARAR` | os seis passos feitos | IT-01 |
| Servidor em uso | outro app no ar em `127.0.0.1` | o app não reinicia e continua respondendo | IT-01 |
| Rodar de novo, ou responder outra coisa | segunda vez; `sim` | nada muda | IT-01 |
| Docker antigo | versão 26 | para no passo 1, sem mudar nada | IT-01 |
| Cada linha de `conferir` | certo e errado | nível e texto certos | UT-01 |
| Dois sites na entrada | Juker e um app de exemplo | cada nome abre o seu; rotas internas do Juker dão 404 | IT-02 |
| Endereço do cliente | dois celulares pela entrada | cada um tem o próprio limite de tentativas, e o registro guarda o endereço de cada um | IT-02 |
| Pacote com menos poderes | noite ensaiada no pacote | tudo funciona com os limites ligados | IT-03 |
| Nome recusado | `juker.203.0.113.10.nip.io` | para e diz por quê | UT-02 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | um app tenta falar com o banco do Juker pela rede da entrada | sem caminho; o Juker alcança o próprio banco | ADR-0028 | IT-02 |
| AB-02 | acesso | quem chama pela entrada manda `X-Forwarded-For` falso para fugir do limite | vale o endereço da conexão | ADR-0022 | IT-02 |
| AB-03 | acesso | o processo do Juker tenta gravar fora de `/tmp` ou ganhar poderes | recusado pelo contêiner | ADR-0028 | IT-03 |

### 6.3 Propriedades
Nenhuma — são arquivos de configuração e scripts, com poucos casos, todos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — os testes de pacote das SPEC-0035 e SPEC-0006 já prendem o `compose.yaml` e o `Caddyfile`. O `ComposeFileTests` passa a conferir os limites novos, e o `CloudInitTests` sai junto com o arquivo.

### 7.2 Testes Unitários
- **UT-01** — Dadas saídas gravadas de `sshd -T`, `ufw`, `docker`, `getent` e `df`, certas e erradas, quando `conferir-servidor.sh` as lê, então cada linha da tabela sai no nível certo, e o código de saída é o do pior nível.
- **UT-02** — Dados nomes válidos, `nip.io`, `sslip.io`, um número de IP e um vazio, quando a entrada é configurada, então só os válidos passam.
- **UT-03** — Dados os scripts novos, quando lidos, então são executáveis, passam em `bash -n` e não contêm `userdel`, `volume rm`, `prune`, `down -v` nem `rm -rf`.

### 7.3 Testes de Integração
- **IT-01** — Dados um contêiner Ubuntu 24.04 limpo e outro com um app de exemplo no ar, quando `preparar-servidor.sh` recebe `sim`, depois `PREPARAR` e roda de novo, então a primeira vez não muda nada, a segunda faz os seis passos e a terceira não muda nada; o app de exemplo não reinicia. Com Docker 26 falso, para no passo 1.
- **IT-02** — Dados o pacote e um app de exemplo atrás da entrada, quando os dois nomes são pedidos, então cada um responde o seu; `/health/ready` e `/_test/ping` dão 404; dois clientes têm limites separados, mesmo com `X-Forwarded-For` falso; o registro de acesso tem o endereço de cada um; e o app de exemplo não alcança o Postgres do Juker.
- **IT-03** — Dado o pacote no ar com os limites, quando a jornada curta da noite roda, então passa; gravar na raiz do contêiner falha; e `docker inspect` mostra teto de memória e nenhum poder extra.

### 7.4 Testes de Contrato
- N/A — as SPEC-0060 e SPEC-0061 dependem desta já implementada, e os testes de integração delas usam estes scripts.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda; a noite no pacote é coberta pelo IT-03.

### 7.6 Outros
- `bash tools/ci/ci-tools.sh shellcheck` nos scripts novos, sem aviso.
- **No servidor de verdade (G6):** `conferir-servidor.sh` sem nenhum grave; os outros apps respondendo antes e depois; da máquina de Thomas, só as portas do SSH, 80 e 443 respondem; `sudo reboot` e tudo volta sozinho.

**Dublês e dados de teste:** contêiner Ubuntu com systemd simulado por comandos falsos no `PATH`, como o `ssh` falso da SPEC-0006; app de exemplo de uma página.

**Ambiente de execução:** local com Docker e CI (job `integration`). Nenhum teste toca o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** nesta ordem, com a pessoa: cópia do que for valioso, limpeza, troca do Ubuntu, `preparar-servidor.sh`, "Proteger o acesso" e `conferir-servidor.sh`.
- **Dados/schema:** N/A — nenhum dado do Juker existe lá ainda.
- **Compatibilidade:** nesta máquina o pacote continua igual, com o próprio Caddy.
- **Observabilidade:** `conferir-servidor.sh` todo mês; o vigia da SPEC-0061.
- **Rollback:** `docker compose down` na pasta `entrada` tira o Caddy comum; cada passo de acesso diz como voltar. Quem decide é a pessoa.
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
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0059`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
