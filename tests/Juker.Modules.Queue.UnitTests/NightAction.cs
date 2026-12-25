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
}
