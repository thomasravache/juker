namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>Uma chamada que chegou ao B2 falso, com a resposta que ela teve.</summary>
/// <param name="Operation">O nome na API, como <c>b2_upload_file</c>.</param>
/// <param name="KeyId">De que chave era a autorização, se ela valia.</param>
/// <param name="Fields">O que foi pedido, em JSON ou na linha do endereço. Num envio, só os cabeçalhos <c>X-Bz-*</c>.</param>
/// <param name="Status">O status da resposta. Zero se quem chamou desistiu antes.</param>
/// <param name="Code">O código do erro, ou nulo se deu certo.</param>
/// <param name="At">Quando chegou, pelo relógio de verdade.</param>
internal sealed record B2Call(string Operation, string? KeyId, string Fields, int Status, string? Code, DateTimeOffset At);
