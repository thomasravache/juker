---
id: SPEC-0035
title: Pacote de execução
tier: full
type: foundation
user_facing: false
security: [acesso, dados-usuario]
status: implemented
created: 2026-12-24
parent: SPEC-0010
depends_on: [SPEC-0007, SPEC-0034]
consumes_contract: []
contract_version: 1
touches: ["deploy/**", "docs/piloto.md", "src/Juker.Host/Juker.Host.csproj", "tests/Juker.IntegrationTests/Package/**"]
adrs: [ADR-0016, ADR-0018, ADR-0025]
external: []
size: M
approved_by: thomas
approved_at: 2026-12-24
approved_via: chat
approved_contract: sha256:1736d401fa38048862a93a04d54a2132894d59caa8c31e3195ab23d93749d751;emendas=0
---

# SPEC-0035 — Pacote de execução

## 1. Visão Geral
Junta o Juker, o banco de dados e a porta de entrada do site num pacote que sobe com dois comandos, nesta máquina ou num servidor. O pacote guarda cópias dos dados, restaura uma cópia, atualiza o Juker e volta sozinho para a versão anterior se a nova não funcionar. Traz também uma página de instruções para o bar: abrir, fechar, ligar a TV e o que fazer quando algo falha.

## 2. Motivação & Escopo
**Motivação:** hoje o Juker só roda em desenvolvimento, com o Aspire. Sem um pacote testado, a primeira noite no bar seria também a primeira vez que alguém sobe, copia e restaura o sistema.

**Objetivos (dentro do escopo):**
- Pasta `deploy/`: `compose.yaml`, `Caddyfile`, `.env.exemplo`, `.gitignore`, `preparar.sh`, `atualizar.sh`, `copia.sh` e `restaurar.sh`.
- Imagem do Juker feita nesta máquina, sem Dockerfile nem registro na internet, com HTTPS automático e endereços internos fechados para fora.
- `docs/piloto.md`, uma página para o bar.
- Testes que sobem o pacote de verdade no Docker desta máquina.

**Não-objetivos (fora do escopo):**
- Servidor, domínio, firewall, cópia automática às 04:30, cópia fora do servidor e envio da imagem por SSH: SPEC-0006.
- Avisos: SPEC-0008. Chave do YouTube e catálogo de verdade: SPEC-0044.
- Jornada do cliente contra o pacote e peso das páginas: SPEC-0036.

## 3. Dependências
- **Implementações necessárias:** SPEC-0007 (página inicial, páginas de erro, arquivos estáticos e, por ela, `Juker:TrustedProxies`, `Juker:PublicUrl` e HSTS da SPEC-0009) e SPEC-0034 (`juker admin` e banco atualizado na subida).
- **Contratos consumidos:** N/A — usa a implementação das specs acima.
- **Pré-requisitos externos:** Docker com Compose v2 na máquina. As imagens públicas `postgres:18`, `caddy` e a base do ASP.NET (`mcr.microsoft.com`) são baixadas sem conta, e a montagem da imagem consulta a base toda vez. Os testes não usam a internet para mais nada.

## 4. Decisão Arquitetural
**Contexto:** projeto existente. `src/Juker.Host/Juker.Host.csproj` não tem configuração de contêiner; o job `image` do `.github/workflows/ci.yml` já monta a imagem com `dotnet publish -t:PublishContainer`, sem publicar. Valem o ADR-0025 (um servidor, Compose escrito à mão, Caddy na frente), o ADR-0016 (segredo só no `.env`) e o ADR-0018 (cópia e restauração). O ADR-0025 muda dois pontos dos outros: nenhum segredo vai para o GitHub, e a cópia fica em `deploy/copias/`, sem Object Storage.

**Decisão:** três serviços e quatro scripts em Bash, que usam só Docker, `dotnet` e ferramentas comuns do Linux. Tudo o que muda de um lugar para outro fica no `.env`. A restauração entra num banco novo, que só troca de lugar com o atual no fim.

**Justificativa:** uma pessoa lê todos os arquivos em poucos minutos e ensaia nesta máquina, antes de existir servidor, o mesmo caminho que vai usar nele.

**Desvio do padrão existente:** Nenhum.

**Alternativas descartadas:** Dockerfile (o SDK do .NET já faz a imagem, sem root e com a base corrigida); Compose gerado pelo Aspire (mais peças para entender, ADR-0025); `pg_restore --clean` por cima do banco atual (deixa tabelas de uma versão mais nova e, se falhar no meio, o bar fica sem dados); verificação de saúde dentro do contêiner do Juker (a imagem não traz `curl` nem `wget`).

**ADRs:** ADR-0016, ADR-0018 e ADR-0025.

## 5. Requisitos Não-Funcionais
- **Desempenho e escala:** o Caddy comprime páginas e JSON antes de mandar ao celular — IT-03.
- **Segurança:** ver 6.2.
- **Privacidade e dados pessoais:** só o dono lê o `.env` e as cópias (UT-02 e IT-06); o log do Caddy não guarda endereço de rede nem cabeçalhos do cliente (IT-04).
- **Disponibilidade e resiliência:** Juker que cai volta sozinho, e os dados continuam depois de desligar e ligar o pacote — IT-05. Página aberta com ele fora do ar tenta de novo sozinha — IT-04. A meta do ADR-0018 (perder no máximo 24 h, voltar em até 4 h) depende também da cópia diária da SPEC-0006.
- **Acessibilidade (UI):** N/A — sem tela nesta spec.
- **Custo:** o log de cada contêiner ocupa no máximo 30 MB — IT-02.

## 6. Artefato A — Contrato
**Interface:** a pasta `deploy/`, com quatro scripts e as variáveis do `.env`; nenhuma rota ou tela nova.
O pacote tem três serviços, o Juker, o Postgres e o Caddy, e só o Caddy atende quem vem de fora.
`preparar.sh` escreve o `.env`, `atualizar.sh` põe uma versão no ar, `copia.sh` guarda o banco e `restaurar.sh` traz um banco de volta.
Todo script sai com 0 quando deu certo e com 1 quando recusou ou falhou, com o texto citado aqui na saída de erro; nenhum apaga volume do Docker.
Os scripts funcionam chamados de qualquer pasta. Sem `.env`, os três últimos param com "Falta o .env. Rode ./preparar.sh primeiro."

**Serviços do `compose.yaml`** (projeto `juker`)

| Serviço | Imagem | Portas | Volumes | Configuração |
|---|---|---|---|---|
| `juker` | `${JUKER_IMAGE}`, com `pull_policy: never` | nenhuma | nenhum | `ConnectionStrings__juker` (servidor `postgres`, banco e usuário `juker`), `Juker__PublicUrl`, `Juker__Contact`, `Juker__TrustedProxies` e `YouTube__ApiKey`; sobe quando o Postgres está saudável |
| `postgres` | `postgres:18` | nenhuma | `banco` em `/var/lib/postgresql` | saúde por `pg_isready -h 127.0.0.1 -U juker` |
| `caddy` | a versão estável 2.x mais nova no dia, fixada por número e digest | 80 e 443 | `caddy-dados` em `/data`, `caddy-config` em `/config` | `JUKER_DOMAIN` e o `Caddyfile` |

- Nos três: `restart: unless-stopped` e log `json-file` com 3 arquivos de 10 MB.
- Rede própria com `enable_ipv6: true` e duas sub-redes fixas. `Juker__TrustedProxies` recebe as duas num texto só, separadas por vírgula. Sem IPv6 na rede, todos os celulares em IPv6 chegariam com o mesmo endereço e dividiriam o limite de tentativas.
- Duas armadilhas do Postgres: na versão 18 os dados não ficam mais em `/var/lib/postgresql/data`, e um volume ali não os guarda; `pg_isready` sem `-h` responde cedo demais na primeira subida.
- Versão do Caddy: `docker pull caddy:2-alpine` e `docker run --rm caddy:2-alpine caddy version` mostram `v2.X.Y`; `docker pull caddy:2.X.Y-alpine` mostra `Digest: sha256:…`. No arquivo fica `caddy:2.X.Y-alpine@sha256:…`.

**Variáveis do `.env`**

| Variável | Quem escreve | Valor |
|---|---|---|
| `JUKER_DOMAIN` (obrigatória) | `preparar.sh` | nome do site, como `juker.meubar.com.br` |
| `JUKER_CONTACT` (obrigatória) | `preparar.sh` | e-mail ou telefone de quem instalou, entre aspas simples |
| `JUKER_DB_PASSWORD` (obrigatória) | `preparar.sh` | senha do banco, 64 caracteres hexadecimais; o banco a guarda na primeira subida, então não mude depois |
| `JUKER_IMAGE` (obrigatória) | `atualizar.sh` | imagem no ar, como `juker:20261224-213000` |
| `JUKER_PUBLIC_URL` | a pessoa | padrão `https://` e o `JUKER_DOMAIN`; só muda quando a porta não é 443 |
| `YOUTUBE_API_KEY` | a pessoa | padrão vazio |
| `JUKER_HTTP_PORT` e `JUKER_HTTPS_PORT` | a pessoa | padrão 80 e 443; `127.0.0.1:8443` atende só esta máquina |
| `JUKER_SUBNET_V4` e `JUKER_SUBNET_V6` | a pessoa | padrão `172.30.0.0/24` e `fd00:6a75::/64`; só mudam se outra rede do Docker já as usa |

- Faltando uma obrigatória, todo comando `docker compose` para e diz o nome dela e o que rodar: `./atualizar.sh` para `JUKER_IMAGE`, `./preparar.sh` para as outras.
- `.env.exemplo` traz todas, com um comentário cada e nenhum segredo preenchido. Variável vazia vale como ausente. `deploy/.gitignore` ignora `.env` e `copias/` e aceita `.env.exemplo`, que o `.gitignore` da raiz esconde.

**`Caddyfile`**
- Um site, `{$JUKER_DOMAIN}`, com certificado automático: público para domínio de verdade, do próprio Caddy para `localhost` e nomes `.internal`. HTTP é levado para HTTPS.
- `/_test`, `/_diag`, `/health` e tudo abaixo deles: 404 sem corpo, dado pelo Caddy. O resto vai para `juker:8080`.
- O Caddy já joga fora o `X-Forwarded-*` que vem de fora e escreve o próprio: não ligue `trusted_proxies` nele.
- `encode zstd gzip`. Só HTTP/1.1 e HTTP/2 (`protocols h1 h2`), porque a porta UDP do HTTP/3 não é publicada.
- Juker fora do ar: `handle_errors 502 503 504` mantém o status e responde uma página pequena, escrita no próprio arquivo, com `Content-Type: text/html; charset=utf-8` e `Cache-Control: no-store`. Em GET, "O Juker está voltando. Esta página tenta de novo sozinha." e o cabeçalho `Refresh: 5`; nos outros métodos, "O Juker está voltando. Volte e tente de novo em 1 minuto.", sem ele. O navegador não tenta de novo sozinho quando o servidor responde erro, e a TV ligada nessa hora ficaria parada.
- Sem log de acesso. O log de erros usa o formato `filter`, que apaga `request>remote_ip`, `request>remote_port`, `request>client_ip` e `request>headers`.

**Imagem.** `Juker.Host.csproj` ganha `ContainerRepository` com `juker` e `ContainerEnvironmentVariable` com `ASPNETCORE_ENVIRONMENT=Production`. O `compose.yaml` não repete o ambiente. A base padrão do SDK fica: já roda sem root, na porta 8080, com idiomas e fusos horários.

**`preparar.sh`**
1. Já existe `.env`: "Já existe um .env nesta pasta. Nada foi mudado."
2. Pergunta "Endereço do site (exemplo: juker.meubar.com.br): ". Tira os espaços das pontas e passa para minúsculas. Vale `localhost` ou nome com ponto, só com letras sem acento, números e hífen. Com `https://`, porta, caminho, número de IP ou qualquer outra coisa: "Digite só o nome do site, como juker.meubar.com.br. Número de IP não serve: o YouTube recusa vídeos."
3. Pergunta "Contato que aparece no aviso de privacidade (e-mail ou telefone): ". Também sem os espaços das pontas. Vazio, com mais de 120 letras, com aspas simples ou com `\`: "Digite um e-mail ou telefone de até 120 letras, sem aspas nem barra invertida."
4. Sorteia a senha em `/dev/urandom`, preenche uma cópia do `.env.exemplo` e a grava como `.env`, com permissão 600 desde o começo. Mostra "Pronto: .env criado. Agora rode ./atualizar.sh". A senha não aparece na tela. Recusa não deixa arquivo nenhum.

**`atualizar.sh [imagem]`**
1. Imagem informada que não está nesta máquina: "A imagem juker:x não está nesta máquina."
2. Sem argumento, monta `juker:AAAAMMDD-HHMMSS` (hora de São Paulo) com `dotnet publish src/Juker.Host/Juker.Host.csproj -c Release -t:PublishContainer -p:ContainerImageTag=…`, na pasta do código e com `--artifacts-path` numa pasta temporária. O código é o da pasta acima de `deploy/`, ou o da variável de ambiente `JUKER_REPO`. Sem código: "Não achei o código do Juker. Informe uma imagem pronta: ./atualizar.sh juker:AAAAMMDD-HHMMSS". Montagem que falha: "A imagem não foi montada. Nada foi atualizado."
3. Se o `.env` já tem uma imagem, liga o Postgres, caso esteja parado, e roda `copia.sh`. Falhou: "A cópia falhou. Nada foi atualizado."
4. Grava `JUKER_IMAGE` no `.env`, sobe tudo e recria o Caddy, para valer um `Caddyfile` novo.
5. A cada 2 s, por até 90 s, pergunta `/health/ready` por dentro: `docker compose exec -T caddy wget -q -T 5 -O /dev/null http://juker:8080/health/ready`. A variável de ambiente `JUKER_WAIT_SECONDS` troca os 90 s, também nos textos.
6. Ficou pronto: "O Juker está no ar em https://juker.meubar.com.br com a imagem juker:nova."
7. Não ficou, ou a subida deu erro: mostra as 30 últimas linhas do log do Juker, põe a imagem anterior no `.env`, sobe e espera do mesmo jeito: "A imagem juker:nova não ficou pronta em 90 s. O Juker voltou para juker:anterior." ou "A imagem juker:nova não ficou pronta em 90 s, e juker:anterior também não. Veja: docker compose logs juker". Na primeira instalação, a imagem nova fica no `.env`: "A imagem juker:nova não ficou pronta em 90 s e não há versão anterior. Veja: docker compose logs juker".

**`copia.sh`**
1. `pg_dump -Fc` para `copias/juker-AAAA-MM-DD-HHMM.dump`, na hora de São Paulo; se o nome já existe, `-2`, `-3` antes de `.dump`. Pasta com permissão 700, arquivo com 600.
2. O arquivo nasce com outro nome e só ganha o final depois de lido inteiro por `pg_restore -f /dev/null`: `pg_restore --list` lê só o começo e aceita arquivo cortado.
3. Ficam os 14 `juker-*.dump` mais novos, pela data do arquivo. O que tem outro nome não é tocado.
4. Mostra "Cópia pronta: copias/juker-2026-12-24-0430.dump". Falhou: tira o arquivo incompleto, "A cópia falhou. As cópias antigas continuam em copias/."

**`restaurar.sh arquivo`** (o caminho vale a partir da pasta de quem chama)
1. Sem arquivo: "Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump". Se o arquivo existe, liga o Postgres, caso esteja parado: a conferência usa o `pg_restore` dele. Arquivo que não existe, que não é cópia ou que está cortado: "Esse arquivo não é uma cópia inteira do Juker."
2. Pergunta "Isto troca os dados de agora pelos de juker-2026-12-24-0430.dump. Digite RESTAURAR para continuar: ". Qualquer outra resposta: "Nada foi mudado."
3. Roda `copia.sh`; a limpeza das 14 não conta nem apaga o arquivo pedido. Falhou: "A cópia de antes falhou. Nada foi mudado."
4. Para o Juker, apaga o que sobrou de uma restauração interrompida e restaura no banco `juker_nova`, criado na hora, com `pg_restore --exit-on-error`. Só com tudo certo troca os nomes, numa transação só, e apaga o banco antigo. Falhou: apaga `juker_nova`, religa o Juker e diz "A restauração falhou. Os dados de antes continuam valendo."
5. Sobe o Juker, que atualiza o banco se a cópia é de uma versão anterior, e espera como no `atualizar.sh`. Pronto: "Os dados de juker-2026-12-24-0430.dump estão no ar. Para desfazer: ./restaurar.sh copias/juker-2026-12-24-2130.dump" e, em outra linha, "As senhas da equipe voltaram a ser as daquele dia. Quem saiu ou trocou a senha depois disso precisa de uma nova: docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue <bar> --user <usuário>". Não ficou: "Os dados foram trocados, mas o Juker não ficou pronto em 90 s. Para desfazer: ./restaurar.sh copias/juker-2026-12-24-2130.dump"

**`docs/piloto.md`:** até 90 linhas; nasce com até 85, porque a SPEC-0008 e a SPEC-0039 acrescentam uma cada. Tem estes títulos e, letra por letra, as quatro linhas de comando abaixo.

| Título | O que diz |
|---|---|
| Abrir a casa | ligar a TV e o computador dela; a página abre pelo atalho; no celular, o painel (`/admin`) mostra "TV ligada"; conferir se sai som |
| Fechar a casa | tocar em "Pausar pedidos" no painel e desligar a TV e o computador; às 06:00 a fila é apagada e o bar volta a aceitar pedidos sozinho; "Recomeçar a fila", no painel, também apaga todos os pedidos, na hora |
| Ligar a TV pela primeira vez | no Chrome, entrar no YouTube com uma conta Google só da TV, com Premium, nunca a pessoal do dono, e permitir cookies de terceiros para `[*.]youtube.com`; abrir `/tv` pelo nome do site, nunca por número de IP, e usar "Conectar esta TV"; se o Chrome oferecer para salvar a senha, escolher "Nunca"; fechar todas as janelas do Chrome, criar o atalho e pô-lo para abrir com o computador; o computador não dorme, entra sozinho, sem pedir senha, e não reinicia para atualizar no horário do bar; com o teclado ao alcance de clientes, não abrir o painel nele; uma TV por bar, com divisor HDMI para várias telas; a página sempre na frente; no fim, reiniciar o computador e ver a música começar sem tocar em nada |
| Sem som | volume e saída de som da TV; Enter no teclado do computador da TV; desligar e ligar esse computador |
| Sem internet | a música para, porque o vídeo vem do YouTube, e a TV mostra "Sem conexão com o Juker. Tentando de novo…"; religar o roteador ou ligar o computador da TV na internet do celular; a TV volta sozinha; se a internet voltou e ela mostra uma página de erro do navegador, desligar e ligar o computador dela |
| Plano B | "caiu tudo: toque no celular do bar a playlist que já está baixada", com um espaço para escrever qual celular e qual playlist; baixá-la antes da primeira noite, no YouTube Music, com a mesma conta Premium, e pôr esse celular na internet pelo menos uma vez por mês, senão ela some |
| Músicas novas | os dois comandos, uma vez para cada playlist nova. `--house` vai só na playlist da casa: outra planilha com ele trocaria a playlist inteira |
| Alguém saiu da equipe | pedir na hora a quem cuida do servidor uma senha nova para o usuário dessa pessoa (`admin staff`); o acesso dela acaba na mesma hora |
| Para quem cuida do servidor | os quatro scripts, uma linha cada; atualizar só com o bar fechado; `docker compose up -d` depois de mudar o `.env`; `docker compose logs juker` |

```text
"C:\Program Files\Google\Chrome\Application\chrome.exe" --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv
google-chrome --kiosk --autoplay-policy=no-user-gesture-required --hide-crash-restore-bubble https://juker.meubar.com.br/tv
docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<link da playlist>" --kind clipe --house > casa.csv
docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < casa.csv
```

**Design:** N/A — sem interface.

**Arquivos/módulos afetados:** ver `touches`.

**Liberdade de implementação:** nomes internos, funções dos scripts, comentários dos arquivos e arranjo de pastas dentro de `touches`.

### 6.1 Mapa de Comportamentos
| Cenário | Condição / Entrada | Resultado esperado | Testes |
|---|---|---|---|
| Exemplo completo e sem segredo | `.env.exemplo` e as variáveis usadas | todas lá, segredos vazios; o Git ignora `.env` e `copias/` | UT-01 |
| Preparar | nome e contato válidos | `.env` com permissão 600 e senha sorteada, que não aparece na tela | UT-02 |
| Preparar recusa | casos do UT-03; `.env` que já existe | o texto do caso; nenhum `.env` novo, e o antigo fica igual | UT-03 |
| Scripts sem perigo | os quatro `.sh` de `deploy/` | executáveis, sem comando que apaga volume | UT-04 |
| Guia do bar | `docs/piloto.md` | os nove títulos, as quatro linhas e o plano B | UT-05 |
| Variável que falta | `.env` sem uma obrigatória; sem `.env` | o Compose para, com o nome dela e o script a rodar | IT-01 |
| Forma do pacote | `docker compose config` | portas, volumes, log, reinício, sub-redes e Caddy fixado como na tabela | IT-02 |
| Primeira subida | `preparar.sh` e `atualizar.sh` sem argumento | página inicial em HTTPS, com estilo e compressão; o Juker sabe que é HTTPS | IT-03 |
| Contêiner do Juker | a imagem que o `atualizar.sh` montou | `Production`, sem root, com o contato digitado e sem `/_test` nem por dentro | IT-03 |
| Endereço interno pedido de fora | `/_test/ping`, `/_diag/modules`, `/health/ready` | 404 sem corpo, sem chegar ao Juker | IT-04 |
| `X-Forwarded-For` forjado | `203.0.113.9` mandado pelo cliente | o Juker recebe só o endereço da conexão | IT-04 |
| Juker fora do ar | GET e POST com ele parado | 502 com o texto de cada um, e a recarga só no GET; o erro está no log do Caddy, sem endereço de rede | IT-04 |
| Queda e religada | processo do Juker encerrado; `docker compose down` e `up` | volta sozinho; os dados continuam | IT-05 |
| Copiar | 14 cópias na pasta, duas com o nome do minuto | cópia nova com `-2`; sobram 14; o resto fica | IT-06 |
| Cópia que falha | Postgres parado | o texto, sem arquivo incompleto; as antigas ficam | IT-07 |
| Restaurar e desfazer | a cópia mais antiga das 14 | dados da cópia e o lembrete das senhas; ela continua na pasta; a cópia de antes desfaz | IT-08 |
| Restaurar recusa | casos do IT-09, um deles com o Postgres parado | o texto do caso; nada muda | IT-09 |
| Restauração que falha no meio | cópia que não entra no banco novo | dados de antes, com o Juker no ar | IT-09 |
| Atualizar | imagem boa e `Caddyfile` novo | cópia antes, imagem nova, dados iguais, `Caddyfile` valendo | IT-10 |
| Atualizar com imagem ruim | imagem que nunca fica pronta | volta para a anterior, avisa e sai com 1 | IT-11 |
| Atualizar recusa; script sem `.env` | casos do IT-12 | o texto do caso; `.env` e imagem no ar iguais | IT-12 |
| Sem versão boa para voltar | primeira imagem ruim; segunda também, com o Postgres parado | os outros dois textos do passo 7 | IT-13 |
| Restaurou, mas o Juker não ficou pronto | imagem ruim no ar | o texto do passo 5, com a cópia para desfazer | IT-13 |

### 6.2 Casos de Abuso
| Caso | Gatilho | Tentativa | Resultado que bloqueia | Requisito | Testes |
|---|---|---|---|---|---|
| AB-01 | acesso | abrir de fora `/_test/ping`, `/_diag/modules` e `/health/ready`, também em maiúsculas | 404 do Caddy, sem chegar ao Juker; a página inicial abre | v5.0.0-8.2.1 | IT-03, IT-04 |
| AB-02 | acesso | falar direto com o Postgres ou com o Juker, sem passar pelo Caddy | nenhum dos dois publica porta; pelo Caddy, o site atende | regra do produto | IT-02, IT-03 |
| AB-03 | acesso | forjar `X-Forwarded-For` para ganhar tentativas novas | o Juker recebe só o endereço da conexão, e a página responde normalmente | regra do produto | IT-04 |
| AB-04 | dados-usuario | achar a senha do banco no repositório, na tela do script ou num arquivo aberto a todos | exemplo sem valor, tela sem a senha e `.env` com permissão 600; com ele, o pacote sobe | v5.0.0-13.3.1 | UT-01, UT-02, IT-03 |
| AB-05 | dados-usuario | outra pessoa do servidor ler uma cópia do banco | pasta 700 e arquivo 600; o dono lê e restaura | regra do produto | IT-06, IT-08 |
| AB-06 | dados-usuario | procurar no log do Caddy o endereço de um cliente | o erro 502 está lá, sem endereço nem cabeçalhos | regra do produto | IT-04 |

### 6.3 Propriedades
Nenhuma — são arquivos de configuração e scripts, com poucos casos, todos escritos nos testes.

## 7. Artefato B — Plano de Testes (TDD)

### 7.1 Testes de Caracterização
- N/A — a pasta `deploy/` é nova; o job `image` do CI continua montando a mesma imagem.

### 7.2 Testes Unitários
- **UT-01** — Dado os arquivos de `deploy/`, quando lidos, então toda variável usada no `compose.yaml` e no `Caddyfile` está no `.env.exemplo`, `JUKER_DB_PASSWORD` e `YOUTUBE_API_KEY` estão vazias, e `git check-ignore --no-index` pega `deploy/.env` e `deploy/copias/x.dump`, mas não `deploy/.env.exemplo`.
- **UT-02** — Dado duas cópias de `deploy/` em pastas temporárias, quando `preparar.sh` recebe " Juker.MeuBar.com.br " e "bar@exemplo.com / #2 & $HOME", então sai com 0 e o `.env` tem permissão 600, `JUKER_DOMAIN=juker.meubar.com.br`, `JUKER_CONTACT='bar@exemplo.com / #2 & $HOME'` e uma senha de 64 caracteres hexadecimais, diferente nas duas pastas e ausente da tela.
- **UT-03** — Dado uma cópia de `deploy/` sem `.env`, quando `preparar.sh` recebe os endereços `https://juker.meubar.com.br`, `juker.meubar.com.br:8443`, `juker.meubar.com.br/tv`, `192.168.0.10`, `juker`, `juker.josé.com.br` e vazio, e os contatos vazio, `D'Avila`, `a\b` e um de 121 letras, então cada um sai com 1, com o texto do passo, e nenhum `.env` aparece; numa pasta que já tem `.env`, ele fica igual, byte por byte.
- **UT-04** — Dado os quatro `.sh` de `deploy/`, quando lidos, então cada um é executável, passa em `bash -n` e não contém `down -v`, `--volumes`, `volume rm` nem `prune`.
- **UT-05** — Dado `docs/piloto.md`, quando lido, então tem até 90 linhas, os nove títulos, as quatro linhas de comando e "caiu tudo: toque no celular do bar a playlist que já está baixada".

### 7.3 Testes de Integração
"No ar" quer dizer página inicial com 200. Cada teste usa a própria tabela no banco (`prova_01`, `prova_02`), começa com `copias/` vazia e deixa o pacote no ar.
- **IT-01** — Dado um `.env` completo, quando cada uma das quatro obrigatórias é retirada e `docker compose config` roda, então falha com o nome dela e o script a rodar; sem o arquivo, falha com o nome de uma das quatro; com tudo, sai com 0.
- **IT-02** — Dado o `.env` do UT-02 com `JUKER_IMAGE` preenchida, quando `docker compose config --format json` roda, então só o `caddy` tem portas (80 e 443); os três têm `unless-stopped` e log de 3 arquivos de 10 MB; `banco` está em `/var/lib/postgresql`; a imagem do Caddy tem número e `@sha256:`; a rede tem IPv6 e as duas sub-redes, iguais às de `Juker__TrustedProxies`; e `ASPNETCORE_ENVIRONMENT` não aparece.
- **IT-03** — Dado o pacote subido por `preparar.sh` e por `atualizar.sh` sem argumento, quando a página inicial é aberta em HTTPS, então responde 200 com "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.", comprimida, com `Strict-Transport-Security`, e a folha de estilo que ela cita tem conteúdo; em HTTP, a resposta é um redirecionamento para `https://juker.internal/`, sem a porta de fora, que o Caddy não conhece; `/nao-existe` traz "Página não encontrada."; por dentro, `/health/ready` dá 200 e `/_test/ping` dá 404; no contêiner, `ASPNETCORE_ENVIRONMENT` é `Production`, `Juker__Contact` é o texto digitado e `id -u` não é 0.
- **IT-04** — Dado o mesmo `compose.yaml` e o mesmo `Caddyfile`, em `localhost`, com um segundo Caddy no lugar do Juker (por um `compose.override.yaml` do teste) que responde os cabeçalhos que recebeu, quando a página inicial é pedida com `X-Forwarded-For: 203.0.113.9`, então chegam um endereço só, que não é esse, e `X-Forwarded-Proto` `https`; `/_test`, `/_test/ping`, `/_diag/modules`, `/health/ready` e `/HEALTH/live` dão 404 sem corpo e `/healthy` chega lá; com esse serviço parado, o mesmo pedido dá 502, em HTML, com "Esta página tenta de novo sozinha." e `Refresh: 5`, um POST dá 502 com "Volte e tente de novo em 1 minuto." e sem `Refresh`, e o log do Caddy tem o erro, sem `203.0.113.9` nem o endereço que tinha chegado.
- **IT-05** — Dado uma linha gravada no banco, quando o processo do Juker recebe `bash -c 'kill -TERM 1'` por dentro do contêiner, então o contêiner reinicia sozinho e o site volta ao ar em até 60 s; e, depois de `docker compose down` e `docker compose up -d`, a linha continua lá.
- **IT-06** — Dado `copias/` com doze `juker-*.dump` de 1 a 12 dias atrás, dois com o nome do minuto atual e do seguinte e um `lista.txt`, quando `copia.sh` roda, então nasce um arquivo terminado em `-2.dump`, que `pg_restore --list` lê e traz a tabela do teste; some só o de 12 dias atrás; `lista.txt` e os dois do minuto ficam iguais; a pasta tem permissão 700 e o arquivo, 600.
- **IT-07** — Dado uma cópia boa, quando o Postgres está parado e `copia.sh` roda, então sai com 1 e o texto da falha, e `copias/` fica igual; com o Postgres de volta, sai com 0.
- **IT-08** — Dado a linha "antes" copiada num arquivo que é o mais antigo de 14, depois a linha "depois", uma tabela nova e um banco `juker_nova` esquecido, quando `restaurar.sh` recebe esse arquivo por caminho relativo, de outra pasta, e a resposta `RESTAURAR`, então sai com 0 e lembra das senhas da equipe, existe só "antes", a tabela nova sumiu, o arquivo continua lá e o site está no ar; restaurar a cópia que o script fez antes traz "depois" e a tabela de volta.
- **IT-09** — Dado o pacote no ar, quando `restaurar.sh` roda sem arquivo, com um caminho que não existe, com um texto comum, com uma cópia cortada pela metade, com o Postgres parado e a resposta `sim`, que diz "Nada foi mudado.", e com um arquivo comum no lugar da pasta `copias/`, então sai com 1 e o texto de cada caso, sem reiniciar o Juker; e com a cópia de uma tabela que tem uma linha e `CHECK (current_database() = 'juker')`, que não entra em banco de outro nome, diz que a restauração falhou, os dados são os mesmos e o site está no ar. O teste apaga essa tabela no fim.
- **IT-10** — Dado a mesma imagem com outra etiqueta e um `Caddyfile` trocado por um com o cabeçalho `X-Prova: 1`, quando `atualizar.sh` recebe essa etiqueta, então sai com 0, o contêiner e o `.env` têm a etiqueta nova, o `.env` segue com permissão 600, há uma cópia a mais, a linha do teste continua e a página inicial traz `X-Prova`.
- **IT-11** — Dado a imagem do Caddy com uma etiqueta `juker:…` do teste, que nunca responde na porta 8080, quando `atualizar.sh` a recebe com `JUKER_WAIT_SECONDS=40`, então sai com 1 e "O Juker voltou para" com a imagem anterior; o contêiner e o `.env` têm a anterior e o site está no ar.
- **IT-12** — Dado o pacote no ar, quando `atualizar.sh` roda com `juker:nao-existe`, sem argumento e sem código por perto, com `JUKER_REPO` numa pasta de projeto que não compila e com um arquivo comum no lugar da pasta `copias/`, então sai com 1 e o texto de cada caso, e o `.env`, o contêiner e o site ficam iguais; numa pasta sem `.env`, os três scripts pedem `./preparar.sh`.
- **IT-13** — Dado outro pacote, sem imagem no `.env`, e duas etiquetas da imagem do Caddy, quando `atualizar.sh` recebe a primeira e, depois de `docker compose stop`, a segunda, com `JUKER_WAIT_SECONDS=5`, então sai com 1 e diz primeiro que não há versão anterior e depois que a anterior também não ficou pronta; e `restaurar.sh`, com uma cópia feita ali, diz que os dados foram trocados, mas o Juker não ficou pronto.

### 7.4 Testes de Contrato
- N/A — as specs que usam este contrato dependem da implementação (`depends_on`).

### 7.5 Testes E2E
- N/A — a jornada é provada na SPEC-0036, que abre o pacote no navegador.

### 7.6 Outros
- `bash tools/ci/ci-tools.sh shellcheck deploy/*.sh` sem nenhum aviso, antes do review.

**Dublês e dados de teste:** tudo em `tests/Juker.IntegrationTests/Package`, no namespace da pasta, que a suíte `pacote` do `sdd-config.yml` filtra, e na coleção `NestedTestRun`, que roda sozinha depois das outras.
- Um pacote montado uma vez para a classe e um para cada um de IT-04 e IT-13: cópia de `deploy/` em pasta temporária, sem o `.env` nem a `copias/` de quem já usa o pacote nesta máquina, `COMPOSE_PROJECT_NAME=juker-teste-<8 letras sorteadas>` e, no `.env`, portas livres acima de 20000 em `127.0.0.1` e sub-redes próprias (`10.213.<n>.0/24` e `fd00:6a75:<n>::/64`, com `n` sorteado uma vez por execução dos testes, de 1 a 254, e somado de 1 a cada pacote novo; depois de 254 vem 1). `JUKER_REPO` é `RepositoryPaths.Root`.
- A peça que monta o pacote recebe o nome do site: a SPEC-0036 a usa com `localhost`. Aqui o nome é `juker.internal`, com a porta em `JUKER_PUBLIC_URL`, e o contato é o do UT-02. Em `localhost` a SPEC-0009 não manda `Strict-Transport-Security`, que é a prova de que o Juker reconhece o HTTPS do Caddy.
- O cliente HTTP vem do `IHttpClientFactory`, com um `SocketsHttpHandler` que liga em `127.0.0.1` e só aceita certificado emitido por "Caddy Local Authority". Espera é com `HealthPolling`.
- Os processos filhos não herdam `JUKER_*`, `YOUTUBE_*` nem `MSBuild*`. No fim, mesmo com falha: `docker compose down --volumes` só nos projetos criados e `docker image rm` só nas etiquetas criadas.

**Ambiente de execução:** local com Docker e CI (job `integration`).

## 8. Plano de Rollout
- **Estratégia:** merge na `main`; não há ambiente no ar até a SPEC-0006.
- **Dados/schema:** N/A — nenhuma tabela nova.
- **Compatibilidade:** a imagem passa a rodar em `Production` por padrão; o CI continua mudando nome e etiqueta por parâmetro.
- **Observabilidade:** `docker compose logs`, com limite de tamanho; todo script diz o que fez e sai com 0 ou 1.
- **Rollback:** reverter o merge. No pacote em uso, `./atualizar.sh` com a imagem anterior.
- **Etapas de migração/coexistência:** N/A — não é migração.

## 9. Questões em Aberto
Nenhuma

## 10. Aprovação (H1)
Registrada no frontmatter (`approved_by`, `approved_at`) somente depois que o humano responder "Aprovado". O arquiteto nunca aprova a própria spec.

## 11. Checklist de Implementação
**Fase 1: arquivos e preparo**
- [x] Red: UT-02, UT-03 e UT-05 com a tag `SPEC-0035:<ID>`, falhando pelo motivo certo
- [x] Green: `.env.exemplo`, `.gitignore`, `preparar.sh` e `docs/piloto.md`
- [x] Refactor e validação (G2/G3)

**Fase 2: pacote no ar**
- [x] Red: UT-01 e IT-01 a IT-05
- [x] Green: `Juker.Host.csproj`, `compose.yaml`, `Caddyfile` e a primeira subida pelo `atualizar.sh`
- [x] Refactor e validação (G2/G3)

**Fase 3: cópia, restauração e atualização**
- [x] Red: UT-04 e IT-06 a IT-13
- [x] Green: `copia.sh`, `restaurar.sh` e, no `atualizar.sh`, a cópia antes e a volta à imagem anterior
- [x] Refactor e validação (G2/G3)

**Fase final: integração, entrega e documentação**
- [x] Review independente (G4)
- [x] Integração + CI verde (G5) e H2
- [x] G6 N/A: não há ambiente no ar; o deploy é a SPEC-0006
- [x] Relatório de Entrega, docs raiz e CHANGELOG (G7)

## 12. Registro de Gates
<!-- Status: PENDING | PASS | FAIL | N/A. PASS e N/A exigem evidência (comando + resultado, SHA, execução de CI, veredito). -->
| Gate | Status | Evidência | Data |
|---|---|---|---|
| G0 Spec | PASS | validate: 0 erro(s) — 6b09ee7 | 2026-12-24 |
| G1 Red | PASS | verify G1: PASS; suítes afetadas 4/14: it_produto exit 0 (verde: duration: 4s 541ms); pacote exit 2 (red: Test run completed with non-success exit code: 2 (see: https://aka.ms/testingplatform/exit); arquitetura exit 0 (verde: duration: 3s 124ms); docs exit 0 (verde: G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 11 aviso(s)) — b9edbbf | 2026-12-25 |
| G2 Green | PASS | build exit 0 (Time Elapsed 00:00:38.54); suítes afetadas 5/14: it_produto exit 0 (duration: 4s 509ms); pacote exit 0 (duration: 3m 14s 438ms); e2e exit 0 (duration: 26s 260ms); arquitetura exit 0 (duration: 3s 052ms); docs exit 0 (G0 [projeto inteiro, exceto 0 rascunho(s)]: PASS — 0 erro(s), 12 aviso(s)); lint exit 0 () — 9818b81 | 2026-12-26 |
| G3 Arquitetura | PASS | arch_test exit 0 (duration: 2s 795ms) — 9818b81 | 2026-12-26 |
| G4 Review | PASS | verify G1+G4: PASS; revisão: Reviewer independente: APPROVED em 9818b81 (ACH-01 a ACH-06 fechados; 2 minor novos, ACH-07 e ACH-08) — 9818b81 | 2026-12-26 |
| G5 Integração & CI | PASS | build exit 0 (Time Elapsed 00:00:40.36); test exit 0 (duration: 5m 04s 353ms); test_integration exit 0 (duration: 4m 45s 402ms); test_e2e exit 0 (duration: 28s 715ms); arch_test exit 0 (duration: 3s 148ms); security_scan exit 0 ([90m1:53AM[0m [32mINF[0m [1mno leaks found[0m); dispensada: secrets (já roda no security_scan (gitleaks com --redact) e no job security do CI), dependencies (já roda no security_scan (dotnet list package --vulnerable) e no job security do CI), code (os analisadores do .NET rodam no build, com aviso tratado como erro), iac (sem infraestrutura como código até a SPEC-0006) — 2f48f21 | 2026-12-26 |
| H2 Integração aprovada | PASS | política auto-on-green (aprovada por thomas em 2026-10-13); G5 PASS | 2026-12-26 |
| G6 Deploy | N/A | não há ambiente no ar; o deploy é a SPEC-0006 | 2026-12-26 |
| G7 Pronto & Docs | PASS | Relatório de Entrega e Definição de Pronto: ok — a023e03 (árvore suja) | 2026-12-26 |

### Histórico de reprovações
- G4 FAIL 2026-12-26 — atualizar.sh interrompido perde a última imagem boa (ACH-01) e o log do Caddy guarda o endereço do cliente dentro do campo error (ACH-02) — 8c74bd5
- G4 PASS 2026-12-26 — depois de 1 reprovação(ões)

## 13. Registro de Impedimentos
<!-- Toda parada é registrada pelo Architect com `spec_graph.py impede` e fechada com `resolve` — não edite à mão. Tipos: spec (spec errada/incompleta → resolve com Emenda) | decisão (só o humano decide → resposta ou ADR) | trabalho (falta algo que exige código → SPEC-NNNN nova) | externo (acesso, ambiente, terceiro → ação tomada) | falha (3 FAILs seguidos no mesmo gate → diagnóstico e decisão). Com impedimento aberto a spec aparece como parada no INDEX e não pode ser fechada. -->
| ID | Aberto em | Fase/Gate | Tipo | Descrição | Tentativas | Responsável | Resolução | Fechado em |
|---|---|---|---|---|---|---|---|---|

## Registro de Achados
<!-- Escrito só pela ferramenta: `finding` registra o achado e `guard` dá o destino — não edite à mão. -->
| ID | Data | Origem | Severidade | Classe | Achado | Destino | Prova | Revisar em |
|---|---|---|---|---|---|---|---|---|
| ACH-01 | 2026-12-26T03:37:27Z | review | major | interrupcao-sem-volta | deploy/atualizar.sh:76: interrompido na espera, deixa a imagem ruim no .env sem avisar, e a atualização seguinte a trata como a anterior: a última imagem boa se perde | teste:tests/Juker.IntegrationTests/Package/InterruptedScriptsTests.cs | vermelho em 915dad1 (.env ficava com juker:ruim), verde em 9818b81; interromper.py do revisor confirma (manual) | 2027-06-24 |
| ACH-02 | 2026-12-26T03:37:27Z | review | major | dado-pessoal-no-log | deploy/Caddyfile:5: o endereço do cliente que some no meio da resposta (HTTP/1.1) sai dentro do texto do campo error | teste:tests/Juker.IntegrationTests/Package/EdgeTests.cs | vermelho em 915dad1 em IPv4 e IPv6, verde em 9818b81; o revisor repetiu com dois Caddys de verdade (manual) | 2027-06-24 |
| ACH-03 | 2026-12-26T03:37:27Z | review | minor | corrida-entre-scripts | deploy/copia.sh:27: dois scripts ao mesmo tempo: duas cópias no mesmo minuto ficam com o mesmo nome e uma apaga a outra | teste:tests/Juker.IntegrationTests/Package/ScriptLockTests.cs | vermelho em 915dad1 nos quatro pares, verde em 9818b81 (manual) | 2027-06-24 |
| ACH-04 | 2026-12-26T03:37:28Z | review | minor | sobra-de-interrupcao | deploy/copia.sh:19 e deploy/atualizar.sh:17: queda de energia deixa .incompleta-* com dados do banco, e Ctrl+C deixa a pasta da montagem | teste:tests/Juker.IntegrationTests/Package/InterruptedScriptsTests.cs | vermelho em 915dad1 (sobravam .incompleta-* e juker-imagem-*), verde em 9818b81 (manual) | 2027-06-24 |
| ACH-05 | 2026-12-26T03:37:28Z | review | minor | texto-incompleto | deploy/restaurar.sh:35: se religar o Juker falhar, o texto não diz que ele ficou parado | teste:tests/Juker.IntegrationTests/Package/InterruptedScriptsTests.cs | vermelho em 915dad1 (faltava a linha), verde em 9818b81 (manual) | 2027-06-24 |
| ACH-06 | 2026-12-26T03:37:28Z | review | minor | queda-de-energia | deploy/restaurar.sh:68: faltou luz durante a restauração e o Juker não volta sozinho; o guia não diz o que fazer | teste:tests/Juker.IntegrationTests/Package/PackageFilesTests.cs | vermelho em 915dad1 (o guia não falava disso), verde em 9818b81 (manual) | 2027-06-24 |
| ACH-07 | 2026-12-26T04:41:14Z | review | minor | registro-velho | deploy/atualizar.sh:81: o .versao-anterior vale mais que o .env mesmo quando a imagem dele já não está na máquina; só em sequência rara de queda de energia, imagem apagada e atualização que falha |  |  |  |
| ACH-08 | 2026-12-26T04:41:14Z | review | minor | texto-falso | deploy/atualizar.sh:52: se gravar o .env falhar na volta (disco cheio), o texto diz que a versão anterior também não ficou pronta, mas ela nem foi tentada |  |  |  |

## 14. Relatório de Entrega
<!-- Preenchido no CLOSE (G7). Diz o que foi feito, como, e prova que foi resolvido. Para status implemented o validate exige todas as subseções preenchidas, todo teste do plano com PASS + evidência e a Definição de Pronto toda marcada. -->

### O que foi entregue
O Juker pode ser instalado e cuidado com quatro comandos: `preparar.sh` cria a configuração com senha sorteada, `atualizar.sh` põe uma versão no ar, `copia.sh` guarda os dados e `restaurar.sh` volta a uma cópia. O pacote sobe o Juker, o Postgres e o Caddy, com HTTPS, e volta sozinho depois de uma queda. Se uma versão nova não fica pronta, a anterior volta sozinha. O `docs/piloto.md` explica tudo em menos de 90 linhas para quem cuida do bar.

### Como foi feito
Testes em `e91b2d2` (esqueleto), `ac82750`, `7160976`, `3238d7c`, `58e1307`, `6cd0371`, `915dad1`, `fd6b951` e `9818b81`; código em `e9fb085`, `d196103`, `b2e2ef6`, `88e0f63`, `1c980f0`, `4fdd10f` e `9a157f9`.

- Atualizar e restaurar fazem uma cópia antes de mudar qualquer coisa, e nenhum script apaga volume.
- A restauração monta tudo num banco à parte e troca os nomes numa transação só: interrompida no meio, os dados de antes ficam.
- Interromper a atualização ou a restauração (Ctrl+C, terminal fechado, queda de energia) não perde a última versão boa nem deixa o Juker parado, e só um dos três scripts roda por vez na pasta.
- A cópia só ganha o nome final depois de lida inteira.
- Só o Caddy abre portas. O log dele não guarda endereço de rede nem cabeçalhos do cliente, nem dentro do texto dos erros.
- Detalhes escolhidos na construção, sem mudar o contrato: o Caddy comprime a partir de 256 bytes, porque a página inicial tem 441; e o erro de Juker fora do ar sai num registro à parte.
- O que os três scripts têm em comum ficou em `deploy/comum.bash`, e o `deploy/.shellcheckrc` faz o shellcheck lê-lo.
- A primeira revisão reprovou o pacote (ACH-01 a ACH-06); tudo foi corrigido com teste antes, e a segunda aprovou.

### Prova de Correção
N/A — não é correção de defeito.

### Verificação
| Teste | Comportamento | Resultado | Evidência |
|---|---|---|---|
| UT-01 | Toda variável usada no `compose.yaml` e no `Caddyfile` está no `.env.exemplo`, `JUKER_DB_PASSWORD` e `YOUTUBE_API_KEY` estão vazias, e `git check-ignore --no-index`… | PASS | `PackageFilesTests.cs`; CI 51899429329 do PR 36 |
| UT-02 | Sai com 0 e o `.env` tem permissão 600, `JUKER_DOMAIN=juker.meubar.com.br`, `JUKER_CONTACT='bar@exemplo.com / #2 & $HOME'` e uma senha de 64 caracteres hexadecimais,… | PASS | `PrepareScriptTests.cs`; CI 51899429329 do PR 36 |
| UT-03 | Cada um sai com 1, com o texto do passo, e nenhum `.env` aparece; numa pasta que já tem `.env`, ele fica igual, byte por byte | PASS | `PrepareScriptTests.cs`; CI 51899429329 do PR 36 |
| UT-04 | Cada um é executável, passa em `bash -n` e não contém `down -v`, `--volumes`, `volume rm` nem `prune` | PASS | `PackageFilesTests.cs`; CI 51899429329 do PR 36 |
| UT-05 | Tem até 90 linhas, os nove títulos, as quatro linhas de comando e "caiu tudo: toque no celular do bar a playlist que já está baixada" | PASS | `PackageFilesTests.cs`; CI 51899429329 do PR 36 |
| IT-01 | Falha com o nome dela e o script a rodar; sem o arquivo, falha com o nome de uma das quatro; com tudo, sai com 0 | PASS | `ComposeFileTests.cs`; CI 51899429329 do PR 36 |
| IT-02 | Só o `caddy` tem portas (80 e 443); os três têm `unless-stopped` e log de 3 arquivos de 10 MB; `banco` está em `/var/lib/postgresql`; a imagem do Caddy tem número e… | PASS | `ComposeFileTests.cs`; CI 51899429329 do PR 36 |
| IT-03 | Responde 200 com "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.", comprimida, com `Strict-Transport-Security`, e a folha de estilo que… | PASS | `RunningPackageTests.cs`, `TerminalVariablesTests.cs`; CI 51899429329 do PR 36 |
| IT-04 | Chegam um endereço só, que não é esse, e `X-Forwarded-Proto` `https`; `/_test`, `/_test/ping`, `/_diag/modules`, `/health/ready` e `/HEALTH/live` dão 404 sem corpo e… | PASS | `EdgeTests.cs`; CI 51899429329 do PR 36 |
| IT-05 | O contêiner reinicia sozinho e o site volta ao ar em até 60 s; e, depois de `docker compose down` e `docker compose up -d`, a linha continua lá | PASS | `RunningPackageTests.cs`; CI 51899429329 do PR 36 |
| IT-06 | Nasce um arquivo terminado em `-2.dump`, que `pg_restore --list` lê e traz a tabela do teste; some só o de 12 dias atrás; `lista.txt` e os dois do minuto ficam… | PASS | `InterruptedScriptsTests.cs`, `RunningPackageTests.cs`; CI 51899429329 do PR 36 |
| IT-07 | Sai com 1 e o texto da falha, e `copias/` fica igual; com o Postgres de volta, sai com 0 | PASS | `RunningPackageTests.cs`; CI 51899429329 do PR 36 |
| IT-08 | Sai com 0 e lembra das senhas da equipe, existe só "antes", a tabela nova sumiu, o arquivo continua lá e o site está no ar; restaurar a cópia que o script fez antes… | PASS | `RunningPackageTests.cs`, `TerminalVariablesTests.cs`; CI 51899429329 do PR 36 |
| IT-09 | Sai com 1 e o texto de cada caso, sem reiniciar o Juker; e com a cópia de uma tabela que tem uma linha e `CHECK (current_database() = 'juker')`, que não entra em… | PASS | `InterruptedScriptsTests.cs`, `RunningPackageTests.cs`, `ScriptLockTests.cs`; CI 51899429329 do PR 36 |
| IT-10 | Sai com 0, o contêiner e o `.env` têm a etiqueta nova, o `.env` segue com permissão 600, há uma cópia a mais, a linha do teste continua e a página inicial traz `X-Prova` | PASS | `RunningPackageTests.cs`; CI 51899429329 do PR 36 |
| IT-11 | Sai com 1 e "O Juker voltou para" com a imagem anterior; o contêiner e o `.env` têm a anterior e o site está no ar | PASS | `InterruptedScriptsTests.cs`, `RunningPackageTests.cs`; CI 51899429329 do PR 36 |
| IT-12 | Sai com 1 e o texto de cada caso, e o `.env`, o contêiner e o site ficam iguais; numa pasta sem `.env`, os três scripts pedem `./preparar.sh` | PASS | `RunningPackageTests.cs`, `ScriptLockTests.cs`; CI 51899429329 do PR 36 |
| IT-13 | Sai com 1 e diz primeiro que não há versão anterior e depois que a anterior também não ficou pronta; e `restaurar.sh`, com uma cópia feita ali, diz que os dados foram… | PASS | `FirstInstallTests.cs`; CI 51899429329 do PR 36 |

### Definição de Pronto
- [x] Todos os testes do plano passando e listados na Verificação
- [x] Todo comportamento do Mapa de Comportamentos coberto e verificado
- [x] Suíte completa, arquitetura e CI verdes no resultado integrado (G5)
- [x] Review independente sem achados blocker/major (G4)
- [x] Padrão arquitetural existente mantido, ou desvio coberto por ADR aprovado
- [x] Requisitos não-funcionais medidos com evidência (ou N/A justificado) — o log de cada contêiner ocupa até 30 MB (IT-02); só o dono lê a configuração e as cópias (UT-02 e IT-06); o log do Caddy não traz endereço nem cabeçalhos (IT-04); a primeira subida leva cerca de 30 s nesta máquina, com a compilação da imagem
- [x] Disponível no ambiente-alvo via pipeline, com smoke/E2E passando no ambiente (G6) — N/A: não há ambiente no ar até a SPEC-0006; integrada à `main`
- [x] Observabilidade e rollback prontos conforme o Plano de Rollout
- [x] Documentação raiz e CHANGELOG atualizados (G7) — documentação nesta entrega; a entrada do CHANGELOG sai no PR de versão (`index_policy: release`)
- [x] Guia de jornadas e mapa do sistema atualizados quando a entrega muda uma jornada ou um componente (G7) — N/A: o projeto não tem esses dois documentos
- [x] Pendências registradas como novas specs (ou nenhuma) — Nenhuma spec nova. Conferir na SPEC-0043 as linhas do guia sobre o Chrome e o Windows, que não dá para testar aqui. Cada atualização deixa a imagem anterior no disco (357 MB), e nada a apaga ainda. Dois achados menores ficam abertos, ACH-07 e ACH-08: casos raros da volta automática, sem perda de dados.
- [x] Textos da interface em português do Brasil, sem conceitos fora do produto (contas, créditos, mesa, música ao vivo)

### Deploy
N/A — não há ambiente no ar até a SPEC-0006. Integrada à `main` pelo PR 36, com merge commit.

### Pendências
Nenhuma spec nova. Conferir na SPEC-0043 as linhas do guia sobre o Chrome e o Windows, que não dá para testar aqui. Cada atualização deixa a imagem anterior no disco (357 MB), e nada a apaga ainda. Dois achados menores ficam abertos, ACH-07 e ACH-08: casos raros da volta automática, sem perda de dados.

## 15. Emendas
<!-- Mudança em spec aprovada: uma linha por emenda. -->
| Versão do contrato | Data | Mudança | Motivo | Specs impactadas | Aprovado por |
|---|---|---|---|---|---|
