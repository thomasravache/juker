---
id: ADR-0021
title: Telas ao vivo por consulta periódica
status: accepted
origin: decision
date: 2026-12-24
pillars: []
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes: ADR-0005
superseded_by:
enforced_by: Testes do trecho ao vivo da SPEC-0048, da batida da TV na SPEC-0020 e da TV sem servidor na SPEC-0045; revisão G4
---

# ADR-0021 — Telas ao vivo por consulta periódica

## Contexto e Problema
Fila, "tocando agora" e estado da TV precisam aparecer atualizados no celular, na TV e no painel. O ADR-0005 escolheu SignalR pensando em telas Blazor e em vários bares. Com páginas estáticas (ADR-0020) e um bar no piloto, vale manter uma conexão aberta por aparelho?

## Direcionadores da Decisão
- Wi-Fi e 4G ruins no bar: a tela precisa se recuperar sozinha, sem botão.
- Reinício do servidor no meio da noite não pode derrubar nada.
- Menos peças e menos código para um desenvolvedor sozinho.
- Mudança feita por outra pessoa pode levar alguns segundos para aparecer; a da própria pessoa aparece na hora.

## Opções Consideradas
- Consulta periódica por HTTP
- SignalR com grupos por bar, instância única (ADR-0005)
- Server-Sent Events

## Resultado da Decisão
**Opção escolhida:** "consulta periódica", porque resolve reconexão, reinício e aba em segundo plano com a mesma requisição que desenha a tela.

Regras:
- O celular pergunta a cada 4 s, o painel a cada 3 s e a TV a cada 2 s. Com a aba escondida, celular e painel param e, ao voltar, perguntam na hora. A TV nunca para.
- A resposta é um pedaço de HTML (celular e painel) ou JSON (TV). O navegador compara com o anterior e só troca o que está na tela se o texto mudou.
- Duas falhas seguidas mostram "Sem conexão. Tentando de novo…"; o aviso some na primeira resposta boa.
- Quem faz a ação recebe a página já atualizada, sem esperar a próxima consulta.
- O fim de uma música não espera a consulta: a TV avisa na hora.
- Não há SignalR, WebSocket nem barramento no produto. A SPEC-0012 é descontinuada.

Conta do piloto: 100 celulares com a tela aberta são 25 requisições por segundo. Cada resposta comprimida tem perto de 3 KB, ou cerca de 3 MB por hora de tela aberta (estimativa, não medida). A SPEC-0036 mede no pacote.

**Gatilho para rever:** mais de 20 bares ao mesmo tempo, mais de 500 consultas por segundo, ou uma função que precise de resposta de outra pessoa em menos de 1 s.

### Consequências
- **Boa**, porque queda de rede, troca de versão e celular bloqueado se resolvem na consulta seguinte, sem código de reconexão.
- **Boa**, porque o teste de "tela ao vivo" é um GET comum.
- **Ruim**, porque a mudança de outra pessoa aparece em até 4 s, e não em menos de 1 s. O critério de aceite do SPEC-0010 muda por emenda.
- **Ruim**, porque há requisições mesmo quando nada acontece; aceitável na carga do piloto.

### Confirmação (G3)
Testes do trecho ao vivo da SPEC-0048 (troca só quando muda, aba escondida, volta da conexão), da batida da TV na SPEC-0020 e da TV sem servidor na SPEC-0045, e revisão do G4 para que nenhuma tela crie outro mecanismo.

## Prós e Contras das Opções
| Critério (peso) | Consulta periódica | SignalR | Server-Sent Events |
|---|---|---|---|
| Recuperação em rede ruim (5) | 5 | 4 | 4 |
| Pouco código próprio e de teste (5) | 5 | 2 | 3 |
| Rapidez para mostrar mudança alheia (3) | 3 | 5 | 5 |
| Carga no servidor (2) | 3 | 5 | 4 |
| **Total ponderado** | **65** | **55** | **58** |

## Mais Informações
- Resposta condicional (`ETag` e 304), que fica como economia para depois, se o consumo de dados incomodar — https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/Conditional_requests (consultado em 2026-12-24).
- No SignalR, reconectar sozinho é opcional no cliente e desiste depois de 4 tentativas se nada for configurado — https://learn.microsoft.com/en-us/aspnet/core/signalr/javascript-client?view=aspnetcore-10.0 (consultado em 2026-12-24).
- Relacionados: ADR-0020; substitui o ADR-0005; tira o uso da regra 9 do ADR-0012 (cliente SignalR nos testes).
