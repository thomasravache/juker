---
id: ADR-0023
title: Chamadas diretas entre módulos e outbox por opção
status: accepted
origin: decision
date: 2026-12-24
pillars: [arquitetura]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: ARQ-01/ARQ-02 e testes da SPEC-0033 para módulo com e sem outbox
---

# ADR-0023 — Chamadas diretas entre módulos e outbox por opção

## Contexto e Problema
O ADR-0006 separou a conversa entre módulos em dois: chamada direta para consultar e evento com outbox para causar efeito. Nenhum módulo usa o outbox ainda. A leitura do código em 2026-12-24 achou oito defeitos nele, e nenhum efeito dos dois primeiros épicos precisa de entrega garantida entre módulos. Consertar agora ou usar só quando houver motivo?

## Direcionadores da Decisão
- Quem aperta um botão precisa saber na hora se deu certo.
- Uma operação que é "tudo ou nada" não pode ficar pela metade.
- Não gastar tempo com infraestrutura sem uso no piloto.
- Não jogar fora o que já está pronto e testado.

## Opções Consideradas
- Chamada direta para tudo; o outbox fica no código, desligado por padrão, e cada módulo liga se precisar
- Manter eventos com outbox para efeitos (ADR-0006) e corrigir os defeitos agora
- Apagar o outbox

## Resultado da Decisão
**Opção escolhida:** "chamada direta, outbox por opção", porque dá resposta imediata e não custa nada enquanto não houver evento.

Regras:
- Um módulo pede efeito a outro chamando o `.Contracts` dele e trata a recusa.
- O que precisa ser "tudo ou nada" fica dentro de um módulo só, numa transação. Por isso o bloqueio de comanda mora na Queue, junto dos pedidos que ele remove.
- Efeito em dois módulos tem ordem definida e pode ser repetido sem dobrar: primeiro o que o usuário vê, depois o resto.
- `ModuleDbContext.UsesOutbox` é falso por padrão. Desligado, o módulo não cria as tabelas do outbox, o despachante não consulta o banco dele, e levantar um evento lança erro na hora.
- A primeira spec que precisar de evento liga a opção e corrige, na mesma spec, os defeitos abaixo.

Defeitos conhecidos do outbox (em `src/BuildingBlocks/Juker.Infrastructure/Outbox`):
1. Uma mensagem que não pode ser lida, ou um consumidor sem registro, derruba o lote inteiro.
2. O lote usa um `DbContext` só: a falha de um consumidor contamina as mensagens seguintes.
3. A marca de "processado" é gravada no fim do lote: uma queda no meio repete efeitos.
4. Ao desistir de uma mensagem não há log de erro nem métrica.
5. Dois eventos do mesmo instante podem sair fora de ordem.
6. Mensagem sem consumidor é dada como entregue.
7. Não há índice nem limpeza; com cinco módulos são dez consultas por segundo com o bar vazio.
8. Duas instâncias do servidor entregariam a mesma mensagem duas vezes.

### Consequências
- **Boa**, porque o botão "Pular" responde com o resultado real, e o fluxo inteiro cabe num teste.
- **Boa**, porque o banco fica quieto com o bar vazio.
- **Ruim**, porque uma queda entre duas chamadas deixa o segundo efeito sem fazer; as specs só usam isso onde a repetição ou a tarefa diária conserta.
- **Ruim**, porque os defeitos continuam no código; ficam registrados aqui e não são alcançados com a opção desligada.

### Confirmação (G3)
ARQ-01 e ARQ-02 (só `.Contracts`) e os testes da SPEC-0033 para o módulo com e sem a opção.

## Prós e Contras das Opções
| Critério (peso) | Direta + opção | Eventos com outbox | Apagar o outbox |
|---|---|---|---|
| Resposta na hora para quem age (5) | 5 | 2 | 5 |
| Trabalho antes do piloto (4) | 4 | 1 | 3 |
| Garantia de efeito entre módulos (3) | 3 | 5 | 3 |
| Reaproveita o que está pronto (2) | 5 | 5 | 1 |
| **Total ponderado** | **60** | **39** | **48** |

## Mais Informações
- Só construir quando houver uso — https://martinfowler.com/bliki/Yagni.html (consultado em 2026-12-24).
- Padrão Transactional Outbox, para quando for preciso — https://microservices.io/patterns/data/transactional-outbox.html (citado no ADR-0006; não reconsultado).
- Relacionados: ADR-0001; muda o ADR-0006, que segue valendo para a separação por `.Contracts`, e a frase "exatamente uma vez" do ADR-0018: a entrega do outbox é "ao menos uma vez".
