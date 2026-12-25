---
id: ADR-0022
title: Sessões por código aleatório, origem das requisições e separação entre bares
status: accepted
origin: decision
date: 2026-12-24
pillars: [seguranca-acesso]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes: ADR-0008
superseded_by:
enforced_by: SPEC-0009 (política em todas as rotas, origem e cookies) e SPEC-0033 (separação entre bares)
---

# ADR-0022 — Sessões por código aleatório, origem das requisições e separação entre bares

## Contexto e Problema
Três tipos de acesso usam o Juker: o cliente (comanda e código da TV, sem cadastro), a equipe do bar (usuário e senha) e a TV (aparelho sem teclado). O ADR-0008 previu ASP.NET Core Identity para a equipe, cookie assinado para o cliente e token para a TV: três mecanismos diferentes, e o cookie assinado não pode ser cancelado no servidor. Como simplificar sem perder segurança e sem deixar um bar ver o outro?

## Direcionadores da Decisão
- Sair, bloquear ou desconectar a TV precisa valer na hora.
- Trocar o contêiner não pode derrubar quem está no bar.
- Uma regra só para os três acessos, fácil de testar.
- Senha tratada com o mesmo algoritmo do ASP.NET Core, sem inventar criptografia.
- Isolamento entre bares por construção, mesmo com um bar só no piloto.

## Opções Consideradas
- Código de sessão aleatório guardado no banco (só o hash), igual para os três acessos, com senha conferida pelo `PasswordHasher<T>` do ASP.NET Core
- ASP.NET Core Identity completo para a equipe, cookie assinado para o cliente e token para a TV (ADR-0008)
- Provedor de identidade externo para a equipe

## Resultado da Decisão
**Opção escolhida:** "código de sessão aleatório para os três", porque um mecanismo só cobre tudo, vale na hora e não depende de chaves guardadas fora do banco.

**Sessão:**
- O cookie leva um código aleatório de 256 bits; o banco guarda só o SHA-256 dele, com a validade.
- Cookies `__Host-juker-cliente`, `__Host-juker-equipe` e `__Host-juker-tv`: `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`. Em `http://localhost` (desenvolvimento e testes) o nome perde o `__Host-` e o cookie perde o `Secure`.
- Três esquemas de autenticação do ASP.NET Core (`Guest`, `Staff`, `Tv`), cada um com a política de mesmo nome. Rota sem política declarada é negada.
- Senha da equipe: gerada pelo comando de administração, conferida com `PasswordHasher<T>`. É o mesmo formato do Identity: adotar o Identity depois não pede troca de senha.
- Da equipe se guarda nome, usuário e hash da senha. Sem e-mail e sem telefone.
- Limite de tentativas erradas por usuário, aparelho, rede e bar, na memória do servidor: a tentativa conta ao chegar e é devolvida se deu certo, para que muitas ao mesmo tempo não furem o limite. O Juker nunca grava o endereço de rede; a única exceção é o registro de acesso do Caddy, no pacote, a partir da SPEC-0006, que o Marco Civil da Internet manda guardar por 6 meses (art. 15).

**Entrada do cliente:** o código de 4 dígitos da TV troca a cada 15 minutos e o anterior ainda vale. O QR leva, depois do `#`, um passe de 128 bits da mesma janela: quem lê o QR não digita nada nem gasta tentativa. O que vem depois do `#` não vai para o servidor nem para o log na abertura da página.

**Origem das requisições (CSRF):** método que muda estado só é aceito se vier do próprio site, pela regra que o ASP.NET Core 11 passou a aplicar por padrão:
1. `Sec-Fetch-Site` igual a `same-origin` ou `none`: aceita; outro valor: 403 `CROSS_SITE`.
2. Sem esse cabeçalho e com `Origin`: aceita só se for o endereço do próprio site.
3. Sem nenhum dos dois (não é navegador): aceita, porque o ataque depende do navegador da vítima.
Não há token de formulário (`DisableAntiforgery` no grupo das telas). Quando o projeto for para uma versão do .NET que traga essa regra, a do framework substitui a nossa.

**Separação entre bares:**
- `VenueId` obrigatório em toda entidade de módulo, com filtro global no EF Core chamado `"Tenant"`. Só duas ficam de fora: `venues`, que é o próprio bar, e `media`, o catálogo comum a todos.
- O bar vem da sessão autenticada; nas páginas públicas, do endereço `/b/{slug}` depois de conferido. Sem bar definido, a consulta falha em vez de trazer tudo.
- Quem recebe só um código de sessão ou um usuário (entrada, leitura do cookie, limpeza diária) lê ignorando esse filtro pelo nome e devolve o bar encontrado. Também leem sem esse filtro a contagem da cota e o resultado guardado da busca no YouTube, que são do servidor inteiro (SPEC-0014). Todo o resto define o bar antes de consultar, e trocar de bar na mesma requisição dá erro.
- Sessão de um bar usada no endereço de outro vale como "não entrou".

### Consequências
- **Boa**, porque sair, desconectar e bloquear valem na hora e nada depende das chaves do Data Protection.
- **Boa**, porque a origem é conferida num lugar só, sem token em cada formulário.
- **Ruim**, porque não há recuperação de senha por e-mail nem segundo fator: quem administra gera outra senha pelo comando. Rever quando houver cadastro próprio de bares.
- **Ruim**, porque o limite de tentativas zera quando o servidor reinicia; aceitável com uma instância e um bar.

### Confirmação (G3)
SPEC-0009: teste que percorre todas as rotas e exige política declarada, testes da regra de origem e dos cookies, e teste de separação entre dois bares.

## Prós e Contras das Opções
| Critério (peso) | Código de sessão | Identity + cookie assinado + token | Provedor externo |
|---|---|---|---|
| Cancelar na hora (5) | 5 | 3 | 3 |
| Pouco código e poucas tabelas (4) | 4 | 2 | 2 |
| Recursos prontos de conta (2) | 1 | 5 | 5 |
| Sem serviço extra (4) | 5 | 5 | 1 |
| **Total ponderado** | **63** | **53** | **37** |

## Mais Informações
- Proteção automática por `Sec-Fetch-Site` e `Origin` no ASP.NET Core 11, com a regra passo a passo — https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-11.0 (consultado em 2026-12-24).
- OWASP: quem atende só navegadores atuais pode usar Fetch Metadata com o recuo para `Origin` — https://cheatsheetseries.owasp.org/cheatsheets/Cross-Site_Request_Forgery_Prevention_Cheat_Sheet.html (consultado em 2026-12-24).
- `Sec-Fetch-Site` está em todos os navegadores desde março de 2023 — https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Sec-Fetch-Site (consultado em 2026-12-24).
- Código de sessão aleatório e guardado no servidor — https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html (consultado em 2026-12-24).
- `PasswordHasher<T>` — https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.identity.passwordhasher-1?view=aspnetcore-10.0 (consultado em 2026-12-24).
- Relacionados: ADR-0001; substitui o ADR-0008; muda regras do ADR-0012 (credencial nos testes) e do ADR-0016 (dados da equipe).
