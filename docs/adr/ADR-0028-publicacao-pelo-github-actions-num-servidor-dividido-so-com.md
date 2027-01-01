---
id: ADR-0028
title: Publicação pelo GitHub Actions num servidor dividido, só com ferramentas grátis
status: proposed
origin: user
date: 2027-01-01
pillars: [entrega, resiliencia, segredos-dados]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: Testes das SPEC-0059, SPEC-0060 e SPEC-0061
---

# ADR-0028 — Publicação pelo GitHub Actions num servidor dividido, só com ferramentas grátis

## Contexto e Problema
O ADR-0025 previa um servidor novo só do Juker, publicação à mão e nenhum registro de imagens. Em 01/01/2027 Thomas decidiu usar o servidor que já paga, com mais de um app e um padrão só; publicar pelo GitHub Actions; e usar só ferramentas grátis, com um nome grátis no lugar do domínio comprado. O repositório do Juker hoje é público. Qual é o jeito mais seguro e simples de fazer isso?

## Direcionadores da Decisão
- Mensalidade nova igual a zero.
- Nada entra no ar sem o sim de Thomas.
- Uma chave roubada não pode dar o servidor.
- Uma pessoa sozinha entende e recupera tudo.

## Opções Consideradas
- O GitHub manda o código do commit, e o servidor busca a versão pronta
- O GitHub manda a imagem e os arquivos por SSH
- Um executor do GitHub dentro do servidor

## Resultado da Decisão
**Opção escolhida:** "o GitHub manda o código do commit, e o servidor busca a versão pronta", porque a chave guardada no GitHub só consegue pôr no ar o que já passou por PR e CI.

**Publicação:**
- Só commit da `main` com CI verde, com aprovação no ambiente `producao` do GitHub.
- A imagem fica no GHCR, pública como o código. O servidor não compila nem tem credencial do GitHub.
- A chave do GitHub é de uma conta sem poderes e só aceita publicar, voltar e situação.
- O registro do Actions é público: o servidor só devolve frases fixas.
- Segredos do Juker ficam só no `.env` do servidor. No GitHub ficam só a chave de publicar e o endereço do servidor.

**Servidor:**
- Um Caddy comum nas portas 80 e 443. Cada app tem pasta em `/srv/apps/<app>`, rede própria, banco sem porta e teto de memória.
- Serve qualquer nome apontado para o servidor, menos `nip.io` e `sslip.io`.
- O agente só entra no servidor quando Thomas pede, a cada vez, e nunca lê o `.env`.

**Cópia e vigia:**
- Cópia diária, provada antes de valer. O computador de Thomas busca; o servidor nunca envia.
- Um serviço grátis avisa quando o sinal do servidor para.

**Proteções grátis do GitHub, ligadas por Thomas:** proteção da `main` com os 10 checks, busca de segredos com bloqueio no envio, alertas de dependência e exigência de Actions fixadas.

**O que muda no que já foi aprovado:**

| Onde | Antes | Agora |
|---|---|---|
| ADR-0025 | sem publicação pela CI nem registro de imagens | pelo Actions, com GHCR |
| ADR-0025 | três serviços, com o Caddy do pacote na internet | o Caddy comum atende; o do pacote fica só por dentro |
| ADR-0016 | nenhum segredo no GitHub | a chave de publicar e o endereço do servidor |
| ADR-0018 | cópia fora do servidor levada à mão | busca diária e automática; até 48 horas de perda se o servidor sumir |
| SPEC-0006 | servidor novo, `cloud-init.yaml`, `publicar.sh`, `baixar-copia.sh`, domínio comprado, agente fora do servidor | SPEC-0059, SPEC-0060 e SPEC-0061 |
| SPEC-0006 | servidor só depois do teste da TV | o teste continua obrigatório antes de abrir num bar, mas não trava a publicação, porque o servidor já está pago |
| SPEC-0042 | três specs filhas | seis |

O resto do ADR-0025 continua valendo: Compose escrito à mão, `atualizar.sh` com volta sozinha, cópia antes de trocar e migrations compatíveis.

**Gatilhos para rever:**
- Cadastro de clientes, ou cópia em nuvem: cifrar as cópias antes, com a chave no cofre de Thomas.
- Primeiro bar pagante: domínio próprio, e segunda cópia fora.
- O repositório virar privado: a aprovação obrigatória some no plano grátis, e o servidor deixa de conseguir baixar o código e a imagem.
- Um segundo app de Thomas ganhar o próprio comando de publicar: avaliar um só para os dois.

### Consequências
- **Boa**, porque publicar e voltar viram um clique, com histórico
- **Boa**, porque um app com problema não enxerga o banco do outro
- **Boa**, porque a cópia que sai do servidor já foi aberta uma vez
- **Ruim**, porque a aprovação do GitHub vale para quem usa a conta de Thomas, e o agente usa essa conta; o que o segura é a regra de nunca aprovar no lugar dele
- **Ruim**, porque um servidor só: se ele parar, todos os apps param
- **Ruim**, porque o nome grátis depende de terceiros, e trocá-lo muda o QR Code da TV
- **Ruim**, porque o vigia roda no próprio servidor: bloqueio só no caminho de fora pode passar sem aviso

### Confirmação (G3)
Testes das três specs: chave que só aceita três pedidos, commit fora da `main` recusado, segredo fora do registro, redes separadas e cópia provada.

## Prós e Contras das Opções
| Critério (peso) | Servidor busca a versão | GitHub manda tudo por SSH | Executor no servidor |
|---|---|---|---|
| Estrago com a chave roubada (5) | 5 | 2 | 1 |
| Nada no ar sem o sim (5) | 5 | 5 | 4 |
| Poucas peças (4) | 4 | 4 | 2 |
| Erro visível na hora (3) | 5 | 5 | 5 |
| Custo zero (4) | 5 | 5 | 5 |
| **Total (de 105)** | **101** | **86** | **68** |

Pesos e notas são julgamento do agente.

## Mais Informações
Páginas lidas em 2027-01-01:
- Aprovação obrigatória no plano grátis só em repositório público: https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments
- Executor próprio desaconselhado em repositório público: https://docs.github.com/en/actions/reference/security/secure-use
- Actions grátis em repositório público: https://docs.github.com/en/billing/concepts/product-billing/github-actions
- GHCR grátis para pacote público: https://docs.github.com/en/billing/concepts/product-billing/github-packages
- Busca de segredos grátis em repositório público: https://docs.github.com/en/code-security/concepts/secret-security/about-secret-scanning
- Plano grátis do vigia, 20 verificações: https://healthchecks.io/pricing/
- Ubuntu 22.04 com suporte padrão até maio de 2027: https://ubuntu.com/about/release-cycle
- `duckdns.org` está na lista que isola um nome do outro: https://publicsuffix.org/list/public_suffix_list.dat

Relacionados: ADR-0016, ADR-0018 e ADR-0025.
