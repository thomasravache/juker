---
id: ADR-0026
title: Processo enxuto para um desenvolvedor
status: proposed
origin: decision
date: 2026-12-24
pillars: [qualidade-codigo, fluxo-mudanca]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: Testes da SPEC-0031 sobre o CI e chaves do sdd-config.yml
---

# ADR-0026 — Processo enxuto para um desenvolvedor

## Contexto e Problema
O processo foi montado para um time. Com um desenvolvedor e agentes, parte dele custa tempo sem proteger nada no piloto: teste de mutação semanal, fotografias da API interna do kit, cobertura mínima em arquivo de tela e índice regravado em todo PR. O que tirar sem perder a proteção que importa?

## Direcionadores da Decisão
- Defeito não pode chegar à `main` sem alguém ver.
- O piloto automático trabalha horas sozinho: um teste que falha por motivo errado para tudo.
- A máquina tem pouca memória livre; suíte pesada roda uma por vez.

## Opções Consideradas
- Manter o que pega defeito e congelar o resto
- Manter tudo como está (ADR-0014)
- Tirar as specs e os gates e ficar só com CI

## Resultado da Decisão
**Opção escolhida:** "manter o que pega defeito", porque cada regra que fica já barrou ou barra um erro real, e as que saem só repetiam trabalho.

**Fica, sem exceção:** contrato aprovado antes do código; teste escrito antes e falhando; revisão por quem não escreveu; regras de arquitetura; API proibida quebra o build; varredura de segredo e de pacote com falha alta ou crítica; integração com Postgres de verdade; E2E das jornadas; PR com CI verde.

**Muda:**
- Teste de mutação: só quando pedido, sem agenda semanal. A SPEC-0030 é descontinuada. A fila e a TV são provadas por propriedades com muitas entradas geradas.
- Fotografia de API: só do `Juker.SharedKernel`, que todos os módulos usam.
- Cobertura de 80% das linhas mudadas: medida e cobrada só no CI; vale para tudo, menos `src/Web`, onde a prova é teste de componente, de integração e E2E.
- Durante o trabalho (G1 e G2) rodam só as suítes que a mudança toca; a suíte completa roda na integração (G5) e no CI.
- Índice de specs e versão: regravados num PR de fechamento, não em cada PR.
- Aviso de vulnerabilidade do NuGet não quebra a compilação; quem barra é o job de segurança, só para falha alta ou crítica.
- Até 2 specs ao mesmo tempo, com uma suíte pesada por vez na máquina inteira: `tools/ci/pesado.sh` faz a fila e põe teto de memória.
- WebKit é obrigatório no CI e opcional na máquina de desenvolvimento.
- E2E: o bar e a equipe nascem pelos comandos de administração; as classes rodam em sequência; o Playwright troca o `iframe_api` do YouTube por um player falso.
- Dublês de módulo são escritos à mão em `tests/Juker.Fakes`, sem biblioteca de mock.

**Pacotes novos** (o ADR-0017 pede ADR para cada um): `System.CommandLine` (MIT, comandos de administração), `CsvHelper` (Apache-2.0, planilha do catálogo), `Net.Codecrete.QrCodeGenerator` (MIT, QR Code no servidor) e `Jint` (BSD-2, só nos testes, para rodar o JavaScript da TV). O `CsCheck` já estava no ADR-0011.

### Consequências
- **Boa**, porque o ciclo por spec encurta e o piloto automático para menos.
- **Ruim**, porque teste fraco pode passar despercebido sem a mutação; a revisão do G4 cobra o motivo da falha de cada teste.
- **Ruim**, porque o índice fica atrasado entre um fechamento e outro; o estado real sai do comando `status`.

### Confirmação (G3)
Testes da SPEC-0031 sobre o CI e as chaves `test_suites`, `affected_gates`, `index_policy` e `max_parallel` do `sdd-config.yml`.

## Prós e Contras das Opções
| Critério (peso) | Congelar o que não protege | Manter tudo | Só CI |
|---|---|---|---|
| Pega defeito antes da `main` (5) | 5 | 5 | 2 |
| Tempo por spec (4) | 4 | 2 | 5 |
| Trabalho sozinho sem parar (4) | 4 | 2 | 3 |
| Registro do que foi decidido (2) | 5 | 5 | 1 |
| **Total ponderado (de 75)** | **67** | **51** | **44** |

## Mais Informações
- Só construir quando houver uso — https://martinfowler.com/bliki/Yagni.html (consultado em 2026-12-24).
- Relacionados: muda regras do ADR-0011 e do ADR-0013 (dublês, player falso, E2E em sequência) e do ADR-0014 (mutação e cobertura das telas); ADR-0015 e ADR-0017 continuam.
