---
id: SPEC-0059
title: Servidor dividido, protegido e com uma entrada só
tier: full
type: foundation
user_facing: false
security: [acesso]
status: implemented
created: 2027-01-01
parent: SPEC-0042
depends_on: []
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: ["deploy/**", "docs/operations.md", "docs/piloto.md", "docs/ci.md", "tests/Juker.CiTests/Server/**", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0025, ADR-0028]
external: []
size: M
approved_by: thomas
approved_at: 2027-01-01
approved_via: chat
approved_contract: sha256:8a9175027fa20504b2cd74d0229c4f44b4da3fa61aa124e36c31f13c766a3dd0;emendas=0
---

# SPEC-0059 — Servidor dividido, protegido e com uma entrada só

## 1. Visão Geral
O servidor que Thomas já paga passa a receber vários apps. Um Caddy só atende a internet, e cada app tem a própria pasta e a própria rede. Um comando prepara o servidor, e outro só confere e diz o que está fora das regras.

## 2. Motivação & Escopo
**Motivação:** o `cloud-init.yaml` da SPEC-0006 só serve para servidor novo. Um servidor que já existe precisa chegar às mesmas regras sem derrubar o que está nele, e alguém precisa conferir se elas continuam valendo.

**Objetivos (dentro do escopo):**
- `deploy/servidor/preparar-servidor.sh`, para servidor novo ou já em uso, e para cada app que entrar.
- `deploy/servidor/conferir-servidor.sh`, que só lê.
- `deploy/entrada/`, o Caddy comum, com um arquivo por site e o registro de acesso de 6 meses de cada um.
- Juker e Postgres com menos poderes e com teto de memória.
- Em `docs/operations.md`, um passo por vez: proteger o acesso, trocar o Ubuntu, a revisão do mês e ligar o domínio.

**Não-objetivos (fora do escopo):**
- Publicar uma versão (SPEC-0060); copiar (SPEC-0061); painel e avisos (SPEC-0062).
- Apagar arquivo, conta, volume ou app que já está no servidor: isso é feito com a pessoa, item por item.
- Publicar os outros apps do servidor.
- Bloqueio automático por endereço: num bar, todos os celulares chegam com o mesmo.
- Comprar o domínio: quem compra é a pessoa, com o roteiro.

## 3. Dependências
- **Implementações necessárias:** N/A — o pacote das SPEC-0035 e SPEC-0006 já está na `main`.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar: um nome apontado para o servidor e o console do provedor à mão, para o caso de perder o acesso.

## 4. Decisão Arquitetural
**Contexto:** ADR-0028. Segue os scripts de `deploy/` (Bash, `comum.bash`, textos em português) e o desenho já aprovado para outro app de Thomas, para os dois usarem o mesmo padrão. O Caddy comum foi ensaiado nesta máquina em 01/01/2027, com 150 celulares e nenhum erro.

**Decisão:** `preparar-servidor.sh` só acrescenta, e atualiza o que ele mesmo pôs. O que tira acesso de alguém fica no roteiro, com uma segunda conexão aberta. Cada app divide com a entrada uma rede só dele, criada uma vez, e por isso um app não enxerga o outro.

**Justificativa:** um script que tira acessos sozinho pode trancar a pessoa do lado de fora.

**Desvio do padrão existente:** o Caddy do pacote deixa de atender a internet no servidor, e a pasta passa de `/opt/juker/deploy` para `/srv/apps/juker`. Aprovado pelo ADR-0028.

**Alternativas descartadas:** reinstalar o servidor (apaga tudo, pode ter taxa e não traz um Ubuntu mais novo); Ansible (mais uma ferramenta para um servidor só); o Caddy do Juker direto nas portas públicas (o segundo app não teria como entrar); uma rede só para todos os apps (um alcançaria o outro).

**ADRs:** ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** Juker e Postgres com até 512 MB cada um. No ensaio de 01/01/2027, com esse teto, 150 celulares não tiveram erro.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** nenhum script mostra ou abre um segredo; o que confere diz só que ele existe. Quem recebe o cliente é a entrada, então o registro de acesso de 6 meses passa para um volume dela, com os mesmos campos e o mesmo prazo. Nenhum outro registro dela diz quem era o cliente.
- **Disponibilidade e resiliência:** rodar de novo não mexe no que já está certo. Os outros apps não reiniciam; a entrada para por uns 2 segundos quando entra um app novo. Ela volta sozinha depois de um reinício, mesmo que a rede interna de um app tenha sido refeita.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** zero.

## 6. Artefato A — Contrato
**Interface:** dois scripts em `deploy/servidor/`, a pasta `deploy/entrada/` e o `compose.yaml` do pacote

```text
sudo ./preparar-servidor.sh [app]    app = juker se não disser; mostra a lista, com cada porta aberta hoje que vai fechar,
                                     e só faz depois de "PREPARAR"; outra resposta: "Nada foi mudado."
  1. Docker 27 ou mais e Compose v2: instala se não houver; se houver um mais antigo, para e diz
  2. conta `publicador`: sem senha, sem sudo geral e fora do grupo docker
  3. /srv/apps, /srv/apps/<app> e /srv/apps/entrada: do root, 750, e o grupo sudo entra para ler;
     na primeira vez, a do Juker recebe os arquivos de deploy/ do clone em que o script está;
     a de outro app nasce vazia, porque os arquivos vêm do repositório dele
  4. firewall: libera a porta do SSH que está em uso, 80 e 443 em TCP, e só depois liga
     (porta publicada pelo Docker passa por fora dele: quem acusa é o conferir-servidor.sh)
  5. correções de segurança automáticas, com reinício às 07:00; fuso America/Sao_Paulo;
     horário da cópia às 04:30, como root, que não faz nada enquanto o app não tiver servidor/copia-diaria.sh
  6. rede `entrada-<app>`, sem saída para a internet, e o Caddy comum nas portas 80 e 443, também em IPv6;
     porta ocupada por outro programa: para e diz qual
  rodar de novo: troca só o que mudou nos arquivos ao lado do script, e diz o quê
  saída: 0 = feito | 1 = recusado ou falhou, com o passo

sudo ./conferir-servidor.sh          só lê; uma linha por item: ok | aviso | grave, e o que fazer
  saída: 0 = tudo certo | 1 = há aviso | 2 = há grave

sudo ./preparar.sh servidor          em /srv/apps/juker: pergunta o nome do site e o contato, escreve o .env, põe o site na entrada
                                     e a recarrega; sem a palavra "servidor", continua como hoje

deploy/entrada/                compose.yaml e Caddyfile, o Caddy comum
/srv/apps/entrada/sites/       para cada app, um arquivo com o nome do site e uma cópia do miolo dele
deploy/site.caddy              o miolo do site do Juker; o Caddyfile do pacote e a entrada usam este mesmo arquivo
deploy/geral.caddy             as opções gerais, que tiram dos registros quem era o cliente; também usado pelos dois
deploy/compose.servidor.yaml   põe o Juker na rede `entrada-juker` e faz ele acreditar no endereço que vem dela;
                               só vale no servidor, pelo COMPOSE_FILE do .env
```

| `conferir-servidor.sh` olha | Nível |
|---|---|
| entrada por senha no SSH; root entrando por SSH | grave |
| alguém no grupo `docker`, ou `sudo` sem senha além da linha da SPEC-0060 | grave |
| contêiner privilegiado, ou com `docker.sock` além do filtro da SPEC-0062 | grave |
| firewall desligado; porta pública além da do SSH, 80 e 443 | grave |
| chave privada de SSH, ou login de ferramenta de desenvolvimento, guardados numa conta | grave |
| reinício pendente; correções automáticas ou cópia das 04:30 desligadas; versão nova do Docker esperando | aviso |
| Ubuntu a menos de 6 meses do fim do suporte padrão | aviso |
| menos de 10 GB de disco livre | aviso |

| Parte do pacote | Passa a ter |
|---|---|
| `juker` | `cap_drop: ALL`, `no-new-privileges`, raiz só de leitura com `/tmp` em memória, `mem_limit: 512m` |
| `postgres` | `no-new-privileges`, `mem_limit: 512m` |
| a entrada | a mesma imagem do Caddy do pacote, só o poder de abrir as portas 80 e 443, `no-new-privileges`, `mem_limit: 256m` |

O `.env` do servidor tem `JUKER_DOMAIN=localhost`, `JUKER_PUBLIC_URL` com o endereço de verdade, a sub-rede de `entrada-juker` e as portas do Caddy do pacote em `127.0.0.1`. O nome do site fica também em `entrada/sites/juker.caddy`. Serve qualquer nome apontado para o servidor, e trocar de nome é mudar essas duas linhas.

A entrada sobe mesmo sem nenhum site e só enxerga a própria pasta. O `preparar.sh servidor` e cada publicação copiam para lá o miolo do site; a pasta do app, com o `.env` e as cópias, nunca é montada nela. O registro de acesso fica em `/registros/<app>/acesso.log`, no volume dela, e é de lá que o roteiro lê.

O roteiro deixa de usar o `cloud-init.yaml`: `preparar-servidor.sh` serve também para um servidor novo. O arquivo sai na SPEC-0060, junto com o `publicar.sh` de hoje, que ainda o leva. Até a SPEC-0060 e a SPEC-0061 os trocarem, o `publicar.sh` e o `baixar-copia.sh` passam a usar a pasta nova, e o `publicar.sh` leva também os arquivos novos do Caddy.

`docs/operations.md` ganha, cada um com a conferência e a volta:
- **Proteger o acesso:** chave SSH com senha, aberta com `ssh-add -t 1h` só quando for para o agente entrar; senha para a conta de quem cuida do servidor, fim do `sudo` sem senha, saída do grupo `docker`, fim da entrada como root.
- **Trocar o Ubuntu:** de 22.04 para 24.04, antes da primeira publicação.
- **Todo mês, com o bar fechado:** atualizar o Docker, que a correção automática não alcança, e rodar `sudo /srv/apps/juker/servidor/preparar-servidor.sh`, que atualiza a entrada.
- **Domínio:** registrar no Registro.br com a proteção em duas etapas, apontar o nome e renovar.

Os comandos do roteiro e do `docs/piloto.md` passam a usar `/srv/apps/juker` e `sudo`, e a planilha da playlist vai para a pasta pessoal. O agente nunca lê o `.env`.

**Design:** N/A — sem interface

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Servidor limpo | Ubuntu 24.04, resposta `PREPARAR` | os seis passos feitos; a entrada sobe sem nenhum site | IT-01 |
| Servidor em uso | outro app no ar em `127.0.0.1`, e uma porta aberta | a lista mostra a porta que vai fechar; o app não reinicia e continua respondendo | IT-01 |
| Segundo app | `preparar-servidor.sh outro` | pasta vazia e rede novas; o primeiro não reinicia | IT-01 |
| Rodar de novo, ou responder outra coisa | nada mudou; entrada mais nova ao lado do script; `sim` | nada muda; só a entrada é trocada, e ele diz; nada muda | IT-01 |
| Docker antigo; porta 80 ocupada | versão 26; outro programa na porta | para no passo 1 ou no 6 e diz por quê | IT-01 |
| Cada linha de `conferir` | certo e errado | nível e texto certos | UT-01 |
| Site do Juker | `preparar.sh servidor` com nome e contato | `.env` certo, senha do banco sorteada e o site na entrada | IT-02 |
| Nome recusado | `203.0.113.10`, `https://meubar.com.br`, vazio | para e diz por quê | UT-02 |
| Dois sites na entrada | Juker e um app de exemplo | cada nome abre o seu; rotas internas do Juker dão 404 | IT-02 |
| Endereço do cliente | dois celulares pela entrada, em IPv4 e em IPv6 | cada um tem o próprio limite de tentativas | IT-02 |
| Registro de acesso | pedidos aos dois sites, com o Juker no ar e parado | cada app tem o seu, com hora, endereço e porta; nenhum endereço de cliente fora dele | IT-02 |
| Rede do Juker refeita | `docker compose down` e `up -d` na pasta do Juker | a entrada volta a achar o Juker sem ninguém mexer nela | IT-02 |
| Pacote com menos poderes | noite ensaiada no pacote | tudo funciona com os limites ligados | IT-03 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | um app tenta falar com o Juker, ou com o banco dele, por dentro do servidor | sem caminho; a entrada alcança o Juker, e o Juker alcança o próprio banco | ADR-0028 | IT-02 |
| AB-02 | acesso | quem chama pela entrada manda `X-Forwarded-For` falso para fugir do limite | vale o endereço da conexão | ADR-0022 | IT-02 |
| AB-03 | acesso | o processo do Juker tenta gravar fora de `/tmp` ou ganhar poderes | recusado pelo contêiner | ADR-0028 | IT-03 |
| AB-04 | acesso | quem invadir a entrada, que é quem fala com a internet, tenta ler o `.env` ou as cópias de um app | a pasta do app não está nela | ADR-0028 | IT-02 |

### 6.3 Propriedades
Nenhuma — são arquivos de configuração e scripts, com poucos casos, todos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — os testes de pacote das SPEC-0035 e SPEC-0006 já prendem o `compose.yaml`, o `Caddyfile` e o `preparar.sh`. O `ComposeFileTests` passa a conferir os limites novos e a imagem igual nos dois Caddies; `OperationsGuideTests`, `PackageFilesTests`, `PublishScriptTests`, `DownloadBackupTests` e `ServerPackageTests` acompanham a pasta, os comandos, os arquivos e o lugar do registro.

### 7.2 Testes Unitários
- **UT-01** — Dadas saídas gravadas de `sshd -T`, `ufw`, `docker`, `apt`, `getent` e `df`, e pastas de conta com e sem chave privada, quando `conferir-servidor.sh` as lê, então cada linha da tabela sai no nível certo, o código de saída é o do pior nível e nenhum conteúdo de segredo aparece.
- **UT-02** — Dados nomes válidos, um número de IP, um com `https://`, um com espaço e um vazio, quando a entrada é configurada, então só os válidos passam.
- **UT-03** — Dados os scripts novos, quando lidos, então são executáveis, passam em `bash -n` e não contêm `userdel`, `volume rm`, `prune`, `down -v` nem `rm -rf`.

### 7.3 Testes de Integração
- **IT-01** — Dados um contêiner Ubuntu 24.04 limpo e outro com um app de exemplo no ar e uma porta aberta, quando `preparar-servidor.sh` recebe `sim`, depois `PREPARAR`, roda de novo, roda com uma entrada mais nova e roda para um segundo app, então a primeira vez não muda nada, a segunda faz os seis passos, a terceira não muda nada, a quarta troca só a entrada e a quinta só acrescenta, com o horário da cópia do segundo app; a lista mostra a porta que vai fechar, e o app de exemplo não reinicia. Com Docker 26 falso, para no passo 1; com a porta 80 ocupada, no 6.
- **IT-02** — Dados o pacote preparado com `preparar.sh servidor` e um app de exemplo atrás da entrada, quando os dois nomes são pedidos, então cada um responde o seu; `/health/ready` e `/_test/ping` dão 404; dois clientes têm limites separados, em IPv4 e em IPv6, mesmo com `X-Forwarded-For` falso; o registro de acesso de cada app tem só os pedidos dele, com o endereço de cada cliente, e nenhum endereço aparece nos outros registros da entrada, nem com o Juker parado; o app de exemplo não alcança o Juker nem o Postgres dele; de dentro da entrada, não se acha o `.env` nem as cópias de nenhum app; e, com a rede do Juker refeita, o site volta sem mexer na entrada.
- **IT-03** — Dado o pacote no ar com os limites, quando a jornada curta da noite roda, então passa; gravar na raiz do contêiner falha; e `docker inspect` mostra teto de memória e nenhum poder extra.

### 7.4 Testes de Contrato
- N/A — as SPEC-0060, SPEC-0061 e SPEC-0062 dependem desta já implementada, e os testes de integração delas usam estes scripts.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda; a noite no pacote é coberta pelo IT-03.

### 7.6 Outros
- `bash tools/ci/ci-tools.sh shellcheck` nos scripts novos, sem aviso.
- **No servidor de verdade, com a pessoa (lista da SPEC-0006):** `conferir-servidor.sh` sem nenhum grave; o que já estava no ar responde antes e depois; da máquina de Thomas, só as portas do SSH, 80 e 443 respondem.

**Dublês e dados de teste:** contêiner Ubuntu com systemd simulado por comandos falsos no `PATH`, como o `ssh` falso da SPEC-0006; app de exemplo de uma página.

**Ambiente de execução:** local com Docker e CI (job `integration`). Nenhum teste toca o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** nesta ordem, com a pessoa: cópia do que for valioso, limpeza, troca do Ubuntu, `preparar-servidor.sh`, "Proteger o acesso" e `conferir-servidor.sh`.
- **Dados/schema:** N/A — nenhum dado do Juker existe lá ainda.
- **Compatibilidade:** nesta máquina o pacote continua igual, com o próprio Caddy.
- **Observabilidade:** `conferir-servidor.sh` todo mês; o painel e os avisos da SPEC-0062.
- **Rollback:** `docker compose down` na pasta `entrada` tira o Caddy comum; cada passo de acesso diz como voltar. Quem decide é a pessoa.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: pacote com limites e site dividido**
- [x] Red: IT-03 e o `ComposeFileTests`, com a tag `SPEC-0059:<ID>`, falhando pelo motivo certo
- [x] Green: `compose.yaml`, `compose.servidor.yaml`, `site.caddy`, `geral.caddy` e `preparar.sh servidor`
- [x] Refactor e validação (G2/G3)

**Fase 2: preparar e conferir o servidor**
- [x] Red: UT-01, UT-02, UT-03 e IT-01, com a tag `SPEC-0059:<ID>`, falhando pelo motivo certo
- [x] Green: `preparar-servidor.sh` e `conferir-servidor.sh`
- [x] Refactor e validação (G2/G3)

**Fase 3: entrada comum e roteiro**
- [x] Red: IT-02 e o `OperationsGuideTests`, com a tag `SPEC-0059:<ID>`, falhando pelo motivo certo
- [x] Green: `deploy/entrada/`, `docs/operations.md` e `docs/piloto.md`
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6: N/A, a conferência no servidor de verdade é da SPEC-0006, com a pessoa
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 4c4d7f7 | 2027-01-01 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: it_produto exit 0 (verde: duration: 4s 804ms); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 101ms); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit) — 6c53007 | 2027-01-01 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:06.63); suítes afetadas 5/14: it_produto exit 0 (duration: 4s 907ms); pacote exit 0 (duration: 7m 25s 617ms); arquitetura exit 0 (duration: 4s 230ms); ci exit 0 (duration: 46s 495ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 22 aviso(s)); lint exit 0 () — d83b601 | 2027-01-01 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 574ms) — d83b601 | 2027-01-01 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em d83b601, sem achado novo; ACH-01 a ACH-12, ACH-14 a ACH-16 e ACH-18 a ACH-24 fechados; ACH-13 e ACH-17 passam do contrato aprovado e vão como proposta — d83b601 | 2027-01-01 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:04.69); test exit 0 (duration: 12m 22s 401ms); test_integration exit 0 (duration: 11m 20s 309ms); test_e2e exit 0 (duration: 7m 42s 957ms); arch_test exit 0 (duration: 4s 033ms); security_scan exit 0 ([90m5:54PM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — d40665c | 2027-01-01 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2027-01-01 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2027-01-01 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — 1d795c2 (árvore suja) | 2027-01-01 |

### Histórico de reprovações
- G4 FAIL 2027-01-01 — revisor independente: CHANGES_REQUESTED em 3f5b823; 5 major e 13 minor, ACH-01 a ACH-18 — 2dacf64
- G4 FAIL 2027-01-01 — revisor independente: CHANGES_REQUESTED em 01a8313; 1 major e 4 minor, ACH-19 a ACH-23 — 4736027
- G4 FAIL 2027-01-01 — revisor independente: CHANGES_REQUESTED em 74ca50f; 1 major, ACH-24; ACH-19 a ACH-23 fechados — 4736027
- G4 RETOMADA 2027-01-01 — IMP-01 resolvido
- G4 PASS 2027-01-01 — depois de 3 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|
| IMP-01 | 2027-01-01 | G4 | falha | 3 reprovações seguidas no G4. Das três rodadas, as duas últimas acharam um problema sério criado pela correção da rodada anterior; falta o ACH-24 (regra do firewall que libera o SSH junto com outra porta). Falta a pessoa autorizar mais uma rodada. | três rodadas de teste, correção e revisão com os programas reais do Ubuntu 24.04; ACH-01 a ACH-12, ACH-14 a ACH-16 e ACH-18 a ACH-23 fechados, segundo o revisor | thomas | thomas autorizou mais uma rodada de correção e revisão em 01/01/2027, no chat: "Liberado, pode seguir no piloto automático do fermion". Diagnóstico: as duas últimas reprovações vieram da correção anterior; esta rodada mexe só na regra do SSH (ACH-24), e o revisor repete os casos de SSH e firewall. | 2027-01-01 |

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-01T17:21:44Z | review | major | bloqueio-de-acesso | preparar-servidor.sh: uma regra antiga que nega a porta do SSH fica antes da que libera, e quem cuida do servidor é trancado para fora quando o firewall liga | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-02 | 2027-01-01T17:21:44Z | review | major | firewall-aberto | preparar-servidor.sh: um firewall ligado, mas aberto por padrão, continua aberto, e o script diz que está pronto | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-03 | 2027-01-01T17:21:44Z | review | major | falso-ok | as correções automáticas podem não rodar e os dois scripts dizem ok: pacote removido com a configuração guardada, ou APT::Periodic::Enable em 0 | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-04 | 2027-01-01T17:21:44Z | review | major | isolamento-entre-apps | preparar-servidor.sh: o arquivo de site errado de um app derruba todos os sites quando entra um app novo, e a volta não recupera | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-05 | 2027-01-01T17:21:45Z | review | major | falso-ok | conferir-servidor.sh: uma chave privada de SSH com nome fora de id_* sai como ok | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-06 | 2027-01-01T17:21:45Z | review | minor | mensagem-sem-causa | com o Docker 27 e o Compose novo, o passo 6 para sem dizer o que fazer | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04, com o Docker 27.5.1 (manual) | 2027-06-30 |
| ACH-07 | 2027-01-01T17:21:45Z | review | minor | roteiro-incompleto | conferir-servidor.sh: o comando sugerido para fechar uma porta do firewall não funciona sem o protocolo | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-08 | 2027-01-01T17:21:45Z | review | minor | falso-alarme | conferir-servidor.sh: depois de um reinício, sem ninguém ter entrado por SSH, a linha do SSH sai grave | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-09 | 2027-01-01T17:21:45Z | review | minor | acesso-alargado | preparar-servidor.sh: um SSH liberado só para um endereço passa a valer para todos, e a lista não avisa | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-10 | 2027-01-01T17:21:46Z | review | minor | mensagem-sem-causa | um programa só em 127.0.0.1:80 passa na conferência do começo e o passo 6 falha sem dizer o nome dele | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-11 | 2027-01-01T17:21:46Z | review | minor | espera-ausente | o apt-get update falha na hora se outra atualização estiver rodando, o que é comum num servidor novo | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-12 | 2027-01-01T17:21:46Z | review | minor | efeito-escondido | instalar o ufw tira o iptables-persistent, e a lista não diz | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-13 | 2027-01-01T17:21:46Z | review | minor | falso-ok | conferir-servidor.sh: contêiner com o containerd, com todos os poderes e a lista de processos do servidor, ou com /etc montado sai como ok |  |  |  |
| ACH-14 | 2027-01-01T17:21:47Z | review | minor | falso-ok | conferir-servidor.sh: logins do git em .config, do Docker e de outro agente não são vistos | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-15 | 2027-01-01T17:21:48Z | review | minor | falso-ok | conferir-servidor.sh: regras do firewall em UDP, por faixa grande de endereços ou por porta de origem saem como ok | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-16 | 2027-01-01T17:21:49Z | review | minor | falso-ok | conferir-servidor.sh: blocos Match por endereço do SSH não são vistos | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-17 | 2027-01-01T17:21:49Z | review | minor | spec-lacuna | o grupo lxd, que costuma dar os poderes do root, não é conferido nem citado no roteiro; não reproduzido |  |  |  |
| ACH-18 | 2027-01-01T17:21:49Z | review | minor | bloqueio-de-acesso | com o ufw sem IPv6, quem está ligado só por IPv6 seria cortado; não reproduzido | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 74fc03a, verde em 3731dd7; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-19 | 2027-01-01T18:49:08Z | review | major | falso-ok | conferir-servidor.sh: um bloco Match que fecha a senha ou o root só para uma conta ou um endereço esconde que o SSH aceita de todos os outros, e a linha sai ok; veio da correção do ACH-16 | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 1a6d9df, verde em 74ca50f; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-20 | 2027-01-01T18:49:08Z | review | minor | leitura-como-root | conferir-servidor.sh: com a pasta .ssh ou .docker de uma conta sendo um link, o root abre arquivos escolhidos por ela, até dispositivos | teste:tests/Juker.CiTests/Server/CheckServerScriptTests.cs | vermelho em 1a6d9df, verde em 74ca50f; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-21 | 2027-01-01T18:49:08Z | review | minor | acesso-alargado | preparar-servidor.sh: uma regra que limita as tentativas de SSH vira liberação simples, sem aviso | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 1a6d9df, verde em 74ca50f; fechado pelo revisor com os programas reais do Ubuntu 24.04 (manual) | 2027-06-30 |
| ACH-22 | 2027-01-01T18:49:08Z | review | minor | roteiro-incompleto | docs/operations.md: o erro de um arquivo de site mostra /etc/caddy, um caminho que não existe no servidor |  |  |  |
| ACH-23 | 2027-01-01T18:49:08Z | review | minor | mensagem-errada | preparar-servidor.sh: o motivo dado para recusar o ufw sem IPv6 está errado; recusar está certo |  |  |  |
| ACH-24 | 2027-01-01T18:49:09Z | review | major | bloqueio-de-acesso | preparar-servidor.sh: uma regra que libera o SSH junto com outra porta conta como a do SSH, e o comando que o conferir sugere para fechar a outra porta fecha também o SSH; veio da correção do ACH-21 | teste:tests/Juker.IntegrationTests/Package/PrepareUsedServerTests.cs | vermelho em 1e67e1a e dd3a17a, verde em d83b601; o revisor seguiu cada conselho dos scripts em mais de 100 combinações e o SSH continuou aberto (manual) | 2027-06-30 |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
Três coisas para o servidor do bar. O `preparar-servidor.sh` deixa um Ubuntu 24.04 pronto: Docker, firewall, correções automáticas, a conta `publicador` e a entrada comum dos sites. O `conferir-servidor.sh` diz, sem mudar nada, o que está certo, o que pede aviso e o que é grave. E a entrada, um Caddy só, recebe todos os sites e deixa cada app na própria rede. O Juker passa a caber num servidor dividido, com 512 MB para ele e 512 MB para o banco. O `docs/operations.md` tem o passo a passo.

### Como foi feito
Testes em `dc31b09`, `6c53007`, `74fc03a`, `01a8313`, `1a6d9df`, `1e67e1a` e `dd3a17a`; código em `28f6faf`, `812bfc7`, `3f5b823`, `3731dd7`, `74ca50f` e `d83b601`.

- O script mostra o que vai mudar e só começa depois que a pessoa escreve PREPARAR. Rodar de novo não mexe no que já está certo.
- Regra antiga do firewall que fecharia o SSH, outro firewall no lugar do `ufw` ou firewall sem IPv6: ele para antes de mudar algo e mostra a saída.
- A configuração nova da entrada é validada num contêiner à parte antes de tocar na que está no ar: um site com erro não derruba os outros.
- O `conferir-servidor.sh` nunca mostra o conteúdo de um segredo e não passa por links das pastas das contas.
- Os testes usam um Ubuntu falso em contêiner. Por isso a revisão rodou tudo também com o systemd, o ufw, o sshd e o Docker de verdade, em contêineres descartáveis.
- O G4 reprovou três vezes (ACH-01 a ACH-24). A pessoa autorizou a quarta rodada (IMP-01), que aprovou sem achado novo.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Cada linha da tabela sai no nível certo, o código de saída é o do pior nível e nenhum conteúdo de segredo aparece | PASS | `CheckServerScriptTests.cs`; CI 53193561539 do PR 71 |
| UT-02 | Só os válidos passam | PASS | `SiteNameTests.cs`; CI 53193561539 do PR 71 |
| UT-03 | São executáveis, passam em `bash -n` e não contêm `userdel`, `volume rm`, `prune`, `down -v` nem `rm -rf` | PASS | `ServerScriptsTests.cs`; CI 53193561539 do PR 71 |
| IT-01 | A primeira vez não muda nada, a segunda faz os seis passos, a terceira não muda nada, a quarta troca só a entrada e a quinta só acrescenta, com o horário da cópia do… | PASS | `PrepareServerTests.cs`, `PrepareUsedServerTests.cs`; CI 53193561539 do PR 71 |
| IT-02 | Cada um responde o seu; `/health/ready` e `/_test/ping` dão 404; dois clientes têm limites separados, em IPv4 e em IPv6, mesmo com `X-Forwarded-For` falso; o registro… | PASS | `OperationsGuideTests.cs`, `ComposeFileTests.cs`, `EntryTests.cs`; CI 53193561539 do PR 71 |
| IT-03 | Passa; gravar na raiz do contêiner falha; e `docker inspect` mostra teto de memória e nenhum poder extra | PASS | `ComposeFileTests.cs`, `RehearsalTests.cs`; CI 53193561539 do PR 71 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — Juker e Postgres com até 512 MB cada um (IT-03; no ensaio de 01/01/2027, com esse teto, 150 celulares não tiveram erro); a segunda execução não muda nada, nem reinicia a entrada (IT-01); nenhum script mostra segredo (UT-01); o endereço do cliente fica só no registro de acesso da entrada (IT-02); custo zero
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — `docs/operations.md`, `docs/piloto.md` e `docs/ci.md` nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova ainda. ACH-13 e ACH-17 passam do contrato aprovado e vão para a pessoa como proposta, depois da SPEC-0062: avisar de contêiner com poder demais e de conta no grupo `lxd`. Os scripts ainda não rodaram num servidor de verdade: isso está no IMP-04 da SPEC-0006. Até a SPEC-0060, o `publicar.sh` antigo não escreve na pasta nova do servidor, e o guia diz.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 71, com merge commit.

### Pendências
Nenhuma spec nova ainda. ACH-13 e ACH-17 passam do contrato aprovado e vão para a pessoa como proposta, depois da SPEC-0062: avisar de contêiner com poder demais e de conta no grupo `lxd`. Os scripts ainda não rodaram num servidor de verdade: isso está no IMP-04 da SPEC-0006. Até a SPEC-0060, o `publicar.sh` antigo não escreve na pasta nova do servidor, e o guia diz.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0059`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
