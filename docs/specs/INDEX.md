# Índice de Specs

> Gerado por `spec_graph.py index` em 2026-12-24 — não edite manualmente.

## Saúde

- Validação (G0): **0 erro(s), 9 aviso(s)** — rode `spec_graph.py validate`
- Specs: approved 32, implemented 8, deprecated 4
- Impedimentos: **0 aberto(s)**, 9 resolvido(s)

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
**Paradas por impedimento:** —  
**Próximo lote:** SPEC-0031, SPEC-0043

| Onda | Spec | Título | Tier/Tam. | Status | Prontidão | Observação |
|---|---|---|---|---|---|---|
| 1 | SPEC-0031 | Testes prontos para o piloto automático | full/M | approved | ✅ pronta |  |
| 1 | SPEC-0043 | Testar o YouTube na TV do bar | lite/S | approved | ✅ pronta |  |
| 2 | SPEC-0032 | Contratos entre os módulos | full/M | approved | ⛔ aguarda implementação de SPEC-0031 |  |
| 2 | SPEC-0033 | Kit e host sem armadilhas | full/M | approved | ⛔ aguarda implementação de SPEC-0031 |  |
| 3 | SPEC-0009 | Segurança básica e sessões | full/M | approved | ⛔ aguarda implementação de SPEC-0032; aguarda implementação de SPEC-0033 |  |
| 3 | SPEC-0034 | Comandos, banco atualizado e tarefas diárias | full/M | approved | ⛔ aguarda implementação de SPEC-0032; aguarda implementação de SPEC-0033 |  |
| 4 | SPEC-0007 | Base das telas | full/M | approved | ⛔ aguarda implementação de SPEC-0009 |  |
| 4 | SPEC-0011 | Bar, regras da noite e equipe | full/M | approved | ⛔ aguarda implementação de SPEC-0009; aguarda implementação de SPEC-0034 |  |
| 5 | SPEC-0013 | Entrada com comanda e código da TV | full/M | approved | ⛔ aguarda implementação de SPEC-0009; aguarda implementação de SPEC-0034 | saiu da onda 4: max_parallel=2 |
| 5 | SPEC-0015 | Catálogo: importar e buscar | full/M | approved | ⛔ aguarda implementação de SPEC-0011; aguarda implementação de SPEC-0032; aguarda implementação de SPEC-0034 |  |
| 6 | SPEC-0016 | Montar o catálogo a partir do YouTube | full/M | approved | ⛔ aguarda implementação de SPEC-0015 |  |
| 6 | SPEC-0018 | Fila justa e bloqueio de comanda | full/M | approved | ⛔ aguarda implementação de SPEC-0032; aguarda implementação de SPEC-0034 | saiu da onda 4: max_parallel=2; saiu da onda 5: max_parallel=2 |
| 7 | SPEC-0020 | Reprodução e TV conectada | full/M | approved | ⛔ aguarda implementação de SPEC-0009; aguarda implementação de SPEC-0034 | saiu da onda 4: arquivos em comum com SPEC-0007; saiu da onda 5: max_parallel=2; saiu da onda 6: max_parallel=2 |
| 7 | SPEC-0035 | Pacote de execução | full/M | approved | ⛔ aguarda implementação de SPEC-0007; aguarda implementação de SPEC-0034 | saiu da onda 5: max_parallel=2; saiu da onda 6: max_parallel=2 |
| 8 | SPEC-0045 | Decisão da TV | full/M | approved | ⛔ aguarda implementação de SPEC-0007; aguarda implementação de SPEC-0020 |  |
| 8 | SPEC-0048 | Trecho ao vivo e formulários | full/M | approved | ⛔ aguarda implementação de SPEC-0007 | saiu da onda 5: max_parallel=2; saiu da onda 6: max_parallel=2; saiu da onda 7: arquivos em comum com SPEC-0020 |
| 9 | SPEC-0021 | Tela da TV | full/M | approved | ⛔ aguarda implementação de SPEC-0007; aguarda implementação de SPEC-0011; aguarda implementação de SPEC-0013; aguarda implementação de SPEC-0015; aguarda implementação de SPEC-0018; aguarda implementação de SPEC-0020; aguarda implementação de SPEC-0045 |  |
| 9 | SPEC-0023 | Painel do gerente | full/M | approved | ⛔ aguarda implementação de SPEC-0048; aguarda implementação de SPEC-0011; aguarda implementação de SPEC-0013; aguarda implementação de SPEC-0015; aguarda implementação de SPEC-0018; aguarda implementação de SPEC-0020 |  |
| 10 | SPEC-0024 | Telas do cliente | full/M | approved | ⛔ aguarda implementação de SPEC-0048; aguarda implementação de SPEC-0011; aguarda implementação de SPEC-0013; aguarda implementação de SPEC-0015; aguarda implementação de SPEC-0018; aguarda implementação de SPEC-0020 | saiu da onda 9: max_parallel=2 |
| 11 | SPEC-0036 | Ensaio geral | full/M | approved | ⛔ aguarda implementação de SPEC-0016; aguarda implementação de SPEC-0021; aguarda implementação de SPEC-0023; aguarda implementação de SPEC-0024; aguarda implementação de SPEC-0035 |  |
| 12 | SPEC-0008 | Saber antes do dono do bar | full/M | approved | ⛔ aguarda implementação de SPEC-0036 |  |
| 12 | SPEC-0014 | Buscar no YouTube | full/M | approved | ⛔ aguarda implementação de SPEC-0016; aguarda implementação de SPEC-0023; aguarda implementação de SPEC-0024; aguarda implementação de SPEC-0036 |  |
| 13 | SPEC-0006 | Servidor, domínio e segredos | full/M | approved | ⛔ aguarda implementação de SPEC-0008; aguarda implementação de SPEC-0036 |  |
| 13 | SPEC-0017 | Modo karaokê | full/M | approved | ⛔ aguarda implementação de SPEC-0014 |  |
| 14 | SPEC-0038 | Conferir as músicas do YouTube todo dia | full/M | approved | ⛔ aguarda implementação de SPEC-0014 | saiu da onda 13: arquivos em comum com SPEC-0017 |
| 14 | SPEC-0041 | Minhas músicas e pedir de novo | full/M | approved | ⛔ aguarda implementação de SPEC-0024; aguarda implementação de SPEC-0036 | saiu da onda 12: arquivos em comum com SPEC-0014; saiu da onda 13: arquivos em comum com SPEC-0017 |
| 15 | SPEC-0039 | Resumo da noite e pedido para apagar dados | full/M | approved | ⛔ aguarda implementação de SPEC-0038 |  |
| 15 | SPEC-0044 | Chave do YouTube e catálogo de verdade | lite/S | approved | ⛔ aguarda implementação de SPEC-0036; aguarda implementação de SPEC-0043 | saiu da onda 12: max_parallel=2; saiu da onda 13: max_parallel=2; saiu da onda 14: max_parallel=2 |
| 16 | SPEC-0019 | Votos | full/M | approved | ⛔ aguarda implementação de SPEC-0021; aguarda implementação de SPEC-0039 |  |
| 17 | SPEC-0040 | Ajustes no painel | full/M | approved | ⛔ aguarda implementação de SPEC-0019 |  |
| 18 | SPEC-0046 | Colar o link do YouTube | full/M | approved | ⛔ aguarda implementação de SPEC-0014 | saiu da onda 13: arquivos em comum com SPEC-0017; saiu da onda 14: arquivos em comum com SPEC-0038, SPEC-0041; saiu da onda 15: arquivos em comum com SPEC-0039; saiu da onda 16: arquivos em comum com SPEC-0019; saiu da onda 17: arquivos em comum com SPEC-0040 |
| 19 | SPEC-0047 | Termos de uso no painel | full/M | approved | ⛔ aguarda implementação de SPEC-0040 | saiu da onda 18: arquivos em comum com SPEC-0046 |

## Épicos

| Épico | Título | Status | Progresso |
|---|---|---|---|
| SPEC-0001 | Fundação do Juker | deprecated | 8/8 implementadas |
| SPEC-0010 | Primeira noite: o Juker num bar de verdade | approved | 0/19 implementadas |
| SPEC-0037 | Logo depois da primeira noite | approved | 0/10 implementadas |
| SPEC-0042 | Depende de você: YouTube, chave e servidor | approved | 0/3 implementadas |

## Grafo de Dependências

Seta contínua: depende da implementação. Seta tracejada: consome contrato.

```mermaid
flowchart LR
  subgraph E0010["SPEC-0010 · Primeira noite: o Juker num bar de verdade"]
    S0007["SPEC-0007<br/>Base das telas"]:::approved
    S0009["SPEC-0009<br/>Segurança básica e sessões"]:::approved
    S0011["SPEC-0011<br/>Bar, regras da noite e equipe"]:::approved
    S0013["SPEC-0013<br/>Entrada com comanda e código da TV"]:::approved
    S0015["SPEC-0015<br/>Catálogo: importar e buscar"]:::approved
    S0016["SPEC-0016<br/>Montar o catálogo a partir do YouTube"]:::approved
    S0018["SPEC-0018<br/>Fila justa e bloqueio de comanda"]:::approved
    S0020["SPEC-0020<br/>Reprodução e TV conectada"]:::approved
    S0021["SPEC-0021<br/>Tela da TV"]:::approved
    S0023["SPEC-0023<br/>Painel do gerente"]:::approved
    S0024["SPEC-0024<br/>Telas do cliente"]:::approved
    S0031["SPEC-0031<br/>Testes prontos para o piloto automático"]:::approved
    S0032["SPEC-0032<br/>Contratos entre os módulos"]:::approved
    S0033["SPEC-0033<br/>Kit e host sem armadilhas"]:::approved
    S0034["SPEC-0034<br/>Comandos, banco atualizado e tarefas di…"]:::approved
    S0035["SPEC-0035<br/>Pacote de execução"]:::approved
    S0036["SPEC-0036<br/>Ensaio geral"]:::approved
    S0045["SPEC-0045<br/>Decisão da TV"]:::approved
    S0048["SPEC-0048<br/>Trecho ao vivo e formulários"]:::approved
  end
  subgraph E0037["SPEC-0037 · Logo depois da primeira noite"]
    S0008["SPEC-0008<br/>Saber antes do dono do bar"]:::approved
    S0014["SPEC-0014<br/>Buscar no YouTube"]:::approved
    S0017["SPEC-0017<br/>Modo karaokê"]:::approved
    S0019["SPEC-0019<br/>Votos"]:::approved
    S0038["SPEC-0038<br/>Conferir as músicas do YouTube todo dia"]:::approved
    S0039["SPEC-0039<br/>Resumo da noite e pedido para apagar da…"]:::approved
    S0040["SPEC-0040<br/>Ajustes no painel"]:::approved
    S0041["SPEC-0041<br/>Minhas músicas e pedir de novo"]:::approved
    S0046["SPEC-0046<br/>Colar o link do YouTube"]:::approved
    S0047["SPEC-0047<br/>Termos de uso no painel"]:::approved
  end
  subgraph E0042["SPEC-0042 · Depende de você: YouTube, chave e servidor"]
    S0006["SPEC-0006<br/>Servidor, domínio e segredos"]:::approved
    S0043["SPEC-0043<br/>Testar o YouTube na TV do bar"]:::approved
    S0044["SPEC-0044<br/>Chave do YouTube e catálogo de verdade"]:::approved
  end
  S0008 --> S0006
  S0036 --> S0006
  S0009 --> S0007
  S0036 --> S0008
  S0032 --> S0009
  S0033 --> S0009
  S0009 --> S0011
  S0034 --> S0011
  S0009 --> S0013
  S0034 --> S0013
  S0016 --> S0014
  S0023 --> S0014
  S0024 --> S0014
  S0036 --> S0014
  S0011 --> S0015
  S0032 --> S0015
  S0034 --> S0015
  S0015 --> S0016
  S0014 --> S0017
  S0032 --> S0018
  S0034 --> S0018
  S0021 --> S0019
  S0039 --> S0019
  S0009 --> S0020
  S0034 --> S0020
  S0007 --> S0021
  S0011 --> S0021
  S0013 --> S0021
  S0015 --> S0021
  S0018 --> S0021
  S0020 --> S0021
  S0045 --> S0021
  S0048 --> S0023
  S0011 --> S0023
  S0013 --> S0023
  S0015 --> S0023
  S0018 --> S0023
  S0020 --> S0023
  S0048 --> S0024
  S0011 --> S0024
  S0013 --> S0024
  S0015 --> S0024
  S0018 --> S0024
  S0020 --> S0024
  S0031 --> S0032
  S0031 --> S0033
  S0032 --> S0034
  S0033 --> S0034
  S0007 --> S0035
  S0034 --> S0035
  S0016 --> S0036
  S0021 --> S0036
  S0023 --> S0036
  S0024 --> S0036
  S0035 --> S0036
  S0014 --> S0038
  S0038 --> S0039
  S0019 --> S0040
  S0024 --> S0041
  S0036 --> S0041
  S0036 --> S0044
  S0043 --> S0044
  S0007 --> S0045
  S0020 --> S0045
  S0014 --> S0046
  S0040 --> S0047
  S0007 --> S0048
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
| [SPEC-0006](SPEC-0006-ambientes-iac-segredos-migrations-e-backup.md) | Servidor, domínio e segredos | full | foundation | approved | 2026-09-30 | SPEC-0042 | SPEC-0008, SPEC-0036 | — |
| [SPEC-0007](SPEC-0007-walking-skeleton-pagina-do-bar-e-tv.md) | Base das telas | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0009 | — |
| [SPEC-0008](SPEC-0008-observabilidade-basica.md) | Saber antes do dono do bar | full | foundation | approved | 2026-09-30 | SPEC-0037 | SPEC-0036 | — |
| [SPEC-0009](SPEC-0009-seguranca-basica-e-autorizacao.md) | Segurança básica e sessões | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0032, SPEC-0033 | — |
| [SPEC-0010](SPEC-0010-mvp-jukebox-colaborativa.md) | Primeira noite: o Juker num bar de verdade | epic | feature | approved | 2026-09-30 | — | — | — |
| [SPEC-0011](SPEC-0011-bar-configuracoes-da-noite-e-termos.md) | Bar, regras da noite e equipe | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0012](SPEC-0012-tempo-real-por-bar.md) | Tempo real por bar | full | feature | deprecated | 2026-09-30 | SPEC-0010 | SPEC-0008, SPEC-0009 | — |
| [SPEC-0013](SPEC-0013-entrada-do-cliente-com-comanda-e-pin.md) | Entrada com comanda e código da TV | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0014](SPEC-0014-busca-externa-youtube-com-controle-de-cota.md) | Buscar no YouTube | full | feature | approved | 2026-09-30 | SPEC-0037 | SPEC-0016, SPEC-0023, SPEC-0024, SPEC-0036 | — |
| [SPEC-0015](SPEC-0015-catalogo-e-busca-local.md) | Catálogo: importar e buscar | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0011, SPEC-0032, SPEC-0034 | — |
| [SPEC-0016](SPEC-0016-manutencao-do-catalogo.md) | Montar o catálogo a partir do YouTube | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0015 | — |
| [SPEC-0017](SPEC-0017-modo-karaoke.md) | Modo karaokê | full | feature | approved | 2026-09-30 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0018](SPEC-0018-fila-justa.md) | Fila justa e bloqueio de comanda | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0032, SPEC-0034 | — |
| [SPEC-0019](SPEC-0019-votos-e-auto-remocao.md) | Votos | full | feature | approved | 2026-09-30 | SPEC-0037 | SPEC-0021, SPEC-0039 | — |
| [SPEC-0020](SPEC-0020-reproducao-e-controle-do-player.md) | Reprodução e TV conectada | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0009, SPEC-0034 | — |
| [SPEC-0021](SPEC-0021-tela-da-tv.md) | Tela da TV | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0007, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020, SPEC-0045 | — |
| [SPEC-0022](SPEC-0022-bloqueio-de-comanda-e-modo-ouvinte.md) | Bloqueio de comanda e modo ouvinte | full | feature | deprecated | 2026-09-30 | SPEC-0010 | SPEC-0013, SPEC-0018 | — |
| [SPEC-0023](SPEC-0023-painel-do-gerente.md) | Painel do gerente | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| [SPEC-0024](SPEC-0024-telas-da-fila-minhas-e-pedido.md) | Telas do cliente | full | feature | approved | 2026-09-30 | SPEC-0010 | SPEC-0048, SPEC-0011, SPEC-0013, SPEC-0015, SPEC-0018, SPEC-0020 | — |
| [SPEC-0025](SPEC-0025-harness-de-e2e-e-ambiente-de-teste-controlavel.md) | Harness de E2E e ambiente de teste controlável | full | foundation | implemented | 2026-09-30 | SPEC-0001 | SPEC-0003 | — |
| [SPEC-0026](SPEC-0026-pendencias-do-review-da-spec-0002.md) | Pendências do review da SPEC-0002 | lite | fix | implemented | 2026-09-30 | SPEC-0001 | SPEC-0002 | — |
| [SPEC-0027](SPEC-0027-pendencias-do-review-da-spec-0003.md) | Pendências do review da SPEC-0003 | lite | refactor | implemented | 2026-10-01 | SPEC-0001 | SPEC-0003 | — |
| [SPEC-0028](SPEC-0028-pendencias-do-review-da-spec-0026.md) | Pendências do review da SPEC-0026 | lite | fix | implemented | 2026-10-01 | SPEC-0001 | SPEC-0026 | — |
| [SPEC-0029](SPEC-0029-pendencias-do-review-da-spec-0025.md) | Pendências do review da SPEC-0025 | lite | fix | deprecated | 2026-10-13 | SPEC-0001 | SPEC-0025 | — |
| [SPEC-0030](SPEC-0030-reforco-dos-testes-do-juker-infrastructure-mutation-score.md) | Reforço dos testes do Juker.Infrastructure (mutation score) | lite | refactor | deprecated | 2026-10-15 | SPEC-0001 | SPEC-0004, SPEC-0005 | — |
| [SPEC-0031](SPEC-0031-testes-prontos-para-o-piloto-automatico.md) | Testes prontos para o piloto automático | full | foundation | approved | 2026-12-24 | SPEC-0010 | — | — |
| [SPEC-0032](SPEC-0032-contratos-entre-os-modulos.md) | Contratos entre os módulos | full | foundation | approved | 2026-12-24 | SPEC-0010 | SPEC-0031 | — |
| [SPEC-0033](SPEC-0033-kit-e-host-sem-armadilhas.md) | Kit e host sem armadilhas | full | foundation | approved | 2026-12-24 | SPEC-0010 | SPEC-0031 | — |
| [SPEC-0034](SPEC-0034-comandos-banco-atualizado-e-tarefas-diarias.md) | Comandos, banco atualizado e tarefas diárias | full | foundation | approved | 2026-12-24 | SPEC-0010 | SPEC-0032, SPEC-0033 | — |
| [SPEC-0035](SPEC-0035-pacote-de-execucao.md) | Pacote de execução | full | foundation | approved | 2026-12-24 | SPEC-0010 | SPEC-0007, SPEC-0034 | — |
| [SPEC-0036](SPEC-0036-ensaio-geral.md) | Ensaio geral | full | feature | approved | 2026-12-24 | SPEC-0010 | SPEC-0016, SPEC-0021, SPEC-0023, SPEC-0024, SPEC-0035 | — |
| [SPEC-0037](SPEC-0037-logo-depois-da-primeira-noite.md) | Logo depois da primeira noite | epic | feature | approved | 2026-12-24 | — | — | — |
| [SPEC-0038](SPEC-0038-conferir-as-musicas-do-youtube-todo-dia.md) | Conferir as músicas do YouTube todo dia | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0039](SPEC-0039-resumo-da-noite-e-pedido-para-apagar-dados.md) | Resumo da noite e pedido para apagar dados | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0038 | — |
| [SPEC-0040](SPEC-0040-ajustes-no-painel.md) | Ajustes no painel | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0019 | — |
| [SPEC-0041](SPEC-0041-minhas-musicas-e-pedir-de-novo.md) | Minhas músicas e pedir de novo | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0024, SPEC-0036 | — |
| [SPEC-0042](SPEC-0042-depende-de-voce-youtube-chave-e-servidor.md) | Depende de você: YouTube, chave e servidor | epic | feature | approved | 2026-12-24 | — | — | — |
| [SPEC-0043](SPEC-0043-testar-o-youtube-na-tv-do-bar.md) | Testar o YouTube na TV do bar | lite | feature | approved | 2026-12-24 | SPEC-0042 | — | — |
| [SPEC-0044](SPEC-0044-chave-do-youtube-e-catalogo-de-verdade.md) | Chave do YouTube e catálogo de verdade | lite | feature | approved | 2026-12-24 | SPEC-0042 | SPEC-0036, SPEC-0043 | — |
| [SPEC-0045](SPEC-0045-decisao-da-tv.md) | Decisão da TV | full | feature | approved | 2026-12-24 | SPEC-0010 | SPEC-0007, SPEC-0020 | — |
| [SPEC-0046](SPEC-0046-colar-o-link-do-youtube.md) | Colar o link do YouTube | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0014 | — |
| [SPEC-0047](SPEC-0047-termos-de-uso-no-painel.md) | Termos de uso no painel | full | feature | approved | 2026-12-24 | SPEC-0037 | SPEC-0040 | — |
| [SPEC-0048](SPEC-0048-trecho-ao-vivo-e-formularios.md) | Trecho ao vivo e formulários | full | feature | approved | 2026-12-24 | SPEC-0010 | SPEC-0007 | — |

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
