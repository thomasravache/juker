# Juker no servidor: roteiro de quem cuida dele

Como preparar e proteger o servidor, ligar o domínio, publicar uma versão, voltar, copiar os dados, restaurar, trocar segredos e revisar todo mês. O guia do bar é o `docs/piloto.md`.

Nos exemplos, troque:
- `juker.meubar.com.br` pelo nome do seu site;
- `maria` pelo nome da sua conta no servidor;
- `rock` pelo nome curto do seu bar, o que aparece no link do cliente depois de `/b/`;
- `dono/juker` pelo repositório do Juker no GitHub, e `dono` pela conta que publica.

Cada bloco de comandos diz onde roda:
- **nesta máquina**: o seu computador, na pasta `deploy` do código (`cd deploy`);
- **no servidor**: depois de `ssh maria@juker.meubar.com.br` e de `cd /srv/apps/juker`. Para sair dele, `exit`. O `sudo` na frente de um comando pede a senha da sua conta no servidor.

No servidor, cada app tem a própria pasta em `/srv/apps`. A pasta `/srv/apps/entrada` é a do Caddy comum, que recebe quem vem da internet e leva cada um para o app certo.

Rode uma linha por vez e confira o que ela mostra antes da próxima. Apareceu outra coisa? Pare e pergunte ao agente.

## Quem faz o quê

| A pessoa | O agente |
|---|---|
| cria a conta no provedor, paga e liga o alerta de gasto | compara os planos no dia, na página oficial de cada um |
| cria a chave SSH, a senha dela e a da conta do servidor | explica cada passo |
| roda o que pede `sudo`, como `preparar-servidor.sh` e `conferir-servidor.sh` | escreve e testa os scripts, e lê com a pessoa o que eles mostram |
| compra o domínio e o aponta para o servidor | confere de fora se o nome já responde |
| digita os segredos no `.env` | explica cada linha |
| lê o que mudou e assina cada versão, com a senha da chave de publicar | deixa a mudança pronta na `main`, com a CI verde |
| cria a conta da verificação de fora | diz o endereço a vigiar |

- Senha, chave e conteúdo do `.env` nunca passam pelo chat, por foto de tela nem por linha de comando. Se passarem, vazaram: troque-os, pelo título "Trocar segredos".
- O agente só entra no servidor quando a pessoa abre a chave SSH, por 1 hora, como em "Proteger o acesso". Ele nunca lê o `.env`. Para o que pede `sudo`, a pessoa roda o comando deste roteiro e cola a resposta. Nenhum comando de conferência daqui mostra segredo. A senha nova que o `admin staff` mostra é segredo: não cole.

## Servidor

Só abra o Juker num bar depois que `docs/piloto/teste-da-tv.md` terminar com a decisão "Seguir com o YouTube" (SPEC-0043).

Antes de começar, abra o console do servidor no site do provedor e deixe-o à mão: é por ele que você entra se o SSH falhar.

**A chave SSH.** É ela, e não uma senha, que abre o servidor. Nesta máquina:

1. Veja se você já tem uma: `ls ~/.ssh/id_ed25519.pub`. Apareceu o nome do arquivo? Você já tem.
2. Não existe? Crie com `ssh-keygen -t ed25519`. Aceite o lugar que ele sugere e digite uma senha para a chave. Se ele perguntar se pode trocar um arquivo que já existe, responda `n`.

**Servidor novo.** No site do provedor:

1. Ligue o alerta de gasto.
2. Peça um servidor com Ubuntu 24.04 LTS, processador x86-64 (não ARM), 2 processadores, 4 GB de memória e 40 GB de disco, de preferência em São Paulo. No campo da chave SSH, cole o que `cat ~/.ssh/id_ed25519.pub` mostra nesta máquina. A chave pública não é segredo.
3. O provedor tem um firewall próprio, no site? Libere nele também as portas 22, 80 e 443, em TCP.
4. Anote o endereço IPv4 do servidor e, se houver, o IPv6.

Agora crie a sua conta nele. No lugar de `203.0.113.10`, ponha o IPv4 do servidor:

1. Nesta máquina, rode `ssh root@203.0.113.10`. Ele mostra uma impressão digital e pergunta se pode continuar. Compare com a do console, na linha que termina em `(ED25519)`: no console, `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` também a mostra. É igual? Digite `yes`. É diferente? Digite `no` e pare: pode não ser o seu servidor.
2. No servidor, rode `adduser maria`, digite uma senha nova e guarde-a no cofre de senhas. Depois rode `usermod -aG sudo maria`.
3. Dê a ela a sua chave:
   ```bash
   install -d -m 700 -o maria -g maria /home/maria/.ssh
   install -m 600 -o maria -g maria /root/.ssh/authorized_keys /home/maria/.ssh/authorized_keys
   ```
4. Em outra janela, rode `ssh maria@203.0.113.10` e, dentro, `sudo -v`. Ele pede a senha da conta e não mostra erro. Só então feche a primeira janela.

**Servidor que já está em uso.** Faça nesta ordem, com o agente:

1. Copie para fora o que for valioso.
2. Apague o que não serve mais, um item por vez. Nenhum script daqui faz isso.
3. É Ubuntu 22.04? Siga o título "Trocar o Ubuntu".

**Preparar.** Vale para o novo e para o que já está em uso. O script mostra o que vai fazer e só faz depois do seu sim. Ele não derruba os apps que estão no ar.

1. Nesta máquina, faça antes as partes 1 a 3 de "Ligar a publicação". Elas criam as duas chaves públicas que o script pede.
2. No servidor, traga o código: `git clone https://github.com/dono/juker.git`. Depois, `cd juker`.
3. Rode `sudo ./deploy/servidor/preparar-servidor.sh`. Ele mostra sete passos e, no passo 4, cada porta aberta hoje que vai fechar. Se o SSH só aceita alguns endereços, avisa que vai aceitar qualquer um.
4. Alguma dessas portas faz falta? Responda `não` e fale com o agente. Está tudo certo? Digite `PREPARAR`.
5. Para o passo 7, ele pede três coisas, uma por vez: o repositório, `dono/juker`; a chave pública de quem assina; e a chave pública do GitHub. Nenhuma delas é segredo.
6. No fim aparece `Pronto: o servidor está preparado para o app juker`. Se ele parar antes, diz em que passo e por quê: conserte e rode de novo, quantas vezes precisar.
7. Em outra janela, prove que você ainda entra, com `ssh maria@203.0.113.10`.
8. Apague o código com `cd` e depois `rm -rf ~/juker`. Daqui em diante, vale o que está em `/srv/apps/juker`, e depois da primeira publicação o script recusa rodar de outro lugar.

Agora siga "Proteger o acesso", que termina com a conferência.

**Outro app no mesmo servidor:** rode `sudo /srv/apps/juker/servidor/preparar-servidor.sh` com o nome dele no fim. O script pede o repositório desse app e as duas chaves públicas. A de quem assina pode ser a mesma. A do GitHub, não: cada app tem a sua, criada como na parte 3 de "Ligar a publicação" e guardada no repositório dele, como nas partes 5 e 6. O app ganha pasta vazia, rede e horário de cópia, e os outros continuam no ar. Só a entrada para, por uns 2 segundos. Um arquivo com erro em `/srv/apps/entrada/sites` faz o script parar antes de mexer nela, e ele diz qual é.

**Como voltar.** Para tirar só a entrada do ar, rode `cd /srv/apps/entrada` e `sudo docker compose down`. Para abrir de novo uma porta que fechou, `sudo ufw allow 3000/tcp`, com o número dela.

## Proteger o acesso

Estes passos tiram acessos, e por isso nenhum script os faz por você. **Abra duas janelas** com `ssh maria@203.0.113.10` e deixe a segunda aberta, sem usar, até o fim: é por ela que você conserta um erro. Se perder as duas, entre pelo console do provedor.

**1. Senha na chave SSH.** Nesta máquina:

1. Rode `ssh-keygen -p -f ~/.ssh/id_ed25519` e digite uma senha nova. Se ele pedir antes a senha antiga, a chave já tinha uma.
2. Tire da memória a que estava aberta com `ssh-add -D`.
3. Confira: `ssh maria@203.0.113.10` pede a senha da chave.

Para o agente entrar, abra a chave por 1 hora com `ssh-add -t 1h`, e só na hora. Para fechar antes, `ssh-add -D`. Para voltar atrás, rode de novo o passo 1 e deixe a senha nova vazia.

**2. Senha na sua conta do servidor.** No servidor:

1. Rode `sudo passwd maria`, digite uma senha nova e guarde-a no cofre de senhas.
2. Confira com `su - maria`: ele pede a senha e entra. Saia com `exit`.
3. Confira que a conta está no grupo `sudo`, com `id maria`. Não está? Rode `sudo usermod -aG sudo maria`.

**3. Fim do `sudo` sem senha.** Só depois do passo 2 dar certo:

1. Na segunda janela, rode `sudo -i`. Ela fica como root, para o caso de um erro.
2. Na primeira, rode `sudo grep -rn NOPASSWD /etc/sudoers /etc/sudoers.d`. Não apareceu nada? Pule para o 4. A linha do `publicador` com `publicar-app`, se existir, fica.
3. Abra cada arquivo que apareceu com `sudo visudo -f` e o caminho dele, ponha `#` na frente da linha com `NOPASSWD` e salve.
4. Confira: `sudo -k` e depois `sudo -v`. Ele pede a senha.

Para voltar, abra o mesmo arquivo e tire o `#`. Se o `sudo` não aceitar você, faça isso na segunda janela.

**4. Ninguém no grupo `docker`.** Quem está nele manda no servidor sem senha.

1. Veja quem está, com `getent group docker`. Os nomes vêm depois do último `:`.
2. Tire cada um com `sudo gpasswd -d maria docker`.
3. Saia, entre de novo e confira: `docker ps` é recusado, e `sudo docker ps` funciona.

Para voltar, `sudo usermod -aG docker maria`.

**5. SSH só com chave, e sem o root.**

1. Crie o arquivo com a linha abaixo. O `00` no nome faz ele valer mais que os outros.
   ```bash
   printf 'PasswordAuthentication no\nKbdInteractiveAuthentication no\nPermitRootLogin no\n' | sudo tee /etc/ssh/sshd_config.d/00-acesso.conf
   ```
2. Rode `sudo sshd -t`. Não pode aparecer nada.
3. Rode `sudo systemctl restart ssh`. As janelas abertas continuam abertas.
4. Confira, numa terceira janela: `ssh maria@203.0.113.10` entra, e `ssh root@203.0.113.10` é recusado.

Não entrou? Na segunda janela, volte com `sudo rm /etc/ssh/sshd_config.d/00-acesso.conf` e `sudo systemctl restart ssh`.

**6. Conferir tudo.** No servidor:

```bash
sudo /srv/apps/juker/servidor/conferir-servidor.sh
```

Ele só lê. Cada linha começa com `ok`, `aviso` ou `grave`, e as duas últimas dizem o que fazer. Não pode sobrar nenhum `grave`. Só então feche a segunda janela.

## Trocar o Ubuntu

De 22.04 para 24.04, antes da primeira publicação: o suporte do 22.04 acaba em maio de 2027. Leva até 1 hora, e os apps do servidor ficam fora do ar nesse tempo.

1. No site do provedor, faça um snapshot do servidor. É ele que permite voltar. O provedor não tem? Copie antes para esta máquina tudo o que for valioso.
2. Abra o console do provedor e deixe-o à mão.
3. No servidor, rode `sudo apt update`, depois `sudo apt full-upgrade` e `sudo reboot`. Espere 2 minutos e entre de novo.
4. Rode `sudo do-release-upgrade` e siga as perguntas. Se ele perguntar sobre um arquivo de configuração que você mudou, fique com o que está lá, que é a resposta `N`. No fim, aceite o reinício.
5. Espere 5 minutos e entre de novo.

**Conferir:** `lsb_release -d` mostra `Ubuntu 24.04`; `sudo docker ps` mostra os apps de antes; e cada site que estava no ar abre. O Docker sumiu ou ficou antigo? Fale com o agente: o repositório de onde ele veio pode ter sido desligado na troca.

**Como voltar:** no site do provedor, restaure o snapshot do passo 1. Deu certo? Apague o snapshot depois de alguns dias: ele pode ser cobrado.

## Domínio

Serve qualquer nome apontado para o servidor, até um grátis, para testar antes de comprar. Para comprar:

1. Crie a conta no Registro.br (`https://registro.br`) e ligue nela a verificação em duas etapas. Quem entrar nessa conta leva o seu site. Guarde os códigos de reserva no cofre de senhas.
2. Registre o nome e pague. A consulta pública do Registro.br mostra o nome de quem registrou.
3. Ponha a data de vencimento na sua agenda, com aviso 30 dias antes. Domínio vencido tira o site do ar. Dá para pagar mais de um ano de uma vez.

**Apontar o nome:**

1. No lugar em que o nome foi criado, abra a parte de DNS e crie um registro `A`: nome `juker`, valor o IPv4 do servidor, validade (TTL) de 5 minutos, se ele perguntar.
2. O servidor tem IPv6? Crie também um registro `AAAA`, com o mesmo nome, e o IPv6 como valor. Não tem? Não crie.
3. Deixe desligado qualquer "proxy" ou "CDN" na frente do site. Com ele, todos os celulares chegam ao Juker com o mesmo endereço.
4. Confira depois de uns 10 minutos, nesta máquina: `getent ahosts juker.meubar.com.br` mostra o endereço do servidor. Um nome novo no Registro.br pode levar algumas horas.

Na primeira vez em que você usar o nome no lugar do número, o `ssh` pergunta de novo pela impressão digital. Ela é a mesma.

**Trocar o nome do site** depois que ele já está no ar, com o bar fechado e o nome novo já apontado. São duas linhas, no servidor:

1. Com `sudo nano /srv/apps/juker/.env`, mude o nome em `JUKER_PUBLIC_URL=`, que começa com `https://`. Salve com Ctrl+O e Enter, e feche com Ctrl+X.
2. Com `sudo nano /srv/apps/entrada/sites/juker.caddy`, mude o nome que vem antes da chave `{`.
3. Rode `cd /srv/apps/juker` e `sudo docker compose up -d`.
4. Rode `cd /srv/apps/entrada` e `sudo docker compose exec caddy caddy reload --config /etc/caddy/Caddyfile`. Apareceu a palavra `error`? **Não saia assim.** Os sites ainda abrem, com a configuração de antes, mas o próximo reinício derrubaria todos. A mensagem diz o arquivo e a linha, com a pasta como o Caddy a vê: `/etc/caddy/sites` é a `/srv/apps/entrada/sites` do servidor. Conserte e rode de novo, ou volte como está abaixo.
5. Confira: o nome novo abre no celular, fora do Wi-Fi, sem aviso de certificado. Troque também o endereço no atalho da TV, na verificação de fora e, no GitHub, na variável `PUBLICAR_SITE` do ambiente `producao`.

Para voltar, ponha o nome antigo nas duas linhas e repita os passos 3 e 4, até o passo 4 não mostrar `error`. Não apague o nome antigo antes de o novo funcionar.

## Primeira publicação

**Nesta máquina**, para provar a versão antes:

1. Rode `./preparar.sh`. No endereço, digite `localhost`; no contato, o seu e-mail ou telefone. Deve aparecer `Pronto: .env criado`. Se disser que já existe um `.env`, siga em frente.
2. Rode `./atualizar.sh`. Demora alguns minutos e termina em `O Juker está no ar em https://localhost`, com o nome da imagem.
3. Abra `https://localhost` no navegador. Ele avisa que não conhece o certificado: nesta máquina, pode continuar. Deve aparecer a página inicial do Juker.

**No servidor**, com o nome já apontado para ele, porque é assim que o certificado do site sai sozinho:

1. Rode `cd /srv/apps/juker` e `sudo ./preparar.sh servidor`. No endereço, digite `juker.meubar.com.br`; no contato, o que vai aparecer no aviso de privacidade. Deve aparecer `Pronto: .env criado`.
2. Abra o arquivo com `sudo nano .env`. Depois de `YOUTUBE_API_KEY=`, cole a chave do YouTube. Depois de `JUKER_ALERTS_URL=`, cole o endereço dos avisos. Não mude o resto.
3. Salve com Ctrl+O e Enter, e feche com Ctrl+X.
4. Abra `https://juker.meubar.com.br` no celular, fora do Wi-Fi. Deve aparecer "O Juker está voltando", sem aviso de certificado: a entrada já funciona, e só falta a versão.

**Pôr a versão no ar:** siga "Ligar a publicação", que é uma vez só, e depois "Publicar e voltar".

Depois da publicação, prove os avisos, no servidor:

```bash
sudo docker compose exec -T juker dotnet Juker.Host.dll admin test-alert
```

Deve aparecer `Aviso de teste enviado.`, e a mensagem deve chegar ao seu celular.

## Ligar a publicação

Uma vez só. No fim, `publicar juker` no seu computador põe uma versão no ar. São duas chaves, e elas não se misturam:

- a **chave de assinar** é sua, tem senha e fica no seu computador. O servidor só aceita a versão que ela assinou.
- a **chave do GitHub** fica guardada no GitHub e só faz três pedidos ao servidor: publicar uma versão já assinada, voltar e dizer a situação.

O agente não digita a sua senha nem vê as chaves. Ele pode ficar ao lado e explicar o que aparece.

**1. O programa `publicar`.** Nesta máquina:

1. Instale o `gh`, o programa do GitHub, pelo repositório oficial: siga a parte do Linux em `https://cli.github.com`. Outro jeito de instalar não serve: ele precisa estar numa pasta do root.
2. Confira com `ls -l /usr/bin/gh`. A linha mostra `root root`.
3. Entre com a conta que publica: `gh auth login`. Escolha `GitHub.com`, `HTTPS` e o navegador, e responda sim à pergunta sobre o Git. Já entrou com ela antes, como mostra o `gh auth status`? Pule. O `gh` passa a usar a conta em que você entrou por último; para voltar à outra, `gh auth switch`.
4. Vá para a pasta do código, a de cima da `deploy`: se você está na `deploy`, rode `cd ..`. Traga o código novo com `git switch main` e `git pull`, e instale o programa:
   ```bash
   sudo install -m 755 deploy/servidor/publicar.sh /usr/local/bin/publicar
   ```

**2. A chave de assinar.** Nesta máquina:

1. Rode `publicar criar-chave`. Ele pede uma senha nova, duas vezes. Use 4 palavras ou mais, que você não usa em outro lugar.
2. Copie a linha que começa com `ssh-ed25519` e termina com `publicar`. É a chave pública de quem assina, e não é segredo.
3. Guarde a segunda via no cofre de senhas: a senha e, como anexo, o arquivo `~/.config/publicar/chave`. Sem ela, um computador quebrado obriga você a criar outra chave.

Num computador novo, faça a parte 1 e não crie outra chave: tire o arquivo do cofre, rode `publicar criar-chave ~/Downloads/chave`, com o lugar em que ele ficou, e apague esse arquivo com `rm ~/Downloads/chave`.

**3. A chave do GitHub.** Nesta máquina:

1. Crie a chave. Ela não tem senha, porque quem a usa é uma máquina:
   ```bash
   ssh-keygen -q -t ed25519 -N "" -C github -f ~/chave-do-github
   ```
2. Veja a parte pública com `cat ~/chave-do-github.pub`, e copie a linha. É a chave pública do GitHub, e não é segredo. O outro arquivo, sem `.pub`, é segredo: não abra nem mostre.

**4. O servidor.** O `preparar-servidor.sh` recebe as duas chaves públicas no passo 7. Servidor novo? Siga "Preparar", no título "Servidor", e volte aqui. O servidor já foi preparado sem isso? Siga "Preparar" de novo, do item 2 em diante: ele só faz o que falta.

Confira no servidor:

```bash
sudo cat /home/publicador/.ssh/authorized_keys
```

Aparece uma linha, que começa com `restrict,command="/usr/local/bin/porteiro juker"`. Cada outro app tem a sua, com o nome dele.

O script parou no passo 7 por causa de outra linha? Ela deixaria alguém entrar sem passar pelo porteiro. Ele diz o número da linha e o arquivo, que é `/home/publicador/.ssh/authorized_keys` ou `/home/publicador/.ssh/authorized_keys2`. Mostre a linha ao agente, abra esse arquivo com `sudo nano` e o caminho dele, apague a linha, salve e rode o script de novo.

**5. O ambiente no GitHub.** No site, no repositório do Juker:

1. Abra **Settings → Environments → New environment**, digite `producao` e confirme.
2. Em **Deployment branches and tags**, escolha **Selected branches and tags**, depois **Add deployment branch or tag rule**, e digite `main`. Sem isso, outro ramo leria os segredos.
3. Mais abaixo, em **Environment variables**, crie `PUBLICAR_SITE`, com o endereço do site: `https://juker.meubar.com.br`.

**6. Os segredos.** Nesta máquina, numa janela nova do terminal:

1. O `gh` conhece mais de uma conta? Diga qual vale nesta janela, sem trocar a de sempre:
   ```bash
   export GH_TOKEN="$(gh auth token --user dono)"
   ```
2. Mande a chave do GitHub. Ela vai do arquivo direto para lá, sem aparecer na tela:
   ```bash
   gh secret set PUBLICAR_CHAVE --env producao --repo dono/juker < ~/chave-do-github
   ```
3. Rode a linha abaixo. Quando ele pedir, cole `publicador@203.0.113.10:22`, com o IPv4 do seu servidor e a porta do SSH, e tecle Enter. Na tela aparecem só asteriscos:
   ```bash
   gh secret set PUBLICAR_SERVIDOR --env producao --repo dono/juker
   ```
4. Falta a identidade do servidor, para o GitHub nunca falar com outro no lugar dele. **No servidor**, rode a linha abaixo, com o mesmo endereço do item 3, e copie o que ela mostra:
   ```bash
   echo "203.0.113.10 $(cut -d ' ' -f 1,2 /etc/ssh/ssh_host_ed25519_key.pub)"
   ```
   O SSH atende em outra porta, como 2222? No lugar de `203.0.113.10`, escreva `[203.0.113.10]:2222`.
5. De volta a esta máquina, na mesma janela do item 1, rode a linha abaixo e cole o que você copiou:
   ```bash
   gh secret set PUBLICAR_KNOWN_HOSTS --env producao --repo dono/juker
   ```
6. Confira: `gh secret list --env producao --repo dono/juker` mostra os três nomes. Os valores, ninguém mais lê.
7. Apague a chave desta máquina e feche a janela:
   ```bash
   rm ~/chave-do-github ~/chave-do-github.pub
   ```

**7. A imagem e a `main`.** No site do GitHub:

1. Em **Settings → Secrets and variables → Actions → Variables**, crie a variável `PUBLISH_IMAGE` com o valor `true`. Daí em diante, cada mudança que entra na `main` com a CI verde publica uma imagem. Ela só fica pronta: nada vai para o ar sem a sua assinatura.
2. Espere entrar a próxima mudança na `main` e a CI terminar. As de antes não têm imagem.
3. Na página do repositório, à direita, abra **Packages → juker → Package settings**. Em **Change visibility**, deixe o pacote **Public**. Ele nasce fechado, e o servidor baixa a imagem sem conta. Ela tem o mesmo código que já é público, e nenhum segredo.
4. Ligue a proteção da `main`, como no título "Ativar a proteção da main" do `docs/ci.md`.

**Conferir tudo.** No site do GitHub, abra **Actions → publicar → Run workflow**, deixe `situacao` e confirme. Abra a execução e o passo "Falar com o servidor". Ele termina com `resposta: Nada no ar ainda.` ou, se você já publicou, com a versão que está no ar. Apareceu `Não sei o que aconteceu no servidor`? O GitHub não conseguiu entrar: confira as partes 4 e 6.

**Desligar tudo.** No servidor, abra `sudo nano /home/publicador/.ssh/authorized_keys`, apague a linha do `porteiro juker` e salve. Na mesma hora, o GitHub não pede mais nada. Quem está no ar continua no ar. Para ligar de novo, crie outra chave, como em "Chave que o GitHub usa", no título "Trocar segredos": a antiga não está mais em nenhum lugar onde você possa copiá-la.

## Publicar e voltar

Só com o bar fechado: o site para por alguns segundos.

**Publicar.** Nesta máquina, em qualquer pasta:

1. Rode `publicar juker`. Na primeira vez, ele pergunta o repositório, `dono/juker`, e a conta, `dono`.
2. Leia a lista. Ela mostra tudo o que entrou na `main` desde a última versão que você assinou. À parte, ela mostra o que mexe no banco, em `.github/` e em `deploy/`, que roda como root no servidor. Não reconhece uma linha? Aperte Ctrl+C e pergunte ao agente. Nada foi publicado.
3. Ele confere a CI e a imagem. Se algo falta, diz o quê e para.
4. Aceite o número da versão com Enter.
5. Digite a senha da chave de assinar. Este é o seu sim: depois dela, a versão vai para o servidor. Versão assinada está valendo, mesmo que não tenha entrado no ar: desistiu de uma? Publique outra por cima.
6. Espere a resposta, que leva até 5 minutos. Antes de trocar, o servidor copia o banco. Se a versão nova não ficar pronta, ele volta sozinho para a de antes.

| Apareceu | O que fazer |
|---|---|
| `Versão v1.2.0 no ar.` | Abra o site no celular, fora do Wi-Fi, e confira o que mudou. |
| `A versão v1.2.0 não ficou pronta. Continua no ar a v1.1.0.` | O bar pode abrir, com a versão de antes. Mostre a frase ao agente. |
| `Nenhuma versão ficou pronta. Entre no servidor.` | O site está fora do ar. Entre no servidor e chame o agente. O motivo está no arquivo mais novo: veja o nome com `sudo ls -l /var/log/publicar-app` e abra com `sudo less`. |
| `Versão v1.2.0 no ar, mas o site não respondeu de fora.` | Abra o site no celular. Não abriu? Volte, como está abaixo. |
| `Não sei o que aconteceu no servidor. Peça a situação.` | Peça a situação, como está abaixo. A troca pode ter terminado. |
| outra frase | Nada foi publicado, e a frase diz o motivo. Conserte e rode de novo. |

**Apareceu um aviso de etiqueta antes da lista?** Alguém criou no GitHub uma versão que você não assinou. Ela não vai para o ar, mas mostre ao agente. Só é esperado depois de trocar a chave de assinar: as versões antigas, da outra chave, aparecem todas.

**Faltou luz ou o servidor reiniciou no meio?** Publique de novo, com o número seguinte. Não há nada novo na `main`? Ele pergunta se é para pôr a mesma no ar: digite `sim`.

**Pedir a situação.** No site do GitHub, **Actions → publicar → Run workflow**, com `situacao`. A resposta está no passo "Falar com o servidor", como `No ar: v1.2.0. Anterior: v1.1.0.` Ela também é `Não sei o que aconteceu no servidor`? O GitHub não conseguiu entrar. Pergunte no servidor:

```bash
sudo publicar-app juker situacao
```

**Voltar para a versão anterior.** No mesmo lugar, escolha `voltar`. Ele não pede senha, porque a anterior já foi assinada, e leva até 2 minutos. Os dados do bar continuam os de agora. Só dá para voltar uma vez. Para pôr de novo no ar a que saiu, rode `publicar juker` e digite `sim`: ele assina o mesmo código com o número seguinte. Se algo novo já entrou na `main`, não há pergunta, e o que vai é o novo.

O GitHub está fora do ar? Volte pelo servidor:

```bash
sudo publicar-app juker voltar
```

**Trocar o programa do seu computador.** O `publicar juker` avisa quando o programa instalado não é o da última versão assinada. Ele continua funcionando. Para trocar, rode `publicar atualizar`, que pede a senha do `sudo`.

**Trocar os programas do servidor.** Uma publicação nunca troca o `porteiro` nem o `publicar-app` instalados. Apareceu na lista `deploy/servidor/porteiro.sh`, `deploy/servidor/publicar-app.sh`, `deploy/servidor/preparar-servidor.sh`, `deploy/geral.caddy` ou algo de `deploy/entrada/`? Depois que a versão estiver no ar, e com o bar fechado, rode no servidor:

```bash
sudo /srv/apps/juker/servidor/preparar-servidor.sh
```

Ele mostra o que vai fazer e pede para digitar `PREPARAR`. Depois, pede de novo o repositório e as duas chaves públicas, e mostra os valores de hoje: copie e cole cada um.

## Bar, equipe e catálogo

Tudo no servidor, em `/srv/apps/juker`.

1. Crie o bar, com os números de comanda que ele usa. O comando mostra como o bar ficou.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin venue --slug rock --name "Bar do Rock" --comandas 1-300
   ```
2. Crie cada pessoa da equipe. O comando mostra a senha dela uma vez só: entregue em mãos. Rodar de novo para a mesma pessoa gera outra senha.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana --name "Ana"
   ```
3. Monte a planilha da playlist da casa, com o link dela no YouTube. O comando diz quantas músicas escreveu.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin youtube-csv --source "<link da playlist>" --kind clipe --house > ~/casa.csv
   ```
   A playlist é toda do mesmo gênero? Escreva também `--genre sertanejo`, ou mais de um, como `--genre sertanejo,forro`. O dono escolhe os gêneros do bar no painel, em Ajustes, e daí em diante só aparece música com gênero.
4. Confira a planilha com `less ~/casa.csv`. Para sair, tecle `q`.
5. Ponha as músicas no catálogo. O comando diz quantas entraram.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin import-catalog --file - --venue rock < ~/casa.csv
   ```
6. Apague a planilha com `rm ~/casa.csv`.
7. Repita os passos 3 a 6 para cada playlist ou canal, sem `--house`: outra planilha com essa palavra trocaria a playlist da casa inteira. Para karaokê, use `--kind karaoke`.
8. Abra `https://juker.meubar.com.br/b/rock`. Deve aparecer a entrada do bar.

Para conferir na hora se as músicas ainda tocam:

```bash
sudo docker compose exec -T juker dotnet Juker.Host.dll admin check-catalog
```

## Verificação de fora

Um serviço de fora abre o site de tempos em tempos e avisa quando ele cai.

1. Crie uma conta num serviço grátis que aceite uso comercial. O agente ajuda a comparar os do dia.
2. Crie uma verificação do endereço `https://juker.meubar.com.br/b/rock`, de 5 em 5 minutos, esperando a resposta 200. Essa página prova o Caddy, o Juker e o banco de uma vez.
3. Ligue o aviso por e-mail ou pelo aplicativo do serviço, no seu celular.
4. Com o bar fechado, prove que ele funciona. No servidor, rode `sudo docker compose stop juker`, espere 10 minutos e rode `sudo docker compose start juker`. Devem chegar dois avisos: o da queda e o da volta.

## Atualizar e voltar

Só com o bar fechado, e com a `main` verde no CI.

**Provar a versão nova**, nesta máquina:

1. Traga o código novo com `git switch main` e `git pull`.
2. Rode `./atualizar.sh`. Deve terminar em `O Juker está no ar em https://localhost`.
3. Abra `https://localhost` e confira o que mudou.

**Levar para o servidor, ou voltar para a anterior:** siga "Publicar e voltar". Não rode o `atualizar.sh` à mão no servidor: a publicação não ficaria sabendo da troca.

## Cópias e restauração

O servidor copia os dados toda madrugada, às 04:30, e guarda as 14 cópias mais novas em `/srv/apps/juker/copias`. Se a cópia falhar, chega um aviso. As cópias trazem dados de clientes: não mande para ninguém nem ponha em pasta compartilhada.

**Uma vez por semana**, traga a mais nova para esta máquina. É ela que salva o bar se o servidor se perder. Só o root lê essa pasta, e por isso o `baixar-copia.sh` de hoje não a alcança. Até a SPEC-0061 trocar esse script, são três passos, com o nome da sua cópia no lugar deste:

1. No servidor, veja o nome com `sudo ls -l /srv/apps/juker/copias` e ponha a cópia na sua pasta pessoal:
   ```bash
   sudo install -m 600 -o maria /srv/apps/juker/copias/juker-2026-12-24-0430.dump /home/maria/
   ```
2. Nesta máquina, crie a pasta com `mkdir -p -m 700 ~/juker-copias` e traga a cópia:
   ```bash
   scp maria@juker.meubar.com.br:juker-2026-12-24-0430.dump ~/juker-copias/
   ```
3. Confira com `ls -l ~/juker-copias`: o tamanho é o mesmo do servidor. Apague a que ficou na pasta pessoal do servidor com `rm ~/juker-2026-12-24-0430.dump` e, daqui, as que têm mais de 21 dias.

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

**Restaurar no servidor**, em `/srv/apps/juker`, troca os dados de agora pelos daquele dia. Faça só com o bar fechado:

1. Veja as cópias com `sudo ls -l copias`.
2. Rode `sudo ./restaurar.sh copias/juker-2026-12-24-0430.dump`, com a cópia que você quer, e digite `RESTAURAR`. No fim, ele mostra como desfazer: rode essa linha com `sudo` na frente.
3. A cópia traz de volta também as pessoas e as senhas daquele dia. Para cada pessoa que saiu da equipe ou trocou a senha desde então, gere uma senha nova. Não entregue a de quem saiu.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
   ```

## Perdi o servidor

A meta é voltar em até 4 horas, com os dados da última cópia que você baixou.

1. Crie outro servidor e prepare-o, pelos títulos "Servidor" e "Proteger o acesso". Das partes 1 a 3 de "Ligar a publicação", faça só a 3, que cria outra chave do GitHub. A de assinar continua a mesma: a parte pública dela aparece com `cat ~/.config/publicar/chave.pub`, nesta máquina.
2. No DNS do domínio, troque o valor do registro `A` pelo IPv4 novo. Se havia `AAAA`, troque pelo IPv6 novo ou apague.
3. Nesta máquina, esqueça a impressão digital do servidor antigo com `ssh-keygen -R juker.meubar.com.br`. Sem isso, o `ssh` se recusa a entrar.
4. Publique, pelo título "Primeira publicação". A chave do YouTube e o endereço dos avisos são digitados de novo no `.env`. De "Ligar a publicação", faça só a parte 6, com o endereço do servidor novo. Ao publicar, se não há nada novo na `main`, digite `sim`.
5. Nesta máquina, veja a cópia mais nova com `ls -l ~/juker-copias` e mande-a para a sua pasta pessoal do servidor:
   ```bash
   scp ~/juker-copias/juker-2026-12-24-0430.dump maria@juker.meubar.com.br:
   ```
6. No servidor, em `/srv/apps/juker`, rode `sudo ./restaurar.sh ~/juker-2026-12-24-0430.dump` e digite `RESTAURAR`. Deve aparecer que os dados dessa cópia estão no ar.
7. Dê senha nova a quem saiu da equipe ou trocou a senha depois do dia da cópia, como em "Cópias e restauração".
8. Apague o arquivo enviado com `rm ~/juker-2026-12-24-0430.dump`.
9. Abra `https://juker.meubar.com.br/b/rock` no celular. O bar deve aparecer.
10. Apague o servidor antigo no site do provedor, se ele ainda estiver lá. Ele continua sendo cobrado.

## Trocar segredos

Troque todos uma vez por ano, e na hora o que vazar. Faça com o bar fechado: cada troca reinicia o Juker.

**Senha do banco**, no servidor, em `/srv/apps/juker`:

1. Sorteie uma senha com `openssl rand -hex 32`. Copie o que aparecer.
2. Rode a linha abaixo e cole a senha nova nas duas vezes em que ele pedir. Nada aparece enquanto você cola.
   ```bash
   sudo docker compose exec postgres psql -U juker -d juker -c '\password juker'
   ```
3. Abra o arquivo com `sudo nano .env`, ponha a mesma senha depois de `JUKER_DB_PASSWORD=` e salve.
4. Rode `sudo docker compose up -d` e abra o site. O bar deve aparecer.

**Chave do YouTube e endereço dos avisos**:

1. No site do Google ou no do serviço de avisos, crie o novo. Não apague o antigo ainda.
2. No servidor, abra o arquivo com `sudo nano .env`, troque o valor de `YOUTUBE_API_KEY=` ou de `JUKER_ALERTS_URL=` e salve.
3. Rode `sudo docker compose up -d`.
4. Confira. Para a chave, rode `sudo docker compose exec -T juker dotnet Juker.Host.dll admin check-catalog`. Para os avisos, rode o mesmo com `admin test-alert`.
5. Deu certo? Só então apague o antigo.

**Chave que o GitHub usa**, também na hora se alguém entrou na conta do GitHub. São três passos:

1. Nesta máquina, crie outra, como na parte 3 de "Ligar a publicação".
2. No servidor, rode `sudo /srv/apps/juker/servidor/preparar-servidor.sh`. Repita o repositório e a chave de quem assina, que ele mostra, e cole a chave pública nova do GitHub. A antiga deixa de valer na mesma hora.
3. Nesta máquina, faça os itens 1, 2 e 7 da parte 6, e depois "Conferir tudo".

**Chave de assinar.** Mudar só a senha: nesta máquina, `ssh-keygen -p -f ~/.config/publicar/chave`, e guarde a segunda via nova no cofre. Alguém pode ter copiado a chave, ou você a perdeu sem segunda via?

1. Nesta máquina, rode `ls ~/.config/publicar/chave`. A antiga está lá? Tire-a do lugar com `mv ~/.config/publicar/chave ~/.config/publicar/chave-antiga`. Depois rode `publicar criar-chave` e guarde a segunda via.
2. No servidor, rode `sudo /srv/apps/juker/servidor/preparar-servidor.sh` e cole a chave pública nova no lugar da de quem assina. Daí em diante, a antiga não assina mais nada.
3. Na próxima vez, o `publicar juker` mostra a lista desde o começo e um aviso para cada versão antiga, porque nenhuma tem a assinatura nova. Não apague as etiquetas delas.
4. A antiga ainda estava aqui? Apague-a com `rm ~/.config/publicar/chave-antiga`.

**Chave SSH**:

1. Nesta máquina, crie outra com `ssh-keygen -t ed25519 -f ~/.ssh/id_ed25519_nova`, com senha, e mostre a parte pública com `cat ~/.ssh/id_ed25519_nova.pub`.
2. Entre no servidor, abra `nano ~/.ssh/authorized_keys`, cole a chave nova numa linha só dela e salve. Não feche esta janela.
3. Em outra janela, nesta máquina, rode `ssh -o IdentitiesOnly=yes -i ~/.ssh/id_ed25519_nova maria@juker.meubar.com.br`. Você deve entrar.
4. Entrou? Na primeira janela, abra `nano ~/.ssh/authorized_keys` de novo, apague a linha da chave antiga e salve. Não entrou? Não apague nada: confira a linha nova.
5. Nesta máquina, abra `nano ~/.ssh/config`, acrescente estas linhas e salve. Daqui em diante, vale a chave nova.
   ```text
   Host juker.meubar.com.br
     IdentityFile ~/.ssh/id_ed25519_nova
     IdentitiesOnly yes
   ```
6. Entre mais uma vez com `ssh maria@juker.meubar.com.br`. Para o agente, abra a nova com `ssh-add -t 1h ~/.ssh/id_ed25519_nova`.

Para criar outro servidor depois disso, use `id_ed25519_nova.pub` no lugar de `id_ed25519.pub`, no título "Servidor".

**Senha da equipe**, no servidor. Também na hora em que alguém sai da equipe: o acesso dessa pessoa acaba com a senha nova.

```bash
sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
```

## Registro de acesso

O Marco Civil da Internet (Lei 12.965/2014, art. 15) manda guardar por 6 meses os registros de acesso do site.

- **O que guarda:** a data, a hora, o endereço de internet e a porta de cada acesso. Nada da comanda, da página, das músicas nem do aparelho.
- **Por quanto tempo:** 184 dias. Depois ele se apaga sozinho.
- **Onde fica:** só no servidor, no volume da entrada, um registro por app. Ele não entra nas cópias e se perde junto com o servidor.
- **Para quem:** só com ordem da Justiça. Pediram sem ordem? Não entregue, e fale com um advogado.

Para separar um período, no servidor, em `/srv/apps/entrada`:

```bash
sudo docker compose exec -T caddy sh -c 'zcat /registros/juker/*.gz; cat /registros/juker/acesso.log' | grep '"ts":"2030-01-02T00:'
```

O exemplo mostra os acessos de 2 de janeiro de 2030, das 00:00 às 00:59. A hora do registro é a UTC, 3 horas à frente de São Paulo: ali eram 21:00 a 21:59 do dia 1. Some 3 horas à que você procura e troque a data e a hora na linha. Se aparecer `zcat: /registros/juker/*.gz: No such file or directory`, está certo: o registro ainda é pequeno e não foi dividido.

## Todo mês

**Conferir:**

1. No site do provedor, a fatura.
2. No servidor, rode a linha abaixo. Ela só lê, e cada linha diz `ok`, `aviso` ou `grave`. Resolva primeiro os `grave`.
   ```bash
   sudo /srv/apps/juker/servidor/conferir-servidor.sh
   ```
3. Pouco disco? Rode `sudo docker system df` e mostre ao agente. As versões antigas do Juker saem sozinhas a cada publicação: ficam só a que está no ar e a anterior.
4. No servidor, em `/srv/apps/juker`, `sudo ls -l copias`: a cópia de hoje, das 04:30, está lá. Não está? Rode `sudo journalctl -u juker-copia.service -n 30` e mostre ao agente.
5. Nesta máquina, `ls -lA ~/juker-copias`: a cópia desta semana está lá, e nenhuma tem mais de 30 dias. Alguma tem? Apague com `rm`, pelo nome.
6. No serviço da verificação de fora: tudo no verde.

**Corrigir.** O Ubuntu se corrige sozinho, mas não alcança o Docker nem o que roda dentro dos contêineres. Faça todo mês, com o bar fechado, mesmo sem novidade no Juker.

O Docker e a entrada, no servidor. Os apps param por alguns segundos:

1. O provedor faz snapshot? Faça um: é o jeito mais fácil de voltar.
2. Rode `sudo apt update` e depois `sudo apt full-upgrade`. Leia a lista e confirme.
3. Atualize a entrada com a linha abaixo e digite `PREPARAR`. Ela pede de novo o repositório e as duas chaves públicas, e mostra os valores de hoje: copie e cole cada um. Depois diz qual arquivo trocou; sem novidade, nada muda. Mas ela abre o SSH de novo para qualquer endereço: não o limite a alguns, aqui nem no site do provedor, porque o GitHub entra para publicar por endereços que sempre mudam.
   ```bash
   sudo /srv/apps/juker/servidor/preparar-servidor.sh
   ```
4. Confira com `sudo docker ps`: todos os apps estão lá. Abra o site de cada um.

O Postgres, no servidor, em `/srv/apps/juker`:

1. Rode `sudo docker compose pull postgres`.
2. Rode `sudo docker compose up -d` e abra o site. O bar deve aparecer.

O Caddy, nesta máquina:

1. Rode `docker pull caddy:2-alpine` e depois `docker run --rm caddy:2-alpine caddy version`. Aparece a versão mais nova, como `v2.11.9`.
2. É a mesma que está no `compose.yaml`? Não há o que fazer.
3. Rode `docker pull caddy:2.11.9-alpine`, com o número novo. Copie o que aparece depois de `Digest:`.
4. No `compose.yaml` e no `entrada/compose.yaml`, na linha `image: caddy:`, troque o número e o que vem depois de `@`. Os dois ficam iguais. Peça ao agente para guardar a troca no repositório.
5. Rode `./atualizar.sh`, abra `https://localhost` e confira. Ela chega ao servidor na próxima publicação, e a entrada só a usa depois do passo 3 de "O Docker e a entrada", aqui em cima.

**Algo não voltou?** Rode `sudo docker compose up -d` na pasta do app, em `/srv/apps`. Se não bastar, volte para o snapshot, no site do provedor, e fale com o agente. O que foi pedido no bar depois do snapshot se perde.

Anote cada revisão:

| Data | Fatura | Conferência | Cópias | Correções |
|---|---|---|---|---|
| | | | | |
