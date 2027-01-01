# O Docker do servidor de mentira: atende no docker.sock o que a linha de comando do Docker, que é a de verdade, pergunta.
# Assim um script pode perguntar do jeito que quiser. Nada sobe: os contêineres e as redes são linhas e arquivos em
# /falso/estado, e todo pedido que mudaria algo fica anotado em /falso/estado/docker-mudou.
#
# conteineres:  nome|projeto|serviço|privilegiado (sim ou vazio)|origem:destino,...|ip:porta daqui:porta de dentro,...
# redes/<nome>: saída para a internet (sim ou nao)|IPv6 (sim ou nao)|sub-rede|sub-rede
use strict;
use warnings;
use IO::Socket::UNIX;

my $estado = '/falso/estado';
my $inicio = '2026-12-31T12:00:00.000000000Z';

sub json {
  my ($v) = @_;
  return 'null' unless defined $v;
  return '{' . join(',', map { json("$_") . ':' . json($v->{$_}) } sort keys %$v) . '}' if ref $v eq 'HASH';
  return '[' . join(',', map { json($_) } @$v) . ']' if ref $v eq 'ARRAY';
  return $$v ? 'true' : 'false' if ref $v eq 'SCALAR';
  return $$v if ref $v eq 'Numero';
  $v =~ s/(["\\])/\\$1/g;
  return qq("$v");
}

sub numero { return bless \(my $numero = $_[0]), 'Numero' }

sub linhas {
  my ($arquivo) = @_;
  open my $f, '<', "$estado/$arquivo" or return ();
  chomp(my @linhas = <$f>);
  return grep { /\S/ } @linhas;
}

# O código de um contêiner ou de uma rede: 64 letras que só dependem do nome.
sub codigo {
  my ($nome) = @_;
  return join '', map {
    my $soma = $_;
    $soma = ($soma * 31 + ord) % 4294967291 for split //, "$nome$nome";
    sprintf '%08x', $soma;
  } 1 .. 8;
}

sub conteineres {
  return map {
    my ($nome, $projeto, $servico, $privilegiado, $pastas, $portas) = split /\|/, $_, -1;
    {
      nome => $nome, projeto => $projeto, servico => $servico, privilegiado => $privilegiado eq 'sim',
      pastas => [map { [split /:/] } split /,/, $pastas // ''],
      portas => [map { [/^\[?(.*?)\]?:(\d+):(\d+)$/] } split /,/, $portas // ''],
    }
  } linhas('conteineres');
}

sub etiquetas {
  my ($c) = @_;
  return { 'com.docker.compose.project' => $c->{projeto}, 'com.docker.compose.service' => $c->{servico} };
}

sub montagens {
  my ($c) = @_;
  return [map { {
    Type => 'bind', Source => $_->[0], Destination => $_->[1], Mode => $_->[2] // '',
    RW => \(($_->[2] // '') ne 'ro'), Propagation => 'rprivate',
  } } @{ $c->{pastas} }];
}

sub resumo {
  my ($c) = @_;
  return {
    Id => codigo($c->{nome}), Names => ["/$c->{nome}"], Image => 'exemplo:1', ImageID => 'sha256:' . codigo('imagem'),
    Command => 'exemplo', Created => numero(1798718400), State => 'running', Status => 'Up 2 hours', Labels => etiquetas($c),
    Ports => [map { { IP => $_->[0], PublicPort => numero($_->[1]), PrivatePort => numero($_->[2]), Type => 'tcp' } } @{ $c->{portas} }],
    Mounts => montagens($c), HostConfig => { NetworkMode => 'bridge' }, NetworkSettings => { Networks => {} },
  };
}

sub inteiro {
  my ($c) = @_;
  my %portas;
  push @{ $portas{"$_->[2]/tcp"} }, { HostIp => $_->[0], HostPort => $_->[1] } for @{ $c->{portas} };
  return {
    Id => codigo($c->{nome}), Name => "/$c->{nome}", Created => $inicio, Image => 'sha256:' . codigo('imagem'), RestartCount => numero(0),
    State => { Status => 'running', Running => \1, StartedAt => $inicio, Pid => numero(4242), ExitCode => numero(0) },
    Config => { Image => 'exemplo:1', Labels => etiquetas($c), Env => ['SEGREDO=segredo-do-conteiner'] },
    HostConfig => {
      Privileged => \$c->{privilegiado}, NetworkMode => 'bridge', PortBindings => \%portas,
      Binds => [map { join ':', @$_ } @{ $c->{pastas} }], RestartPolicy => { Name => 'unless-stopped' },
    },
    Mounts => montagens($c), NetworkSettings => { Ports => \%portas, Networks => {} },
  };
}

sub rede {
  my ($nome) = @_;
  my ($linha) = linhas("redes/$nome") or return;
  my ($saida, $ipv6, @sub) = split /\|/, $linha;
  return {
    Name => $nome, Id => codigo("rede-$nome"), Created => $inicio, Scope => 'local', Driver => 'bridge',
    EnableIPv4 => \1, EnableIPv6 => \($ipv6 eq 'sim'), Internal => \($saida ne 'sim'), Attachable => \0, Ingress => \0,
    IPAM => { Driver => 'default', Options => {}, Config => [map { { Subnet => $_ } } @sub] },
    Containers => {}, Options => {}, Labels => {},
  };
}

sub redes { return map { rede(s{.*/}{}r) } glob "$estado/redes/*" }

# Os filtros chegam como {"publish":{"80":true}} ou, nos programas antigos, {"publish":["80"]}.
sub filtros {
  my ($pedido) = @_;
  my %filtros;
  my ($texto) = $pedido =~ /[?&]filters=([^&]*)/ or return %filtros;
  $texto =~ s/%([0-9A-Fa-f]{2})/chr hex $1/ge;
  while ($texto =~ /"(\w+)":[\{\[]([^\}\]]*)[\}\]]/g) {
    my ($nome, $valores) = ($1, $2);
    $filtros{$nome} = [$valores =~ /"([^"]*)"/g];
  }
  return %filtros;
}

sub passa {
  my ($c, %filtros) = @_;
  my %etiquetas = %{ etiquetas($c) };
  my %prova = (
    name => sub { $c->{nome} =~ /$_[0]/ },
    id => sub { index(codigo($c->{nome}), $_[0]) == 0 },
    label => sub { my ($k, $v) = split /=/, $_[0], 2; exists $etiquetas{$k} && (!defined $v || $etiquetas{$k} eq $v) },
    publish => sub { my ($p) = $_[0] =~ /^(\d+)/; grep { $_->[1] == $p } @{ $c->{portas} } },
    volume => sub { my $v = $_[0]; grep { $_->[0] eq $v || $_->[1] eq $v } @{ $c->{pastas} } },
    status => sub { $_[0] eq 'running' },
  );
  for my $nome (keys %filtros) {
    my $prova = $prova{$nome} or next;
    return 0 unless grep { $prova->($_) } @{ $filtros{$nome} };
  }
  return 1;
}

sub anotar {
  my ($arquivo, $texto) = @_;
  open my $f, '>>', "$estado/$arquivo" or die $!;
  print $f "$texto\n";
}

sub criar_rede {
  my ($corpo) = @_;
  my ($nome) = $corpo =~ /"Name":"([^"]+)"/;
  return (409, { message => "network with name $nome already exists" }) if rede($nome);
  return (500, { message => 'could not find an available, non-overlapping IPv6 address pool among the defaults to assign to the network' })
    if grep { $_ eq 'criar' } linhas('rede-quebrada');
  my @sub = $corpo =~ /"Subnet":"([^"]+)"/g;
  my $ipv6 = $corpo =~ /"EnableIPv6":true/ ? 'sim' : 'nao';
  my $numero = () = glob "$estado/redes/*";
  push @sub, "172.20.$numero.0/24" unless grep { !/:/ } @sub;
  push @sub, "fd00:20:$numero\::/64" if $ipv6 eq 'sim' && !grep { /:/ } @sub;
  open my $f, '>', "$estado/redes/$nome" or die $!;
  print $f join('|', ($corpo =~ /"Internal":true/ ? 'nao' : 'sim'), $ipv6, @sub), "\n";
  return (201, { Id => codigo("rede-$nome"), Warning => '' });
}

sub responder {
  my ($metodo, $caminho, $corpo) = @_;
  my ($versao) = linhas('docker-versao');
  my %filtros = filtros($caminho);
  (my $onde = $caminho) =~ s{^/v[\d.]+|\?.*$}{}g;
  anotar('docker-mudou', "$metodo $onde") unless $metodo eq 'GET' || $metodo eq 'HEAD';

  return (200, {}) if $onde eq '/_ping';
  return (200, { Version => $versao, ApiVersion => '1.45', MinAPIVersion => '1.24', Os => 'linux', Arch => 'amd64',
      Components => [{ Name => 'Engine', Version => $versao }] }) if $onde eq '/version';
  return (200, { ServerVersion => $versao, OSType => 'linux', Name => 'servidor', Driver => 'overlay2' }) if $onde eq '/info';
  return (200, [map { resumo($_) } grep { passa($_, %filtros) } conteineres()]) if $onde eq '/containers/json';
  if ($metodo eq 'GET' && $onde =~ m{^/containers/([^/]+)/json$}) {
    my $qual = $1;
    my ($achado) = grep { $_->{nome} eq $qual || index(codigo($_->{nome}), $qual) == 0 } conteineres();
    return $achado ? (200, inteiro($achado)) : (404, { message => "No such container: $qual" });
  }
  return (200, [grep { !$filtros{name} || $_->{Name} =~ /$filtros{name}[0]/ } redes()]) if $onde eq '/networks';
  return criar_rede($corpo) if $onde eq '/networks/create';
  if ($metodo eq 'GET' && $onde =~ m{^/networks/([^/]+)$}) {
    my $qual = $1;
    my ($achada) = grep { $_->{Name} eq $qual || index($_->{Id}, $qual) == 0 } redes();
    return $achada ? (200, $achada) : (404, { message => "network $qual not found" });
  }
  return (404, { message => "No such object: $onde" }) if $metodo eq 'GET';
  return (200, {}) if $metodo eq 'POST' && $onde =~ m{^/networks/[^/]+/connect$};
  return (501, { message => "O Docker de mentira não faz isto: $metodo $onde" });
}

my $socket = IO::Socket::UNIX->new(Local => '/var/run/docker.sock', Listen => 16) or die "docker.sock: $!";
# Só devolve o terminal depois de estar atendendo.
exit 0 if fork;
open STDIN, '<', '/dev/null';
open STDOUT, '>', '/dev/null';
open STDERR, '>>', "$estado/docker-erros";
while (1) {
  my $cliente = $socket->accept or next;
  my $primeira = <$cliente> // '';
  my $tamanho = 0;
  while (my $linha = <$cliente>) {
    last if $linha =~ /^\r?\n$/;
    $tamanho = $1 if $linha =~ /^Content-Length:\s*(\d+)/i;
  }
  my $corpo = '';
  read $cliente, $corpo, $tamanho if $tamanho;
  if (my ($metodo, $caminho) = $primeira =~ m{^(\w+) (\S+)}) {
    my ($codigo, $resposta) = eval { responder($metodo, $caminho, $corpo) };
    ($codigo, $resposta) = (500, { message => "$@" }) if $@;
    my $texto = json($resposta);
    print $cliente "HTTP/1.1 $codigo .\r\nApi-Version: 1.45\r\nContent-Type: application/json\r\nContent-Length: ",
      length $texto, "\r\nConnection: close\r\n\r\n", ($metodo eq 'HEAD' ? '' : $texto);
  }
  close $cliente;
}
