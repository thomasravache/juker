using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Queue.Domain;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

[Trait("Category", "Unit")]
public sealed class FairOrderTests
{
    // Cada item é "comanda hora"; os começos são só os que contam, por isso a falha da 9 no exemplo 4 fica de fora.
    [Theory]
    [InlineData("", "12 20:00, 12 20:01, 12 20:02, 7 20:05", "12 20:00, 7 20:05, 12 20:01, 12 20:02")]
    [InlineData(
        "3 22:40, 8 22:45, 12 22:50",
        "3 22:41, 3 22:42, 8 22:46, 12 22:51, 40 23:00, 40 23:01, 40 23:02",
        "40 23:00, 3 22:41, 8 22:46, 12 22:51, 40 23:01, 3 22:42, 40 23:02")]
    [InlineData("5 20:58", "5 21:00, 5 21:01, 6 21:02", "6 21:02, 5 21:00, 5 21:01")]
    [InlineData("2 20:50, 5 21:00", "2 21:05, 5 21:06, 9 21:07, 9 21:08", "9 21:07, 2 21:05, 5 21:06, 9 21:08")]
    [InlineData("7 21:00", "7 21:01", "7 21:01")]
    [InlineData("7 21:00", "7 21:01, 40 21:10", "40 21:10, 7 21:01")]
    [Trait("Spec", "SPEC-0018:UT-01")]
    [Trait("Spec", "SPEC-0019:CH-01")]
    public void Os_cinco_exemplos_da_spec_dao_a_ordem_certa(string starts, string waiting, string expected) =>
        Sort(starts, waiting).Should().Be(expected);

    // O saldo vem depois da hora, quando não é 0. Nos cinco, quem tem mais votos não fura a volta de ninguém.
    [Theory]
    [InlineData("", "7 20:00, 9 20:01 +2, 12 20:02 -1", "9 20:01, 7 20:00, 12 20:02")]
    [InlineData("12 21:00", "12 21:01 +10, 7 21:02 -3, 9 21:03", "9 21:03, 7 21:02, 12 21:01")]
    [InlineData("3 22:40, 8 22:45, 3 22:50", "3 22:51 +5, 8 22:52, 40 23:00 -1, 40 23:01", "8 22:52, 40 23:00, 3 22:51, 40 23:01")]
    [InlineData("5 21:00, 6 21:04", "5 21:05, 6 21:06 +8", "5 21:05, 6 21:06")]
    [InlineData(
        "5 21:00", "5 21:01 -4, 6 21:02, 6 21:03 +3, 7 21:04 +1, 7 21:05 +2", "7 21:04, 6 21:02, 7 21:05, 6 21:03, 5 21:01")]
    [Trait("Spec", "SPEC-0019:UT-01")]
    public void Os_cinco_exemplos_com_votos_dao_a_ordem_certa(string starts, string waiting, string expected) =>
        Sort(starts, waiting).Should().Be(expected);

    [Theory]
    [InlineData("", "", "")]
    [InlineData("5 20:00", "", "")]
    //// Da comanda que já tocou várias, vale o começo mais novo.
    [InlineData("5 20:00, 6 20:10, 5 20:20", "5 20:21, 6 20:22", "6 20:22, 5 20:21")]
    //// Quem já começou e não espera mais nada não ocupa lugar.
    [InlineData("4 20:00, 6 20:10", "6 20:11, 6 20:12", "6 20:11, 6 20:12")]
    //// Duas comandas que ainda não começaram: vale o primeiro pedido que espera, e não o último.
    [InlineData("", "8 20:00, 3 20:01, 3 20:02, 8 20:09", "8 20:00, 3 20:01, 8 20:09, 3 20:02")]
    [Trait("Spec", "SPEC-0018:UT-01")]
    public void Fila_vazia_e_comanda_que_ja_tocou_varias_seguem_a_mesma_regra(string starts, string waiting, string expected) =>
        Sort(starts, waiting).Should().Be(expected);

    [Theory]
    //// Pedidos no mesmo instante: a comanda que gravou primeiro, com o número maior ou menor.
    [InlineData("", "9 20:00, 2 20:00, 9 20:00", "9 20:00, 2 20:00, 9 20:00")]
    [InlineData("", "2 20:00, 9 20:00, 2 20:00", "2 20:00, 9 20:00, 2 20:00")]
    //// Começos no mesmo instante: a comanda que começou primeiro, sem olhar a hora do pedido.
    [InlineData("9 20:00, 2 20:00", "2 20:01, 9 20:02", "9 20:02, 2 20:01")]
    [InlineData("2 20:00, 9 20:00", "9 20:01, 2 20:02", "2 20:02, 9 20:01")]
    //// Hora diferente vale mais que a ordem da gravação, nos pedidos e nos começos.
    [InlineData("", "7 20:05, 12 20:00", "12 20:00, 7 20:05")]
    [InlineData("9 20:10, 2 20:00", "9 20:11, 2 20:12", "2 20:12, 9 20:11")]
    [Trait("Spec", "SPEC-0018:UT-01")]
    public void No_mesmo_instante_vale_a_ordem_em_que_foram_gravados(string starts, string waiting, string expected) =>
        Sort(starts, waiting).Should().Be(expected);

    [Fact]
    [Trait("Spec", "SPEC-0018:UT-01")]
    public void Pedidos_da_mesma_comanda_no_mesmo_instante_ficam_na_ordem_em_que_foram_gravados()
    {
        // Dado três pedidos da 12 e um da 7, todos no mesmo instante, com códigos que não seguem a ordem
        var at = new DateTimeOffset(2030, 1, 1, 20, 0, 0, TimeSpan.Zero);
        (string Code, int Comanda)[] waiting = [("z", 12), ("m", 12), ("a", 12), ("k", 7)];

        // Então os da 12 tocam na ordem em que chegaram, com o da 7 entre eles
        FairOrder.Sort([], waiting, request => new ComandaMoment(request.Comanda, at), _ => 0)
            .Select(request => request.Code).Should().Equal("z", "k", "m", "a");
    }

    private static string Sort(string starts, string waiting) => string.Join(
        ", ",
        FairOrder.Sort([.. Read(starts).Select(item => item.Moment)], [.. Read(waiting)], item => item.Moment, item => item.Score).Select(item => item.Text));

    private static IEnumerable<(string Text, ComandaMoment Moment, int Score)> Read(string items)
    {
        foreach (var item in items.Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split(' ');
            var hour = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
            var moment = new ComandaMoment(
                int.Parse(parts[0], CultureInfo.InvariantCulture), new DateTimeOffset(new DateOnly(2030, 1, 1), hour, TimeSpan.Zero));
            var score = parts.Length > 2 ? int.Parse(parts[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) : 0;
            yield return ($"{parts[0]} {parts[1]}", moment, score);
        }
    }
}
