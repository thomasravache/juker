---
id: SPEC-0060
title: Publicar pelo GitHub Actions com assinatura e volta
tier: full
type: foundation
user_facing: false
security: [acesso, integracao]
status: implemented
created: 2027-01-01
parent: SPEC-0042
depends_on: [SPEC-0059]
consumes_contract: []
contract_version: 1
# breaking: "o que quebra para consumidores e como migrar"   # só se houver quebra; vai para o PR e pede `!` no título
touches: [.github/workflows/**, AGENTS.md, deploy/**, docs/operations.md, docs/ci.md, tests/Juker.CiTests/Juker.CiTests.csproj, tests/Juker.CiTests/Publishing/**, tests/Juker.CiTests/Server/**, tests/Juker.CiTests/Tooling/**, tests/Juker.CiTests/Workflows/**, tests/Juker.IntegrationTests/Package/**]
adrs: [ADR-0016, ADR-0025, ADR-0028]
external: []
size: M
approved_by: thomas
approved_at: 2027-01-01
approved_via: chat
approved_contract: sha256:a0528693e97dd15b6d4e3b59cc73d457a585c1b7414b58c42dd5e84029efeafa;emendas=0
---

# SPEC-0060 — Publicar pelo GitHub Actions com assinatura e volta

## 1. Visão Geral
Quando uma mudança entra na `main` com a CI verde, a versão fica pronta no GitHub. Para pôr no ar, Thomas roda um comando no próprio computador, lê o que vai mudar e digita uma senha. O GitHub Actions leva a versão, e o servidor só aceita se a assinatura for de Thomas. Ele copia o banco, troca a versão e volta sozinho para a anterior se a nova falhar. Voltar é um botão no GitHub.

## 2. Motivação & Escopo
**Motivação:** Thomas pediu a publicação pelo GitHub Actions. Hoje ela depende de scripts com uma conta que manda no servidor inteiro. E o Approve do GitHub não prova que foi Thomas: o agente usa a mesma conta.

**Objetivos (dentro do escopo):**
- Comando `publicar` no computador: mostra o que entra, assina a versão e chama o Actions.
- Workflow `publicar.yml`, com um comando só por SSH.
- Imagem no registro do GitHub (GHCR), só depois da CI verde, com atestado de origem.
- Porteiro no servidor, que confere a assinatura e serve para qualquer app.
- Limpeza das imagens antigas do app a cada publicação.

**Não-objetivos (fora do escopo):**
- Publicar sem a pessoa, ambiente de teste no ar e troca sem nenhuma pausa: a pausa medida foi de 1,8 s.
- Publicar os outros apps do servidor.
- Mudar o `CHANGELOG.md` ao publicar: o próximo PR de versão troca `[Unreleased]` pelo número e pela data.
- Guardar no GitHub qualquer segredo do Juker.

## 3. Dependências
- **Implementações necessárias:** SPEC-0059 — conta `publicador`, pasta `/srv/apps/juker` e entrada.
- **Contratos consumidos:** N/A
- **Pré-requisitos externos:** nenhum para construir e testar. Para usar, com o roteiro: no GitHub, o ambiente `producao` só para a `main`, com os segredos e o endereço do site, a variável `PUBLISH_IMAGE`, o pacote da imagem aberto ao público, porque ele nasce fechado, e a proteção da `main`; no computador, o `gh` do repositório oficial, numa pasta do root.

## 4. Decisão Arquitetural
**Contexto:** ADR-0028. O job `image` do `ci.yml` já publica no GHCR quando `PUBLISH_IMAGE` é `true`, e só roda depois de todos os outros. O `atualizar.sh` já copia, troca e volta.

**Decisão:** a versão é uma etiqueta do git assinada com uma chave SSH que só serve para isso, guardada fora do `~/.ssh` e nunca posta no agente de chaves. O comando que assina é instalado fora da pasta do código, em nome do root, só usa programas de pastas do root e trabalha num clone novo. O GitHub manda só o número da versão. O servidor busca a etiqueta, confere a assinatura com uma chave pública que é do root e chama o `atualizar.sh`.

**Justificativa:** com a chave do GitHub, ou com a conta inteira, ninguém põe no ar o que Thomas não assinou. O servidor não precisa de credencial do GitHub, porque o repositório e a imagem são públicos. A assinatura fica no lugar do Approve, e continua sendo um passo só.

**Desvio do padrão existente:** o ADR-0025 proibia publicar pela CI e usar registro de imagens. O ADR-0028 muda as duas regras.

**Alternativas descartadas:** só o Approve do GitHub (vale para quem tem a conta); mandar a imagem e o `compose.yaml` pela conexão (quem tivesse a chave mandaria no servidor); uma máquina de CI dentro do servidor (o GitHub desaconselha em repositório público); o servidor buscar versões sozinho (ninguém vê na hora se deu errado).

**ADRs:** ADR-0016, ADR-0025 e ADR-0028.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** da senha digitada ao site no ar, até 5 minutos; voltar, até 2.
- **Segurança:** ver 6.2. Toda Action fixada pelo código do commit.
- **Privacidade e dados pessoais:** o registro do Actions é público neste repositório. O porteiro só devolve as frases da tabela; o detalhe fica no servidor, em `/var/log/publicar-app`, por 30 dias.
- **Disponibilidade e resiliência:** uma publicação por vez, com trava no servidor. Conexão que cai no meio não interrompe a troca. Com menos de 5 GB livres, recusa antes de começar.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** zero: Actions, GHCR e atestado são grátis para repositório e pacote públicos (páginas do GitHub lidas em 2027-01-01).

## 6. Artefato A — Contrato
**Interface:** o comando `publicar` no computador, `.github/workflows/publicar.yml` e dois programas no servidor

```text
nesta máquina
  sudo install -m 755 deploy/servidor/publicar.sh /usr/local/bin/publicar      só na primeira vez
  publicar criar-chave [segunda via]      cria a chave da assinatura, com senha, em ~/.config/publicar/, ou põe lá a segunda via
                            que está no cofre; mostra a linha pública
  publicar atualizar        troca este programa pelo da última versão assinada; pede a senha do sudo
  publicar juker
    0. baixa um clone novo do GitHub; na primeira vez pergunta o repositório e a conta do GitHub,
       e guarda em ~/.config/publicar/juker.conf
    1. mostra o que mudou desde a última versão assinada que está na main: uma linha por commit da linha principal,
       com ou sem PR (de um merge, o título do PR, que está no corpo do commit); e à parte o que mexe no banco,
       em .github/ e em deploy/, que roda como root no servidor
    2. confere: CI verde no commit; a imagem saiu do ci.yml, da main e desse commit, pelo atestado do GitHub;
       e ela baixa sem conta
    3. sugere o número pelo maior tipo entre os títulos: quebra = maior, feat = menor, o resto = correção;
       sempre acima de qualquer etiqueta que exista; a primeira é v1.0.0; Enter aceita
    4. pede a senha, cria a etiqueta e confere a própria assinatura
    5. envia a etiqueta, chama o publicar.yml, espera e mostra a frase do servidor
    nada novo: diz, e pergunta se é para pôr a mesma no ar de novo, com o número seguinte e a senha; Enter = não
    saída: 0 = no ar | 1 = nada foi publicado, com o motivo | 3 = não ficou pronta, e a de antes continua no ar
           4 = precisa de você: nenhuma ficou pronta, o site não respondeu de fora ou a conexão falhou no meio

a etiqueta vX.Y.Z tem na mensagem:   imagem: ghcr.io/thomasravache/juker@sha256:<64 letras>

publicar.yml   só à mão, a partir da main: acao = publicar (com a versão) | voltar | situacao
  ambiente `producao`, só da main; uma por vez, sem cancelar a que já começou
  um comando por SSH, que só escreve no registro uma frase da tabela: o erro do próprio ssh mostraria o endereço;
  e depois a conferência de fora: / e /privacidade dão 200; /health/ready dá 404
  do ambiente: os segredos PUBLICAR_CHAVE, PUBLICAR_SERVIDOR (conta, endereço e porta) e PUBLICAR_KNOWN_HOSTS,
  e a variável PUBLICAR_SITE, com o endereço do site

no servidor, a linha da chave do `publicador`:
  restrict,command="/usr/local/bin/porteiro juker" ssh-ed25519 ...
o porteiro lê o pedido, e só estes passam para `sudo /usr/local/sbin/publicar-app <app>`:
  publicar vX.Y.Z | voltar | situacao

/etc/apps/<app>/app.conf       repositório e imagem do app                                  (do root)
/etc/apps/<app>/assinantes     a chave pública de quem assina                               (do root)
/var/lib/publicar-app/<app>/   a versão no ar, a última que chegou ao passo 6, a anterior e os arquivos dela    (do root)

publicar-app <app> publicar vX.Y.Z
  1. espaço, e a trava da pasta do app, a mesma da cópia das 04:30
  2. busca a etiqueta e a main no repositório de app.conf
  3. confere: assinatura de quem está em assinantes; o nome gravado dentro da etiqueta é o pedido;
     o commit está na main; a imagem é a de app.conf; a versão é maior que a última que chegou ao passo 6,
     e por isso cada assinatura vale uma troca só
  4. baixa a imagem pelo código gravado na etiqueta
  5. confere os arquivos de deploy/ desse commit: o Compose os aceita, e o Caddy aceita o site junto com os outros
  6. guarda os arquivos de agora e põe os novos; .env, .versao-anterior e copias/ nunca são tocados;
     uma troca cortada no meio não refaz a guarda
  7. atualizar.sh <imagem>; se falhar, voltam os arquivos do passo 6, e a imagem anterior sobe de novo com eles
  8. copia o site.caddy para a entrada e a recarrega; só aqui a de antes vira a anterior, e as outras imagens do app saem
publicar-app <app> voltar      os passos 1, 6, 7 e 8 com a imagem e os arquivos guardados da anterior, sem o GitHub
saída: 0 = feito | 1 = recusado, e nada mudou | 3 = não ficou pronta, e a de antes continua no ar | 4 = nenhuma ficou pronta

atualizar.sh   passa a sair com 3 quando a anterior voltou e com 4 quando nenhuma ficou pronta; no resto, 1 como hoje
```

| Resultado | Frase |
|---|---|
| no ar, por publicar ou voltar | `Versão v1.2.0 no ar.` |
| já estava | `A versão v1.2.0 já está no ar.` |
| não ficou pronta | `A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.` |
| nenhuma ficou pronta | `Nenhuma versão ficou pronta. Entre no servidor.` |
| no ar, mas a conferência de fora falhou | `Versão v1.2.0 no ar, mas o site não respondeu de fora.` |
| conexão que falha, ou resposta fora desta tabela | `Não sei o que aconteceu no servidor. Peça a situação.` |
| pedido estranho | `Pedido recusado.` |
| sem `.env`, `app.conf` ou `assinantes` | `Falta preparar o servidor. Nada mudou.` |
| GitHub fora do ar | `Não consegui falar com o GitHub. Nada mudou.` |
| versão que não existe | `Essa versão não existe.` |
| sem assinatura, de outra chave, renomeada, adulterada ou de outro app | `Essa versão não tem a assinatura de quem publica.` |
| commit fora da main | `Essa versão não está na main.` |
| não é maior que a última que chegou ao passo 6 | `Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar.` |
| imagem que não baixa | `Não consegui baixar a imagem dessa versão. Nada mudou.` |
| Compose ou Caddy recusa os arquivos | `Os arquivos dessa versão têm um erro. Nada mudou.` |
| cópia do banco falhou | `A cópia do banco falhou. Nada mudou.` |
| pouco espaço | `Menos de 5 GB livres. Nada mudou.` |
| outra em andamento | `Já há uma publicação ou uma cópia em andamento.` |
| voltar sem anterior | `Não há versão anterior.` |
| situação | `No ar: v1.2.0. Anterior: v1.1.0.`, `No ar: v1.1.0. Não há anterior.` ou `Nada no ar ainda.` |
| situação, depois de uma troca cortada no meio | `A última troca foi cortada no meio. Publique de novo, ou use voltar.` |

No computador:
- O `publicar` só assina num terminal de verdade, e a senha é digitada a cada vez.
- Ele só usa programas de pastas do root, inclusive o `bash` e o `gh`, e nenhuma configuração do git, nem a da pessoa nem a da pasta do código. O endereço do GitHub é fixo nele. O ambiente é limpo para ele e para cada programa que ele chama, sem confiar em nenhuma variável.
- Ele usa a conta do GitHub guardada para o app e não troca a que está ativa no `gh`.
- Etiqueta sem a assinatura certa, ou fora da `main`, não conta na comparação, e ele avisa que ela existe. Os títulos saem sem caracteres de controle.
- Instalado diferente do que está na última versão assinada: ele avisa e continua com o instalado.

No servidor:
- `preparar-servidor.sh` ganha o passo 7: põe os dois programas e pergunta o repositório e a imagem do app, a chave pública de quem assina e a do GitHub. Uma publicação nunca troca esses programas.
- Depois da primeira publicação, `preparar-servidor.sh` só roda de dentro de `/srv/apps`, onde está o que veio de uma versão assinada.
- Voltar não pede assinatura: só existe para a versão anterior, que já foi assinada, e uma vez só. Para pôr de novo a que saiu, a pessoa assina o mesmo código com o número seguinte.
- Um site com erro nunca chega à entrada, que é de todos os apps.
- Sem GitHub, a pessoa roda `sudo publicar-app juker voltar`.
- Para outro app usar o mesmo caminho, o repositório dele tem `deploy/` com um `atualizar.sh <imagem>`, com as mesmas saídas, e um `site.caddy`. O serviço que atende tem o nome do app.

No repositório:
- No `ci.yml`, o job `image` passa a atestar a origem da imagem quando publica. Só ele ganha `id-token: write` e `attestations: write`.
- O `publicar.sh` da SPEC-0006 dá lugar a este, que não leva imagem nem arquivos por SSH. O `cloud-init.yaml` sai junto.
- `AGENTS.md` deixa de dizer que não há registro de imagens nem publicação automática.
- `docs/operations.md` ganha "Ligar a publicação" e "Publicar e voltar". A chave do GitHub é criada no computador da pessoa, mandada com `gh secret set` sem aparecer na tela, e o arquivo é apagado. O texto lembra: só com o bar fechado e, se faltar luz no meio, publicar de novo.

**Design:** N/A — sem interface

**Arquivos/módulos afetados:** ver `touches` no frontmatter.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Publicar | versão assinada pelo `publicar` | no ar; dados e `.env` iguais; só ficam a imagem atual e a anterior | IT-01 |
| O que vai entrar | merges do GitHub, commit direto, quebra, só correção | tudo listado pelo título do PR, com banco, `deploy/` e `.github/` à parte; número certo | UT-02 |
| Nada novo | Enter; "sim" | não faz nada; a mesma, com o número seguinte e a senha | UT-02 |
| Computador novo | segunda via da chave | a mesma lista de antes, e o servidor aceita | UT-05 |
| Outra conta ativa no `gh` | a do app não é a ativa | usa a do app; a ativa continua a mesma | UT-05 |
| Programa antigo | instalado diferente; `publicar atualizar` | avisa e continua; instala o da última assinada | UT-05 |
| Não pode assinar | CI vermelha ou rodando; imagem sem atestado ou fechada ao público; senha errada; sem terminal | nada é enviado, com o motivo | UT-04 |
| Resposta do servidor | no ar; não ficou pronta; nenhuma pronta; sem resposta de fora; conexão que falha | a frase e a saída de cada uma | UT-06, UT-07 |
| Versão que não fica pronta | imagem que nunca responde; `compose.yaml` que não sobe | a anterior no ar com os arquivos dela; saída 3; os outros sites não caem | IT-02 |
| Nenhuma fica pronta | a nova e a anterior quebradas | a frase da tabela; saída 4 | IT-02 |
| Voltar | depois de duas publicações; depois de uma que não subiu; de novo; sem anterior | a anterior no ar, nos dois primeiros; recusa nos outros | IT-02 |
| A mesma versão de novo | depois de voltar; o mesmo código com número novo | recusa; no ar | IT-02 |
| Conexão cai no meio | SSH cortado no passo 7 | a troca termina | IT-02 |
| Falta luz no meio | o programa morto depois do passo 6, e a seguinte não sobe | a anterior no ar, com os arquivos dela | IT-02 |
| Versão recusada | cada recusa da tabela de frases | a frase dela, e nada muda | IT-03 |
| Preparar de um clone | depois da primeira publicação | recusa e diz qual usar | IT-01 |
| Gatilhos e permissões | os arquivos dos workflows | só à mão, da `main`; permissões mínimas; atestado só quando publica | UT-01 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | com a chave do GitHub, pedir terminal, túnel, sftp ou `publicar v1.0.0; id` | recusado sem executar nada; o pedido certo passa | v5.0.0-1.2.5 | UT-03, IT-04 |
| AB-02 | acesso | com a conta do GitHub, publicar sem a senha: etiqueta sem assinatura, de outra chave, com a imagem trocada ou trazida de outro app | `Essa versão não tem a assinatura de quem publica.` | ADR-0028 | IT-03 |
| AB-03 | acesso | com a conta do GitHub, pôr de volta uma versão com falha conhecida: pelo nome dela, com um nome novo, voltando várias vezes ou repondo a que Thomas acabou de tirar | recusada; no máximo, uma versão para trás | ADR-0028 | IT-02, IT-03 |
| AB-04 | integracao | trocar no GHCR a imagem da `main` antes da assinatura, por um workflow de outro ramo, que também atesta | só vale o atestado do `ci.yml`, da `main` e desse commit | ADR-0028 | UT-04 |
| AB-05 | integracao | PR de um estranho tenta ler os segredos ou publicar | o workflow não roda em PR, e os segredos só existem no ambiente da `main` | ADR-0016 | UT-01 |
| AB-06 | integracao | achar segredo, endereço ou registro do Juker no Actions, que é público | só as frases da tabela, mesmo quando a troca ou a conexão falha | v5.0.0-16.2.5 | UT-07, IT-02 |
| AB-07 | acesso | mudar no repositório, na configuração do git, no `PATH`, nas variáveis ou nas funções da pessoa o que pede a senha e o que é assinado | nada disso é usado | ADR-0028 | UT-05 |
| AB-08 | acesso | esconder uma mudança da lista: etiqueta sem assinatura depois dela, commit direto na `main` ou código de terminal no título | ela aparece, e a etiqueta vira aviso | ADR-0028 | UT-02 |
| AB-09 | acesso | pôr em `deploy/`, com um título inocente, algo que rode como root no servidor | os arquivos de `deploy/` e de `.github/` que mudam saem à parte, antes da senha | ADR-0028 | UT-02 |
| AB-10 | acesso | uma publicação troca sem querer o porteiro, a chave de quem assina ou o `.env` | os três ficam fora da pasta trocada | ADR-0028 | IT-01 |

### 6.3 Propriedades
Nenhuma — o porteiro aceita três formas de pedido, e as recusas estão escritas no UT-03.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — `InterruptedScriptsTests`, `RunningPackageTests` e `FirstInstallTests` já prendem o `atualizar.sh`. Só duas saídas mudam: quando a anterior volta, de 1 para 3; quando nenhuma fica pronta, de 1 para 4. Os testes do `publicar.sh` antigo e do `cloud-init.yaml` saem junto com eles.

### 7.2 Testes Unitários
- **UT-01** — Dados `publicar.yml` e `ci.yml`, quando lidos, então `publicar.yml` só dispara à mão, só usa o ambiente `producao` a partir da `main`, tem `concurrency` sem cancelar e nenhuma permissão além das mínimas; os segredos só aparecem no passo do SSH; toda Action tem código de 40 letras; o atestado só roda quando a imagem é publicada; e só o job `image` tem permissão de escrever pacote, identidade e atestado.
- **UT-02** — Dados repositórios locais com merges de vários tipos no formato do GitHub, um commit direto na `main`, uma etiqueta sem assinatura e de número alto depois de uma mudança, um título com código de terminal e mudanças no banco, em `deploy/` e em `.github/`, quando `publicar` prepara a versão, então tudo aparece, pelo título do PR e não pelo nome do ramo; o que pede atenção sai à parte; e o número segue o maior tipo e passa de qualquer etiqueta. Sem nada novo, só assina de novo se a pessoa disser que sim.
- **UT-03** — Dados pedidos certos e adulterados (`;`, `$()`, quebra de linha, `v1.0`, `v01.0.0`, palavra a mais, vazio), quando o porteiro os lê, então só os três certos passam.
- **UT-04** — Dados um `gh` falso com CI vermelha, CI rodando e atestado recusado, um registro que pede conta, uma senha errada e uma entrada que não é terminal, quando `publicar` roda, então nenhuma etiqueta é enviada, nenhum workflow é chamado e a frase diz o motivo; e o atestado é pedido com o `ci.yml`, a `main` e o commit que vai ser assinado.
- **UT-05** — Dados uma pasta de código e um `~/.gitconfig` que trocam o programa de assinatura, um `gh`, um `git` e um `bash` estranhos no `PATH` da pessoa, as variáveis `BASH_ENV` e `GIT_CONFIG_COUNT`, uma função `git` exportada, outra conta ativa e uma `main` com outro `publicar.sh`, quando o `publicar` instalado roda, então nada disso é usado, a etiqueta sai com a chave certa e pela conta do app, e a conta ativa continua a mesma; `publicar atualizar` instala o da última versão assinada, e não o da `main`; e, noutra pasta pessoal, a segunda via da chave mostra a mesma lista.
- **UT-06** — Dadas as respostas do workflow, quando `publicar` as recebe, então mostra a frase e sai com 0 no ar, 3 quando a de antes continua e 4 quando nenhuma ficou pronta, o site não respondeu de fora ou a conexão falhou.
- **UT-07** — Dados o passo do SSH do `publicar.yml` e um `ssh` falso que responde certo, responde um texto estranho e falha mostrando o endereço, quando o passo roda, então só sai uma frase da tabela.

### 7.3 Testes de Integração
- **IT-01** — Dados o pacote no ar em `v1.0.0`, um repositório e um registro de imagens locais, quando o `publicar` de verdade assina `v1.1.0` com a senha digitada num terminal simulado e `publicar v1.1.0` roda, então ela responde, o que ela mudou no `site.caddy` aparece pela entrada, uma linha gravada antes continua lá, `.env`, porteiro e `assinantes` têm os mesmos bytes e só ficam as imagens das duas; e `preparar-servidor.sh` de um clone é recusado.
- **IT-02** — Dada `v1.0.0` no ar, quando chega uma versão assinada que nunca fica pronta, e depois outra com um `compose.yaml` que não sobe, então `v1.0.0` responde de novo com os arquivos dela, a saída é 3, a resposta é só a frase da tabela e um segundo site na entrada não cai; com a anterior também quebrada, a saída é 4; com a conexão cortada no meio de uma boa, a troca termina; com o programa morto depois do passo 6, a próxima que não sobe ainda volta para a `v1.0.0`, com os arquivos dela; `voltar`, também depois de uma que não subiu, põe a anterior no ar; um segundo `voltar` e a versão que saiu são recusados, e o mesmo código com número novo entra.
- **IT-03** — Dadas etiquetas que não existem, sem assinatura, de outra chave, com a mensagem adulterada, antiga com nome novo, antiga com o próprio nome, de outro app, fora da `main`, sem imagem, com `compose.yaml` torto e com site torto, mais um servidor sem `assinantes`, o GitHub fora do ar, a cópia do banco falhando, 4 GB livres e uma segunda publicação durante a primeira, quando pedidas, então cada uma é recusada com a frase dela, a versão no ar não reinicia, o segundo site não cai, e a assinada certa passa.
- **IT-04** — Dado um SSH de verdade num contêiner com a linha de chave que o `preparar-servidor.sh` escreve, quando a chave pede terminal, `-L`, `-R`, sftp e outro comando, então tudo é recusado; `situacao` funciona.

### 7.4 Testes de Contrato
- N/A — nenhuma spec consome este contrato.

### 7.5 Testes E2E
- N/A — nenhuma jornada de tela muda; depois de publicar, o workflow confere o site de fora.

### 7.6 Outros
- `actionlint` e `shellcheck` sem aviso, pelos comandos de `tools/ci`.
- **No servidor de verdade, com a pessoa (lista da SPEC-0006):** publicar, publicar outra, voltar e pôr a última no ar de novo; pedir uma versão sem assinatura e ver a recusa; e o smoke de `JUKER_E2E_BASE_URL`.

**Dublês e dados de teste:** repositório git local, registro de imagens local e `gh` falso no lugar do GitHub. O endereço do GitHub e as pastas de programas ficam fixos no começo do `publicar`, e os testes instalam uma cópia dele com outros. As chaves dos testes são sorteadas a cada vez.

**Ambiente de execução:** local com Docker e CI. Nenhum teste toca o GitHub nem o servidor de verdade.

## 8. Plano de Rollout
- **Estratégia:** nada publica até a pessoa criar o ambiente, as duas chaves e ligar `PUBLISH_IMAGE`. Sem elas, `publicar` para e diz o que falta.
- **Dados/schema:** N/A — o Juker aplica as próprias migrations ao subir, sempre compatíveis com a versão anterior.
- **Compatibilidade:** N/A
- **Observabilidade:** cada publicação fica no histórico de implantações do GitHub, na lista de versões do repositório e no servidor.
- **Rollback:** botão "voltar" no GitHub, ou `sudo publicar-app juker voltar` no servidor. Desligar tudo: apagar a linha da chave no servidor.
- **Etapas de migração/coexistência:** N/A

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: servidor**
- [x] Red: UT-03, IT-02, IT-03 e IT-04, com a tag `SPEC-0060:<ID>`, falhando pelo motivo certo
- [x] Green: porteiro, `publicar-app`, as saídas do `atualizar.sh` e o passo 7 do `preparar-servidor.sh`
- [x] Refactor e validação (G2/G3)

**Fase 2: computador**
- [x] Red: UT-02, UT-04, UT-05 e IT-01, com a tag `SPEC-0060:<ID>`, falhando pelo motivo certo
- [x] Green: `publicar.sh` novo
- [x] Refactor e validação (G2/G3)

**Fase 3: GitHub Actions e roteiro**
- [x] Red: UT-01, UT-06, UT-07 e o `OperationsGuideTests`, com a tag `SPEC-0060:<ID>`, falhando pelo motivo certo
- [x] Green: `publicar.yml`, o atestado no `ci.yml`, `docs/operations.md`, `docs/ci.md` e `AGENTS.md`; saem o `publicar.sh` antigo e o `cloud-init.yaml`
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6: N/A, a conferência no servidor de verdade é da SPEC-0006, com a pessoa
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — b92c251 | 2027-01-01 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 5/14: it_produto exit 0 (verde: duration: 4s 813ms); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 4s 564ms); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 24 aviso(s)) — 4511c94 | 2027-01-01 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:46.54); suítes afetadas 5/14: it_produto exit 0 (duration: 4s 769ms); pacote exit 0 (duration: 15m 36s 687ms); arquitetura exit 0 (duration: 3s 981ms); ci exit 0 (duration: 1m 28s 079ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 23 aviso(s)); lint exit 0 () — 55878ff | 2027-01-02 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 571ms) — 55878ff | 2027-01-02 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: revisor independente: APPROVED em 55878ff, na terceira rodada; ACH-01 a ACH-08, ACH-10 a ACH-16 resolvidos; ACH-09 aceito como está; ACH-17 a ACH-19, minor, seguem para uma spec pequena; depois da revisão só mudou o teto de tempo de um job da CI — adb5d67 | 2027-01-02 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:01:01.45); test exit 0 (duration: 20m 23s 405ms); test_integration exit 0 (duration: 19m 31s 619ms); test_e2e exit 0 (duration: 7m 42s 030ms); arch_test exit 0 (duration: 3s 819ms); security_scan exit 0 ([90m3:42AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 31e2edf | 2027-01-02 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2027-01-02 |
| G6 Deploy | N/A | não há servidor no ar; o deploy depende da pessoa, na SPEC-0006 | 2027-01-02 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — e878938 (árvore suja) | 2027-01-02 |

### Histórico de reprovações
- G4 FAIL 2027-01-02 — rodada 1 em d6a2525: 2 major e 10 minor (ACH-01 a ACH-12) — 685f4fa
- G4 FAIL 2027-01-02 — rodada 2 em 4cad079: 1 major e 3 minor (ACH-13 a ACH-16); os achados da rodada 1 confirmados como resolvidos — 685f4fa
- G4 PASS 2027-01-02 — depois de 2 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2027-01-02T01:53:53Z | review | major | servico-orfao | publicar-app.sh: serviço que só existe na versão recusada, ou na que saiu, continua rodando depois da volta, do voltar e das publicações seguintes | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | vermelho em 281fcdc, verde em a28f5c8; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-02 | 2027-01-02T01:53:53Z | review | major | comportamento-sem-teste | publicar-app.sh: nenhum teste prova que o site volta quando a versão nova estraga o banco; trocar o compose up da volta por nada deixa a suíte verde | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | falha com o defeito plantado e passa sem ele, em 281fcdc; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-03 | 2027-01-02T01:53:53Z | review | minor | primeira-sem-saida | publicar-app.sh: uma primeira versão com o banco quebrado faz todas as seguintes serem recusadas na cópia do banco | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | vermelho em 281fcdc, verde em a28f5c8; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-04 | 2027-01-02T01:53:53Z | review | minor | acesso-alargado | preparar-servidor.sh: linha antiga e sem restrição no authorized_keys do publicador sobrevive ao passo 7, e aquela chave abre um terminal | teste:tests/Juker.IntegrationTests/Package/PublisherSetupTests.cs | vermelho em 0605a53 e 972ad9c, verde em f73c2a5 e 68c7143; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-05 | 2027-01-02T01:53:54Z | review | minor | teste-que-nao-prova | nenhum teste segura que o registro de publicar-app não recebe valor do .env | teste:tests/Juker.IntegrationTests/Package/RefusedVersionTests.cs | falha com o defeito plantado e passa sem ele, em 281fcdc; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-06 | 2027-01-02T01:53:54Z | review | minor | regra-sem-teste | publicar-app.sh: a condição de recarregar a entrada depois de uma troca cortada não tem teste | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | a condição saiu do código; falha com o defeito plantado e passa sem ele, em 55878ff; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-07 | 2027-01-02T01:53:55Z | review | minor | regra-sem-teste | publicar.sh: a recusa de atestado feito em máquina própria não tem teste | teste:tests/Juker.CiTests/Publishing/RefusalToSignTests.cs | falha sem a opção e passa com ela, em 5f131f5; repetido pelo revisor (manual) | 2027-07-01 |
| ACH-08 | 2027-01-02T01:53:55Z | review | minor | mensagem-imprecisa | publicar.sh: uma etiqueta com número no máximo impede publicar, e a mensagem não diz qual apagar | teste:tests/Juker.CiTests/Publishing/WhatGoesInTests.cs | vermelho em 0238ab7, verde em 900943b; falha de novo sem a correção, conferido pelo revisor (manual) | 2027-07-01 |
| ACH-09 | 2027-01-02T01:53:56Z | review | minor | mensagem-imprecisa | publicar-app.sh: interrompido antes da troca, diz que não sabe o que aconteceu, e nada tinha mudado |  |  |  |
| ACH-10 | 2027-01-02T01:53:56Z | review | minor | roteiro-incompleto | operations.md: a instalação do publicar não diz de qual pasta rodar; outro app no servidor não diz que o script pede repositório e chaves; falta dizer que versão assinada vale |  |  |  |
| ACH-11 | 2027-01-02T01:53:56Z | review | minor | cache-na-publicacao | ci.yml: o job que publica e atesta a imagem usa cache de pacotes, que quem tem a conta inteira poderia adulterar | teste:tests/Juker.CiTests/Workflows/ImageAttestationTests.cs | vermelho em 31165e2, verde em f73f999; conferido pelo revisor só por leitura (manual) | 2027-07-01 |
| ACH-12 | 2027-01-02T01:53:56Z | review | minor | spec-lacuna | publicar.sh: etiqueta sem assinatura abaixo da última versão válida não gera aviso | teste:tests/Juker.CiTests/Publishing/WhatGoesInTests.cs | vermelho em 0238ab7, verde em 900943b; falha de novo sem a correção, conferido pelo revisor (manual) | 2027-07-01 |
| ACH-13 | 2027-01-02T04:32:01Z | review | major | volta-presa-a-outro-app | publicar-app.sh: com um erro no arquivo de site de outro app, o voltar é desfeito e responde que nenhuma versão ficou pronta; nasceu da correção do ACH-06 | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | vermelho em 5363df0, verde em 103c899; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-14 | 2027-01-02T04:32:01Z | review | minor | regra-sem-teste | publicar-app.sh: nenhum teste prova que a entrada recarrega depois de uma troca cortada entre a cópia do site e a recarga | teste:tests/Juker.IntegrationTests/Package/PublishSwapTests.cs | falha com o defeito plantado e passa sem ele, em 55878ff; conferido pelo revisor com os programas de verdade (manual) | 2027-07-01 |
| ACH-15 | 2027-01-02T04:32:01Z | review | minor | acesso-ao-que-nao-e-seu | publicar-app.sh: se o Docker não responde na hora de ver se há um app posto à mão, uma primeira versão com defeito o tira do ar |  |  |  |
| ACH-16 | 2027-01-02T04:32:01Z | review | minor | roteiro-incompleto | operations.md: trocar os programas do servidor não diz para digitar PREPARAR nem que é com o bar fechado |  |  |  |
| ACH-17 | 2027-01-02T05:51:51Z | review | minor | regra-sem-teste | publicar-app.sh: nenhum teste segura que, sem resposta do Docker, nada muda |  |  |  |
| ACH-18 | 2027-01-02T05:51:51Z | review | minor | mensagem-imprecisa | publicar-app.sh: com a entrada parada, o voltar diz que a versão está no ar, e o registro manda consertar um arquivo de site |  |  |  |
| ACH-19 | 2027-01-02T05:51:51Z | review | minor | acesso-ao-que-nao-e-seu | publicar-app.sh: um segundo app posto à mão, com outro nome de variável de imagem, sai do ar se a primeira publicação dele falhar |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
A publicação do Juker pelo GitHub Actions, com a assinatura da pessoa. No computador, `publicar juker` mostra o que mudou desde a última versão, confere a CI e a origem da imagem, pede a senha e assina. O `publicar.yml` só leva o pedido. No servidor, o `porteiro` aceita três pedidos (publicar, voltar e situação), e o `publicar-app` confere a assinatura, troca a versão e devolve a anterior se a nova não ficar pronta. O `preparar-servidor.sh` ganhou o passo 7, que liga tudo isso. O `docs/operations.md` ensina a ligar, publicar, voltar e desligar.

### Como foi feito
Testes de `b525900` a `c99aa83`, e os da revisão em `5f131f5`, `0238ab7`, `31165e2`, `281fcdc`, `0605a53`, `af2255f`, `972ad9c`, `5363df0` e `55878ff`; código em `6250857`, `20d2af6`, `9209497`, `c0cd26f`, `527ef92`, `f73f999`, `900943b`, `a28f5c8`, `f73c2a5`, `4cad079`, `68c7143` e `103c899`.

- A chave do GitHub só fala com o `porteiro`: não abre terminal, túnel nem cópia de arquivos.
- A etiqueta assinada leva o código da imagem. Renomeada, adulterada, de outra chave, de outro app ou fora da `main`, é recusada, e cada assinatura vale uma troca só.
- Os arquivos de uma versão são conferidos pelo Compose e pelo Caddy antes de tocar no que está no ar.
- O registro do Actions é público e só recebe as frases da tabela; o detalhe fica no servidor, só para o root.
- Uma troca cortada no meio aparece na situação, e o voltar a resolve. O revisor cortou a troca em 72 pontos, e a versão, os arquivos e o estado bateram em todos.
- Os testes sobem um servidor inteiro num contêiner, com Docker, SSH, sudo e git de verdade. O GitHub é de mentira.
- O G4 reprovou duas vezes (ACH-01 a ACH-16) e aprovou na terceira.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | `publicar.yml` só dispara à mão, só usa o ambiente `producao` a partir da `main`, tem `concurrency` sem cancelar e nenhuma permissão além das mínimas; os segredos só… | PASS | `OperationsGuideTests.cs`, `ImageAttestationTests.cs`, `PublishWorkflowContractTests.cs`, `WorkflowLintTests.cs`; CI 53256604778 do PR 72 |
| UT-02 | Tudo aparece, pelo título do PR e não pelo nome do ramo; o que pede atenção sai à parte; e o número segue o maior tipo e passa de qualquer etiqueta. Sem nada novo, só… | PASS | `WhatGoesInTests.cs`; CI 53256604778 do PR 72 |
| UT-03 | Só os três certos passam | PASS | `DoorkeeperScriptTests.cs`, `ServerScriptsTests.cs`; CI 53256604778 do PR 72 |
| UT-04 | Nenhuma etiqueta é enviada, nenhum workflow é chamado e a frase diz o motivo; e o atestado é pedido com o `ci.yml`, a `main` e o commit que vai ser assinado | PASS | `FakeGitHubTests.cs`, `RefusalToSignTests.cs`; CI 53256604778 do PR 72 |
| UT-05 | Nada disso é usado, a etiqueta sai com a chave certa e pela conta do app, e a conta ativa continua a mesma; `publicar atualizar` instala o da última versão assinada,… | PASS | `InstalledProgramTests.cs`, `SigningKeyTests.cs`; CI 53256604778 do PR 72 |
| UT-06 | Mostra a frase e sai com 0 no ar, 3 quando a de antes continua e 4 quando nenhuma ficou pronta, o site não respondeu de fora ou a conexão falhou | PASS | `ServerAnswerTests.cs`, `OperationsGuideTests.cs`; CI 53256604778 do PR 72 |
| UT-07 | Só sai uma frase da tabela | PASS | `PublishWorkflowContractTests.cs`, `PublishWorkflowRunTests.cs`; CI 53256604778 do PR 72 |
| IT-01 | Ela responde, o que ela mudou no `site.caddy` aparece pela entrada, uma linha gravada antes continua lá, `.env`, porteiro e `assinantes` têm os mesmos bytes e só… | PASS | `FakeGitHubTests.cs`, `PublishJourneyTests.cs`; CI 53256604778 do PR 72 |
| IT-02 | `v1.0.0` responde de novo com os arquivos dela, a saída é 3, a resposta é só a frase da tabela e um segundo site na entrada não cai; com a anterior também quebrada, a… | PASS | `PublishSwapTests.cs`, `UpdateExitCodeTests.cs`; CI 53256604778 do PR 72 |
| IT-03 | Cada uma é recusada com a frase dela, a versão no ar não reinicia, o segundo site não cai, e a assinada certa passa | PASS | `RefusedVersionTests.cs`; CI 53256604778 do PR 72 |
| IT-04 | Tudo é recusado; `situacao` funciona | PASS | `PublishAccessTests.cs`, `PublishSwapTests.cs`, `PublisherSetupTests.cs`; CI 53256604778 do PR 72 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — Uma publicação por vez, com a mesma trava da cópia do banco (IT-03); SSH cortado não interrompe a troca (IT-02); recusa com menos de 5 GB livres (IT-03); nenhum valor do `.env` no registro (IT-03); registro de 30 dias; custo zero. Os tempos de 5 minutos para publicar e 2 para voltar serão medidos no servidor de verdade
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há servidor no ar: ele depende da pessoa (SPEC-0006, G6); integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — `AGENTS.md`, `docs/operations.md` e `docs/ci.md` nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova ainda. ACH-17 a ACH-19 são menores e vão para a pessoa como proposta, junto com os da SPEC-0059, depois da SPEC-0062: um teste para quando o Docker não responde, a frase do registro com a entrada parada e a proteção de um segundo app posto à mão. Na mesma proposta: o `conferir-servidor.sh` avisar de arquivo de site com erro, que derrubaria todos os sites no próximo reinício. A publicação pelo GitHub de verdade, com ambiente, GHCR e atestado, só é provada na primeira vez, com a pessoa (IMP-04 da SPEC-0006).
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há servidor no ar: ele depende da pessoa (SPEC-0006, G6). Integrada à `main` pelo PR 72, com merge commit.

### Pendências
Nenhuma spec nova ainda. ACH-17 a ACH-19 são menores e vão para a pessoa como proposta, junto com os da SPEC-0059, depois da SPEC-0062: um teste para quando o Docker não responde, a frase do registro com a entrada parada e a proteção de um segundo app posto à mão. Na mesma proposta: o `conferir-servidor.sh` avisar de arquivo de site com erro, que derrubaria todos os sites no próximo reinício. A publicação pelo GitHub de verdade, com ambiente, GHCR e atestado, só é provada na primeira vez, com a pessoa (IMP-04 da SPEC-0006).

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. Mudou o contrato? Incremente `contract_version` e rode `spec_graph.py impacted SPEC-0060`. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
