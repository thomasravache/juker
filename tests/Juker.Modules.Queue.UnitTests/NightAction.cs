namespace Juker.Modules.Queue.UnitTests;

/// <summary>O que acontece num passo da noite.</summary>
internal enum NightAction
{
    /// <summary>A comanda pede uma música, se tem menos de 3 esperando.</summary>
    Request,

    /// <summary>A comanda tira o pedido mais antigo dela.</summary>
    Leave,

    /// <summary>A que toca acaba e a próxima começa.</summary>
    Next,

    /// <summary>A que toca acaba e nada começa.</summary>
    Finish,

    /// <summary>O salão vota: um pedido da comanda passa a ter outro saldo.</summary>
    Vote,

    /// <summary>O bar bloqueia a comanda: os pedidos dela saem e a que toca, se for dela, é pulada. Depois ela pode pedir de novo.</summary>
    Block,
}
