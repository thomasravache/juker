---
id: SPEC-0006
title: Servidor, domínio e segredos
tier: full
type: foundation
user_facing: false
security: [acesso, dados-usuario, integracao]
status: in-progress
created: 2026-09-30
parent: SPEC-0042
depends_on: [SPEC-0008, SPEC-0036]
consumes_contract: []
contract_version: 4
touches: ["tests/Juker.E2ETests/Smoke/**", "tests/Juker.IntegrationTests/Testing/**", "docs/testing.md"]
adrs: [ADR-0016, ADR-0018, ADR-0022, ADR-0025, ADR-0028]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:466b58fff08078d439b9cf08bfbdc334bc02745ea2c9c199965d1a1b2d314a40;emendas=4
---

# SPEC-0006 — Servidor, domínio e segredos

## 1. Visão Geral
Põe o Juker na internet, num servidor pequeno e com nome próprio. Os dados são copiados toda madrugada, e uma cópia sai do servidor. Se o site cair, chega um aviso em poucos minutos. O dono cria as contas, paga e guarda as senhas; o resto vem pronto, com passo a passo. A lei pede um registro de acessos de 6 meses: o servidor guarda só a data, a hora, o endereço de internet e a porta de cada um.

## 2. Motivação & Escopo
**Motivação:** o celular do cliente só usa o Juker por HTTPS, e a TV não toca vídeo quando a página abre por número de IP. Para sair desta máquina, faltam um servidor e um nome. A versão antiga desta spec pedia dois servidores, publicação automática e um serviço de arquivos, e ficou parada à espera dessas contas.

**Objetivos (dentro do escopo):**
- Pasta `deploy/servidor/`: `cloud-init.yaml`, `publicar.sh`, `copia-diaria.sh` e `baixar-copia.sh`.
- `docs/operations.md`: o roteiro para criar, publicar, copiar, restaurar, trocar segredos e revisar todo mês.
- Registro de acesso por 6 meses, separado do resto.
- Smoke que só lê páginas públicas.
- O servidor no ar, criado pela pessoa com esse roteiro.

**Não-objetivos (fora do escopo):**
- Ambiente de teste no ar, publicação automática, registro de imagens, bucket e segundo servidor.
- Criar conta, pagar, comprar domínio ou digitar segredo no lugar da pessoa.
- Chave do YouTube e catálogo (SPEC-0044); avisos da TV e do bar (SPEC-0008); textos das telas, que já falam do registro (SPEC-0024). Nada muda em `src/` nem em `docs/piloto.md`.

## 3. Dependências
- **Implementações necessárias:** SPEC-0036 (a noite ensaiada e a jornada curta provada no pacote) e, por ela, SPEC-0035 (pacote e os quatro scripts); e SPEC-0008 (`JUKER_ALERTS_URL` e `admin test-alert`).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** nenhum para construir e testar. Para a conferência no servidor de verdade (emenda 4): as SPEC-0059 a SPEC-0062 prontas, o servidor que a pessoa já paga e um domínio, comprado ou grátis. A decisão "Seguir com o YouTube" em `docs/piloto/teste-da-tv.md` (SPEC-0043) vale antes de abrir num bar. Enquanto falta um deles, a spec espera no G6, com um impedimento do tipo `externo`.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. O pacote da SPEC-0035 já sobe, copia, restaura e volta de versão nesta máquina. Falta levá-lo a um servidor (ADR-0025).

**Decisão:** um servidor só, criado com um arquivo que a pessoa cola no site do provedor. A versão é montada e testada no pacote desta máquina, e a mesma imagem vai para o servidor por SSH; lá, quem troca a versão é o `atualizar.sh`, que copia o banco antes e volta sozinho se ela falhar. A cópia diária é um temporizador do sistema, e não uma tarefa do Juker, para funcionar com ele fora do ar.

**Decisão do dono: registro de acesso.** O Marco Civil da Internet (Lei 12.965/2014, art. 15) manda a empresa que mantém um site com fim econômico guardar os registros de acesso por 6 meses. **Recomendação: guardar desde o começo**, sempre ligado, e só data, hora, endereço de rede e porta de origem, no Caddy, fora do banco do Juker. A porta entra porque, no 4G, muitos celulares usam o mesmo endereço, e o art. 15-A do Decreto 8.771/2016, posto pelo Decreto 12.975/2026 e em vigor desde julho de 2026, pede que ela seja guardada quando é precisa para achar o aparelho. O Juker nunca grava o endereço de rede; a única exceção é este registro de acesso do Caddy (ADR-0022). Aprovar esta spec aceita a recomendação; antes de cobrar de um bar, vale confirmar com um advogado.

**Justificativa:** uma pessoa entende todas as peças, refaz o servidor em menos de 4 h e não deixa nenhuma senha dele em outro serviço.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** publicar pelo GitHub Actions (põe a chave do servidor fora dele; o ADR-0025 diz quando rever); montar a imagem no servidor (leva o código para lá, e a versão não seria a testada); cópia num bucket (mais uma conta e uma chave); guardar o acesso no banco do Juker (junta o endereço com a comanda e vai para as cópias).

**ADRs:** ADR-0016, ADR-0018, ADR-0022 e ADR-0025.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** servidor com 2 processadores, 4 GB de memória e 40 GB de disco, de preferência em São Paulo. Fora do Brasil serve: a SPEC-0036 mede a página com 150 ms de rede.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** o registro não traz comanda, página nem código do aparelho, não entra nas cópias e é apagado depois de 6 meses — IT-05. A cópia baixada só o dono lê, e as velhas são apagadas — IT-04.
- **Disponibilidade e resiliência:** com o servidor de pé, perdem-se no máximo 24 h de dados. Se ele se perder, vale a última cópia baixada, e a meta é voltar em até 4 h (ADR-0018) — IT-02.
- **Acessibilidade (UI):** N/A — nenhuma tela muda.
- **Custo:** até €20 por mês, com alerta de gasto nesse valor. Estimativa do registro de 6 meses: menos de 1 GB de disco, com 100 celulares e 3 noites por semana.

## 6. Artefato A — Contrato
> **Desde a emenda 4**, são desta spec só o registro de acesso, o smoke e a conferência no servidor de verdade (7.6). O resto desta seção conta o que foi entregue em 2026-12-29, e é trocado pelas SPEC-0059 a SPEC-0062, com os testes de cada arquivo.

**Interface:** a pasta `deploy/servidor/`, com um arquivo que cria o servidor e três scripts, e o roteiro `docs/operations.md`.
A pessoa cria as contas, paga, digita os segredos e é a única que entra no servidor; o agente escreve, testa e confere de fora.
`publicar.sh` e `baixar-copia.sh` rodam na máquina da pessoa; `copia-diaria.sh` roda no servidor, às 04:30.
Todo script sai com 0 quando deu certo e com 1 quando recusou ou falhou, com o texto citado aqui na saída de erro.
O Caddy guarda por 6 meses a data, a hora, o endereço de rede e a porta de cada acesso, e nada mais.

**Quem faz o quê**

| A pessoa | O agente |
|---|---|
| cria a conta no provedor, paga e liga o alerta de gasto em €20 | compara os planos no dia, na página oficial de cada um |
| cria a chave SSH e o servidor, colando o `cloud-init.yaml` | escreve e testa esse arquivo |
| compra o domínio e o aponta para o servidor | confere de fora se o nome já responde |
| no servidor, roda `preparar.sh` e digita os segredos no `.env` | explica cada linha |
| roda `publicar.sh` e `baixar-copia.sh` | escreve e testa os scripts; depois de publicar, roda o smoke contra o endereço |
| cria a conta da verificação de fora | diz o endereço a vigiar |

- Senha, chave e conteúdo do `.env` nunca passam pelo chat, por foto de tela nem por linha de comando. Se passarem, vazaram: a pessoa os troca, pelo título "Trocar segredos" do roteiro.
- O agente não entra no servidor. Para o que só se vê lá dentro, a pessoa roda o comando do roteiro e cola a resposta; nenhum desses comandos mostra segredo.

**`cloud-init.yaml`.** Serve em Ubuntu LTS, 24.04 ou mais novo, com processador x86-64, como o desta máquina, porque a imagem é montada aqui.

| Parte | Valor |
|---|---|
| Usuário | só `juker`, sem senha (`lock_passwd: true`), nos grupos `sudo` e `docker`, com `sudo` sem pedir senha; a chave pública entra no lugar de `COLE_AQUI_A_CHAVE_PUBLICA`, que aparece uma vez no arquivo |
| SSH | `ssh_pwauth: false` e `disable_root: true` |
| Pacotes | `docker.io`, `docker-compose-v2`, `ufw`, `unattended-upgrades` e `curl`, todos do Ubuntu, com o sistema atualizado na criação |
| Firewall | `ufw` libera 22, 80 e 443 em TCP e só depois é ligado |
| Atualização e relógio | correções de segurança automáticas; reinício, quando elas pedem, às 07:00; `timezone: America/Sao_Paulo` |
| Pasta | `/opt/juker/deploy`, do usuário `juker`, com permissão 750 |
| Cópia | `juker-copia.timer`, com `OnCalendar=*-*-* 04:30:00 America/Sao_Paulo` e `Persistent=true`; `juker-copia.service` roda `/opt/juker/deploy/servidor/copia-diaria.sh` como `juker`, só se já existe `/opt/juker/deploy/.env` |

Duas armadilhas: porta publicada pelo Docker não passa pelo `ufw`, então quem protege o banco é ele não publicar porta (SPEC-0035); e, com Docker anterior ao 27, celular em IPv6 chega ao Caddy com o endereço da rede interna.

**`servidor/publicar.sh <usuário@endereço> [imagem]`**
1. Sem destino: "Uso: ./servidor/publicar.sh juker@juker.meubar.com.br [imagem]".
2. Sem imagem no comando, vale a `JUKER_IMAGE` do `.env` desta máquina, que é a que acabou de ser testada aqui. Sem nenhuma das duas: "Rode ./atualizar.sh antes: a imagem que vai para o servidor é a que já funcionou nesta máquina." Imagem que não existe: "A imagem juker:x não está nesta máquina."
3. Pergunta "Isto põe juker:x no ar em juker@juker.meubar.com.br. Faça só com o bar fechado. Digite PUBLICAR para continuar: ". Qualquer outra resposta: "Nada foi publicado."
4. Manda para `/opt/juker/deploy`, por SSH, só `compose.yaml`, `Caddyfile`, `.env.exemplo`, `comum.bash` (as funções que os `.sh` usam), os `.sh` e a pasta `servidor/`. É uma lista do que vai, e não do que fica, para nenhum outro arquivo escapar. Falhou: "Não consegui falar com juker@juker.meubar.com.br. Nada foi publicado."
5. Sem `.env` no servidor: "Os arquivos chegaram, mas falta o .env no servidor. Entre nele, rode /opt/juker/deploy/preparar.sh e publique de novo."
6. Manda a imagem com `docker save`, comprimida, direto para o `docker load` de lá. Falhou: "A imagem não chegou inteira. Nada foi trocado no servidor."
7. Roda `/opt/juker/deploy/atualizar.sh juker:x` no servidor. O que ele diz aparece aqui, e se ele falha este também falha.

**`servidor/copia-diaria.sh`** roda `copia.sh` (SPEC-0035) e sai com o mesmo resultado. Se falhou e o `.env` tem `JUKER_ALERTS_URL` (SPEC-0008), manda para lá um POST, `{ "text": "A cópia de segurança do Juker falhou." }`, e espera no máximo 10 s. O endereço é segredo e não aparece no log.

**`servidor/baixar-copia.sh <usuário@endereço> [pasta]`**
1. Sem destino: "Uso: ./servidor/baixar-copia.sh juker@juker.meubar.com.br [pasta]". Sem pasta, vale `~/juker-copias`.
2. Traz a `juker-*.dump` mais nova de `/opt/juker/deploy/copias`, pela data do arquivo. Sem resposta do servidor: "Não consegui falar com juker@juker.meubar.com.br." Nenhuma cópia lá: "O servidor ainda não tem cópia."
3. O arquivo chega com outro nome e só ganha o final depois que a soma SHA-256 bate com a do servidor. Não bateu: "A cópia não chegou inteira. As antigas continuam em {pasta}."
4. Pasta com permissão 700, arquivo com 600. Apaga dela as `juker-*.dump` com mais de 21 dias, pela data do nome, menos a que acabou de chegar. Arquivo com outro nome não é tocado.
5. Mostra "Cópia guardada em /home/ana/juker-copias/juker-2026-12-24-0430.dump".

**Registro de acesso.** A SPEC-0035 deixou o Caddy sem ele; a partir daqui fica sempre ligado, no servidor e nesta máquina, sem chave de liga e desliga.
- Cada acesso é um objeto JSON numa linha de `/registros/acesso.log`, no volume `registros`: o nível, a hora em UTC (`rfc3339`), o nome e a mensagem fixa do Caddy, e o endereço e a porta da conexão em `request.remote_ip` e `request.remote_port`. O formato `filter`, já usado no log de erros, apaga o resto: caminho, método, cabeçalhos, TLS, resposta e tamanho.
- Pedaços de 5 MB, comprimidos, apagados 184 dias depois de fechados. Os dois limites precisam ser escritos: sem `roll_keep` o Caddy guarda 10 pedaços, e sem `roll_keep_for`, 90 dias. Aqui são 10.000 e 184.
- O que sai em `docker compose logs` não muda: continua sem endereço nem cabeçalho.

**Smoke.** `EnvironmentSmokeTests` deixa de pedir `/health/ready`, que o pacote fecha para fora. Passa a abrir `/`, que responde 200 com "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.", e `/privacidade`, que responde 200 com "Aviso de privacidade". Continua valendo no AppHost e em `JUKER_E2E_BASE_URL`, e o trecho do smoke em `docs/testing.md` perde o bar `juker-smoke` e o endereço de `staging`.

**`docs/operations.md`**, com estes títulos, nesta ordem:

| Título | O que diz |
|---|---|
| Quem faz o quê | a tabela e as duas regras do começo desta seção |
| Servidor | criar só depois da decisão "Seguir com o YouTube" (SPEC-0043); chave SSH: usar a de `~/.ssh/id_ed25519.pub` ou criar com `ssh-keygen -t ed25519`, com senha, e rodar `ssh-add` antes de publicar; conta, alerta de gasto, tamanho e sistema; a linha A, abaixo, mostra o arquivo com a chave, para colar no campo "cloud-init" ou "user data"; na primeira entrada, comparar a impressão digital com a do console do provedor; `cloud-init status --wait` termina em `done` e `docker version` mostra 27 ou mais |
| Domínio | renovação automática; registro A para o IPv4 e, se o servidor tem IPv6, AAAA; validade (TTL) de 5 min; sem proxy na frente, porque com ele todos os celulares chegam com o mesmo endereço |
| Primeira publicação | nesta máquina, `./preparar.sh` com `localhost`, `./atualizar.sh` e conferir `https://localhost`; `./servidor/publicar.sh`, que para na falta do `.env`; no servidor, `./preparar.sh`, sem rodar o `./atualizar.sh` que ele sugere no fim, porque lá não há código, e, com `nano .env`, a chave do YouTube e o endereço dos avisos; publicar de novo |
| Bar, equipe e catálogo | no servidor, com `docker compose exec -T juker dotnet Juker.Host.dll`: `admin venue`, `admin staff` e os comandos do catálogo |
| Verificação de fora | serviço grátis que aceite uso comercial, de 5 em 5 min, em `https://{domínio}/b/{slug}`, esperando 200, com aviso por e-mail ou aplicativo; essa página prova o Caddy, o Juker e o banco de uma vez |
| Atualizar e voltar | só com o bar fechado e com a `main` verde no CI: `./atualizar.sh` nesta máquina, conferir, publicar; se a conexão cair no meio, publicar de novo; para voltar, no servidor, `docker image ls juker` e `./atualizar.sh juker:anterior` |
| Cópias e restauração | `./servidor/baixar-copia.sh` uma vez por semana; a cada 3 meses, restaurar essa cópia no pacote desta máquina, abrir `https://localhost/b/{slug}`, desfazer com a linha que o script mostra, apagar de `copias/` a cópia que o desfazer criou e anotar numa tabela a data, a cópia, os minutos e o resultado; no servidor, uma cópia traz de volta também as pessoas e as senhas daquele dia: depois de restaurar, senha nova, com `admin staff`, para quem saiu da equipe ou trocou a senha desde então |
| Perdi o servidor | em até 4 h: criar outro com o mesmo arquivo, apontar o domínio, publicar, mandar a cópia baixada com `scp` para a pasta pessoal do `juker`, rodar `./restaurar.sh` com ela, dar as senhas novas do título anterior e apagar o arquivo enviado |
| Trocar segredos | uma vez por ano e na hora em que vazar: senha do banco, com a linha B; chave do YouTube e endereço dos avisos, criando o novo, trocando no `.env`, rodando `docker compose up -d` e só então apagando o antigo; chave SSH, testando a nova em outra janela antes de tirar a antiga; senha da equipe, com `admin staff`, também na hora em que alguém sai dela |
| Registro de acesso | o que guarda e por quê; que ele se perde junto com o servidor, porque não entra nas cópias; entregar só com ordem da Justiça; a linha C, que separa um período |
| Todo mês | fatura até €20, disco abaixo de 80%, cópia do dia no servidor, cópia da semana nesta máquina e verificação de fora no verde; nenhuma cópia com mais de 30 dias em `~/juker-copias` e, se houver, apagar; correções, porque a atualização automática do Ubuntu não alcança os contêineres: no `compose.yaml`, trocar o Caddy pela 2.x mais nova, com os comandos da SPEC-0035, rodar `./atualizar.sh` nesta máquina, conferir e publicar, mesmo sem novidade no Juker; no servidor, com o bar fechado, `docker compose pull postgres` e `docker compose up -d`; tabela com a data de cada revisão |

```bash
# A: na pasta do código, mostra o cloud-init.yaml já com a sua chave pública
sed "s|COLE_AQUI_A_CHAVE_PUBLICA|$(cat ~/.ssh/id_ed25519.pub)|" deploy/servidor/cloud-init.yaml
# B: no servidor, em /opt/juker/deploy: pede duas vezes a senha nova, gerada com openssl rand -hex 32; depois, a mesma em JUKER_DB_PASSWORD no .env e docker compose up -d
docker compose exec postgres psql -U juker -d juker -c '\password juker'
# C: no servidor, em /opt/juker/deploy: os acessos de 2 de janeiro de 2030, das 00:00 às 00:59 em UTC (21:00 do dia 1 em São Paulo)
docker compose exec -T caddy sh -c 'zcat /registros/*.gz; cat /registros/acesso.log' | grep '"ts":"2030-01-02T00:'
```

**Design:** N/A — sem interface nova.

**Arquivos/módulos afetados:** ver `touches`. O smoke muda em `tests/Juker.E2ETests/Smoke/EnvironmentSmokeTests.cs`, `tests/Juker.IntegrationTests/Testing/SmokeRunTests.cs` e `tests/Juker.IntegrationTests/Testing/RecordingServer.cs`.

**Liberdade de implementação:** nomes internos, funções dos scripts, comentários dos arquivos, redação do roteiro e arranjo de pastas dentro de `touches`.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Servidor criado pelo arquivo | `cloud-init.yaml` com a chave no lugar | usuário, SSH, pacotes, firewall, atualização e temporizador da tabela | UT-01 |
| Roteiro completo | `docs/operations.md` | títulos em ordem, linhas A, B e C, e só scripts que existem | UT-02 |
| Scripts sem perigo | os três `.sh` de `deploy/servidor/` | executáveis, sem comando que apaga volume ou imagem | UT-03 |
| Publicar recusa ou falha | casos do IT-01 | o texto do caso; o servidor continua com a versão de antes | IT-01 |
| Primeira publicação | servidor sem `.env` | os arquivos chegam e o script diz o que fazer | IT-01 |
| Publicar | `.env` pronto e `PUBLICAR` | site em HTTPS pelo nome; do `.env` do servidor só muda `JUKER_IMAGE` | IT-02 |
| Perda do servidor | cópia baixada e um pacote novo, com outra senha | os dados voltam e o site abre | IT-02 |
| Cópia diária | Postgres no ar | uma cópia a mais; nenhum aviso | IT-03 |
| Cópia diária que falha | Postgres parado, com e sem `JUKER_ALERTS_URL`; destino fora do ar | sai com 1; um aviso, se há destino | IT-03 |
| Baixar a cópia | pasta com cópias de 20 e de 22 dias | arquivo igual ao do servidor, só do dono; some a de 22 dias | IT-04 |
| Baixar recusa ou falha | casos do IT-04 | o texto do caso; a pasta fica igual | IT-04 |
| Registro de acesso | duas páginas abertas, uma com a comanda no endereço | uma linha por acesso, só com hora, endereço e porta; 184 dias de prazo | IT-05 |
| Smoke visto de fora | `/health/ready` responde 404 e as páginas públicas, 200 | passa sem AppHost e sem pedir `/_test`; com `/` em erro, falha | IT-06 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | entrar no servidor com senha ou como `root` | o arquivo desliga os dois; a chave da pessoa entra como `juker` | regra do produto | UT-01 |
| AB-02 | acesso | publicar por engano no meio da noite | sem digitar `PUBLICAR`, nada sai desta máquina; digitando, publica | regra do produto | IT-01, IT-02 |
| AB-03 | dados-usuario | procurar no registro de acesso a comanda, a página ou o código do aparelho de alguém | cada linha tem só hora, endereço e porta; o acesso pedido pela Justiça está lá | regra do produto | IT-05 |
| AB-04 | dados-usuario | outra pessoa da máquina ler a cópia baixada | pasta 700 e arquivo 600; o dono lê e restaura | regra do produto | IT-02, IT-04 |
| AB-05 | integracao | levar para o servidor o `.env` ou as cópias desta máquina, ou trocar o `.env` de lá | esses arquivos nunca são mandados; os do pacote chegam | v5.0.0-13.3.1 | IT-01, IT-02 |
| AB-06 | integracao | ler o endereço dos avisos no que a cópia diária escreve | não aparece; o aviso chega ao destino | v5.0.0-13.3.1 | IT-03 |

### 6.3 Propriedades
Nenhuma — são arquivos de configuração e scripts, com poucos casos, todos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — os testes de pacote da SPEC-0035 já prendem o `compose.yaml` e o `Caddyfile`. Só o `ComposeFileTests` (SPEC-0035:IT-02) muda, para conferir também o volume `registros`; os outros continuam verdes sem mudança.

### 7.2 Testes Unitários
- **UT-01** — Dado `deploy/servidor/cloud-init.yaml` com uma chave pública de teste no lugar da marca, que aparece uma vez, quando lido como YAML, então a primeira linha é `#cloud-config`; há um usuário só, `juker`, com `lock_passwd` verdadeiro, os dois grupos e a chave; `ssh_pwauth` é falso e `disable_root`, verdadeiro; nenhuma chave do arquivo se chama `passwd`, `plain_text_passwd`, `hashed_passwd`, `password` ou `chpasswd`; os cinco pacotes estão lá; as únicas portas liberadas são 22, 80 e 443, antes de o `ufw` ser ligado; o reinício é às 07:00; o temporizador é ligado e tem as duas linhas da tabela; e o serviço roda como `juker` um script que existe em `deploy/servidor/`.
- **UT-02** — Dado `docs/operations.md`, quando lido, então tem os 12 títulos na ordem, os comandos A, B e C letra por letra, `docker compose pull postgres` e nenhum `docker compose config`, `docker inspect` nem `cat .env`; e todo `.sh` citado nele existe em `deploy/`.
- **UT-03** — Dado os três `.sh` de `deploy/servidor/`, quando lidos, então cada um é executável, passa em `bash -n` e não contém `down -v`, `--volumes`, `volume rm`, `image rm` nem `prune`.

### 7.3 Testes de Integração
- **IT-01** — Dado uma pasta no papel desta máquina, com `YOUTUBE_API_KEY=chave-desta-maquina` no `.env`, um `.env.antigo` e `copias/x.dump`, e outra vazia no papel do servidor, quando `publicar.sh` roda sem destino; sem imagem no comando nem no `.env`; com `juker:nao-existe`; com a resposta `sim`; com a conexão recusada; e com `PUBLICAR` num servidor sem `.env`, então sai com 1 e o texto de cada caso. Nos quatro primeiros o `ssh` nem é chamado. No último, chegam os arquivos da lista do passo 4 e nenhum desses três. Com um `.env` lá e a imagem cortada no caminho, sai com 1 e o texto do passo 6. Em nenhum caso o `atualizar.sh` do servidor roda.
- **IT-02** — Dado o servidor falso com os arquivos do pacote e o `.env` que o `preparar.sh` criou ali, quando `publicar.sh` recebe `PUBLICAR`, então sai com 0, a página inicial abre com 200 em `https://juker.internal` e, do `.env` do servidor, só `JUKER_IMAGE` mudou. Dado uma linha gravada nesse banco, copiada por `copia-diaria.sh` e trazida por `baixar-copia.sh`, quando `restaurar.sh` recebe o arquivo num segundo pacote, novo e com outra senha, então a linha está lá e a página inicial dele abre com 200.
- **IT-03** — Dado o pacote no ar e `JUKER_ALERTS_URL` com um caminho secreto num destino falso desta máquina, quando `copia-diaria.sh` roda, então sai com 0, há uma cópia a mais e o destino não recebe nada; com o Postgres parado, sai com 1 e o destino recebe um POST só, com `{ "text": "A cópia de segurança do Juker falhou." }`; sem a variável e com o destino desligado, sai com 1 em até 15 s. Nenhuma saída mostra o endereço.
- **IT-04** — Dado um servidor falso com duas cópias e uma pasta com `juker-*.dump` de 20 e de 22 dias atrás no nome e um `notas.txt`, quando `baixar-copia.sh` roda, então a mais nova chega com os mesmos bytes, permissão 600 e pasta 700, some só a de 22 dias e a saída mostra o caminho; sem destino, com a conexão recusada, com o servidor sem cópia e com o arquivo cortado no caminho, sai com 1 e o texto do caso, e a pasta fica igual, sem arquivo pela metade.
- **IT-05** — Dado o pacote no ar com o `.env` que o `preparar.sh` criou, quando `/` e `/b/rock?comanda=12` são pedidas com um cookie e com `X-Forwarded-For: 203.0.113.9`, então `/registros/acesso.log` ganha duas linhas, cada uma com `level`, `ts` em UTC, `logger`, `msg` e um `request` que só tem `remote_ip`, um IP diferente do forjado, e `remote_port`; o arquivo não tem `comanda`, `rock`, o cookie nem o IP forjado, e `docker compose logs caddy` não tem o endereço da conexão. `caddy adapt`, no contêiner, mostra 5 MB, 10.000 pedaços e 184 dias.
- **IT-06** — Dado um servidor local que responde como o pacote visto de fora (200 com as duas frases em `/` e `/privacidade`; 404 no resto, até em `/health/ready`), quando o comando de smoke roda com `JUKER_E2E_BASE_URL` e o Docker inalcançável (`SmokeRunTests`), então passa, pede as duas páginas e nada em `/_test`; com `/` respondendo 500, falha.

### 7.4 Testes de Contrato
- N/A — nenhuma spec depende desta; quem usa os scripts é a pessoa, pelo roteiro.

### 7.5 Testes E2E
- N/A — nenhuma tela nova; a noite inteira é provada na SPEC-0036, e o site no ar, pelo smoke e pela lista abaixo.

### 7.6 Outros
- `bash tools/ci/ci-tools.sh shellcheck deploy/*.sh deploy/servidor/*.sh` sem nenhum aviso, antes do review.
- **No dia, com o servidor no ar e com a pessoa (G6).** Cada resultado vai para o Relatório de Entrega:

| Quem | Conferência | Resultado |
|---|---|---|
| pessoa e agente | as listas "No servidor de verdade" das SPEC-0059, SPEC-0060, SPEC-0061 e SPEC-0062, nesta ordem | cada item como está escrito lá |
| agente | cabeçalhos de `https://{domínio}/`; `/health/ready` e `/_test/ping` | trazem `Strict-Transport-Security` e `Content-Security-Policy`; 404 nos dois |
| pessoa | `sudo reboot`, com o Juker no ar | o site volta sozinho em até 5 min |
| pessoa | última linha do registro de acesso, na entrada; `admin test-alert` | tem a hora de agora, um endereço e uma porta; a mensagem chega ao celular |

**Dublês e dados de teste:** os testes de pacote usam as peças da SPEC-0035 (pasta temporária, nome de projeto, portas e sub-redes próprias, imagem montada uma vez, tudo desfeito no fim) e ficam na coleção `NestedTestRun`. O destino dos avisos é o servidor HTTP pequeno que a SPEC-0008 deixou em `tests/Juker.IntegrationTests/Alerts`, que guarda os corpos recebidos. UT-01, UT-02 e UT-03 ficam em `tests/Juker.CiTests/Server`, projeto que já tem leitor de YAML.
- **`ssh` falso:** um script do teste, posto na frente no `PATH`. Anota destino e comando, troca `/opt/juker/deploy` pela pasta do servidor falso e roda o comando com `bash -c` nesta máquina. Tem três modos: normal; recusado, que sai com 255; e cortado, que deixa passar só metade dos bytes da imagem ou da cópia e não mexe no resto.

**Ambiente de execução:** local com Docker e CI (job `integration`). Nenhum teste usa conta, chave, servidor ou domínio de verdade.

## 8. Plano de Rollout
- **Estratégia:** merge na `main` com o CI verde; depois, com a pessoa, o roteiro inteiro e a lista do G6. É o primeiro ambiente no ar.
- **Dados/schema:** N/A — nenhuma tabela.
- **Compatibilidade:** pacote já instalado passa a guardar o registro de acesso na próxima atualização; o `.env` não muda.
- **Observabilidade:** verificação de fora a cada 5 min, aviso da cópia que falha e os avisos do bar (SPEC-0008).
- **Rollback:** no servidor, `./atualizar.sh` com a imagem anterior. Desligar o servidor tira tudo do ar.
- **Etapas de migração/coexistência:** N/A — não há ambiente anterior.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: servidor, publicação e cópias**
- [ ] Red: UT-01, UT-03 e IT-01 a IT-04 com a tag `SPEC-0006:<ID>`, falhando pelo motivo certo
- [ ] Green: `cloud-init.yaml`, `publicar.sh`, `copia-diaria.sh` e `baixar-copia.sh`
- [ ] Refactor e validação (G2/G3)

**Fase 2: registro de acesso e smoke**
- [ ] Red: IT-05 e IT-06, este falhando porque o smoke pede `/health/ready`
- [ ] Green: `Caddyfile`, `compose.yaml` e `EnvironmentSmokeTests`
- [ ] Refactor e validação (G2/G3)

**Fase 3: roteiro**
- [ ] Red: UT-02
- [ ] Green: `docs/operations.md` e o trecho do smoke em `docs/testing.md`
- [ ] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [ ] Review independente (G4)
- [ ] Integração + CI verde (G5) e H2; sem a decisão da SPEC-0043, a conta ou o domínio, impedimento `externo` até haver os três
- [ ] G6: a pessoa segue o roteiro até publicar; a lista da seção 7.6 inteira; o Architect preenche `production_url` no `sdd-config.yml`
- [ ] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 7/14: it_produto exit 0 (verde: duration: 4s 823ms); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); harness exit 0 (verde: duration: 1m 40s 680ms); e2e exit 0 (verde: duration: 7m 27s 266ms); arquitetura exit 0 (verde: duration: 3s 927ms); ci exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 20 aviso(s)) — 6b3649f | 2026-12-28 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:01:00.30); suítes afetadas 7/14: it_produto exit 0 (duration: 4s 824ms); pacote exit 0 (duration: 5m 35s 073ms); harness exit 0 (duration: 1m 43s 867ms); e2e exit 0 (duration: 7m 21s 405ms); arquitetura exit 0 (duration: 4s 294ms); ci exit 0 (duration: 625ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 21 aviso(s)); lint exit 0 () — 8a3c223 | 2026-12-28 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 4s 142ms) — 8a3c223 | 2026-12-28 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente (subagente a0b1144946dd02f06): APPROVED em 2915ad4 — 8a3c223 | 2026-12-28 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:56.89); test exit 0 (duration: 9m 08s 626ms); test_integration exit 0 (duration: 8m 43s 592ms); test_e2e exit 0 (duration: 7m 25s 831ms); arch_test exit 0 (duration: 4s 025ms); security_scan exit 0 ([90m3:12AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 0f1cf0b | 2026-12-29 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-29 |
| G6 Deploy | PENDING | | |
| G7 Pronto & Docs | PENDING | | |

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|
| IMP-01 | 2026-09-30 | G1 | externo | Faltam domínio com DNS, VPS de staging na Hetzner, bucket de Object Storage e segredos no GitHub Environment 'staging' — os IT-01..IT-04 rodam contra o staging real | Spec adiada na onda 2 por decisão do fundador (2026-09-30) | thomas (provisionar a infraestrutura e cadastrar os segredos) | Emenda v2 — o servidor sai do caminho das outras specs: a SPEC-0006 fica no épico SPEC-0042, por último, e o ensaio completo roda nesta máquina (SPEC-0036) | 2026-12-24 |
| IMP-02 | 2026-12-28 | G2 | spec | Dois trechos aprovados não batem com o pacote de hoje. (1) Seção 6, publicar.sh, passo 4: a lista do que vai para o servidor não tem o comum.bash, criado em 26/12 e usado por atualizar.sh, copia.sh e restaurar.sh; sem ele nada roda no servidor. (2) Seção 7.1: diz que os testes da SPEC-0035 continuam sem mudança, mas o volume registros, pedido na seção 6, muda a lista de volumes que o ComposeFileTests confere. Emenda proposta: incluir comum.bash na lista e dizer que esse teste ganha o volume registros. | O Test-writer aceitou o comum.bash no IT-01 e pôs o volume no ComposeFileTests; o código segue na branch, e o merge espera a resposta | thomas | Emenda v3 — comum.bash na lista do publicar.sh e volume registros no ComposeFileTests; aprovada por thomas no chat em 2026-12-29 | 2026-12-29 |
| IMP-03 | 2026-12-29 | G6 | externo | Falta o servidor de verdade: conta no provedor, VPS, domínio e a decisão da SPEC-0043. A pessoa segue o docs/operations.md, guiada pelo agente na conversa. | Arquivos e roteiro na main (PR 57), provados no pacote desta máquina | thomas | Emenda v4 — a spec fica só com a conferência no servidor de verdade; o que se constrói passou para as SPEC-0059 a SPEC-0062 | 2027-01-01 |
| IMP-04 | 2027-01-01 | G6 | externo | Falta a conferência no servidor de verdade, depois das SPEC-0059 a SPEC-0062 prontas: contas grátis, um nome grátis apontado para o servidor e a lista da seção 7.6, com a pessoa presente. | O pacote e os roteiros já foram testados nesta máquina e na CI. | thomas |  |  |

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-28T17:58:43Z | review | major | copia-antes-do-banco | cloud-init.yaml:44-49 e :58: com Persistent=true a cópia roda assim que o servidor liga; depois de uma queda o Postgres ainda se recupera, a cópia falha (3 de 3), avisa e o dia fica sem cópia | teste:tests/Juker.CiTests/Server/CloudInitTests.cs | Copia_espera_o_Postgres_quando_o_servidor_acaba_de_ligar: vermelho em 02da248, verde em a2e1783; o revisor repetiu a queda num serviço oneshot: 3 falhas em 3 antes, 3 acertos em 3 depois (manual) | 2027-06-26 |
| ACH-02 | 2026-12-28T17:58:43Z | review | minor | mensagem-imprecisa | publicar.sh:45 e :57: quando a imagem não chega, o texto diz que nada foi trocado, mas compose.yaml, Caddyfile e scripts já foram; o roteiro precisa mandar publicar de novo antes de abrir o bar |  |  |  |
| ACH-03 | 2026-12-28T17:58:43Z | review | minor | roteiro-incompleto | operations.md:48: não fala do firewall do próprio provedor, que pode vir com a porta 443 fechada |  |  |  |
| ACH-04 | 2026-12-28T17:58:43Z | review | minor | doc-contraditoria | .env.exemplo:11: diz para não mudar a senha do banco depois, e o roteiro ensina a trocar |  |  |  |
| ACH-05 | 2026-12-28T17:58:44Z | review | minor | comentario-errado | Caddyfile:23: o comentário diz que o pedido com outro nome vai para o registro; não vai para nenhum |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
<!-- comportamento entregue do ponto de vista do usuário/sistema -->

### Como foi feito
<!-- decisões de implementação, módulos/arquivos principais, desvios e emendas (com versão), dívidas assumidas -->

### Prova de Correção
<!-- type fix: o teste de regressão falhou antes da correção (commit red + saída) e passa depois (commit green + execução). Outros tipos: "N/A". -->

### Verificação
<!-- Uma linha por teste do plano (todos os IDs da seção 7). Resultado: PASS. Evidência: execução de CI, commit ou relatório. -->
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|

### Definição de Pronto
- [ ] Todos os testes do plano passando e listados na Verificação
- [ ] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [ ] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [ ] Review independente sem achados blocker/major (G4)
- [ ] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [ ] Requisitos não-funcionais medidos com evidência (ou N/A justificado)
- [ ] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6)
- [ ] Observabilidade e rollback prontos conforme o Plano de Rollout
- [ ] Documentação raiz e CHANGELOG atualizados (G7)
- [ ] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7)
- [ ] Pendências registradas como novas specs (ou nenhuma)
- [ ] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
<!-- ambiente(s), versão/tag, data, estratégia, estado da feature flag, execução do pipeline -->

### Pendências
<!-- specs criadas para o que ficou de fora, ou "Nenhuma" -->

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
| escopo | 2026-09-30 | Recebe as verificações em ambiente real das SPECs 0007, 0008 e 0009 | CD e ambientes adiados por decisão do fundador; testes locais e CI primeiro | SPEC-0007, SPEC-0008, SPEC-0009 | thomas — autorização prévia no chat (2026-09-30: "deixar a infra de fora… optar pela recomendação"), confirmada por thomas no chat em 2026-10-13 |
| 2 | 2026-12-24 | Um servidor só com o pacote da SPEC-0035, cópia diária e cópia fora do servidor, verificação de fora e registro de acesso no Caddy por 6 meses, com data, hora, endereço e porta; saem staging, deploy.yml, GHCR e bucket | O piloto é um bar; a infraestrutura estava parada no IMP-01 à espera de contas que deixaram de ser necessárias | nenhuma | thomas, 2026-12-24 |
| 3 | 2026-12-29 | O `publicar.sh` manda também o `comum.bash`; o `ComposeFileTests` passa a conferir o volume `registros` | O `comum.bash` nasceu em 26/12 e três scripts precisam dele no servidor; o volume é do registro de acesso desta spec (IMP-02) | nenhuma | thomas, 2026-12-29 |
| 4 | 2027-01-01 | Servidor, publicação, cópias e verificação de fora passam para as SPEC-0059 a SPEC-0062, que trocam os arquivos e os testes daqui. Ficam nesta spec o registro de acesso, o smoke e a conferência no servidor de verdade, com a lista das quatro. O servidor pode ir para o ar antes do teste da TV; abrir num bar, não. O agente entra no servidor quando a pessoa abre a chave, por 1 hora | A pessoa escolheu usar o servidor que já paga e publicar pelo GitHub Actions (ADR-0028). Sem soltar os arquivos, esta spec impediria as quatro de começar, e sem as quatro ela nunca fecharia | SPEC-0042, SPEC-0059, SPEC-0060, SPEC-0061, SPEC-0062 | thomas, 2027-01-01 |
