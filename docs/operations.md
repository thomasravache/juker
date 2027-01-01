# Juker no servidor: roteiro de quem cuida dele

Como criar o servidor, publicar, copiar os dados, restaurar, trocar segredos e revisar todo mês. O guia do bar é o `docs/piloto.md`.

Nos exemplos, troque:
- `juker.meubar.com.br` pelo nome do seu site;
- `rock` pelo nome curto do seu bar, o que aparece no link do cliente depois de `/b/`.

Cada bloco de comandos diz onde roda:
- **nesta máquina**: o seu computador, na pasta `deploy` do código (`cd deploy`);
- **no servidor**: depois de `ssh juker@juker.meubar.com.br` e de `cd /opt/juker/deploy`. Para sair dele, `exit`.

Rode uma linha por vez e confira o que ela mostra antes da próxima. Apareceu outra coisa? Pare e pergunte ao agente.

## Quem faz o quê

| A pessoa | O agente |
|---|---|
| cria a conta no provedor, paga e liga o alerta de gasto em €20 | compara os planos no dia, na página oficial de cada um |
| cria a chave SSH e o servidor, colando o `cloud-init.yaml` | escreve e testa esse arquivo |
| compra o domínio e o aponta para o servidor | confere de fora se o nome já responde |
| no servidor, roda `preparar.sh` e digita os segredos no `.env` | explica cada linha |
| roda `publicar.sh` e `baixar-copia.sh` | escreve e testa os scripts; depois de publicar, roda o smoke contra o endereço |
| cria a conta da verificação de fora | diz o endereço a vigiar |

- Senha, chave e conteúdo do `.env` nunca passam pelo chat, por foto de tela nem por linha de comando. Se passarem, vazaram: troque-os, pelo título "Trocar segredos".
- O agente não entra no servidor. Para o que só se vê lá dentro, a pessoa roda o comando deste roteiro e cola a resposta. Nenhum comando de conferência daqui mostra segredo. A senha nova que o `admin staff` mostra é segredo: não cole.

## Servidor

Só crie o servidor depois que `docs/piloto/teste-da-tv.md` terminar com a decisão "Seguir com o YouTube" (SPEC-0043). Antes disso, seria pagar por algo que talvez não sirva.

**A chave SSH.** É ela, e não uma senha, que abre o servidor. Nesta máquina:

1. Veja se você já tem uma: `ls ~/.ssh/id_ed25519.pub`. Apareceu o nome do arquivo? Pule para o passo 3.
2. Não existe? Crie com `ssh-keygen -t ed25519`. Aceite o lugar que ele sugere e digite uma senha para a chave. Se ele perguntar se pode trocar um arquivo que já existe, responda `n`.
3. Rode `ssh-add` e digite a senha da chave. Deve aparecer `Identity added`. Repita este passo depois de ligar o computador, antes de publicar ou de baixar a cópia.

**O servidor.** No site do provedor:

1. Crie a conta e ponha a forma de pagamento.
2. Ligue o alerta de gasto em €20 por mês.
3. Nesta máquina, na pasta do código (a que contém `deploy`), rode a linha abaixo. Ela mostra o arquivo que cria o servidor, já com a sua chave pública. A chave pública não é segredo.
   ```bash
   sed "s|COLE_AQUI_A_CHAVE_PUBLICA|$(cat ~/.ssh/id_ed25519.pub)|" deploy/servidor/cloud-init.yaml
   ```
4. Copie tudo o que apareceu, de `#cloud-config` até a última linha.
5. No site, peça um servidor novo: Ubuntu 24.04 LTS ou LTS mais novo, processador x86-64 (não ARM), 2 processadores, 4 GB de memória e 40 GB de disco, de preferência em São Paulo.
6. Cole o texto no campo "cloud-init" ou "user data". Sem isso, o servidor nasce sem o Juker poder entrar: se esqueceu, apague-o e crie outro.
7. O provedor tem um firewall próprio, no site? Libere nele também as portas 22, 80 e 443, em TCP. Sem a 22 você não entra no servidor; sem a 80 e a 443, o site não abre.
8. Crie o servidor e anote o endereço IPv4 dele e, se houver, o IPv6.

**A primeira entrada.** Espere uns 5 minutos. No lugar de `203.0.113.10`, ponha o IPv4 do servidor.

1. No site do provedor, abra o console do servidor e procure `BEGIN SSH HOST KEY FINGERPRINTS`. Anote a linha que termina em `(ED25519)`: é a impressão digital do servidor.
2. Nesta máquina, rode `ssh juker@203.0.113.10`. Ele mostra uma impressão digital e pergunta se pode continuar.
3. É igual à do console? Digite `yes`. É diferente? Digite `no` e pare: pode não ser o seu servidor.
4. No servidor, rode `cloud-init status --wait`. Demora alguns minutos e termina em `status: done`.
5. Rode `docker version`. Em `Server`, a versão deve ser 27 ou mais. Com uma mais antiga, os celulares em IPv6 chegam todos com o mesmo endereço.
6. Rode `systemctl list-timers juker-copia.timer`. A próxima cópia deve ser às 04:30.
7. Saia com `exit`.

## Domínio

1. Compre o domínio e ligue a renovação automática. Domínio vencido tira o site do ar.
2. No site em que o comprou, abra a parte de DNS e crie um registro `A`: nome `juker`, valor o IPv4 do servidor, validade (TTL) de 5 minutos.
3. O servidor tem IPv6? Crie também um registro `AAAA`, com o mesmo nome e a mesma validade, e o IPv6 como valor. Não tem? Não crie.
4. Deixe desligado qualquer "proxy" ou "CDN" na frente do site. Com ele, todos os celulares chegam ao Juker com o mesmo endereço.
5. Depois de uns 10 minutos, nesta máquina, rode `getent ahosts juker.meubar.com.br`. Deve aparecer o endereço do servidor.

Na primeira vez em que você usar o nome no lugar do número, o `ssh` pergunta de novo pela impressão digital. Ela é a mesma.

## Primeira publicação

O domínio já precisa apontar para o servidor: é assim que o certificado do site sai sozinho.

**Nesta máquina**, para provar a versão antes:

1. Rode `./preparar.sh`. No endereço, digite `localhost`; no contato, o seu e-mail ou telefone. Deve aparecer `Pronto: .env criado`. Se disser que já existe um `.env`, siga em frente.
2. Rode `./atualizar.sh`. Demora alguns minutos e termina em `O Juker está no ar em https://localhost`, com o nome da imagem.
3. Abra `https://localhost` no navegador. Ele avisa que não conhece o certificado: nesta máquina, pode continuar. Deve aparecer a página inicial do Juker.
4. Rode `./servidor/publicar.sh juker@juker.meubar.com.br` e digite `PUBLICAR`. Na primeira vez ele para em `Os arquivos chegaram, mas falta o .env no servidor`. É o esperado.

**No servidor**:

1. Entre com `ssh juker@juker.meubar.com.br` e vá para a pasta com `cd /opt/juker/deploy`.
2. Rode `./preparar.sh`. No endereço, digite `juker.meubar.com.br`; no contato, o que vai aparecer no aviso de privacidade.
3. No fim ele sugere rodar o `./atualizar.sh`. Não rode: no servidor não há código para montar.
4. Abra o arquivo com `nano .env`. Depois de `YOUTUBE_API_KEY=`, cole a chave do YouTube. Depois de `JUKER_ALERTS_URL=`, cole o endereço dos avisos. Não mude o resto.
5. Salve com Ctrl+O e Enter, e feche com Ctrl+X.
6. Saia com `exit`.

**Nesta máquina**, de novo:

1. Rode `./servidor/publicar.sh juker@juker.meubar.com.br` e digite `PUBLICAR`. Deve terminar em `O Juker está no ar em https://juker.meubar.com.br`, com o nome da imagem.
2. Abra `https://juker.meubar.com.br` no celular, fora do Wi-Fi. A página inicial deve abrir sem aviso de certificado.
3. Avise o agente: ele roda o smoke contra o endereço.

**No servidor**, para provar os avisos:

```bash
docker compose exec -T juker dotnet Juker.Host.dll admin test-alert
```

Deve aparecer `Aviso de teste enviado.`, e a mensagem deve chegar ao seu celular.

## Bar, equipe e catálogo

Tudo no servidor, em `/opt/juker/deploy`.

1. Crie o bar, com os números de comanda que ele usa. O comando mostra como o bar ficou.
   ```bash
   docker compose exec -T juker dotnet Juker.Host.dll admin venue --slug rock --name "Bar do Rock" --comandas 1-300
   ```
2. Crie cada pessoa da equipe. O comando mostra a senha dela uma vez só: entregue em mãos. Rodar de novo para a mesma pessoa gera outra senha.
   ```bash
   docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana --name "Ana"
   ```
3. Monte a planilha da playlist da casa, com o link dela no YouTube. O comando diz quantas músicas escreveu.
   ```bash
   docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<link da playlist>" --kind clipe --house > ~/casa.csv
   ```
   A playlist é toda do mesmo gênero? Escreva também `--genre sertanejo`, ou mais de um, como `--genre sertanejo,forro`. O dono escolhe os gêneros do bar no painel, em Ajustes, e daí em diante só aparece música com gênero.
4. Confira a planilha com `less ~/casa.csv`. Para sair, tecle `q`.
5. Ponha as músicas no catálogo. O comando diz quantas entraram.
   ```bash
   docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < ~/casa.csv
   ```
6. Apague a planilha com `rm ~/casa.csv`.
7. Repita os passos 3 a 6 para cada playlist ou canal, sem `--house`: outra planilha com essa palavra trocaria a playlist da casa inteira. Para karaokê, use `--kind karaoke`.
8. Abra `https://juker.meubar.com.br/b/rock`. Deve aparecer a entrada do bar.

Para conferir na hora se as músicas ainda tocam:

```bash
docker compose exec -T juker dotnet Juker.Host.dll admin check-catalog
```

## Verificação de fora

Um serviço de fora abre o site de tempos em tempos e avisa quando ele cai.

1. Crie uma conta num serviço grátis que aceite uso comercial. O agente ajuda a comparar os do dia.
2. Crie uma verificação do endereço `https://juker.meubar.com.br/b/rock`, de 5 em 5 minutos, esperando a resposta 200. Essa página prova o Caddy, o Juker e o banco de uma vez.
3. Ligue o aviso por e-mail ou pelo aplicativo do serviço, no seu celular.
4. Com o bar fechado, prove que ele funciona. No servidor, rode `docker compose stop juker`, espere 10 minutos e rode `docker compose start juker`. Devem chegar dois avisos: o da queda e o da volta.

## Atualizar e voltar

Só com o bar fechado, e com a `main` verde no CI.

**Atualizar**, nesta máquina:

1. Traga o código novo com `git switch main` e `git pull`.
2. Rode `./atualizar.sh`. Deve terminar em `O Juker está no ar em https://localhost`.
3. Abra `https://localhost` e confira o que mudou.
4. Rode `./servidor/publicar.sh juker@juker.meubar.com.br` e digite `PUBLICAR`. Deve terminar em `O Juker está no ar em https://juker.meubar.com.br`.

O servidor copia os dados antes de trocar a versão e volta sozinho para a anterior se a nova não funcionar.
Se a publicação parar no meio, publique de novo antes de abrir o bar: os arquivos do pacote podem já ter mudado no servidor, mesmo com a versão antiga no ar.

**Voltar para a versão anterior**, no servidor:

1. Veja as versões que estão lá com `docker image ls juker`. A coluna `TAG` traz a data e a hora em que cada uma foi montada.
2. Rode `./atualizar.sh juker:20261224-213000`, com a versão que você quer no lugar desta. Deve terminar em `O Juker está no ar`, com essa versão.

## Cópias e restauração

O servidor copia os dados toda madrugada, às 04:30, e guarda as 14 cópias mais novas em `/opt/juker/deploy/copias`. Se a cópia falhar, chega um aviso. As cópias trazem dados de clientes: não mande para ninguém nem ponha em pasta compartilhada.

**Uma vez por semana**, nesta máquina, traga a mais nova para cá. É ela que salva o bar se o servidor se perder:

```bash
./servidor/baixar-copia.sh juker@juker.meubar.com.br
```

Deve aparecer `Cópia guardada em`, com o caminho do arquivo em `~/juker-copias`. As que têm mais de 21 dias saem dali sozinhas.

**A cada 3 meses**, prove que a cópia serve. Tudo nesta máquina:

1. Anote a hora e rode `./restaurar.sh ~/juker-copias/juker-2026-12-24-0430.dump`, com o nome da cópia que acabou de chegar. Digite `RESTAURAR`.
2. No fim, ele mostra `Para desfazer:` e uma linha de comando. Guarde essa linha.
3. Abra `https://localhost/b/rock`. O bar deve aparecer. Anote a hora de novo.
4. Rode a linha que você guardou e digite `RESTAURAR`. Os dados de antes voltam.
5. Esse segundo comando também mostra `Para desfazer:`, com o nome de uma cópia. Ela tem os dados do bar: apague-a com `rm copias/` seguido do nome dela.
6. Anote na tabela:

| Data | Cópia | Minutos | Resultado |
|---|---|---|---|
| | | | |

**Restaurar no servidor** troca os dados de agora pelos daquele dia. Faça só com o bar fechado:

1. Veja as cópias com `ls -l copias`.
2. Rode `./restaurar.sh copias/juker-2026-12-24-0430.dump`, com a cópia que você quer, e digite `RESTAURAR`. No fim, ele mostra como desfazer.
3. A cópia traz de volta também as pessoas e as senhas daquele dia. Para cada pessoa que saiu da equipe ou trocou a senha desde então, gere uma senha nova. Não entregue a de quem saiu.
   ```bash
   docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
   ```

## Perdi o servidor

A meta é voltar em até 4 horas, com os dados da última cópia que você baixou.

1. Crie outro servidor com o mesmo arquivo, pelo título "Servidor".
2. No DNS do domínio, troque o valor do registro `A` pelo IPv4 novo. Se havia `AAAA`, troque pelo IPv6 novo ou apague.
3. Nesta máquina, esqueça a impressão digital do servidor antigo com `ssh-keygen -R juker.meubar.com.br`. Sem isso, o `ssh` se recusa a entrar.
4. Publique, pelo título "Primeira publicação". A chave do YouTube e o endereço dos avisos são digitados de novo no `.env`.
5. Nesta máquina, veja a cópia mais nova com `ls -l ~/juker-copias` e mande-a para a pasta pessoal do `juker`:
   ```bash
   scp ~/juker-copias/juker-2026-12-24-0430.dump juker@juker.meubar.com.br:
   ```
6. No servidor, em `/opt/juker/deploy`, rode `./restaurar.sh ~/juker-2026-12-24-0430.dump` e digite `RESTAURAR`. Deve aparecer que os dados dessa cópia estão no ar.
7. Dê senha nova a quem saiu da equipe ou trocou a senha depois do dia da cópia, como em "Cópias e restauração".
8. Apague o arquivo enviado com `rm ~/juker-2026-12-24-0430.dump`.
9. Abra `https://juker.meubar.com.br/b/rock` no celular. O bar deve aparecer.
10. Apague o servidor antigo no site do provedor, se ele ainda estiver lá. Ele continua sendo cobrado.

## Trocar segredos

Troque todos uma vez por ano, e na hora o que vazar. Faça com o bar fechado: cada troca reinicia o Juker.

**Senha do banco**, no servidor, em `/opt/juker/deploy`:

1. Sorteie uma senha com `openssl rand -hex 32`. Copie o que aparecer.
2. Rode a linha abaixo e cole a senha nova nas duas vezes em que ele pedir. Nada aparece enquanto você cola.
   ```bash
   docker compose exec postgres psql -U juker -d juker -c '\password juker'
   ```
3. Abra o arquivo com `nano .env`, ponha a mesma senha depois de `JUKER_DB_PASSWORD=` e salve.
4. Rode `docker compose up -d` e abra o site. O bar deve aparecer.

**Chave do YouTube e endereço dos avisos**:

1. No site do Google ou no do serviço de avisos, crie o novo. Não apague o antigo ainda.
2. No servidor, abra o arquivo com `nano .env`, troque o valor de `YOUTUBE_API_KEY=` ou de `JUKER_ALERTS_URL=` e salve.
3. Rode `docker compose up -d`.
4. Confira. Para a chave, rode `docker compose exec -T juker dotnet Juker.Host.dll admin check-catalog`. Para os avisos, rode o mesmo com `admin test-alert`.
5. Deu certo? Só então apague o antigo.

**Chave SSH**:

1. Nesta máquina, crie outra com `ssh-keygen -t ed25519 -f ~/.ssh/id_ed25519_nova`, com senha, e mostre a parte pública com `cat ~/.ssh/id_ed25519_nova.pub`.
2. Entre no servidor, abra `nano ~/.ssh/authorized_keys`, cole a chave nova numa linha só dela e salve. Não feche esta janela.
3. Em outra janela, nesta máquina, rode `ssh -o IdentitiesOnly=yes -i ~/.ssh/id_ed25519_nova juker@juker.meubar.com.br`. Você deve entrar.
4. Entrou? Na primeira janela, abra `nano ~/.ssh/authorized_keys` de novo, apague a linha da chave antiga e salve. Não entrou? Não apague nada: confira a linha nova.
5. Nesta máquina, abra `nano ~/.ssh/config`, acrescente estas linhas e salve. Os scripts passam a usar a chave nova.
   ```text
   Host juker.meubar.com.br
     IdentityFile ~/.ssh/id_ed25519_nova
     IdentitiesOnly yes
   ```
6. Rode `ssh-add ~/.ssh/id_ed25519_nova` e entre mais uma vez com `ssh juker@juker.meubar.com.br`.

Para criar outro servidor depois disso, troque `id_ed25519.pub` por `id_ed25519_nova.pub` na linha do título "Servidor".

**Senha da equipe**, no servidor. Também na hora em que alguém sai da equipe: o acesso dessa pessoa acaba com a senha nova.

```bash
docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
```

## Registro de acesso

O Marco Civil da Internet (Lei 12.965/2014, art. 15) manda guardar por 6 meses os registros de acesso do site.

- **O que guarda:** a data, a hora, o endereço de internet e a porta de cada acesso. Nada da comanda, da página, das músicas nem do aparelho.
- **Por quanto tempo:** 184 dias. Depois ele se apaga sozinho.
- **Onde fica:** só no servidor. Ele não entra nas cópias e se perde junto com o servidor.
- **Para quem:** só com ordem da Justiça. Pediram sem ordem? Não entregue, e fale com um advogado.

Para separar um período, no servidor, em `/opt/juker/deploy`:

```bash
docker compose exec -T caddy sh -c 'zcat /registros/*.gz; cat /registros/acesso.log' | grep '"ts":"2030-01-02T00:'
```

O exemplo mostra os acessos de 2 de janeiro de 2030, das 00:00 às 00:59. A hora do registro é a UTC, 3 horas à frente de São Paulo: ali eram 21:00 a 21:59 do dia 1. Some 3 horas à que você procura e troque a data e a hora na linha. Se aparecer `zcat: /registros/*.gz: No such file or directory`, está certo: o registro ainda é pequeno e não foi dividido.

## Todo mês

**Conferir:**

1. No site do provedor, a fatura: até €20.
2. No servidor, `df -h /`: em `Use%`, menos de 80%. Passou? Veja as versões antigas com `docker image ls juker` e apague uma por vez com `docker image rm juker:20261224-213000`, menos a que está no ar e a anterior a ela.
3. No servidor, em `/opt/juker/deploy`, `ls -l copias`: a cópia de hoje, das 04:30, está lá. Não está? Rode `sudo journalctl -u juker-copia.service -n 30` e mostre ao agente.
4. Nesta máquina, `ls -lA ~/juker-copias`: a cópia desta semana está lá, e nenhuma tem mais de 30 dias. Alguma tem? Apague com `rm`, pelo nome.
5. No serviço da verificação de fora: tudo no verde.

**Corrigir.** O Ubuntu se atualiza sozinho, mas não alcança o que roda dentro dos contêineres. Faça todo mês, com o bar fechado, mesmo sem novidade no Juker.

Nesta máquina:

1. Rode `docker pull caddy:2-alpine` e depois `docker run --rm caddy:2-alpine caddy version`. Aparece a versão mais nova, como `v2.11.9`.
2. É a mesma que está no `compose.yaml`? Pule para o passo 5.
3. Rode `docker pull caddy:2.11.9-alpine`, com o número novo. Copie o que aparece depois de `Digest:`.
4. No `compose.yaml`, na linha `image: caddy:`, troque o número e o que vem depois de `@`. Peça ao agente para guardar a troca no repositório.
5. Rode `./atualizar.sh`, abra `https://localhost` e confira.
6. Rode `./servidor/publicar.sh juker@juker.meubar.com.br` e digite `PUBLICAR`.

No servidor, em `/opt/juker/deploy`:

1. Rode `docker compose pull postgres`.
2. Rode `docker compose up -d` e abra o site. O bar deve aparecer.

Anote cada revisão:

| Data | Fatura | Disco | Cópias | Correções |
|---|---|---|---|---|
| | | | | |
