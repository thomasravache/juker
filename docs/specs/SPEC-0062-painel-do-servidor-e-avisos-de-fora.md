---
id: SPEC-0062
title: Painel do servidor e avisos de fora
tier: full
type: foundation
user_facing: false
security: [acesso, integracao]
status: approved
created: 2027-01-01
parent: SPEC-0042
depends_on: [SPEC-0059]
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: ["deploy/painel/**", "deploy/servidor/**", "docs/operations.md", "tests/Juker.CiTests/Server/**", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0010, ADR-0025, ADR-0028]
external: []
size: M
approved_by: thomas
approved_at: 2027-01-01
approved_via: chat
approved_contract: sha256:0bc899713caf801c55f5a1404c80edc5637d28b88667acd5e236c0fcdb8f15e8;emendas=0
---

# SPEC-0062 — Painel do servidor e avisos de fora

## 1. Visão Geral
Thomas abre um painel no próprio computador e vê a máquina, os apps que estão no ar, separados por app, e quanto cada um gasta. Quando o site cai, o certificado vai vencer ou a máquina aperta, o aviso chega sem ninguém olhar.

## 2. Motivação & Escopo
**Motivação:** hoje, para saber como está o servidor, é preciso entrar nele e rodar comandos. Com mais de um app, falta ver de quem é a memória. E quem avisa que o servidor caiu não pode morar nele.

**Objetivos (dentro do escopo):**
- Painel Beszel no servidor, com histórico, separado por app.
- Um comando no computador que abre o painel, sem porta nova na internet.
- Conferência do site a partir de São Paulo e de mais um lugar, com aviso no celular ou por e-mail.
- Uma linha no roteiro para cada aviso, com o que fazer.

**Não-objetivos (fora do escopo):**
- Juntar registros e rastros dos apps num lugar só: entra pelo gatilho do ADR-0028.
- Painel aberto na internet ou no celular: entra pelo gatilho do ADR-0028.
- Pilha própria de Grafana e Prometheus no servidor: gastaria mais memória que o Juker.
- Mudar os avisos que o Juker já manda (SPEC-0008).

## 3. Dependências
- **Implementações necessárias:** SPEC-0059 — pastas, firewall e `conferir-servidor.sh`, que já aceita o filtro desta spec.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar: conta grátis no Grafana Cloud, criada pela pessoa, e o site no ar (SPEC-0060).

## 4. Decisão Arquitetural
**Contexto:** ADR-0010 e ADR-0028. Segue o formato dos pacotes de `deploy/`: Compose escrito à mão, imagens fixadas pelo código, limites e um `.env`.

**Decisão:** três contêineres pequenos: a central do Beszel, o agente que mede e um filtro na frente do Docker. O filtro é o mesmo Caddy que já usamos, com uma regra que só deixa passar a lista de contêineres e o consumo de cada um. A central atende só em `127.0.0.1`, e a pessoa chega nela por túnel SSH.

**Justificativa:** no ensaio de 01/01/2027, com dois apps de exemplo, os três juntos usaram 35 MB. O filtro pronto que a documentação do Beszel indica deixou ler a configuração dos contêineres, com a senha do banco dentro; o nosso recusou.

**Desvio do padrão existente:** Nenhum

**Alternativas descartadas:** o agente direto no `docker.sock` (equivale a root); um filtro pronto (o indicado mostra as senhas, e outro seria mais um fornecedor para o que o Caddy já faz); túnel do Cloudflare ou VPN para abrir o painel (mais uma conta para algo que o SSH já faz); avisar tudo pelo Beszel (ele cai junto com o servidor).

**ADRs:** ADR-0010, ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** até 100 MB de memória para os três, com teto em cada um. A tela se atualiza em até 1 minuto.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** o painel tem só números e nomes de contêiner. O Grafana Cloud abre as mesmas páginas públicas que qualquer cliente abre.
- **Disponibilidade e resiliência:** o painel parado não afeta nenhum app. Os três voltam sozinhos depois de um reinício. O histórico pode se perder: não entra nas cópias.
- **Acessibilidade (UI):** N/A — a tela é do Beszel; nenhuma tela do Juker muda.
- **Custo:** zero. Conferir um site de dois lugares a cada 5 minutos dá 17.280 conferências por mês, e o plano grátis do Grafana Cloud tem 100 mil (página lida em 2027-01-01): cabem 5 apps.

## 6. Artefato A — Contrato
**Interface:** a pasta `deploy/painel/` e dois scripts

```text
/srv/apps/painel            compose.yaml, Caddyfile (o filtro) e .env
  central                   Beszel, só em 127.0.0.1:8090 do servidor; sai para a internet só para mandar avisos
  agente                    Beszel Agent; sem porta e sem internet; fala com a central e com o filtro
  filtro                    o único com docker.sock; deixa passar GET /containers/json e GET /containers/<código>/stats; o resto é 403

no servidor
  sudo ./ligar-painel.sh                                  pergunta o e-mail e a senha do painel, liga os três e espera a máquina aparecer
                                                          de novo: troca só o que mudou no pacote; máquina, histórico e senha ficam
  saída: 0 = ligado | 1 = falhou, com o passo

nesta máquina
  ./servidor/abrir-painel.sh <servidor> [porta]           abre o túnel em 127.0.0.1:8090 daqui e mostra o endereço; Ctrl+C fecha
                                                          servidor: conta@endereço, ou o apelido que está no ~/.ssh/config
```

| A pergunta | Onde olhar |
|---|---|
| Como está a máquina? | a página do servidor: processador, memória, disco e histórico |
| Que apps estão no ar? | "Containers", coluna "Stack": um nome por app |
| Quem gasta mais memória? | "Containers", em ordem de "Memory" |
| Quando começou? | o gráfico "Docker Memory Usage", com o filtro por app |

| Aviso | Quem avisa | Quando |
|---|---|---|
| site fora do ar | Grafana Cloud | 3 falhas em 15 minutos, somando os dois lugares, que conferem a página do bar a cada 5 |
| certificado vencendo | Grafana Cloud | faltam menos de 10 dias |
| memória | Beszel | acima de 85% por 10 minutos |
| disco | Beszel | acima de 80% |
| processador | Beszel | acima de 90% por 15 minutos |

- A página conferida é `/b/<bar>`, com resposta 200: ela prova a entrada, o Juker e o banco de uma vez.
- Servidor desligado aparece como "site fora do ar": quem avisa está fora.
- Cada app precisa de um `name:` próprio no Compose, que é o que aparece na coluna "Stack".
- A senha do painel não fica em arquivo nenhum do servidor depois de ligado. O endereço do canal de avisos é digitado na tela do Beszel.
- As imagens são fixadas pelo código. A revisão do mês em `docs/operations.md` passa a rodar também `sudo /srv/apps/juker/servidor/ligar-painel.sh`, que traz as da última versão assinada.

`docs/operations.md` ganha "Ligar o painel", "Abrir o painel", "Esqueci a senha do painel" e "O que cada aviso quer dizer", e "Verificação de fora" passa a ensinar o Grafana Cloud.

**Design:** N/A — a tela é do Beszel.

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Ligar | servidor sem painel | a máquina aparece com os contêineres separados por app | IT-01 |
| Ligar de novo | pacote igual; pacote mais novo | nada muda; só o que mudou é trocado, e máquina, histórico e senha ficam | IT-02 |
| Não dá para ligar | e-mail torto; senha com menos de 12 letras; porta 8090 do servidor ocupada | diz e para; nada fica no ar | IT-02 |
| Entrar | senha certa; errada | entra; recusa | IT-02 |
| App novo | contêiner sobe | aparece em até 2 minutos | IT-01 |
| Filtro | cada pedido da lista e cada um de fora | 200; 403 | IT-01 |
| Abrir o painel | `conta@endereço` ou apelido; destino estranho; porta 8090 daqui ocupada | abre; recusa; diz e para | UT-02 |
| Regras do pacote | o `compose.yaml` | portas, limites, poderes e imagens fixadas certos | UT-01 |
| Avisos | cada linha da tabela | tem uma linha no roteiro com o que fazer | UT-03 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | o agente, ou quem o invadir, tenta ler a configuração de um contêiner, com as senhas, os registros ou os arquivos dele, ou criar e parar contêineres | 403 em todos, também com `..` no caminho; lista e consumo passam | ADR-0028 | IT-01 |
| AB-02 | acesso | alguém da internet, ou da mesma rede Wi-Fi da pessoa, tenta abrir o painel | o servidor e o computador só atendem em `127.0.0.1`, e o painel pede senha | ADR-0028 | IT-02, UT-02 |
| AB-03 | acesso | achar a senha do painel num arquivo, na configuração do contêiner ou na lista de processos | não está em nenhum | ADR-0016 | IT-02 |
| AB-04 | integracao | uma versão trocada da imagem do painel entra sozinha | a imagem é fixada pelo código e nunca se atualiza sem mudança no repositório | ADR-0017 | UT-01 |

### 6.3 Propriedades
Nenhuma — o filtro deixa passar dois pedidos, e as recusas estão escritas no IT-01.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — pacote novo; nada que existe muda de comportamento.

### 7.2 Testes Unitários
- **UT-01** — Dado o `compose.yaml` do painel, quando lido, então só o filtro tem `docker.sock`, e só de leitura; a única porta é `127.0.0.1:8090`; os três têm teto de memória, `cap_drop: ALL` e `no-new-privileges`; o agente não tem saída para a internet; e toda imagem tem o código `sha256`.
- **UT-02** — Dado um `ssh` falso, quando `abrir-painel.sh` recebe endereço, apelido e destinos e portas estranhos, e a 8090 daqui livre e ocupada, então o túnel só escuta em `127.0.0.1`, e os estranhos são recusados sem chamar o `ssh`.
- **UT-03** — Dados os avisos da tabela, quando comparados com `docs/operations.md`, então cada um tem uma linha com o que fazer.

### 7.3 Testes de Integração
- **IT-01** — Dados o painel no ar e dois apps de exemplo, um deles com uma senha na configuração, quando a central recebe as medidas, então aparecem a máquina e os contêineres dos dois, cada um com o nome do app, e um que sobe depois também; pelo filtro, lista e consumo dão 200; configuração, registros, arquivos, criar, parar, imagens e caminho com `..` dão 403; e a senha de exemplo não aparece em nenhuma resposta.
- **IT-02** — Dado um servidor sem painel, quando `ligar-painel.sh` recebe o e-mail e a senha, então a entrada com a senha certa funciona e com a errada não; a porta só atende em `127.0.0.1`; a senha não está em arquivo, em `docker inspect` nem na lista de processos; rodar de novo, com o pacote igual e com um mais novo, mantém a máquina, o histórico e a senha; e com e-mail torto, senha curta ou porta ocupada, nada fica no ar.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela do Juker muda.

### 7.6 Outros
- `shellcheck` sem aviso nos scripts.
- **No servidor de verdade, com a pessoa (lista da SPEC-0006):** o painel aberto no computador de Thomas, com o Juker na coluna "Stack"; da internet, a porta 8090 não responde; `docker compose stop juker` por 20 minutos, com o bar fechado, gera o aviso da queda e o da volta; um aviso de teste do Beszel chega.

**Dublês e dados de teste:** dois apps de exemplo de uma página; nenhum serviço de fora. O Grafana Cloud é configurado pela pessoa e provado na lista da SPEC-0006.

**Ambiente de execução:** local com Docker e CI. Nenhum teste toca o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** depois da primeira publicação, com a pessoa: `ligar-painel.sh`, abrir o painel, ligar os avisos e criar a conferência no Grafana Cloud.
- **Dados/schema:** N/A — não muda o banco.
- **Compatibilidade:** N/A
- **Observabilidade:** é esta spec.
- **Rollback:** `docker compose down` em `/srv/apps/painel`. Nenhum app depende dele.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: painel e filtro**
- [ ] Red: UT-01 e IT-01, com a tag `SPEC-0062:<ID>`, falhando pelo motivo certo
- [ ] Green: `deploy/painel/`
- [ ] Refactor e validação (G2/G3)

**Fase 2: ligar e abrir**
- [ ] Red: UT-02 e IT-02, com a tag `SPEC-0062:<ID>`, falhando pelo motivo certo
- [ ] Green: `ligar-painel.sh` e `abrir-painel.sh`
- [ ] Refactor e validação (G2/G3)

**Fase 3: roteiro dos avisos**
- [ ] Red: UT-03, com a tag `SPEC-0062:<ID>`, falhando pelo motivo certo
- [ ] Green: `docs/operations.md`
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
| G0 Spec | PASS | validate: 0 erro(s) — 75270df | 2027-01-01 |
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
- [ ] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
<!-- ambiente(s), versão/tag, data, estratégia, estado da feature flag, execução do pipeline -->

### Pendências
<!-- specs criadas para o que ficou de fora, ou "Nenhuma" -->

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0062`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
