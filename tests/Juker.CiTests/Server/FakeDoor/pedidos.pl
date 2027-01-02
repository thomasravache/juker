# Faz pedidos ao porteiro como o sshd faz: o programa certo, com a conta que publica e o pedido em SSH_ORIGINAL_COMMAND.
# No lugar do sudo fica um que anota com o que foi chamado e responde o que o teste mandou.
#
# Uso: pedidos.pl <caso>...   cada caso tem campos em hexadecimal, separados por vírgula: pedido, frase, erro e código
#                             Um pedido "ausente" não põe a variável.
# Mostra, por caso, os campos: código, saída, erro, chamadas do sudo, e "invadido" se algo do pedido foi executado.
use strict;
use warnings;
use POSIX qw(setgid setuid);

my $pasta = '/tmp/porta';
my $invadido = '/tmp/invadido';

sub escreve { my ($onde, $texto) = @_; open my $f, '>:raw', $onde or die "$onde: $!"; print $f $texto; close $f; }
sub conteudo { my ($onde) = @_; open my $f, '<:raw', $onde or return ''; local $/; my $texto = <$f>; return $texto // ''; }

mkdir $pasta;
chmod 0777, $pasta;
my $sudo = <<"FIM";
#!/usr/bin/perl
use strict; use warnings;
open my \$f, '>>:raw', '$pasta/chamadas' or die; print \$f join("\\0", \@ARGV), "\\n"; close \$f;
for (['saida', \\*STDOUT], ['erro', \\*STDERR]) { open my \$r, '<:raw', "$pasta/resposta-\$_->[0]" or die; local \$/; print { \$_->[1] } <\$r> // ''; }
open my \$c, '<', '$pasta/resposta-codigo' or die; exit <\$c>;
FIM
for my $lugar ('/usr/bin/sudo', '/usr/local/bin/sudo') { escreve($lugar, $sudo); chmod 0755, $lugar; }

for my $caso (@ARGV) {
    my ($pedido, $frase, $erro, $codigo) = split /,/, $caso, -1;
    unlink "$pasta/chamadas", $invadido;
    escreve("$pasta/resposta-saida", pack('H*', $frase));
    escreve("$pasta/resposta-erro", pack('H*', $erro));
    escreve("$pasta/resposta-codigo", $codigo);

    my $filho = fork // die "fork: $!";
    if (!$filho) {
        my ($grupo, $conta) = (getpwnam 'publicador')[3, 2];
        open STDIN, '<', '/dev/null';
        open STDOUT, '>', "$pasta/saida";
        open STDERR, '>', "$pasta/erro";
        $) = "$grupo $grupo"; setgid($grupo); setuid($conta);
        chdir '/home/publicador' or die;
        %ENV = (HOME => '/home/publicador', USER => 'publicador', PATH => '/usr/local/bin:/usr/bin:/bin', LANG => 'C.UTF-8');
        $ENV{SSH_ORIGINAL_COMMAND} = pack('H*', $pedido) if $pedido ne 'ausente';
        # O sshd entrega a linha da chave à shell da conta
        exec '/bin/bash', '-c', '/usr/local/bin/porteiro juker' or die;
    }
    waitpid $filho, 0;
    print join(',', $? >> 8, map({ unpack('H*', $_) } conteudo("$pasta/saida"), conteudo("$pasta/erro"), conteudo("$pasta/chamadas")), -e $invadido ? 'invadido' : ''), "\n";
}
