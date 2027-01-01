---
id: ADR-0028
title: Publicação pelo GitHub Actions num servidor dividido, só com ferramentas grátis
status: accepted
origin: user
date: 2027-01-01
pillars: [entrega, resiliencia, segredos-dados, observabilidade]
decision_makers: [thomas]
consulted: [claude]
informed: []
supersedes:
superseded_by:
enforced_by: Testes das SPEC-0059, SPEC-0060, SPEC-0061 e SPEC-0062
---

# ADR-0028 — Publicação pelo GitHub Actions num servidor dividido, só com ferramentas grátis

## Contexto e Problema
O ADR-0025 previa um servidor novo só do Juker, publicação à mão e nenhum registro de imagens. Em 01/01/2027 Thomas decidiu usar o servidor que já paga, com mais de um app e um padrão só; publicar pelo GitHub Actions; acompanhar a máquina e cada app pelo próprio computador; e usar ferramentas grátis. O repositório do Juker é público e continua assim. Qual é o jeito mais seguro e simples de fazer isso, e por onde ele cresce?

## Direcionadores da Decisão
- Mensalidade nova igual a zero.
- Nada entra no ar sem o sim de Thomas, nem por quem tiver a conta do GitHub.
- Uma chave roubada não dá o servidor.
- Uma pessoa sozinha entende e recupera tudo.
- Crescer sem refazer o que já existe.

## Opções Consideradas
- GitHub Actions, Docker Compose e Caddy, com cada versão assinada por Thomas
- Kamal 2
- Painel de hospedagem própria, como Coolify ou Dokploy
- Kubernetes leve (k3s) com Argo CD

## Resultado da Decisão
**Opção escolhida:** "GitHub Actions, Docker Compose e Caddy, com cada versão assinada por Thomas", porque aproveita o que já está testado, não deixa no servidor nenhum painel que mande nele e separa o sim de Thomas da conta do GitHub.

**Publicação:**
- Repositório público, com as máquinas grátis do GitHub. Máquina própria de CI nunca no servidor do ar nem ligada a repositório público.
- Uma versão é uma etiqueta `vX.Y.Z` assinada no computador de Thomas, com uma senha que só Thomas digita. Dentro dela vai o código exato da imagem. O comando que pede a senha roda de uma cópia que só o root troca, e não da pasta do código: quem muda o repositório não muda o que Thomas assina.
- Antes da senha, o comando mostra tudo o que mudou desde a última versão assinada, tirado do git. À parte, o que mexe no banco, na CI e em `deploy/`, que roda como root no servidor.
- Cada assinatura vale uma troca só. Assim, a chave guardada no GitHub não repõe uma versão que Thomas tirou do ar.
- Quem confere a assinatura é o servidor. O botão Approve do GitHub não entra: quem tem a conta clica nele, e o agente usa essa conta.
- A chave guardada no GitHub só pede três coisas: publicar uma versão assinada, voltar e situação.
- A imagem fica no GHCR, pública como o código, com o atestado de que saiu da CI da `main`. O servidor não compila nem tem credencial do GitHub.
- O registro do Actions é público: o servidor só devolve frases fixas.
- Segredos do Juker ficam só no `.env` do servidor e no cofre de Thomas.

**Servidor:**
- Um Caddy comum nas portas 80 e 443. Cada app tem pasta em `/srv/apps/<app>`, rede, banco sem porta, chave e teto de memória próprios.
- Nenhum login de desenvolvimento, chave privada ou agente mora no servidor.
- A chave SSH de Thomas tem senha. O agente só entra quando Thomas a abre, por 1 hora, e nunca lê o `.env`.
- A entrada, o painel e os programas do servidor se atualizam pelos arquivos da última versão assinada. Um clone só serve na primeira instalação.
- Sem bloqueio automático por endereço: num bar, todos os celulares chegam com o mesmo.

**Nome:** um nome próprio por produto, no Registro.br. Até a compra, serve um nome grátis.

**Cópia:** diária e provada antes de valer. Sai do servidor cifrada, para o Backblaze B2, com trava contra apagar; o computador de Thomas busca de lá. A chave que abre as cópias nunca vai ao servidor. Nenhuma cópia passa de 30 dias, como diz o aviso de privacidade.

**Painel e avisos:** Beszel no servidor, visto só por túnel SSH. Grafana Cloud confere o site de fora, e Healthchecks.io avisa quando a cópia não chega. Os três são grátis, e o site continua no ar sem eles.

**Proteções grátis do GitHub, ligadas por Thomas:** proteção da `main` com os 10 checks, busca de segredos com bloqueio no envio, alertas de dependência e exigência de Actions fixadas.

**Se vazar:**

| O quê | Consegue | Não consegue |
|---|---|---|
| a chave que o GitHub guarda | pôr no ar a última versão assinada, se ela ainda não entrou; voltar uma vez | versão sem assinatura ou já tirada do ar, terminal, arquivos, segredos |
| a conta do GitHub | mudar código; pedir a volta | pôr algo no ar sem a assinatura |
| a chave do B2 que está no servidor | gravar, esconder e forjar cópias do dia | ler, apagar, encurtar a trava ou mudar as que já foram |
| o servidor inteiro | o que está nele | ler ou apagar as cópias de fora |
| o computador de Thomas | enganar a próxima assinatura | assinar sem a senha |

**O que muda no que já foi aprovado:**

| Onde | Antes | Agora |
|---|---|---|
| ADR-0010 | no piloto, só avisos por webhook, com a exportação desligada | os mesmos avisos, mais o Grafana Cloud: primeiro a conferência de fora; logs e rastros depois, pelo gatilho |
| ADR-0016 | nenhum segredo no GitHub; cópia sem cifra numa máquina de Thomas | no GitHub, só a chave de publicar e o endereço do servidor; cópia cifrada antes de sair |
| ADR-0018 | cópia fora do servidor levada à mão | sai do servidor logo depois de feita; perda máxima de 24 horas mesmo se ele sumir |
| ADR-0019 | servidor de até €20 por mês | servidor já pago; gasto novo só o domínio, R$ 40 por ano |
| ADR-0025 | sem publicação pela CI nem registro de imagens; o Caddy do pacote na internet | Actions e GHCR; o Caddy comum atende, e o do pacote fica só por dentro |
| SPEC-0006 | servidor novo, `cloud-init.yaml` e `baixar-copia.sh`; o agente não entra no servidor; servidor só depois do teste da TV | isso passa para as SPEC-0059 a SPEC-0062, e ela fica com a conferência no servidor de verdade; o agente entra quando Thomas abre a chave; o teste da TV continua obrigatório antes de abrir num bar |
| SPEC-0042 | três specs filhas; publicação automática fora do escopo; nada no modo autônomo | sete; publicação pelo Actions com assinatura; as quatro novas podem ser construídas no modo autônomo |

O resto do ADR-0025 continua valendo: Compose escrito à mão, `atualizar.sh` com volta sozinha, cópia antes de trocar e migrations compatíveis.

**Por onde cresce:**

| Sinal | Próximo passo |
|---|---|
| processador ou memória acima de 70% no pico por 2 semanas | servidor maior, no mesmo desenho |
| o banco disputa a máquina com os apps | Postgres em outro servidor, ou gerenciado |
| parar 2 segundos na troca, ou com um servidor fora, deixa de ser aceitável | dois servidores de app, com Kamal; antes, rever o Juker, que hoje é um processo só |
| 3 servidores ou mais, mais de 10 serviços, ou várias pessoas publicando | Kubernetes gerenciado com Argo CD |

As mesmas imagens, versões assinadas e cópias servem em todos os passos.

**Gatilhos para rever:**
- O repositório virar privado: o servidor deixa de baixar código e imagem, e somem proteções grátis do GitHub.
- Segundo app no ar, ou um problema que `docker compose logs` não explique: logs e rastros no Grafana Cloud.
- Vontade de ver o painel pelo celular, ou primeiro bar pagante: Cloudflare na frente, com o domínio próprio.
- Cadastro de clientes: rever cópias, prazos e aviso de privacidade.

### Consequências
- **Boa**, porque nem a conta do GitHub nem uma chave roubada põem algo no ar sem a senha de Thomas
- **Boa**, porque um app com problema não enxerga o banco do outro
- **Boa**, porque quem invadir o servidor não lê nem apaga as cópias de fora
- **Boa**, porque o próximo app copia a receita e muda o nome
- **Ruim**, porque quem tomar o computador de Thomas, ou o agente que roda nele com a mesma conta, ainda pode enganar a assinatura, mudando o que a tela mostra; só uma chave física ou outro aparelho fecharia isso
- **Ruim**, porque perder a chave que abre as cópias é perder as cópias; por isso ela fica em dois lugares
- **Ruim**, porque um servidor só: se ele parar, todos os apps param
- **Ruim**, porque são três contas grátis a mais, que podem mudar de regra
- **Ruim**, porque a consulta pública do Registro.br mostra o nome de quem registrou

### Confirmação (G3)
Testes das quatro specs: versão sem assinatura, renomeada ou com a imagem trocada é recusada; a chave do GitHub só faz três pedidos; segredo não aparece no registro; um app não alcança o banco do outro; a cópia abre antes de valer; o painel não lê a configuração dos contêineres.

## Prós e Contras das Opções
| Critério (peso) | Actions e Compose, com assinatura | Kamal 2 | Coolify ou Dokploy | k3s com Argo CD |
|---|---|---|---|---|
| Estrago com conta ou chave roubada (5) | 5 | 3 | 1 | 3 |
| Nada no ar sem o sim (5) | 5 | 3 | 3 | 3 |
| Uma pessoa entende e recupera (5) | 4 | 4 | 3 | 1 |
| Custo zero, com folga de memória (4) | 5 | 5 | 3 | 2 |
| Caminho de crescimento (3) | 3 | 4 | 2 | 5 |
| **Total (de 110)** | **99** | **82** | **53** | **58** |

Pesos e notas são julgamento do agente. O que pesou:
- **Kamal 2:** troca sem nenhuma pausa, mas o acesso dele ao Docker por SSH equivale ao do root. É o segundo colocado e o próximo passo.
- **Coolify e Dokploy:** um painel na internet que manda no servidor, com falhas críticas publicadas em 2026.
- **k3s com Argo CD:** de 1,6 a 2,2 GB de memória antes do primeiro app, sem ganho com um servidor só.

## Mais Informações
Páginas lidas em 2027-01-01:
- Ambientes, segredos e aprovação por plano: https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments
- Máquina própria de CI desaconselhada em repositório público: https://docs.github.com/en/actions/reference/security/secure-use
- Actions e GHCR grátis para o que é público: https://docs.github.com/en/billing/concepts/product-billing/github-actions e https://docs.github.com/en/billing/concepts/product-billing/github-packages
- Atestado de origem, grátis em repositório público: https://github.com/actions/attest-build-provenance
- Etiqueta assinada com chave SSH: https://git-scm.com/docs/git-config
- Kamal: https://kamal-deploy.org/docs/commands/deploy/
- Falhas críticas: https://github.com/coollabsio/coolify/security/advisories, https://github.com/Dokploy/dokploy/security/advisories e https://github.com/argoproj/argo-cd/security/advisories
- Backblaze B2, 10 GB grátis, trava e poderes de cada chave: https://www.backblaze.com/cloud-storage/pricing, https://www.backblaze.com/docs/cloud-storage-object-lock, https://www.backblaze.com/docs/cloud-storage-application-key-capabilities e https://www.backblaze.com/apidocs/b2-create-key
- Beszel: https://beszel.dev/guide/security; o filtro que ele indica para o Docker: https://beszel.dev/guide/environment-variables
- Grafana Cloud, plano grátis e conferência a partir de São Paulo: https://grafana.com/pricing/ e https://grafana.com/docs/grafana-cloud/testing/synthetic-monitoring/create-checks/public-probes/
- Healthchecks.io, 20 verificações grátis: https://healthchecks.io/pricing/
- Registro.br, R$ 40 por ano: https://registro.br/ajuda/pagamento-de-dominio/
- Ubuntu 22.04 com suporte padrão até maio de 2027: https://ubuntu.com/about/release-cycle

Ensaiado nesta máquina em 01/01/2027: etiqueta assinada, renomeada e adulterada no Ubuntu 22.04 e no 24.04; o painel com dois apps de exemplo, usando 35 MB; e o Caddy comum com 150 celulares e nenhum erro.

Relacionados: ADR-0010, ADR-0016, ADR-0018, ADR-0019 e ADR-0025.
