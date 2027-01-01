# Índice de Specs

> Gerado por `spec_graph.py index` em 2027-01-01 — não edite manualmente.

## Saúde

- Validação (G0): **0 erro(s), 22 aviso(s)** — rode `spec_graph.py validate`
- Specs: approved 1, in-progress 2, implemented 46, deprecated 4
- Impedimentos: **2 aberto(s)**, 12 resolvido(s)

## Impedimentos Abertos

| Spec | ID | Tipo | Fase/Gate | Responsável | Aberto em | Idade | Descrição |
|---|---|---|---|---|---|---|---|
| SPEC-0006 | IMP-03 | externo | G6 | thomas | 2026-12-29 | 3d | Falta o servidor de verdade: conta no provedor, VPS, domínio e a decisão da SPEC-0043. A pessoa segue o docs/operations.md, guiada pelo agente na conversa. |
| SPEC-0043 | IMP-01 | externo | G2 | thomas | 2026-12-28 | 4d | Falta o teste de uma hora na TV do bar, que só a pessoa pode fazer pelo tools/teste-tv/LEIA-ME.md, e as respostas em docs/piloto/teste-da-tv.md. O IT-01 fica vermelho até lá. |

## Cobertura de Pilares

Perfil: **padrao**

| Pilar | Situação | Detalhe |
|---|---|---|
| Arquitetura e fronteiras | coberto | ADR-0001, ADR-0006, ADR-0023 |
| Estratégia de testes | coberto | ADR-0011, ADR-0012, ADR-0013 |
| Qualidade de código | coberto | ADR-0014, ADR-0026 |
| Entrega contínua e ambientes | coberto | ADR-0025 |
| Fluxo de mudança | coberto | ADR-0015, ADR-0026 |
| Segredos e dados sensíveis | coberto | ADR-0016 |
| Identidade e acesso | coberto | ADR-0022 |
| Dependências e ciclo de vida da stack | coberto | ADR-0017 |
| Observabilidade | coberto | ADR-0010 |
| Resiliência e recuperação | coberto | ADR-0018, ADR-0025 |
| Dados e migrações | coberto | ADR-0004 |
| Custo | coberto | ADR-0019 |

## Plano de Execução

**Em andamento:** —  
**Paradas por impedimento:** SPEC-0006, SPEC-0043  
**Próximo lote:** —

| Onda | Spec | Título | Tier/Tam. | Status | Prontidão | Observação |
|---|---|---|---|---|---|---|
| 1 | SPEC-0006 | Servidor, domínio e segredos | full/M | in-progress | 🚧 parada por impedimento: IMP-03 (externo → thomas, 3d) |  |
| 1 | SPEC-0043 | Testar o YouTube na TV do bar | lite/S | in-progress | 🚧 parada por impedimento: IMP-01 (externo → thomas, 4d) |  |
| 2 | SPEC-0044 | Chave do YouTube e catálogo de verdade | lite/S | approved | ⛔ aguarda implementação de SPEC-0043 |  |

## Épicos

| Épico | Título | Status | Progresso |
|---|---|---|---|
| SPEC-0001 | Fundação do Juker | deprecated | 8/8 implementadas |
| SPEC-0010 | Primeira noite: o Juker num bar de verdade | implemented | 19/19 implementadas |
| SPEC-0037 | Logo depois da primeira noite | implemented | 10/10 implementadas |
| SPEC-0042 | Depende de você: YouTube, chave e servidor | approved | 0/3 implementadas |
| SPEC-0053 | Pedidos do teste em casa: busca ao digitar, karaokê e gêneros | implemented | 4/4 implementadas |

## Grafo de Dependências

Seta contínua: depende da implementação. Seta tracejada: consome contrato.

```mermaid
flowchart LR
  subgraph E0010["SPEC-0010 · Primeira noite: o Juker num bar de verdade"]
    S0036["SPEC-0036<br/>Ensaio geral"]:::implemented
  end
  subgraph E0037["SPEC-0037 · Logo depois da primeira noite"]
    S0008["SPEC-0008<br/>Saber antes do dono do bar"]:::implemented
  end
  subgraph E0042["SPEC-0042 · Depende de você: YouTube, chave e servidor"]
    S0006["SPEC-0006<br/>Servidor, domínio e segredos"]:::inprogress
    S0043["SPEC-0043<br/>Testar o YouTube na TV do bar"]:::inprogress
    S0044["SPEC-0044<br/>Chave do YouTube e catálogo de verdade"]:::approved
  end
  S0008 --> S0006
  S0036 --> S0006
  S0036 --> S0008
  S0036 --> S0044
  S0043 --> S0044
  classDef proposed fill:#fef3c7,stroke:#d97706,color:#111
  classDef approved fill:#dbeafe,stroke:#2563eb,color:#111
  classDef inprogress fill:#ede9fe,stroke:#7c3aed,color:#111
  classDef implemented fill:#dcfce7,stroke:#16a34a,color:#111
  classDef deprecated fill:#f3f4f6,stroke:#9ca3af,color:#6b7280
```

## Todas as Specs

| ID | Título | Tier | Tipo | Status | Criada | Épico | Depende de | Consome contrato |
|---|---|---|---|---|---|---|---|---|
| [SPEC-0001](SPEC-0001-fundacao-do-juker.md) | Fundação do Juker | epic | foundation | deprecated | 2026-09-30 | — | — | — |
| [SPEC-0002](SPEC-0002-repositorio-solucao-e-tooling.md) | Repositório, solução e tooling | full | foundation | implemented | 2026-09-30 | SPEC-0001 | — | — |
| [SPEC-0003](SPEC-0003-harness-de-testes-e-suite-de-arquitetura.md) | Harness de testes de integração e suíte de arquitetura | full | foundation | implemented | 2026-09-30 | SPEC-0001 | SPEC-0002 | — |
| [SPEC-0004](SPEC-0004-building-blocks-dos-modulos.md) | Building blocks dos módulos | full | foundation | implemented | 2026-09-30 | SPEC-0001 | SPEC-0002 | SPEC-0003@2 |
| [SPEC-0005](SPEC-0005-pipeline-de-ci.md) | Pipeline de CI | full | foundation | implemented | 2026-09-30 | SPEC-0001 | SPEC-0002, SPEC-0027, SPEC-0025 | SPEC-0003@2, SPEC-0025@3 |
| [SPEC-0006](SPEC-0006-ambientes-iac-segredos-migrations-e-backup.md) | Servidor, domínio e segredos | full | foundation | in-progress | 2026-09-30 | SPEC-0042 | SPEC-0008, SPEC-0036 | — |
| [SPEC-0007](SPEC-0007-walking-skeleton-pagina-do-bar-e-tv.md) | Base das telas | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0009 | — |
| [SPEC-0008](SPEC-0008-observabilidade-basica.md) | Saber antes do dono do bar | full | foundation | implemented | 2026-09-30 | SPEC-0037 | SPEC-0036 | — |
| [SPEC-0009](SPEC-0009-seguranca-basica-e-autorizacao.md) | Segurança básica e sessões | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0032, SPEC-0033 | — |
| [SPEC-0010](SPEC-0010-mvp-jukebox-colaborativa.md) | Primeira noite: o Juker num bar de verdade | epic | feature | implemented | 2026-09-30 | — | — | — |
| [SPEC-0011](SPEC-0011-bar-configuracoes-da-noite-e-termos.md) | Bar, regras da noite e equipe | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0012](SPEC-0012-tempo-real-por-bar.md) | Tempo real por bar | full | feature | deprecated | 2026-09-30 | SPEC-0010 | SPEC-0008, SPEC-0009 | — |
| [SPEC-0013](SPEC-0013-entrada-do-cliente-com-comanda-e-pin.md) | Entrada com comanda e código da TV | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0014](SPEC-0014-busca-externa-youtube-com-controle-de-cota.md) | Buscar no YouTube | full | feature | implemented | 2026-09-30 | SPEC-0037 | SPEC-0016, SPEC-0023, SPEC-0024, SPEC-0036 | — |
| [SPEC-0015](SPEC-0015-catalogo-e-busca-local.md) | Catálogo: importar e buscar | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0011, SPEC-0032, SPEC-0034 | — |
| [SPEC-0016](SPEC-0016-manutencao-do-catalogo.md) | Montar o catálogo a partir do YouTube | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0015 | — |
| [SPEC-0017](SPEC-0017-modo-karaoke.md) | Modo karaokê | full | feature | implemented | 2026-09-30 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0018](SPEC-0018-fila-justa.md) | Fila justa e bloqueio de comanda | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0032, SPEC-0034 | — |
| [SPEC-0019](SPEC-0019-votos-e-auto-remocao.md) | Votos | full | feature | implemented | 2026-09-30 | SPEC-0037 | SPEC-0021, SPEC-0039 | — |
| [SPEC-0020](SPEC-0020-reproducao-e-controle-do-player.md) | Reprodução e TV conectada | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0021](SPEC-0021-tela-da-tv.md) | Tela da TV | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0007, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020, SPEC-0045 | — |
| [SPEC-0022](SPEC-0022-bloqueio-de-comanda-e-modo-ouvinte.md) | Bloqueio de comanda e modo ouvinte | full | feature | deprecated | 2026-09-30 | SPEC-0010 | SPEC-0013, SPEC-0018 | — |
| [SPEC-0023](SPEC-0023-painel-do-gerente.md) | Painel do gerente | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| [SPEC-0024](SPEC-0024-telas-da-fila-minhas-e-pedido.md) | Telas do cliente | full | feature | implemented | 2026-09-30 | SPEC-0010 | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| [SPEC-0025](SPEC-0025-harness-de-e2e-e-ambiente-de-teste-controlavel.md) | Harness de E2E e ambiente de teste controlável | full | foundation | implemented | 2026-09-30 | SPEC-0001 | SPEC-0003 | — |
| [SPEC-0026](SPEC-0026-pendencias-do-review-da-spec-0002.md) | Pendências do review da SPEC-0002 | lite | fix | implemented | 2026-09-30 | SPEC-0001 | SPEC-0002 | — |
| [SPEC-0027](SPEC-0027-pendencias-do-review-da-spec-0003.md) | Pendências do review da SPEC-0003 | lite | refactor | implemented | 2026-10-01 | SPEC-0001 | SPEC-0003 | — |
| [SPEC-0028](SPEC-0028-pendencias-do-review-da-spec-0026.md) | Pendências do review da SPEC-0026 | lite | fix | implemented | 2026-10-01 | SPEC-0001 | SPEC-0026 | — |
| [SPEC-0029](SPEC-0029-pendencias-do-review-da-spec-0025.md) | Pendências do review da SPEC-0025 | lite | fix | deprecated | 2026-10-13 | SPEC-0001 | SPEC-0025 | — |
| [SPEC-0030](SPEC-0030-reforco-dos-testes-do-juker-infrastructure-mutation-score.md) | Reforço dos testes do Juker.Infrastructure (mutation score) | lite | refactor | deprecated | 2026-10-15 | SPEC-0001 | SPEC-0004, SPEC-0005 | — |
| [SPEC-0031](SPEC-0031-testes-prontos-para-o-piloto-automatico.md) | Testes prontos para o piloto automático | full | foundation | implemented | 2026-12-24 | SPEC-0010 | — | — |
| [SPEC-0032](SPEC-0032-contratos-entre-os-modulos.md) | Contratos entre os módulos | full | foundation | implemented | 2026-12-24 | SPEC-0010 | SPEC-0031 | — |
| [SPEC-0033](SPEC-0033-kit-e-host-sem-armadilhas.md) | Kit e host sem armadilhas | full | foundation | implemented | 2026-12-24 | SPEC-0010 | SPEC-0031 | — |
| [SPEC-0034](SPEC-0034-comandos-banco-atualizado-e-tarefas-diarias.md) | Comandos, banco atualizado e tarefas diárias | full | foundation | implemented | 2026-12-24 | SPEC-0010 | SPEC-0032, SPEC-0033 | — |
| [SPEC-0035](SPEC-0035-pacote-de-execucao.md) | Pacote de execução | full | foundation | implemented | 2026-12-24 | SPEC-0010 | SPEC-0007, SPEC-0034 | — |
| [SPEC-0036](SPEC-0036-ensaio-geral.md) | Ensaio geral | full | feature | implemented | 2026-12-24 | SPEC-0010 | SPEC-0016, SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0035 | — |
| [SPEC-0037](SPEC-0037-logo-depois-da-primeira-noite.md) | Logo depois da primeira noite | epic | feature | implemented | 2026-12-24 | — | — | — |
| [SPEC-0038](SPEC-0038-conferir-as-musicas-do-youtube-todo-dia.md) | Conferir as músicas do YouTube todo dia | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0039](SPEC-0039-resumo-da-noite-e-pedido-para-apagar-dados.md) | Resumo da noite e pedido para apagar dados | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0038 | — |
| [SPEC-0040](SPEC-0040-ajustes-no-painel.md) | Ajustes no painel | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0019 | — |
| [SPEC-0041](SPEC-0041-minhas-musicas-e-pedir-de-novo.md) | Minhas músicas e pedir de novo | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0024, SPEC-0036 | — |
| [SPEC-0042](SPEC-0042-depende-de-voce-youtube-chave-e-servidor.md) | Depende de você: YouTube, chave e servidor | epic | feature | approved | 2026-12-24 | — | — | — |
| [SPEC-0043](SPEC-0043-testar-o-youtube-na-tv-do-bar.md) | Testar o YouTube na TV do bar | lite | feature | in-progress | 2026-12-24 | SPEC-0042 | — | — |
| [SPEC-0044](SPEC-0044-chave-do-youtube-e-catalogo-de-verdade.md) | Chave do YouTube e catálogo de verdade | lite | feature | approved | 2026-12-24 | SPEC-0042 | SPEC-0036, SPEC-0043 | — |
| [SPEC-0045](SPEC-0045-decisao-da-tv.md) | Decisão da TV | full | feature | implemented | 2026-12-24 | SPEC-0010 | SPEC-0007, SPEC-0020 | — |
| [SPEC-0046](SPEC-0046-colar-o-link-do-youtube.md) | Colar o link do YouTube | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0047](SPEC-0047-termos-de-uso-no-painel.md) | Termos de uso no painel | full | feature | implemented | 2026-12-24 | SPEC-0037 | SPEC-0040 | — |
| [SPEC-0048](SPEC-0048-trecho-ao-vivo-e-formularios.md) | Trecho ao vivo e formulários | full | feature | implemented | 2026-12-24 | SPEC-0010 | SPEC-0007 | — |
| [SPEC-0049](SPEC-0049-acertos-de-tela-depois-do-ensaio.md) | Acertos de tela depois do ensaio | lite | fix | implemented | 2026-12-28 | — | SPEC-0019, SPEC-0023, SPEC-0024, SPEC-0040, SPEC-0047 | — |
| [SPEC-0050](SPEC-0050-dois-salvando-os-ajustes-ao-mesmo-tempo.md) | Dois salvando os Ajustes ao mesmo tempo | lite | fix | implemented | 2026-12-28 | — | SPEC-0040 | — |
| [SPEC-0051](SPEC-0051-nenhum-segredo-no-texto-dos-registros.md) | Nenhum segredo no texto dos registros | lite | refactor | implemented | 2026-12-28 | — | SPEC-0040 | — |
| [SPEC-0052](SPEC-0052-sobras-pequenas-das-tres-correcoes.md) | Sobras pequenas das três correções | lite | fix | implemented | 2026-12-29 | — | SPEC-0049, SPEC-0051 | — |
| [SPEC-0053](SPEC-0053-pedidos-do-teste-em-casa-busca-ao-digitar-karaoke-e-generos.md) | Pedidos do teste em casa: busca ao digitar, karaokê e gêneros | epic | feature | implemented | 2026-12-30 | — | — | — |
| [SPEC-0054](SPEC-0054-busca-que-aparece-enquanto-digita.md) | Busca que aparece enquanto digita | full | feature | implemented | 2026-12-30 | SPEC-0053 | — | — |
| [SPEC-0055](SPEC-0055-karaoke-ligado-ou-desligado-pelo-bar.md) | Karaokê ligado ou desligado pelo bar | full | feature | implemented | 2026-12-30 | SPEC-0053 | SPEC-0054 | — |
| [SPEC-0056](SPEC-0056-genero-das-musicas-no-catalogo.md) | Gênero das músicas no catálogo | full | feature | implemented | 2026-12-30 | SPEC-0053 | — | — |
| [SPEC-0057](SPEC-0057-generos-que-o-bar-toca.md) | Gêneros que o bar toca | full | feature | implemented | 2026-12-30 | SPEC-0053 | SPEC-0055, SPEC-0056 | — |
| [SPEC-0058](SPEC-0058-conexoes-com-o-banco-dentro-do-limite.md) | Conexões com o banco dentro do limite | lite | fix | implemented | 2027-01-01 | — | SPEC-0035 | — |

## ADRs

| ID | Título | Status | Garantido por (G3) |
|---|---|---|---|
| [ADR-0001](../adr/ADR-0001-monolito-modular-com-vertical-slices.md) | Monólito modular com vertical slices por módulo, em um único host | accepted | tests/Juker.ArchitectureTests (ArchUnitNET) — regras ARQ-01..ARQ-05 |
| [ADR-0002](../adr/ADR-0002-backend-dotnet-10-minimal-apis.md) | Backend em .NET 10 LTS com minimal APIs e handlers próprios (sem MediatR) | accepted | tests/Juker.ArchitectureTests — regra ARQ-06 (sem referência a MediatR/MassTransit/FluentAssertions ≥ 8) e revisão G4 |
| [ADR-0003](../adr/ADR-0003-frontend-blazor-render-modes-tailwind.md) | Frontend em Blazor Web App com render mode por área, Tailwind v4 e tokens do Stitch | superseded | SPEC-0007:IT-03 (orçamento de payload do app do cliente) e ARQ-05; revisão G4 para tokens visuais |
| [ADR-0004](../adr/ADR-0004-dados-postgresql-ef-core.md) | PostgreSQL 18 com EF Core 10, schema e migrations por módulo, busca com pg_trgm | accepted | ARQ-03 (DbContext por módulo) e testes de integração com Testcontainers (SPEC-0003) |
| [ADR-0005](../adr/ADR-0005-tempo-real-signalr-instancia-unica.md) | Tempo real com SignalR, grupos por bar e instância única no MVP (sem Valkey) | superseded | SPEC-0012:CT-01 (contrato dos eventos do hub) e revisão G4 |
| [ADR-0006](../adr/ADR-0006-comunicacao-entre-modulos.md) | Comunicação entre módulos por interfaces síncronas nos Contracts e eventos de integração in-process com outbox | accepted | ARQ-01/ARQ-02 (ADR-0001) e IT do outbox em SPEC-0004 |
| [ADR-0007](../adr/ADR-0007-fonte-de-midia-youtube-como-provedor.md) | Fonte de mídia como provedor plugável; YouTube (IFrame Player + Data API v3) como primeiro provedor, com catálogo próprio | accepted | ARQ-07 (somente Catalog/Infrastructure e o player da TV conhecem YouTube) e SPEC-0014:IT-01 |
| [ADR-0008](../adr/ADR-0008-identidade-e-multi-tenancy.md) | Identidade — gerente com ASP.NET Core Identity (cookie), cliente com token de sessão por comanda; multi-tenancy por VenueId | superseded | SPEC-0009:IT-01..IT-04 (autorização por política) e SPEC-0009:IT-05 (isolamento entre bares) |
| [ADR-0009](../adr/ADR-0009-entrega-github-actions-hetzner-aspire-compose.md) | Entrega com GitHub Actions, imagens no GHCR e VPS Hetzner via Docker Compose gerado pelo Aspire | superseded | SPEC-0005:IT-04 e CT-01 (imagem no GHCR com tag sha), SPEC-0006:IT-01..IT-04 (deploy, rollback, backup e restauração) |
| [ADR-0010](../adr/ADR-0010-observabilidade-opentelemetry.md) | Observabilidade com OpenTelemetry (ServiceDefaults do Aspire) exportando OTLP para um backend gerenciado com plano gratuito | accepted | SPEC-0008:IT-01..IT-03 |
| [ADR-0011](../adr/ADR-0011-estrategia-e-ferramentas-de-teste.md) | Ferramentas de teste — xUnit v3, AwesomeAssertions, NSubstitute, bUnit, Testcontainers, Playwright .NET, ArchUnitNET e CsCheck | accepted | ARQ-06 (sem FluentAssertions ≥ 8) e SPEC-0003 (harness com exemplo de cada nível) |
| [ADR-0012](../adr/ADR-0012-estrategia-de-testes-de-integracao.md) | Estratégia de testes de integração — Postgres real, banco por classe a partir de modelo migrado, esquemas de auth reais e outbox determinístico | accepted | SPEC-0003:IT-04, SPEC-0003:IT-05, ARQ-08 (SPEC-0003:IT-02) e SPEC-0004:IT-05 |
| [ADR-0013](../adr/ADR-0013-estrategia-de-e2e-e-testes-de-interface.md) | Estratégia de E2E e testes de interface — Aspire.Hosting.Testing + Playwright (Chromium e WebKit), ambiente E2E controlável e bUnit para componentes | accepted | SPEC-0003:IT-03, SPEC-0003:IT-06, SPEC-0003:UT-01 e SPEC-0005:IT-05 |
| [ADR-0014](../adr/ADR-0014-qualidade-de-codigo.md) | Qualidade de código — analisadores do SDK + Meziantou, APIs proibidas no build, formatação, cobertura do diff e mutation testing nas regras críticas | accepted | SPEC-0002:IT-03 (build quebra com API proibida e regra do Meziantou), SPEC-0003:UT-02 (tokens do design) e SPEC-0005:IT-06 (cobertura do diff) |
| [ADR-0015](../adr/ADR-0015-fluxo-de-mudanca.md) | Fluxo de mudança — PR para a main com merge commit, checks obrigatórios e merge automático autorizado com CI verde | accepted | Proteção da branch main no GitHub (checks da SPEC-0005); `change_flow: pr` e `h2_policy: auto-on-green` no sdd-config; `spec_graph.py validate` e `pr-check` |
| [ADR-0016](../adr/ADR-0016-segredos-e-dados-sensiveis.md) | Segredos e dados sensíveis — GitHub Environments, .env 600 na VPS, gitleaks no CI e nenhum dado pessoal do cliente | accepted | SPEC-0005:IT-03 (gitleaks bloqueia segredo), SPEC-0006 (segredos por ambiente, .env 600, bucket privado com SSE) e SPEC-0009 (logs sem e-mail completo) |
| [ADR-0017](../adr/ADR-0017-dependencias-e-ciclo-de-vida-da-stack.md) | Dependências e ciclo de vida — varredura no CI, Dependabot semanal, versões centralizadas e calendário de fim de suporte | accepted | SPEC-0005 (job security com `dotnet list package --vulnerable`, `dependabot.yml`); gerenciamento central de pacotes (SPEC-0002); `verify` avisa manifesto alterado sem ADR |
| [ADR-0018](../adr/ADR-0018-resiliencia-e-recuperacao.md) | Resiliência e recuperação — backup diário com restauração testada, RPO 24 h, RTO 4 h e degradação das integrações externas | accepted | SPEC-0006:IT-03 (backup e restauração), SPEC-0014:IT-04 (timeout e retry do YouTube), SPEC-0004:IT-02 (outbox exatamente uma vez) |
| [ADR-0019](../adr/ADR-0019-custo.md) | Custo — piloto abaixo de €20/mês com duas VPS, Object Storage e planos gratuitos, revisão mensal da fatura | accepted | Estimativa neste ADR; alerta de gasto no console da Hetzner (SPEC-0006); revisão mensal registrada em docs/operations.md |
| [ADR-0020](../adr/ADR-0020-telas-em-paginas-razor-estaticas-desenhadas-no-servidor-com-javascript-pequeno.md) | Telas em páginas Razor estáticas desenhadas no servidor, com JavaScript pequeno | accepted | Regras de texto e de dependência da SPEC-0007 na suíte de arquitetura; testes do JavaScript na SPEC-0045 e na SPEC-0048; orçamento de peso na SPEC-0036 |
| [ADR-0021](../adr/ADR-0021-telas-ao-vivo-por-consulta-periodica.md) | Telas ao vivo por consulta periódica | accepted | Testes do trecho ao vivo da SPEC-0048, da batida da TV na SPEC-0020 e da TV sem servidor na SPEC-0045; revisão G4 |
| [ADR-0022](../adr/ADR-0022-sessoes-por-codigo-aleatorio-origem-das-requisicoes-e-separacao-entre-bares.md) | Sessões por código aleatório, origem das requisições e separação entre bares | accepted | SPEC-0009 (política em todas as rotas, origem e cookies) e SPEC-0033 (separação entre bares) |
| [ADR-0023](../adr/ADR-0023-chamadas-diretas-entre-modulos-e-outbox-por-opcao.md) | Chamadas diretas entre módulos e outbox por opção | accepted | ARQ-01/ARQ-02 e testes da SPEC-0033 para módulo com e sem outbox |
| [ADR-0024](../adr/ADR-0024-youtube-no-piloto-cota-catalogo-do-bar-e-regras-do-player.md) | YouTube no piloto: cota, catálogo do bar e regras do player | accepted | ARQ-07, regra de texto da SPEC-0007 e testes das SPEC-0014, SPEC-0016, SPEC-0020, SPEC-0045 e SPEC-0046 |
| [ADR-0025](../adr/ADR-0025-execucao-do-piloto-num-servidor-so-com-docker-compose-escrito-a-mao.md) | Execução do piloto num servidor só, com Docker Compose escrito à mão | accepted | Testes do pacote na SPEC-0035 e do ensaio na SPEC-0036 |
| [ADR-0026](../adr/ADR-0026-processo-enxuto-para-um-desenvolvedor.md) | Processo enxuto para um desenvolvedor | accepted | Testes da SPEC-0031 sobre o CI e chaves do sdd-config.yml |
| [ADR-0027](../adr/ADR-0027-trecho-que-responde-a-quem-digita.md) | Trecho que responde a quem digita | accepted | testes da SPEC-0054 e revisão do G4 |
