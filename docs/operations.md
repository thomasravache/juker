# Juker no servidor: roteiro de quem cuida dele

Como preparar e proteger o servidor, ligar o domínio, publicar uma versão, voltar, copiar os dados para fora, restaurar, trocar segredos e revisar todo mês. O guia do bar é o `docs/piloto.md`.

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
| cria as contas das cópias e a senha que as abre, e guarda a segunda via no cofre | explica cada passo e lê com a pessoa os avisos que chegam |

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

## Ligar as cópias

Uma vez só. No fim, toda madrugada o servidor manda uma cópia cifrada para fora, e este computador a busca sozinho. Sem isto, as cópias ficam só no servidor e se perdem junto com ele.

São duas contas grátis. O **Backblaze B2** guarda as cópias com uma trava: nos primeiros 14 dias, ninguém apaga nem troca uma delas. Só fechar a conta do B2 apaga tudo antes, e por isso a senha dela também vale muito. O **Healthchecks.io** avisa quando uma cópia não chega. Nenhum dos dois consegue abri-las: só a sua senha abre.

O agente não vê nenhuma chave, senha nem endereço daqui. Ele pode ficar ao lado e explicar o que aparece.

**1. O Backblaze B2.** No site `https://www.backblaze.com`:

1. Crie a conta, ligue a verificação em duas etapas e guarde a senha no cofre.
2. Abra **B2 Cloud Storage → Caps & Alerts → Edit Caps**. Desmarque **No Cap** e ponha o limite de gasto em zero em todas as linhas. Salve com **Update Caps**. Os primeiros 10 GB são grátis, e as cópias cabem neles com folga.

**2. O Healthchecks.io.** No site `https://healthchecks.io`:

1. Crie a conta e ligue a verificação em duas etapas. Confira em **Integrations** se o aviso vai para um e-mail que você lê todo dia.
2. Crie a verificação `copia`: período (**Period**) de 1 dia e tolerância (**Grace Time**) de 2 horas. Assim, ela avisa depois de 26 horas sem sinal do servidor.
3. Crie a verificação `busca`: período de 1 dia e tolerância de 2 dias. Assim, ela avisa depois de 3 dias sem sinal deste computador.
4. Ligue o lembrete. Em **Account Settings → Email Reports**, na parte **Ongoing reminders if any checks are down**, escolha **Remind me daily** e salve com **Save Changes**. Sem ele, chega um aviso só, na hora em que a verificação fica vermelha, e é fácil perdê-lo.
5. Cada uma tem um endereço, que começa com `https://hc-ping.com/`. Ele é segredo: quem o tem consegue calar o aviso.

**3. Este computador.** Nesta máquina:

1. Instale o que falta com `sudo apt install age curl jq`.
2. No site do B2, abra **Application Keys → Generate New Master Application Key** e confirme. Aparecem o `keyID` e o `applicationKey`, que é a chave mestra. Deixe a página aberta: ela só mostra a chave uma vez.
3. Na pasta `deploy`, rode:
   ```bash
   ./servidor/buscar-copias.sh instalar
   ```
4. Responda ao que ele pergunta: o `keyID`, a chave mestra, o endereço da verificação `copia`, o da `busca` e uma senha nova, duas vezes. Só o `keyID` aparece na tela. Use na senha 4 palavras ou mais, que você não usa em outro lugar. O B2 recusou a chave mestra? Uma chave nova leva alguns minutos para valer: espere e rode de novo.
5. Ele termina em `Pronto: as cópias estão ligadas neste computador` e mostra três coisas que faltam. São as partes 4, 5 e 6.

Parou no meio? Rode de novo: ele continua de onde parou. A chave já estava criada? Ele pede a mesma senha, uma vez só.

**4. A segunda via.** Guarde no cofre de senhas a senha das cópias e, como anexo, o arquivo `~/.config/juker-copias/chave-das-copias.age`. **Sem os dois, ninguém abre as cópias**, nem você, nem o Backblaze.

**5. O servidor.** Ele já foi preparado antes de existir esta parte? Publique a versão mais nova e, com o bar fechado, rode nele `sudo /srv/apps/juker/servidor/preparar-servidor.sh`, que instala o `age`. Depois:

1. Nesta máquina, mande o arquivo com as cinco linhas para a sua pasta pessoal do servidor:
   ```bash
   scp ~/.config/juker-copias/para-o-servidor.env maria@juker.meubar.com.br:
   ```
2. No servidor, tire do `.env` as linhas antigas das cópias, se houver:
   ```bash
   sudo sed -i '/^COPIA_/d' /srv/apps/juker/.env
   ```
3. Ponha as novas no fim dele:
   ```bash
   sudo sh -c '(echo; cat /home/maria/para-o-servidor.env) >> /srv/apps/juker/.env'
   ```
4. Confira os nomes, sem mostrar os valores:
   ```bash
   sudo grep -o '^COPIA_[A-Z0-9_]*=.' /srv/apps/juker/.env | cut -d = -f 1
   ```
   Aparecem cinco: `COPIA_CHAVE_PUBLICA`, `COPIA_B2_BALDE`, `COPIA_B2_CHAVE_ID`, `COPIA_B2_CHAVE` e `COPIA_SINAL_URL`.
5. Apague o arquivo nos dois lugares. No servidor, `rm ~/para-o-servidor.env`. Nesta máquina, `rm ~/.config/juker-copias/para-o-servidor.env`.

**6. A chave mestra.** No site do B2, gere outra em **Application Keys → Generate New Master Application Key**. A que você digitou deixa de valer. Não precisa guardar a nova: quando precisar de uma, gere de novo.

**Conferir tudo.** Dois endereços de sinal trocados, ou uma chave errada no servidor, não dão erro nenhum: a única prova é ver o sinal chegar e a cópia abrir.

1. No servidor, faça uma cópia agora com `sudo systemctl start juker-copia.service`. Com a internet boa, leva poucos minutos. Depois, `sudo journalctl -u juker-copia.service -n 30` mostra `Cópia pronta`, `Cópia provada` e `Cópia enviada`.
2. No Healthchecks.io, a verificação `copia` fica verde, com a hora de agora. Não ficou? Leia de novo o que o servidor mostrou. Apareceu `A cópia ficou só no servidor`? Falta no `.env` a linha que ele diz: refaça a parte 5. É outra coisa? Mostre ao agente.
3. Nesta máquina, na pasta `deploy`, rode `./servidor/buscar-copias.sh buscar`. Ele termina em `Tudo certo` e diz o nome da cópia mais nova.
4. No Healthchecks.io, a verificação `busca` também fica verde, com a hora de agora. Ficou verde a outra? Os endereços estão trocados: siga "Chaves do B2 e endereços de sinal", no título "Trocar segredos".
5. Ainda nesta máquina, `systemctl --user list-timers juker-copias.timer` mostra a próxima busca, às 08:00. No servidor, `systemctl list-timers juker-copia.timer` mostra a próxima cópia, às 04:30.
6. Prove que a cópia abre. Nesta máquina, na pasta `deploy`, rode a linha abaixo, que pega a mais nova, e digite a senha das cópias:
   ```bash
   ./servidor/buscar-copias.sh abrir "$(ls ~/juker-copias/juker-*.dump.age | tail -n 1)" ~/aberta.dump
   ```
   Ela termina em `Pronto`. Apareceu `Não abri`? O servidor está cifrando com a chave errada, e essas cópias não servem. Siga "Chaves do B2 e endereços de sinal", no título "Trocar segredos", e confira tudo de novo.
7. Apague a cópia aberta com `rm ~/aberta.dump`.
8. Este computador guardava cópias do jeito antigo, sem senha? Elas não somem sozinhas. Agora que a nova abre, apague-as com a linha abaixo. Se ela disser que o arquivo não existe, não havia nenhuma.
   ```bash
   rm ~/juker-copias/juker-*.dump
   ```

**Quando a busca roda.** Todo dia às 8 horas, com este computador ligado e a sua sessão aberta, ou seja, depois de você entrar com a sua senha. Bloquear a tela não atrapalha. Estava desligado, ou ninguém tinha entrado? Ela roda assim que você entrar.

O horário guarda o lugar da pasta do código. Mudou a pasta de lugar? Abra `nano ~/.config/systemd/user/juker-copias.service`, conserte o caminho na linha `ExecStart=`, salve e rode `systemctl --user daemon-reload`.

**Desligar.** Nesta máquina, `systemctl --user disable --now juker-copias.timer` para a busca. No servidor, `sudo sed -i '/^COPIA_/d' /srv/apps/juker/.env` para o envio, e a cópia de lá continua. No Healthchecks.io, pause as duas verificações. As cópias que estão no B2 somem sozinhas em até 24 dias. Para ligar a busca de novo, `systemctl --user enable --now juker-copias.timer`; para o envio, siga "Chaves do B2 e endereços de sinal", em "Trocar segredos".

## Cópias e restauração

O servidor copia os dados toda madrugada, às 04:30. Ele abre a cópia num banco de teste, para provar que ela serve, e só então a cifra e manda para o B2. Este computador busca as que faltam todo dia.

| Onde | Como fica | Some |
|---|---|---|
| no servidor, em `/srv/apps/juker/copias` | aberta, e só o root lê | ficam as 14 mais novas |
| no B2 | cifrada, e com a trava de 14 dias | sozinha, entre 22 e 24 dias |
| nesta máquina, em `~/juker-copias` | cifrada, e só a sua senha abre | com 21 dias |

A trava não encurta. Quem invadir o servidor pode, no máximo, fazer uma cópia sumir do B2 depois dos 14 dias, e a deste computador continua.

A mais nova do servidor e a daqui não somem sozinhas. Uma cópia aberta tem dados de clientes: não mande para ninguém nem ponha em pasta compartilhada, e apague assim que terminar.

**Chegou um aviso?** Ele chega uma vez, quando a verificação fica vermelha. Depois vem só o lembrete de cada dia, até ela voltar ao verde. O Healthchecks.io diz qual verificação falhou. O nome do passo está no registro dela, no site: abra a linha vermelha mais nova. Sem nome nenhum, o sinal é que não chegou: veja se o servidor ou este computador está ligado e com internet. Se o servidor está sem a linha `COPIA_SINAL_URL`, o aviso dele chega pelo `JUKER_ALERTS_URL`, sem o nome do passo.

**Apareceu que um endereço de sinal não existe mais?** Alguém apagou a verificação no Healthchecks.io. A cópia está boa, mas ninguém recebe aviso se a próxima falhar:

1. No site, crie a verificação de novo, como na parte 2 de "Ligar as cópias", e copie o endereço dela.
2. A frase fala em `COPIA_SINAL_URL`? É a verificação `copia`. No servidor, abra `sudo nano /srv/apps/juker/.env`, troque o que vem depois de `COPIA_SINAL_URL=` e salve. Confira com `sudo systemctl start juker-copia.service`.
3. A frase fala no sinal da busca? É a verificação `busca`. Nesta máquina, abra `nano ~/.config/juker-copias/configuracao`, troque o que vem depois de `sinal=`, sem mexer no resto, e salve. Confira com `./servidor/buscar-copias.sh buscar`, na pasta `deploy`.
4. No site, a verificação nova fica verde.

- `copia`: o servidor não conseguiu copiar o banco: ele estava parado, o disco encheu ou uma versão entrava no ar na mesma hora. No servidor, leia o motivo com `sudo journalctl -u juker-copia.service -n 30` e veja o espaço com `df -h /`. Faça outra cópia com `sudo systemctl start juker-copia.service`. Falhou de novo? Mostre ao agente no mesmo dia.
- `prova`: a cópia foi feita, mas não abriu ou não ficou igual ao banco, e por isso não saiu do servidor. Faça outra com `sudo systemctl start juker-copia.service`. Falhou de novo? Não conte com a cópia desse dia nem apague as antigas, e mostre ao agente o que aparece com `sudo journalctl -u juker-copia.service -n 30`.
- `cifra`: a cópia serve, mas o servidor não conseguiu cifrá-la. Leia o motivo com `sudo journalctl -u juker-copia.service -n 30`. Falta o `age`? Rode `sudo /srv/apps/juker/servidor/preparar-servidor.sh`. É a `COPIA_CHAVE_PUBLICA`? Troque as chaves, em "Trocar segredos", que refaz as cinco linhas. Não é nenhum dos dois? Veja o espaço com `df -h /`.
- `envia`: o servidor tentou por 30 minutos, e o B2 não recebeu. A cópia continua no servidor. Leia o motivo com `sudo journalctl -u juker-copia.service -n 30`. `401` é a chave, e `não é do balde` é a linha `COPIA_B2_BALDE`: nos dois, troque as chaves, em "Trocar segredos". Termina em `cap_exceeded`? É o limite da conta, e trocar as chaves não resolve: os de uso voltam ao zero no dia seguinte. Repetiu no outro dia? Mostre ao agente a página **Caps & Alerts** do site do B2. `não respondeu` é a internet ou o B2 fora do ar: espere. Depois, mande de novo com `sudo systemctl start juker-copia.service`.
- `busca`: este computador não conseguiu buscar, e isso não se conserta sozinho. Rode `./servidor/buscar-copias.sh buscar` na pasta `deploy` e leia o motivo. É o disco? Libere espaço. Termina em `cap_exceeded`? É o limite da conta, e trocar as chaves não resolve: os de uso voltam ao zero no dia seguinte. Repetiu no outro dia? Mostre ao agente a página **Caps & Alerts** do site do B2. É outra recusa do B2? Troque as chaves, em "Trocar segredos".
- `recusada`: chegou do B2 um arquivo que não é uma cópia verdadeira, e ele não foi guardado aqui. Siga "Uma cópia recusada", logo abaixo.
- `velha`: a cópia mais nova daqui tem mais de 2 dias, ou a que veio depois dela se estragou no disco. Veja primeiro a verificação `copia`: se ela está vermelha, o problema é no servidor. Está verde? Rode `./servidor/buscar-copias.sh buscar` e mostre ao agente.

**Uma cópia recusada.** Rode `./servidor/buscar-copias.sh buscar` de novo. Terminou em `Tudo certo`? O arquivo só tinha se estragado no caminho, e acabou. Ela foi recusada de novo? Alguém pode estar usando a chave do B2 que fica no servidor:

1. Não apague nenhuma cópia daqui. As verdadeiras continuam guardadas, também no B2.
2. Chame o agente e confira quem entrou no servidor.
3. Troque as chaves do B2, em "Trocar segredos".
4. A busca recusa esse arquivo todo dia, e a verificação `busca` fica vermelha até ele sair do B2. Ele sai sozinho em até 24 dias. Dá para apagá-lo antes no site, em **Browse Files**, mas só depois dos 14 dias da trava. Enquanto ela está vermelha, um problema novo não gera outro aviso: toda semana, confira com `ls -l ~/juker-copias` se a cópia de hoje está lá.

**O registro da busca** nesta máquina aparece com `journalctl --user -u juker-copias.service -n 30`. Ele não mostra segredo.

**Abrir uma cópia.** Nesta máquina, na pasta `deploy`, com o nome inteiro da que você quer, que `ls ~/juker-copias` mostra e termina em `.dump.age`:

```bash
./servidor/buscar-copias.sh abrir ~/juker-copias/<nome da cópia> ~/aberta.dump
```

Ele pede a senha das cópias e cria o `~/aberta.dump`, que serve para o `restaurar.sh`.

**A cada 3 meses**, prove que dá para voltar com a cópia que veio do B2. Tudo nesta máquina, na pasta `deploy`:

1. Anote a hora. Abra a cópia mais nova, como acima.
2. Rode `./restaurar.sh ~/aberta.dump` e digite `RESTAURAR`.
3. No fim, ele mostra `Para desfazer:` e uma linha de comando. Guarde essa linha.
4. Abra `https://localhost/b/rock`. O bar deve aparecer. Anote a hora de novo.
5. Rode a linha que você guardou e digite `RESTAURAR`. Os dados de antes voltam.
6. Esse segundo comando também mostra `Para desfazer:`, com o nome de uma cópia. Ela tem os dados do bar: apague-a com `rm copias/` seguido do nome dela.
7. Apague a cópia aberta com `rm ~/aberta.dump`.
8. Anote na tabela:

| Data | Cópia | Minutos | Resultado |
|---|---|---|---|
| | | | |

**Restaurar no servidor**, em `/srv/apps/juker`, troca os dados de agora pelos daquele dia. Faça só com o bar fechado:

1. Veja as cópias com `sudo ls -l copias`. A que você quer não está mais lá? Abra a daqui e mande-a, como nos passos 6 e 7 de "Perdi o servidor".
2. Rode `sudo ./restaurar.sh copias/juker-2026-12-24-0430.dump`, com a cópia que você quer, e digite `RESTAURAR`. No fim, ele mostra como desfazer: rode essa linha com `sudo` na frente.
3. A cópia traz de volta também as pessoas e as senhas daquele dia. Para cada pessoa que saiu da equipe ou trocou a senha desde então, gere uma senha nova. Não entregue a de quem saiu.
   ```bash
   sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
   ```

**Depois de uma invasão**, restaure uma cópia de antes dela, e nunca uma que está no servidor: abra uma daqui. Quem invadiu pode ter mexido nos dados, e as cópias feitas depois levam isso junto. Faça num servidor novo, por "Perdi o servidor", e troque todos os segredos.

**Desligou o Juker de vez?** A cópia mais nova não some sozinha. Apague as que sobrarem:

1. No servidor, pare a cópia da madrugada com `sudo systemctl disable --now juker-copia.timer`. O `preparar-servidor.sh` liga essa cópia de novo, se você o rodar. Depois, apague as cópias com `sudo rm -r /srv/apps/juker/copias`.
2. Nesta máquina, desligue a busca com `systemctl --user disable --now juker-copias.timer` e apague as cópias com `rm -r ~/juker-copias`.
3. No site do B2, espere 24 dias: as cópias saem sozinhas. Depois, apague o balde e a conta.
4. Apague as duas verificações do Healthchecks.io e, por último, `rm -r ~/.config/juker-copias` e a segunda via do cofre.

## Perdi o servidor

A meta é voltar em até 4 horas, com os dados da última madrugada.

1. Crie outro servidor e prepare-o, pelos títulos "Servidor" e "Proteger o acesso". Das partes 1 a 3 de "Ligar a publicação", faça só a 3, que cria outra chave do GitHub. A de assinar continua a mesma: a parte pública dela aparece com `cat ~/.config/publicar/chave.pub`, nesta máquina.
2. No DNS do domínio, troque o valor do registro `A` pelo IPv4 novo. Se havia `AAAA`, troque pelo IPv6 novo ou apague.
3. Nesta máquina, esqueça a impressão digital do servidor antigo com `ssh-keygen -R juker.meubar.com.br`. Sem isso, o `ssh` se recusa a entrar.
4. Publique, pelo título "Primeira publicação". A chave do YouTube e o endereço dos avisos são digitados de novo no `.env`. De "Ligar a publicação", faça só a parte 6, com o endereço do servidor novo. Ao publicar, se não há nada novo na `main`, digite `sim`.
5. Nesta máquina, na pasta `deploy`, traga as cópias que faltam com `./servidor/buscar-copias.sh buscar`. Ele diz o nome da mais nova. O aviso de que ela está velha, aqui, é esperado. O servidor foi invadido? Escolha uma de antes da invasão.
6. Abra a cópia, com o nome dela, e digite a senha das cópias:
   ```bash
   ./servidor/buscar-copias.sh abrir ~/juker-copias/<nome da cópia> ~/aberta.dump
   ```
7. Mande-a para a sua pasta pessoal do servidor com `scp ~/aberta.dump maria@juker.meubar.com.br:`.
8. No servidor, em `/srv/apps/juker`, rode `sudo ./restaurar.sh ~/aberta.dump` e digite `RESTAURAR`. Deve aparecer que os dados dessa cópia estão no ar.
9. Dê senha nova a quem saiu da equipe ou trocou a senha depois do dia da cópia, como em "Cópias e restauração".
10. Apague a cópia aberta nos dois lugares, no servidor e nesta máquina, com `rm ~/aberta.dump`.
11. Abra `https://juker.meubar.com.br/b/rock` no celular. O bar deve aparecer.
12. Ligue o envio das cópias no servidor novo com chaves novas: siga "Chaves do B2 e endereços de sinal", no título "Trocar segredos". As antigas ficaram no servidor que se perdeu.
13. Apague o servidor antigo no site do provedor, se ele ainda estiver lá. Ele continua sendo cobrado.

## Perdi o computador

O bar continua no ar, e o servidor continua mandando as cópias para o B2. Você precisa do cofre de senhas: nele estão as senhas das contas e a segunda via das duas chaves. Siga só a lista do seu caso, na ordem.

**O computador foi roubado.** Quem o levou tem o disco: corte os acessos antes de arrumar outro. Os itens 1 a 5 são para agora, e dá para fazê-los de qualquer aparelho, até do celular:

1. Troque a senha do cofre e a do seu e-mail e, nos dois, saia de todos os aparelhos. Com um deles, dá para entrar em todo o resto.
2. No site do GitHub, troque a senha. Em **Settings → Sessions**, tire o computador antigo. Em **Settings → Applications → Authorized OAuth Apps**, ache o **GitHub CLI** e escolha **Revoke**. Em **Settings → SSH and GPG keys**, apague as chaves dele, se houver.
3. Troque a senha no provedor do servidor, no Registro.br, no Google, no Backblaze e no Healthchecks.io. Onde houver a opção, saia dos outros aparelhos.
4. No site do B2, em **Application Keys**, apague a chave `juker-copias-le`, que estava no computador. A `juker-copias-grava` é a do servidor: deixe.
5. Entre no servidor pelo console do provedor, com a sua conta e a senha dela. Não use `sudo` nem a conta `publicador`, que é a do GitHub. Rode a linha abaixo. Ela tira da sua conta todas as chaves SSH, também a de outro computador seu, e não mostra nada. Até o item 7, que põe a chave nova, você só entra pelo console.
   ```bash
   truncate -s 0 ~/.ssh/authorized_keys
   ```

Havia no computador uma cópia aberta, com nome que termina em `.dump`? Ou a senha das cópias era curta, ou estava anotada nele? Então conte com os dados dos clientes e da equipe na mão de quem o levou. Avise o dono do bar no mesmo dia e fale logo com um advogado: o prazo para comunicar é de poucos dias úteis. No mesmo dia, dê uma senha nova a cada pessoa da equipe e entregue em mãos. No servidor, pelo console do item 5, rode `cd /srv/apps/juker` e depois a linha abaixo, uma vez para cada pessoa, com o nome dela no lugar de `ana`:

```bash
sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
```

Com o computador novo na mão, e com o bar fechado:

6. Faça "O computador novo", no fim deste título.
7. Crie outra chave SSH e ponha-a no servidor, como em "A chave SSH nova", também no fim deste título.
8. Ponha o programa `publicar`, pela parte 1 de "Ligar a publicação".
9. Crie outra chave de assinar, porque a antiga foi levada: `publicar criar-chave`, sem nada depois. No cofre, troque a segunda via antiga, a senha e o arquivo `~/.config/publicar/chave`, pela nova.
10. Crie outra chave do GitHub, pela parte 3 de "Ligar a publicação".
11. Veja as duas chaves públicas novas com `cat ~/.config/publicar/chave.pub` e `cat ~/chave-do-github.pub`. Em outra janela, entre no servidor, rode `sudo /srv/apps/juker/servidor/preparar-servidor.sh` e digite `PREPARAR`. Repita o repositório que ele mostra e cole as duas chaves novas no lugar das antigas. Ele troca o arquivo `assinantes`, e daí em diante nenhuma das antigas vale.
12. Nesta máquina, faça os itens 1, 2 e 7 da parte 6 de "Ligar a publicação" e, depois, o "Conferir tudo" dela. Na próxima vez, o `publicar juker` mostra a lista desde o começo e um aviso para cada versão antiga: é esperado.
13. No Healthchecks.io, crie duas verificações novas, `copia` e `busca`, como na parte 2 de "Ligar as cópias", e apague as antigas.
14. No site do B2, gere uma chave mestra, como no item 2 da parte 3 de "Ligar as cópias".
15. Ligue as cópias, na pasta `deploy`, com os endereços novos do item 13. Escolha um dos dois jeitos:
    - **A senha das cópias é longa e não estava no computador.** Tire do cofre o arquivo `chave-das-copias.age` e rode a linha abaixo, com o lugar em que ele ficou:
      ```bash
      ./servidor/buscar-copias.sh instalar ~/Downloads/chave-das-copias.age
      ```
    - **Ela era curta, ou estava anotada nele.** Apague também a chave `juker-copias-grava`, no site do B2. Depois, rode `./servidor/buscar-copias.sh instalar`, sem nada depois, e crie outra senha. Guarde a segunda via nova no cofre, pela parte 4 de "Ligar as cópias". Deixe a antiga lá por 30 dias, com um nome que diga isso: só ela abre as cópias de antes.
16. **O servidor está sem mandar cópias até receber as chaves novas.** Faça em seguida as partes 5 e 6 de "Ligar as cópias" e, depois, o "Conferir tudo" dela.
17. Tirou do cofre o arquivo `chave-das-copias.age`? Apague-o desta máquina com `rm ~/Downloads/chave-das-copias.age`.

**O computador quebrou**, e ninguém mais pode ligá-lo:

1. Faça "O computador novo", no fim deste título.
2. Crie outra chave SSH e ponha-a no servidor, como em "A chave SSH nova", também no fim deste título.
3. Ponha o programa `publicar`, pela parte 1 de "Ligar a publicação".
4. Tire do cofre o arquivo da chave de assinar e ponha-a de volta com a linha abaixo, com o lugar em que ele ficou. Ela pede a senha dessa chave.
   ```bash
   publicar criar-chave ~/Downloads/chave
   ```
5. No site do B2, gere uma chave mestra, como no item 2 da parte 3 de "Ligar as cópias".
6. Tire do cofre o arquivo `chave-das-copias.age` e ligue as cópias, na pasta `deploy`, com o lugar em que ele ficou:
   ```bash
   ./servidor/buscar-copias.sh instalar ~/Downloads/chave-das-copias.age
   ```
   Os endereços de sinal são os de antes: estão no site do Healthchecks.io.
7. As chaves do B2 agora são outras. **O servidor está sem mandar cópias até receber as novas.** Faça em seguida as partes 5 e 6 de "Ligar as cópias" e, depois, o "Conferir tudo" dela.
8. Apague desta máquina o que você tirou do cofre:
   ```bash
   rm ~/Downloads/chave ~/Downloads/chave-das-copias.age
   ```

**O computador novo.** Com o Ubuntu 24.04 ou mais novo, e o cofre de senhas já aberto nele:

1. Instale os programas:
   ```bash
   sudo apt update
   sudo apt install git curl nano openssh-client age jq docker.io docker-compose-v2 dotnet-sdk-10.0
   ```
2. Deixe a sua conta usar o Docker e reinicie o computador. É só nesta máquina: no servidor, ninguém fica nesse grupo.
   ```bash
   sudo usermod -aG docker "$USER"
   sudo reboot
   ```
3. Confira com `docker ps`: aparece só uma linha de títulos, sem erro.
4. Traga o código e entre na pasta `deploy`:
   ```bash
   cd ~
   git clone https://github.com/dono/juker.git
   cd juker/deploy
   ```

A prova de cada 3 meses e o teste de uma versão nova usam o Juker nesta máquina. Com tudo resolvido, ponha-o aqui, pela parte "Nesta máquina" de "Primeira publicação".

**A chave SSH nova:**

1. Nesta máquina, crie a chave com `ssh-keygen -t ed25519`. Aceite o lugar que ele sugere e digite uma senha para ela.
2. Mostre a parte pública com `cat ~/.ssh/id_ed25519.pub`.
3. Entre no servidor pelo console do provedor, com a sua conta e a senha dela. Abra `nano ~/.ssh/authorized_keys`, apague a linha da chave antiga, se ela ainda está lá, e ponha a nova, numa linha só. Salve com Ctrl+O e Enter, e feche com Ctrl+X.
   O console não deixa colar? No site do GitHub, em **Settings → SSH and GPG keys**, cadastre a chave pública nova e deixe lá só ela. No console, rode a linha abaixo, com a sua conta do GitHub no lugar de `dono`. Ela troca o arquivo inteiro:
   ```bash
   curl -fsS https://github.com/dono.keys > ~/.ssh/authorized_keys
   ```
4. Ainda no console, veja a impressão digital do servidor com `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`.
5. Nesta máquina, rode `ssh maria@juker.meubar.com.br`. Ele mostra uma impressão digital: é igual à do console? Digite `yes`. Você deve entrar com a senha da chave nova.

## Perdi o servidor e o computador

Tudo volta do cofre de senhas, do GitHub e do B2. **Não deixe para depois:** ninguém mais manda cópias, e as que estão no B2 somem em cerca de 3 semanas. Sem a senha das cópias e o arquivo `chave-das-copias.age`, que estão no cofre, os dados não voltam.

1. Foi roubo? Faça antes os itens 1 a 4 de "O computador foi roubado", no título "Perdi o computador". Leia também o que vem logo depois do item 5, sobre os dados dos clientes e da equipe: o aviso ao dono e o advogado são para hoje, e as senhas da equipe ficam para o item 18.
2. Faça "O computador novo", no mesmo título.
3. Crie a chave SSH desta máquina, como em "A chave SSH", no título "Servidor".
4. Ponha o programa `publicar`, pela parte 1 de "Ligar a publicação".
5. Tire do cofre o arquivo da chave de assinar e rode `publicar criar-chave ~/Downloads/chave`, com o lugar em que ele ficou. Foi roubo? Crie outra com `publicar criar-chave`, sem nada depois, e guarde a segunda via.
6. Crie outra chave do GitHub, pela parte 3 de "Ligar a publicação".
7. Crie o servidor pelas partes "Servidor novo" e "Preparar" do título "Servidor". O item 1 de "Preparar" você já fez. As duas chaves públicas que o script pede aparecem nesta máquina com `cat ~/.config/publicar/chave.pub` e `cat ~/chave-do-github.pub`.
8. Siga "Proteger o acesso". A chave SSH já tem senha: comece pela parte 2.
9. No DNS do domínio, troque o valor do registro `A` pelo IPv4 novo. Se havia `AAAA`, troque pelo IPv6 novo ou apague. Espere uns 10 minutos e confira com `getent ahosts juker.meubar.com.br`: aparece o endereço novo.
10. De "Primeira publicação", faça só a parte "No servidor". A chave do YouTube e o endereço dos avisos não estão no cofre? Crie outros, nos sites deles.
11. Faça a parte 6 de "Ligar a publicação", inteira, com o endereço do servidor novo.
12. Nesta máquina, rode `publicar juker`. Ele pergunta o repositório, `dono/juker`, e a conta, `dono`. Se ele perguntar se é para pôr a mesma versão no ar, digite `sim`. O site abre, ainda sem o bar. Foi roubo? Com a chave de assinar nova, ele mostra a lista desde o começo e um aviso para cada versão antiga: é esperado.
13. No site do B2, gere uma chave mestra, como no item 2 da parte 3 de "Ligar as cópias". Foi roubo? No Healthchecks.io, crie também duas verificações novas, `copia` e `busca`, como na parte 2, e apague as antigas.
14. Tire do cofre o arquivo `chave-das-copias.age`. Nesta máquina, na pasta `deploy`, rode a linha abaixo, com o lugar em que ele ficou. Os endereços de sinal estão no site do Healthchecks.io.
    ```bash
    ./servidor/buscar-copias.sh instalar ~/Downloads/chave-das-copias.age
    ```
15. Traga as cópias do B2 com `./servidor/buscar-copias.sh buscar`. O aviso de que a mais nova está velha, aqui, é esperado. Se ele falar só do B2 ou da internet, espere e rode de novo.
16. Ponha os dados no servidor: faça os itens 6 a 11 de "Perdi o servidor".
17. Ligue o envio: faça as partes 5 e 6 de "Ligar as cópias" e, depois, o "Conferir tudo" dela.
18. Foi roubo, e havia no computador uma cópia aberta, ou a senha das cópias era curta ou estava nele? Dê uma senha nova a cada pessoa da equipe, porque a cópia trouxe de volta as antigas. No servidor, em `/srv/apps/juker`, rode a linha abaixo, uma vez para cada pessoa, com o nome dela no lugar de `ana`. Se o problema era a senha das cópias, siga também "Senha das cópias", no título "Trocar segredos".
    ```bash
    sudo docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue rock --user ana
    ```
19. Apague desta máquina o que você tirou do cofre, com `rm ~/Downloads/chave-das-copias.age` e, se você a usou, `rm ~/Downloads/chave`.
20. Apague o servidor antigo no site do provedor, se ele ainda estiver lá. Ele continua sendo cobrado.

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

**Chaves do B2 e endereços de sinal.** Serve também para trocar só um dos dois. Cada cópia antiga continua abrindo com a mesma senha:

1. No site do B2, gere uma chave mestra, como na parte 3 de "Ligar as cópias". O endereço de sinal vazou? No Healthchecks.io, crie outra verificação igual e apague a antiga.
2. Nesta máquina, rode `rm ~/.config/juker-copias/configuracao`. Não apague mais nada dessa pasta: a chave que abre as cópias está nela.
3. Na pasta `deploy`, rode `./servidor/buscar-copias.sh instalar`. Ele usa o mesmo lugar no B2, cria duas chaves novas e apaga as antigas.
4. O servidor para de enviar até receber as novas. Faça em seguida as partes 5 e 6 de "Ligar as cópias" e, depois, "Conferir tudo".

**Senha das cópias.** Você a esqueceu, ou alguém pode ter a senha e o arquivo da chave? Comece de novo, com outra chave:

1. Nesta máquina, rode `mv ~/.config/juker-copias ~/juker-copias-chave-antiga`.
2. No site do B2, em **Application Keys**, apague as chaves `juker-copias-grava` e `juker-copias-le`.
3. Siga "Ligar as cópias", da parte 3 em diante. As próximas cópias vão para outro lugar no B2. As de lá somem sozinhas em até 24 dias.
4. As cópias de antes só abrem com a chave antiga. Você ainda sabe a senha? Guarde a pasta por 30 dias e depois apague com `rm -r ~/juker-copias-chave-antiga`. Esqueceu? Apague já, e também as cópias antigas de `~/juker-copias`.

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
5. Nesta máquina, `ls -lA ~/juker-copias`: a cópia de hoje ou de ontem está lá. O aviso de privacidade promete que nenhuma passa de 30 dias, e a mais nova não some sozinha, nem daqui nem do servidor. As cópias pararam? Conserte primeiro. Alguma passou de 30 dias, ou vai passar antes da próxima revisão? Apague com `rm`, pelo nome.
6. Nesta máquina, `ls ~`: não sobrou nenhuma cópia aberta, com nome que termina em `.dump`. Sobrou? Apague com `rm`.
7. No Healthchecks.io, as verificações `copia` e `busca`, e no serviço da verificação de fora: tudo no verde.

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
