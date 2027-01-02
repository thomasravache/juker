using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// O B2 falso recusa o que a documentação do de verdade recusa. Sem isto, uma cópia mal enviada passaria nos testes. Quem chama é o
/// <c>curl</c>, o mesmo programa que os scripts usam.
/// </summary>
[Trait("Category", "Integration")]
[UnsupportedOSPlatform("windows")]
public sealed class FakeBackblazeTests : IAsyncLifetime
{
    private static readonly B2Retention Locked14Days = new("compliance", 14, "days");
    private static readonly B2LifecycleRule Cleanup = new("", 21, 1);

    private FakeBackblaze _b2 = null!;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _b2 = await FakeBackblaze.StartAsync(Cancellation);

    public ValueTask DisposeAsync() => _b2.DisposeAsync();

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Chave_mestra_cria_o_balde_a_trava_em_outro_pedido_e_a_chave_de_um_balde_so()
    {
        var master = await AuthorizeAsync(_b2.Master);

        // A trava que vale para todos não é campo do b2_create_bucket, e sem o fileLockEnabled ela não entra
        var fields = new JsonObject { ["accountId"] = _b2.AccountId, ["bucketName"] = "copias-de-teste", ["bucketType"] = "allPrivate", ["fileLockEnabled"] = true };
        var tooMuch = (JsonObject)fields.DeepClone();
        tooMuch["defaultRetention"] = Retention("compliance", 14);
        (await master.PostAsync("b2_create_bucket", tooMuch)).ShouldBe(400, "bad_request");
        var bucket = (await master.PostAsync("b2_create_bucket", fields)).ShouldBeOk()["bucketId"]!.GetValue<string>();
        (await master.PostAsync("b2_create_bucket", fields)).ShouldBe(400, "duplicate_bucket_name");
        (await master.PostAsync("b2_update_bucket", new() { ["bucketId"] = bucket, ["defaultRetention"] = Retention("compliance", 0) })).ShouldBe(400, "bad_request");
        (await master.PostAsync("b2_update_bucket", new() { ["bucketId"] = bucket, ["defaultRetention"] = Retention("compliance", 14) })).ShouldBeOk();
        (await master.PostAsync("b2_update_bucket", new() { ["bucketId"] = bucket, ["fileLockEnabled"] = false })).ShouldBe(400, "file_lock_conflict");
        _b2.Buckets.Should().ContainSingle().Which.Retention.Should().Be(Locked14Days);

        // Uma chave de um balde só não cria chaves, e o campo é "bucketIds", uma lista
        var key = new JsonObject { ["accountId"] = _b2.AccountId, ["keyName"] = "envia", ["capabilities"] = new JsonArray("writeFiles"), ["bucketId"] = bucket };
        (await master.PostAsync("b2_create_key", key)).ShouldBe(400, "bad_request");
        key.Remove("bucketId");
        key["bucketIds"] = new JsonArray(bucket);
        var created = (await master.PostAsync("b2_create_key", key)).ShouldBeOk();
        _b2.Keys.Should().ContainSingle().Which.Secret.Should().Be(created["applicationKey"]!.GetValue<string>());
        key["capabilities"] = new JsonArray("writeFiles", "writeKeys");
        (await master.PostAsync("b2_create_key", key)).ShouldBe(400, "bad_request");

        // E a chave apagada não entra mais
        var old = _b2.Keys.Single();
        (await master.PostAsync("b2_delete_key", new() { ["applicationKeyId"] = old.Id })).ShouldBeOk();
        (await CurlAsync(["--user", $"{old.Id}:{old.Secret}", $"{_b2.Address}/b2api/v4/b2_authorize_account"])).ShouldBe(401, "unauthorized");
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Chave_que_so_grava_grava_e_esconde_e_nada_mais()
    {
        // Dado um balde com uma cópia, e a chave que fica no servidor
        var bucket = _b2.AddBucket("copias-de-teste", Locked14Days, Cleanup);
        var other = _b2.AddBucket("outro-balde");
        var file = _b2.AddFile(bucket, "antiga", RandomNumberGenerator.GetBytes(10), TimeProvider.System.GetUtcNow());
        var server = await AuthorizeAsync(_b2.AddKey(bucket, "writeFiles"));

        // Então o resto é recusado
        (await server.GetAsync($"b2_list_file_versions?bucketId={bucket.Id}")).ShouldBe(401, "unauthorized");
        (await server.GetAsync($"b2_list_file_names?bucketId={bucket.Id}")).ShouldBe(401, "unauthorized");
        (await server.GetAsync($"b2_download_file_by_id?fileId={file.Id}", server.Download)).ShouldBe(401, "unauthorized");
        (await server.PostAsync("b2_delete_file_version", new() { ["fileName"] = file.Name, ["fileId"] = file.Id })).ShouldBe(401, "unauthorized");
        (await server.PostAsync("b2_update_file_retention", new() { ["fileName"] = file.Name, ["fileId"] = file.Id, ["fileRetention"] = new JsonObject { ["mode"] = null } }))
            .ShouldBe(403, "access_denied");
        (await server.PostAsync("b2_update_bucket", new() { ["bucketId"] = bucket.Id, ["lifecycleRules"] = new JsonArray() })).ShouldBe(401, "unauthorized");
        (await server.PostAsync("b2_list_buckets", new() { ["accountId"] = _b2.AccountId })).ShouldBe(401, "unauthorized");
        (await server.PostAsync("b2_get_upload_url", new() { ["bucketId"] = other.Id })).ShouldBe(401, "unauthorized");
        _b2.Refused.Should().HaveCount(8);

        // E esconder passa, mas não apaga
        (await server.PostAsync("b2_hide_file", new() { ["bucketId"] = bucket.Id, ["fileName"] = file.Name })).ShouldBeOk();
        _b2.Versions.Should().HaveCount(2).And.Contain(file);
        _b2.Buckets.Should().Contain(bucket);
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-01")]
    public async Task Envio_e_conferido_e_cada_recusa_gasta_o_endereco()
    {
        var bucket = _b2.AddBucket("copias-de-teste", Locked14Days, Cleanup);
        var server = await AuthorizeAsync(_b2.AddKey(bucket, "writeFiles"));
        var content = RandomNumberGenerator.GetBytes(3_000_000);
        var sha1 = B2Account.HexSha1(content);

        // Bytes trocados, tamanho que falta, nome sem codificar, hora escolhida por quem envia e trava sem o poder dela
        (await server.UploadAsync(content, "a", B2Account.HexSha1([1]))).ShouldBe(400, "bad_request");
        (await server.UploadAsync(content, "a", sha1, "Transfer-Encoding: chunked")).ShouldBe(411, "length_required");
        (await server.UploadAsync(content, "a b", sha1)).ShouldBe(400, "bad_request");
        (await server.UploadAsync(content, "a%0Ab", sha1)).ShouldBe(400, "bad_request");
        (await server.UploadAsync(content, "a", sha1, "X-Bz-Custom-Upload-Timestamp: 1")).ShouldBe(400, "custom_timestamp_not_allowed");
        (await server.UploadAsync(content, "a", sha1, "X-Bz-File-Retention-Mode: compliance")).ShouldBe(401, "unauthorized");
        _b2.Versions.Should().BeEmpty();

        // Um endereço recusado não serve mais, nem para o envio certo
        _b2.Fail(FakeBackblaze.UploadOperation, 503, "service_unavailable", times: 1, retryAfter: 2);
        var (address, token) = await server.TargetAsync();
        (await Client.UploadToAsync(address, token, content, "a", sha1)).ShouldBe(503, "service_unavailable");
        (await Client.UploadToAsync(address, token, content, "a", sha1)).ShouldBe(401, "bad_auth_token");

        // Com outro, o envio entra, com a hora do B2 e a trava do balde
        var at = TimeProvider.System.GetUtcNow().AddDays(-3);
        _b2.UploadTime = at;
        (await server.UploadAsync(content, "../../.a%2Bb", sha1)).ShouldBeOk();
        var version = _b2.Versions.Should().ContainSingle().Subject;
        version.Name.Should().Be("../../.a+b");
        version.Content.Should().Equal(content);
        version.UploadedAt.Should().Be(at);
        version.LockMode.Should().Be("compliance");
        version.LockedUntil.Should().Be(at.AddDays(14));

        // E o código de acesso de ontem não vale
        _b2.ExpireTokens();
        (await server.PostAsync("b2_get_upload_url", new() { ["bucketId"] = bucket.Id })).ShouldBe(401, "expired_auth_token");
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Lista_traz_todas_as_versoes_em_paginas_e_o_download_e_pelo_codigo_de_cada_uma()
    {
        // Dados um arquivo regravado, outro escondido e um terceiro
        var bucket = _b2.AddBucket("copias-de-teste");
        var now = TimeProvider.System.GetUtcNow();
        var first = _b2.AddFile(bucket, "a", [1], now.AddDays(-2));
        var second = _b2.AddFile(bucket, "a", [2], now.AddDays(-1));
        var hidden = _b2.AddFile(bucket, "b", [3], now.AddDays(-2));
        _b2.HideFile(bucket, "b", now);
        var last = _b2.AddFile(bucket, "c\"d/é", [4], now);
        _b2.PageSize = 2;
        var reader = await AuthorizeAsync(_b2.AddKey(bucket, "listFiles", "readFiles"));

        // Quando a lista é seguida até o fim, então vem tudo, por nome e da mais nova para a mais antiga
        List<string> ids = [];
        var query = $"b2_list_file_versions?bucketId={bucket.Id}&maxFileCount=1000";
        for (var next = query; next is not null;)
        {
            var page = (await reader.GetAsync(next)).ShouldBeOk();
            ids.AddRange(page["files"]!.AsArray().Where(file => string.Equals(file!["action"]!.GetValue<string>(), "upload", StringComparison.Ordinal)).Select(file => file!["fileId"]!.GetValue<string>()));
            next = page["nextFileId"] is { } id
                ? $"{query}&startFileName={Uri.EscapeDataString(page["nextFileName"]!.GetValue<string>())}&startFileId={id.GetValue<string>()}"
                : null;
        }

        ids.Should().Equal(second.Id, first.Id, hidden.Id, last.Id);

        // A lista de nomes não mostra a escondida nem a versão de antes
        _b2.PageSize = 1000;
        (await reader.GetAsync($"b2_list_file_names?bucketId={bucket.Id}")).ShouldBeOk()["files"]!.AsArray().Select(file => file!["fileId"]!.GetValue<string>())
            .Should().Equal(second.Id, last.Id);

        // E o código traz qualquer uma, só no endereço de download
        (await reader.GetAsync($"b2_download_file_by_id?fileId={hidden.Id}", reader.Download)).Body.Should().Be("\u0003");
        (await reader.GetAsync($"b2_download_file_by_id?fileId={hidden.Id}")).ShouldBe(400, "bad_request");
        _b2.Calls[^1].Operation.Should().Be(FakeBackblaze.UnknownOperation);

        // Cortado no caminho, o curl percebe
        _b2.CutsDownloads = true;
        _b2.OnTheWay = _ => new byte[200_000];
        (await reader.GetAsync($"b2_download_file_by_id?fileId={hidden.Id}", reader.Download)).ExitCode.Should().BeOneOf([18, 56], "o curl diz que o arquivo veio pela metade");
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public async Task Trava_de_14_dias_nem_a_chave_mestra_apaga_ou_encurta_mas_aumenta()
    {
        var bucket = _b2.AddBucket("copias-de-teste", Locked14Days, Cleanup);
        var now = TimeProvider.System.GetUtcNow();
        var file = _b2.AddFile(bucket, "a", [1], now);
        var old = _b2.AddFile(bucket, "b", [1], now.AddDays(-15));
        var master = await AuthorizeAsync(_b2.Master);

        (await master.PostAsync("b2_delete_file_version", new() { ["fileName"] = "a", ["fileId"] = file.Id, ["bypassGovernance"] = true })).ShouldBe(401, "access_denied");
        (await ChangeAsync("compliance", 13)).ShouldBe(403, "access_denied");
        (await ChangeAsync("governance", 20)).ShouldBe(403, "access_denied");
        (await ChangeAsync("compliance", 20)).ShouldBeOk();

        // Passado o prazo, apaga
        (await master.PostAsync("b2_delete_file_version", new() { ["fileName"] = "b", ["fileId"] = old.Id })).ShouldBeOk();
        _b2.Versions.Should().ContainSingle().Which.Id.Should().Be(file.Id);

        Task<Answer> ChangeAsync(string mode, int days) => master.PostAsync("b2_update_file_retention", new()
        {
            ["fileName"] = "a",
            ["fileId"] = file.Id,
            ["fileRetention"] = new JsonObject { ["mode"] = mode, ["retainUntilTimestamp"] = now.AddDays(days).ToUnixTimeMilliseconds() },
        });
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-02")]
    public void Limpeza_apaga_entre_22_e_24_dias_depois_do_envio_e_a_que_alguem_escondeu_so_depois_da_trava()
    {
        // Dados um balde com a trava e a limpeza da spec, uma cópia e outra que alguém escondeu no mesmo dia
        var bucket = _b2.AddBucket("copias-de-teste", Locked14Days, Cleanup);
        var sent = TimeProvider.System.GetUtcNow();
        _b2.AddFile(bucket, "normal", [1], sent);
        _b2.AddFile(bucket, "escondida", [1], sent);
        _b2.HideFile(bucket, "escondida", sent.AddHours(1));

        // Quando as regras rodam uma vez por dia, numa hora qualquer
        var lastSeen = new Dictionary<string, double>(StringComparer.Ordinal);
        for (var at = sent.AddHours(5); at < sent.AddDays(40); at = at.AddDays(1))
        {
            foreach (var version in _b2.Versions.Where(version => !version.IsHideMarker))
            {
                lastSeen[version.Name] = (at - sent).TotalDays;
            }

            _b2.RunLifecycle(at);
        }

        // Então a normal some entre 22 e 24 dias, a escondida só quando a trava acaba, e não sobra marca nenhuma
        lastSeen["normal"].Should().BeInRange(22, 24);
        lastSeen["escondida"].Should().BeInRange(14, 16);
        _b2.Versions.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Servico_de_sinal_guarda_o_sinal_bom_e_o_de_falha_com_o_corpo_so_do_POST()
    {
        await using var signals = await FakeSignals.StartAsync(Cancellation);
        var check = signals.NewCheck();
        var address = signals.AddressOf(check);

        (await CurlAsync([address])).Body.Should().Be("OK");
        (await CurlAsync(["--data", "copia", $"{address}/fail"])).Body.Should().Be("OK");
        (await CurlAsync([$"{address}/copia"])).Status.Should().Be(400, "o nome do passo não cabe no endereço");
        (await CurlAsync([signals.AddressOf(Guid.NewGuid().ToString())])).Body.Should().Be("OK (not found)");

        signals.PingsOf(check).Select(ping => (ping.Kind, ping.Body)).Should().Equal(("", ""), ("fail", "copia"));
        signals.Pings.Should().HaveCount(3, "o endereço errado também fica anotado");
    }

    [Fact]
    [Trait("Spec", "SPEC-0061:IT-03")]
    public async Task Verificacao_que_nao_existe_responde_200_no_sinal_bom_e_no_de_falha_e_so_o_corpo_conta()
    {
        // Dada uma verificação que alguém apagou no site
        await using var signals = await FakeSignals.StartAsync(Cancellation);
        var check = signals.NewCheck();
        var address = signals.AddressOf(check);
        signals.DeleteCheck(check);

        foreach (var arguments in (string[][])[[address], ["--data", "busca", $"{address}/fail"]])
        {
            var answer = await CurlAsync(["--fail", .. arguments]);
            (answer.ExitCode, answer.Status, answer.Body).Should().Be((0, 200, "OK (not found)"));
        }

        (await CurlAsync(["--data", "texto", $"{address}/log"])).Status.Should().Be(404);

        // Então o serviço não sabe de sinal nenhum, mas o teste sabe
        signals.Pings.Should().BeEmpty();
        signals.Lost.Select(ping => (ping.Check, ping.Kind, ping.Body)).Should().Equal((check, "", ""), (check, "fail", "busca"), (check, "log", "texto"));
    }

    private static JsonObject Retention(string mode, int days) =>
        new() { ["mode"] = mode, ["period"] = new JsonObject { ["duration"] = days, ["unit"] = "days" } };

    private async Task<Client> AuthorizeAsync(B2Key key)
    {
        var answer = (await CurlAsync(["--user", $"{key.Id}:{key.Secret}", $"{_b2.Address}/b2api/v4/b2_authorize_account"])).ShouldBeOk();
        var storage = answer["apiInfo"]!["storageApi"]!;
        storage["allowed"]!["capabilities"]!.AsArray().Select(each => each!.GetValue<string>()).Should().Equal(key.Capabilities);
        return new Client(
            storage["apiUrl"]!.GetValue<string>(), storage["downloadUrl"]!.GetValue<string>(), answer["authorizationToken"]!.GetValue<string>(), key.Buckets?[0] ?? "");
    }

    private static async Task<Answer> CurlAsync(string[] arguments, byte[]? input = null)
    {
        var result = await ChildProcess.RunAsync(
            "curl", ["--silent", "--globoff", "--max-time", "20", "--write-out", "\n%{http_code}", .. arguments], Path.GetTempPath(), Cancellation, input);
        var end = result.Output.LastIndexOf('\n');
        return new Answer(result.ExitCode, int.Parse(result.Output[(end + 1)..], CultureInfo.InvariantCulture), result.Output[..end]);
    }

    private sealed record Answer(int ExitCode, int Status, string Body)
    {
        public JsonNode ShouldBeOk()
        {
            Status.Should().Be(200, "a resposta foi {0}", Body);
            return JsonNode.Parse(Body)!;
        }

        public void ShouldBe(int status, string code)
        {
            Status.Should().Be(status, "a resposta foi {0}", Body);
            var error = JsonNode.Parse(Body)!;
            error["code"]!.GetValue<string>().Should().Be(code);
            error["status"]!.GetValue<int>().Should().Be(status);
        }
    }

    private sealed record Client(string Api, string Download, string Token, string BucketId)
    {
        public Task<Answer> GetAsync(string request, string? host = null) => CurlAsync(["--header", $"Authorization: {Token}", $"{host ?? Api}/b2api/v4/{request}"]);

        public Task<Answer> PostAsync(string operation, JsonObject fields) => CurlAsync(
            ["--header", $"Authorization: {Token}", "--data-binary", "@-", $"{Api}/b2api/v4/{operation}"], Encoding.UTF8.GetBytes(fields.ToJsonString()));

        public async Task<(string Address, string Token)> TargetAsync()
        {
            var target = (await PostAsync("b2_get_upload_url", new() { ["bucketId"] = BucketId })).ShouldBeOk();
            return (target["uploadUrl"]!.GetValue<string>(), target["authorizationToken"]!.GetValue<string>());
        }

        public async Task<Answer> UploadAsync(byte[] content, string name, string sha1, params string[] headers)
        {
            var (address, token) = await TargetAsync();
            return await UploadToAsync(address, token, content, name, sha1, headers);
        }

        public static Task<Answer> UploadToAsync(string address, string token, byte[] content, string name, string sha1, params string[] headers) => CurlAsync(
            [
                "--header", $"Authorization: {token}", "--header", $"X-Bz-File-Name: {name}", "--header", "Content-Type: application/octet-stream",
                "--header", $"X-Bz-Content-Sha1: {sha1}", .. headers.SelectMany(header => (string[])["--header", header]), "--data-binary", "@-", address,
            ],
            content);
    }
}
