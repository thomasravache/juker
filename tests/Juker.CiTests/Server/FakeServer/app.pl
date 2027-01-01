# O app de exemplo: uma página só, na porta pedida. Uso: app.pl <endereço> <porta> <texto>
use strict;
use warnings;
use IO::Socket::INET;

my ($endereco, $porta, $texto) = @ARGV;
my $servidor = IO::Socket::INET->new(LocalAddr => $endereco, LocalPort => $porta, Listen => 8, ReuseAddr => 1) or die "$porta: $!";
# Só devolve o terminal depois de estar atendendo, com o número do processo que ficou.
if (my $filho = fork) {
  print "$filho\n";
  exit 0;
}
open STDIN, '<', '/dev/null';
open STDOUT, '>', '/dev/null';
open STDERR, '>', '/dev/null';
while (1) {
  my $cliente = $servidor->accept or next;
  print $cliente "HTTP/1.0 200 OK\r\n\r\n$texto\n";
  close $cliente;
}
