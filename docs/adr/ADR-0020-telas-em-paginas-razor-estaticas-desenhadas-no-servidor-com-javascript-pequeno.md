---
id: ADR-0020
title: Telas em páginas Razor estáticas desenhadas no servidor, com JavaScript pequeno
status: accepted
origin: decision
date: 2026-12-24
pillars: []
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes: ADR-0003
superseded_by:
enforced_by: Regras de texto e de dependência da SPEC-0007 na suíte de arquitetura; testes do JavaScript na SPEC-0045 e na SPEC-0048; orçamento de peso na SPEC-0036
---

# ADR-0020 — Telas em páginas Razor estáticas desenhadas no servidor, com JavaScript pequeno

## Contexto e Problema
O ADR-0003 escolheu Blazor com um modo de tela por área: WebAssembly no celular e na TV, conexão permanente no painel. Nenhuma tela foi feita ainda. Medições de 2026-12-24, refeitas por uma segunda conferência, mostraram que uma página WebAssembly mínima só responde ao toque depois de 15 s num 4G lento com celular fraco, e de 2,1 a 3,4 s num 4G típico (35 Mbps). Com tudo em cache, ainda leva até 3 s. A conta da matriz do ADR-0003 também estava errada: a distância para "páginas do servidor com JavaScript" era de 3 pontos, não 6. Que tecnologia usar nas telas?

## Direcionadores da Decisão
- O cliente do bar abre a página uma vez, no 4G, e desiste se demorar.
- A TV fica ligada a noite toda e volta sozinha.
- O botão "Pular" do gerente precisa voltar a funcionar assim que a rede volta.
- Quem mantém o produto domina .NET; quem constrói são agentes de IA, que erram menos com menos peças.
- O desenho do Stitch já é HTML.

## Opções Consideradas
- Páginas Razor estáticas, desenhadas no servidor, com JavaScript pequeno
- React com TypeScript e Vite, servido como arquivos estáticos pelo host .NET
- Blazor com um modo de tela por área (ADR-0003)

## Resultado da Decisão
**Opção escolhida:** "páginas Razor estáticas com JavaScript pequeno", em todas as telas, porque responde mais rápido, tem um projeto só e continua em C# e Razor.

Regras:
- Cada tela é uma rota de minimal API que devolve `RazorComponentResult`. Não há WebAssembly, `@rendermode`, `@onclick`, `blazor.web.js`, Node nem empacotador.
- O servidor decide e o navegador executa: texto, regra e formatação ficam em C#. JavaScript cuida só de atualizar trecho, tocar o vídeo e abrir diálogo.
- Ação é formulário HTML comum. A tela funciona sem JavaScript, menos a TV.
- JavaScript em módulos ES, sem etapa de build, com tipos escritos em comentário (JSDoc). A lógica pura é testada dentro do xUnit com Jint; o resto, com Playwright.
- CSS puro com variáveis. Cor literal e `font-family` só em `wwwroot/css/juker.css`, onde ficam os tokens do Stitch. O Tailwind sai.
- Fontes e ícones no próprio site, com a licença junto. Nenhum arquivo de terceiros, exceto miniaturas de `i.ytimg.com` e o player do YouTube na TV.
- Peso máximo da primeira visita, comprimido: página do cliente 130 KB no total e 35 KB de JavaScript.

**Gatilhos para rever:** JavaScript próprio acima de 1.500 linhas (passar para TypeScript); o cliente precisar funcionar sem rede; mais de 10 navegações por visita na mediana do piloto; entrar uma pessoa de front-end (React passa a ser a primeira opção).

### Consequências
- **Boa**, porque no 4G lento a tela responde em 0,5 s, contra 1,1 s no React e 15 s no WebAssembly. No 4G típico, 0,2 s, 0,5 s e 3,4 s.
- **Boa**, porque saem um projeto, o Tailwind e a conexão permanente do painel: cada toque é uma requisição comum, que não espera reconexão.
- **Ruim**, porque o CI não confere os tipos do JavaScript; os testes do Jint e do Playwright cobrem o comportamento.
- **Ruim**, porque o HTML do Stitch usa classes do Tailwind e precisa virar CSS à mão.
- **Ruim**, porque um `@onclick` num componente estático compila e não faz nada; uma regra de arquitetura barra.

### Confirmação (G3)
Regras de texto e de dependência da SPEC-0007 na suíte de arquitetura (`@rendermode`, `@onclick`, `blazor.web.js`, `MarkupString`, cor literal, componente que injeta módulo), os testes do JavaScript com Jint na SPEC-0048 e na SPEC-0045, e o orçamento de peso medido na SPEC-0036.

## Prós e Contras das Opções
Notas de 0 a 100 por superfície, somando primeiro acesso, noite toda ligada, agentes de IA, testes, manutenção em .NET e reaproveitamento do Stitch. São julgamento, apoiado nas medições.

| Critério (peso) | Razor estático + JavaScript | React + TypeScript + Vite | Blazor por área |
|---|---|---|---|
| Celular do cliente (4) | 87 | 72 | 53 |
| TV (3) | 78 | 74 | 67 |
| Painel do gerente (2) | 85 | 71 | 74 |
| Login e páginas simples (1) | 87 | 66 | 84 |
| **Total ponderado (de 100)** | **84** | **72** | **65** |

Com pesos variados em 50% e notas em 1 ponto, em 50 mil sorteios, a escolhida ganhou no total em todos; na TV isolada, em 84%.

## Mais Informações
- Medições próprias em 2026-12-24: Chromium 153, processador 6 vezes mais lento, 4G lento (1,6 Mbps, 150 ms) e típico (35 Mbps, 60 ms), mediana de 3 rodadas, repetidas por outro agente com diferença de até 1%. O laboratório não simula DNS nem TLS, e nada foi medido em aparelho real nem em iPhone.
- A Microsoft não indica WebAssembly para quem precisa de carga inicial pequena — https://learn.microsoft.com/en-us/aspnet/core/blazor/hosting-models (consultado em 2026-12-24).
- `@onclick` não funciona em componente estático — https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-10.0 (consultado em 2026-12-24).
- `RazorComponentResult` em minimal API — https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.http.httpresults.razorcomponentresult (consultado em 2026-12-24).
- Pedido para acelerar o WebAssembly em celular barato, fechado em 2026-01-22 sem melhoria planejada — https://github.com/dotnet/aspnetcore/issues/42284 (consultado em 2026-12-24).
- Não há prova pública de que agentes errem menos em React do que em Razor. O custo menor aparece com menos peças: num teste com 12 pilhas, páginas do servidor custaram menos que React — https://nolanlawson.com/2026/10/28/the-ai-cost-of-javascript-frameworks/ (consultado em 2026-12-24).
- .NET 10 LTS tem suporte até 2028-11-14 — https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core (consultado em 2026-12-24).
- Relacionados: ADR-0021 (atualização das telas); substitui o ADR-0003; muda a regra 7 do ADR-0014 (arquivo dos tokens).
