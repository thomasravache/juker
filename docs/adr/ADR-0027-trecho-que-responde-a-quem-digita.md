---
id: ADR-0027
title: Trecho que responde a quem digita
status: accepted
origin: decision
date: 2026-12-30
pillars: []
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: testes da SPEC-0054 e revisão do G4
---

# ADR-0027 — Trecho que responde a quem digita

## Contexto e Problema
No teste em casa, quem procurava música precisou tocar em "Buscar" a cada tentativa. Queremos que o resultado apareça enquanto a pessoa digita. O ADR-0021 só prevê trecho que se atualiza de tempos em tempos, e a regra do projeto diz que não existe outro mecanismo. Como mostrar o resultado ao digitar sem abrir a porta para telas montadas no navegador?

## Direcionadores da Decisão
- A tela continua funcionando sem JavaScript (ADR-0020).
- Texto e regra ficam em C#, num lugar só.
- Wi-Fi e 4G ruins no bar: resposta velha não pode aparecer por cima da nova.
- Nenhum pacote, empacotador ou estrutura nova.

## Opções Consideradas
- Trecho desenhado no servidor, pedido quando a pessoa para de digitar
- Catálogo inteiro no celular, com a busca feita em JavaScript
- Continuar só com o botão "Buscar"

## Resultado da Decisão
**Opção escolhida:** "trecho desenhado no servidor", porque reaproveita a busca e o HTML que já existem e deixa o botão valendo para quem está sem JavaScript.

Regras:
- O navegador espera 400 ms sem tecla nova e pede um pedaço de HTML por GET. O pedido novo cancela o anterior.
- O trecho só lê: não gasta cota, não grava pedido e nunca chama serviço de fora.
- O botão e a página inteira continuam funcionando do mesmo jeito.
- Só a tela Buscar usa este mecanismo. Outra tela que queira usar precisa dizer na spec por que o formulário comum não basta.
- O trecho ao vivo do ADR-0021 não muda.
- O limite de 1.500 linhas de JavaScript do ADR-0020 passa a contar só linhas de código, sem comentário nem linha vazia. Em 2026-12-30 são 1.057; contando tudo, 1.714.

### Consequências
- **Boa**, porque a pessoa vê o resultado sem tocar em nada, com a mesma regra de busca.
- **Boa**, porque a lógica do navegador cabe em funções puras, testadas com Jint.
- **Ruim**, porque cada busca digitada vira algumas requisições em vez de uma.
- **Ruim**, porque passam a existir dois jeitos de trocar um pedaço da tela; o limite é o uso só em Buscar.

### Confirmação (G3)
Testes da SPEC-0054 (espera, resposta fora de ordem, sem JavaScript, sem conexão) e revisão do G4 para que nenhuma outra tela use o mecanismo sem spec.

## Prós e Contras das Opções
Notas de 1 a 5; são julgamento.

| Critério (peso) | Trecho do servidor | Busca no celular | Só o botão |
|---|---|---|---|
| Resultado sem tocar em nada (5) | 5 | 5 | 1 |
| Regra num lugar só (5) | 5 | 1 | 5 |
| Pouco código e teste (4) | 4 | 2 | 5 |
| Dados gastos no 4G (2) | 3 | 2 | 5 |
| **Total ponderado (de 80)** | **72** | **42** | **60** |

## Mais Informações
- Linhas de JavaScript contadas em `src/Web/Juker.Web/wwwroot/js` em 2026-12-30.
- A espera de 400 ms é escolha de projeto, sem fonte externa: não verificado. Muda numa constante se incomodar no bar.
- Relacionados: ADR-0020, ADR-0021 e SPEC-0054.
