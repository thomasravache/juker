using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Juker.IntegrationTests.BuildingBlocks;
using Microsoft.AspNetCore.Http;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// O Backblaze B2 falso: a API nativa, versão 4, num HTTP de verdade desta máquina. O que a documentação diz que o B2 recusa, ele recusa,
/// com o status e o código dela; o que ela não descreve, ele também recusa. Guarda cada chamada, com a resposta.
/// </summary>
/// <remarks>
/// Escrito a partir das páginas oficiais, lidas em 2027-01-02, em https://www.backblaze.com/apidocs/: b2-authorize-account,
/// b2-create-bucket, b2-update-bucket, b2-list-buckets, b2-create-key, b2-list-keys, b2-delete-key, b2-get-upload-url, b2-upload-file,
/// b2-list-file-names, b2-list-file-versions, b2-download-file-by-id, b2-hide-file, b2-delete-file-version e b2-update-file-retention;
/// e em https://www.backblaze.com/docs/: cloud-storage-application-keys, cloud-storage-application-key-capabilities,
/// cloud-storage-object-lock, cloud-storage-enable-object-lock-with-the-native-api, cloud-storage-lifecycle-rules, cloud-storage-files,
/// cloud-storage-file-versions, cloud-storage-buckets, cloud-storage-native-api-string-encoding e cloud-storage-integration-checklist.
/// Aqui o "http" do teste faz as vezes do "https", e a chave apagada perde na hora os códigos de acesso que tinha: isso a documentação
/// não diz. Como no B2, a entrada, a API, o envio e o download ficam cada um num endereço: só a entrada é fixa.
/// </remarks>
[UnsupportedOSPlatform("windows")]
internal sealed class FakeBackblaze : IAsyncDisposable
{
    public const string AuthorizeOperation = "b2_authorize_account";
    public const string ListOperation = "b2_list_file_versions";
    public const string DownloadOperation = "b2_download_file_by_id";

    /// <summary>Para o <see cref="Hold"/>: o download começa, entrega metade dos bytes e para ali, com a conexão aberta.</summary>
    public const string MiddleOfDownload = "b2_download_file_by_id, no meio";
    public const string UploadOperation = "b2_upload_file";

    /// <summary>Uma chamada que este falso não conhece. Um teste em que ela aparece não prova nada.</summary>
    public const string UnknownOperation = "desconhecida";

    private const string Version = "/b2api/v4/";
    private const string ApiHost = "/api005";
    private const string DownloadHost = "/f005";
    private const string UploadHost = "/pod-050-1007-13";
    private const int MostNamesPerCall = 1000;
    private const int MostHeaderBytes = 2048;

    private static readonly string[] ForbiddenUploadHeaders =
        ["Content-Disposition", "Content-Encoding", "Content-Language", "Content-Location", "Content-Range", "Expires"];

    private static readonly TimeSpan SlowBeat = TimeSpan.FromMilliseconds(250);

    private readonly Lock _gate = new();
    private readonly B2Account _account = new();
    private readonly Dictionary<string, AccountToken> _tokens = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UploadTarget> _targets = new(StringComparer.Ordinal);
    private readonly List<Failure> _failures = [];
    private readonly List<string> _secrets = [];
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _held = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _arrived = new();
    private readonly ConcurrentQueue<B2Call> _calls = new();
    private OutsideService _service = null!;

    private FakeBackblaze() => _secrets.Add(_account.Master.Secret);

    /// <summary>O endereço de entrada para quem roda nesta máquina, sem barra no fim: faz as vezes de <c>https://api.backblazeb2.com</c>.</summary>
    public string Address => Root(_service.Here);

    /// <summary>O mesmo, para quem roda num contêiner.</summary>
    public string AddressFromContainer => Root(_service.FromContainer);

    public string AccountId => _account.Id;

    /// <summary>A chave mestra, que só a pessoa tem.</summary>
    public B2Key Master => _account.Master;

    /// <summary>As chaves que existem agora, fora a mestra.</summary>
    public IReadOnlyList<B2Key> Keys => Locked(() => _account.Keys.Where(key => key != _account.Master).ToList());

    public IReadOnlyList<B2Bucket> Buckets => Locked(() => _account.Buckets);

    /// <summary>Tudo o que está guardado, com as versões escondidas e as marcas.</summary>
    public IReadOnlyList<B2Version> Versions => Locked(() => _account.Versions);

    /// <summary>As chamadas respondidas, na ordem.</summary>
    public IReadOnlyList<B2Call> Calls => [.. _calls];

    /// <summary>As que foram recusadas, de propósito ou não.</summary>
    public IReadOnlyList<B2Call> Refused => [.. _calls.Where(call => call.Code is not null)];

    /// <summary>Tudo o que esta conta já entregou e que ninguém pode mostrar: as chaves, mesmo apagadas, e os códigos de acesso.</summary>
    public IReadOnlyList<string> Secrets => Locked(() => _secrets.ToList());

    /// <summary>A hora que o B2 marca nos próximos envios. Nula: a de verdade.</summary>
    public DateTimeOffset? UploadTime { get; set; }

    /// <summary>Quantos nomes cabem numa resposta da lista. O B2 responde até 1000, mesmo que peçam mais.</summary>
    public int PageSize { get; set; } = MostNamesPerCall;

    /// <summary>O JSON sai numa linha só. O costume do B2 é uma linha por campo, e nenhum dos dois é promessa.</summary>
    public bool HasCompactJson { get; set; }

    /// <summary>O que acontece com os bytes de um arquivo no caminho até quem baixa.</summary>
    public Func<byte[], byte[]>? OnTheWay { get; set; }

    /// <summary>Cada download acaba no meio, com a conexão cortada.</summary>
    public bool CutsDownloads { get; set; }

    /// <summary>O B2 aceita a mudança do balde, responde 200, e a trava não fica. Quem só olha o status não percebe.</summary>
    public bool ForgetsTheLock { get; set; }

    /// <summary>Numa internet lenta: quanto tempo leva cada download, que nunca para de andar. Nulo: o que levar.</summary>
    public TimeSpan? DownloadTime { get; set; }

    public static async Task<FakeBackblaze> StartAsync(CancellationToken cancellationToken)
    {
        var fake = new FakeBackblaze();
        fake._service = await OutsideService.StartAsync(fake.AnswerAsync, cancellationToken);
        return fake;
    }

    /// <summary>Um balde pronto, privado, com a trava e a limpeza que o teste quiser.</summary>
    public B2Bucket AddBucket(string name, B2Retention? retention = null, params B2LifecycleRule[] rules) => Locked(() =>
    {
        var bucket = _account.CreateBucket(name, "allPrivate", "{}", retention is not null, rules);
        return retention is null ? bucket : _account.UpdateBucket(bucket.Id, null, null, null, (true, retention), null, null);
    });

    /// <summary>Uma chave pronta, só daquele balde.</summary>
    public B2Key AddKey(B2Bucket bucket, params string[] capabilities) => Locked(() => _account.CreateKey("chave-do-teste", capabilities, [bucket.Id], null));

    /// <summary>Um arquivo que alguém já enviou, com a hora que o B2 marcou nele.</summary>
    public B2Version AddFile(B2Bucket bucket, string name, byte[] content, DateTimeOffset uploadedAt) => Locked(() =>
        _account.Upload(bucket.Id, name, content, uploadedAt, "application/octet-stream", new Dictionary<string, string>(StringComparer.Ordinal), null, null));

    /// <summary>Alguém esconde um arquivo que está lá.</summary>
    public void HideFile(B2Bucket bucket, string name, DateTimeOffset at) => Locked(() => _account.Hide(bucket.Id, name, at));

    /// <summary>Some tudo o que está guardado. Os baldes e as chaves ficam.</summary>
    public void Empty() => Locked(() =>
    {
        _account.Empty();
        return true;
    });

    /// <summary>A passada diária das regras de limpeza, como se fosse este instante.</summary>
    public void RunLifecycle(DateTimeOffset at) => Locked(() =>
    {
        _account.RunLifecycle(at);
        return true;
    });

    /// <summary>As próximas chamadas desta operação são recusadas assim, e nada acontece nelas.</summary>
    public void Fail(string operation, int status, string code, int times = int.MaxValue, int? retryAfter = null) => Locked(() =>
    {
        _failures.Add(new Failure(operation, new B2Refusal(status, code, "Falha pedida pelo teste", retryAfter)) { Left = times });
        return true;
    });

    /// <summary>As falhas pedidas acabam, e quem estava esperando é atendido.</summary>
    public void Recover()
    {
        Locked(() =>
        {
            _failures.Clear();
            return true;
        });
        foreach (var operation in _held.Keys)
        {
            if (_held.TryRemove(operation, out var wait))
            {
                wait.TrySetResult();
            }
        }
    }

    /// <summary>As chamadas desta operação ficam sem resposta até o <see cref="Recover"/>.</summary>
    public void Hold(string operation) => _held.TryAdd(operation, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

    /// <summary>Espera a operação ter sido chamada este tanto de vezes, mesmo que ainda sem resposta.</summary>
    public Task ArrivedAsync(string operation, int count, CancellationToken cancellationToken) => Eventually.UntilAsync(
        $"{count} chamadas a {operation}",
        () => Task.FromResult(_arrived.Count(each => string.Equals(each, operation, StringComparison.Ordinal)) >= count),
        TimeSpan.FromSeconds(60),
        cancellationToken);

    /// <summary>Passaram-se 24 horas: os códigos de acesso e os endereços de envio entregues até agora não valem mais.</summary>
    public void ExpireTokens() => Locked(() =>
    {
        foreach (var token in _tokens.Values)
        {
            token.HasExpired = true;
        }

        foreach (var target in _targets.Values)
        {
            target.HasExpired = true;
        }

        return true;
    });

    public async ValueTask DisposeAsync()
    {
        Recover();
        await _service.DisposeAsync();
    }

    private static string Root(Uri address) => address.GetLeftPart(UriPartial.Authority);

    private static string OperationOf(PathString path)
    {
        string[] hosts = ["", ApiHost, DownloadHost, UploadHost];
        foreach (var host in hosts)
        {
            if (!path.Value!.StartsWith(host + Version, StringComparison.Ordinal))
            {
                continue;
            }

            var operation = path.Value[(host.Length + Version.Length)..].Split('/')[0];
            var right = operation switch
            {
                AuthorizeOperation => "",
                DownloadOperation => DownloadHost,
                UploadOperation => UploadHost,
                "b2_create_bucket" or "b2_update_bucket" or "b2_list_buckets" or "b2_create_key" or "b2_list_keys" or "b2_delete_key" or "b2_get_upload_url"
                    or ListOperation or "b2_list_file_names" or "b2_hide_file" or "b2_delete_file_version" or "b2_update_file_retention" => ApiHost,
                _ => null,
            };
            return string.Equals(host, right, StringComparison.Ordinal) ? operation : UnknownOperation;
        }

        return UnknownOperation;
    }

    private static string FieldsOf(HttpContext http, string operation, byte[] body) => operation switch
    {
        UploadOperation => string.Join('\n', http.Request.Headers.Where(header => header.Key.StartsWith("X-Bz-", StringComparison.OrdinalIgnoreCase)).Select(header => $"{header.Key}: {header.Value}")),
        UnknownOperation => $"{http.Request.Method} {http.Request.Path}{http.Request.QueryString}",
        _ => body.Length > 0 ? Encoding.UTF8.GetString(body) : http.Request.QueryString.Value ?? "",
    };

    private T Locked<T>(Func<T> action)
    {
        lock (_gate)
        {
            return action();
        }
    }

    private async Task AnswerAsync(HttpContext http)
    {
        var at = TimeProvider.System.GetUtcNow();
        var operation = OperationOf(http.Request.Path);
        _arrived.Enqueue(operation);
        byte[] body = [];
        var keyId = (string?)null;
        var isRecorded = false;
        try
        {
            body = await ReadAsync(http, operation);
            if (_held.TryGetValue(operation, out var wait))
            {
                await wait.Task.WaitAsync(http.RequestAborted);
            }

            var reply = Locked(() =>
            {
                keyId = KeyIdOf(http, operation);
                return Handle(http, operation, body);
            });
            http.Response.StatusCode = StatusCodes.Status200OK;
            foreach (var (name, value) in reply.Headers)
            {
                http.Response.Headers[name] = value;
            }

            // Anota antes de responder: quem chamou pode acabar assim que ler a resposta, e o teste já vai olhar
            Record(StatusCodes.Status200OK, null);
            await (reply.IsFile ? WriteFileAsync(http, reply) : WriteAsync(http, reply.ContentType, reply.Body, isCut: false, stop: null));
        }
        catch (B2Refusal refusal)
        {
            http.Response.StatusCode = refusal.Status;
            if (refusal.RetryAfter is { } seconds)
            {
                http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            }

            Record(refusal.Status, refusal.Code);
            var error = new JsonObject { ["code"] = refusal.Code, ["message"] = refusal.Message, ["status"] = refusal.Status };
            await WriteAsync(http, "application/json;charset=utf-8", Bytes(error), isCut: false, stop: null);
        }
        catch (Exception gone) when (gone is OperationCanceledException or IOException or BadHttpRequestException)
        {
            Record(0, "desistiu");
        }

        void Record(int status, string? code)
        {
            if (!isRecorded)
            {
                isRecorded = true;
                _calls.Enqueue(new B2Call(operation, keyId, FieldsOf(http, operation, body), status, code, at));
            }
        }
    }

    private static async Task<byte[]> ReadAsync(HttpContext http, string operation)
    {
        if (string.Equals(operation, UploadOperation, StringComparison.Ordinal) && http.Request.ContentLength is null)
        {
            throw new B2Refusal(411, "length_required", "The Content-Length header is missing");
        }

        using var buffer = new MemoryStream();
        await http.Request.Body.CopyToAsync(buffer, http.RequestAborted);
        return buffer.ToArray();
    }

    // Um download, do jeito que o teste pediu: inteiro, devagar, cortado ou parado no meio.
    private Task WriteFileAsync(HttpContext http, Reply reply) => DownloadTime is { } time
        ? WriteSlowlyAsync(http, reply.ContentType, reply.Body, time)
        : WriteAsync(http, reply.ContentType, reply.Body, CutsDownloads, _held.GetValueOrDefault(MiddleOfDownload)?.Task);

    // O tamanho anunciado é sempre o do arquivo inteiro: é assim que quem baixa percebe o corte.
    private static async Task WriteAsync(HttpContext http, string contentType, byte[] body, bool isCut, Task? stop)
    {
        http.Response.ContentType = contentType;
        http.Response.ContentLength = body.Length;
        if (!isCut && stop is null)
        {
            await http.Response.Body.WriteAsync(body, http.RequestAborted);
            return;
        }

        await http.Response.Body.WriteAsync(body.AsMemory(0, body.Length / 2), http.RequestAborted);
        await http.Response.Body.FlushAsync(http.RequestAborted);
        if (stop is null)
        {
            http.Abort();
            return;
        }

        await stop.WaitAsync(http.RequestAborted);
        await http.Response.Body.WriteAsync(body.AsMemory(body.Length / 2), http.RequestAborted);
    }

    // Um pedaço a cada batida, do primeiro ao último byte.
    private static async Task WriteSlowlyAsync(HttpContext http, string contentType, byte[] body, TimeSpan time)
    {
        http.Response.ContentType = contentType;
        http.Response.ContentLength = body.Length;
        using var beat = new PeriodicTimer(SlowBeat);
        foreach (var piece in body.Chunk((int)Math.Ceiling(body.Length / (time / SlowBeat))))
        {
            await beat.WaitForNextTickAsync(http.RequestAborted);
            await http.Response.Body.WriteAsync(piece, http.RequestAborted);
            await http.Response.Body.FlushAsync(http.RequestAborted);
        }
    }

    private byte[] Bytes(JsonNode json) => Encoding.UTF8.GetBytes(json.ToJsonString(new JsonSerializerOptions { WriteIndented = !HasCompactJson }) + (HasCompactJson ? "" : "\n"));

    private Reply Json(JsonNode json) => new("application/json;charset=utf-8", Bytes(json), new Dictionary<string, string>(StringComparer.Ordinal), false);

    private string? KeyIdOf(HttpContext http, string operation)
    {
        var authorization = http.Request.Headers.Authorization.ToString();
        return operation switch
        {
            AuthorizeOperation => TryBasic(authorization, out var id, out _) ? id : null,
            UploadOperation => _targets.GetValueOrDefault(authorization)?.Key.Id,
            _ => _tokens.GetValueOrDefault(authorization)?.Key.Id,
        };
    }

    private Reply Handle(HttpContext http, string operation, byte[] body)
    {
        if (_failures.Find(failure => failure.Left > 0 && string.Equals(failure.Operation, operation, StringComparison.Ordinal)) is { } failure)
        {
            failure.Left--;

            // "valid for 24 hours or until the endpoint rejects an upload"
            _targets.Remove(http.Request.Headers.Authorization.ToString());
            throw failure.Refusal;
        }

        return operation switch
        {
            AuthorizeOperation => Authorize(http),
            "b2_create_bucket" => CreateBucket(http, body),
            "b2_update_bucket" => UpdateBucket(http, body),
            "b2_list_buckets" => ListBuckets(http, body),
            "b2_create_key" => CreateKey(http, body),
            "b2_list_keys" => ListKeys(http, body),
            "b2_delete_key" => DeleteKey(http, body),
            "b2_get_upload_url" => GetUploadUrl(http, body),
            UploadOperation => Upload(http, body),
            ListOperation => ListVersions(http, body),
            "b2_list_file_names" => ListNames(http, body),
            DownloadOperation => Download(http, body),
            "b2_hide_file" => Hide(http, body),
            "b2_delete_file_version" => DeleteVersion(http, body),
            "b2_update_file_retention" => UpdateRetention(http, body),
            _ => throw B2Refusal.BadRequest($"o B2 falso não conhece {http.Request.Method} {http.Request.Path}"),
        };
    }

    // ---- quem pode o quê

    private static bool TryBasic(string authorization, out string id, out string secret)
    {
        id = secret = "";
        if (!authorization.StartsWith("Basic ", StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            var pair = Encoding.UTF8.GetString(Convert.FromBase64String(authorization["Basic ".Length..]));
            var colon = pair.IndexOf(':', StringComparison.Ordinal);
            (id, secret) = colon < 0 ? (pair, "") : (pair[..colon], pair[(colon + 1)..]);
            return colon >= 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private Reply Authorize(HttpContext http)
    {
        if (!HttpMethods.IsGet(http.Request.Method))
        {
            throw B2Refusal.BadRequest("b2_authorize_account is a GET");
        }

        var found = TryBasic(http.Request.Headers.Authorization.ToString(), out var id, out var secret)
            ? _account.Keys.FirstOrDefault(each => string.Equals(each.Id, id, StringComparison.Ordinal) && string.Equals(each.Secret, secret, StringComparison.Ordinal))
            : null;
        var key = found ?? throw B2Refusal.Unauthorized("invalid applicationKeyId or applicationKey");
        var token = $"4_{key.Id}_{RandomNumberGenerator.GetHexString(8, lowercase: true)}_{RandomNumberGenerator.GetHexString(6, lowercase: true)}_acct_{NewTokenEnd()}";
        _tokens[token] = new AccountToken(key);
        _secrets.Add(token);
        var root = $"{http.Request.Scheme}://{http.Request.Host}";
        var allowed = new JsonObject
        {
            ["buckets"] = key.Buckets is null ? null : List(key.Buckets.Select(bucket => new JsonObject { ["id"] = bucket, ["name"] = _account.Bucket(bucket).Name })),
            ["capabilities"] = Texts(key.Capabilities),
        };
        if (key.Prefix is not null)
        {
            allowed["namePrefix"] = key.Prefix;
        }

        return Json(new JsonObject
        {
            ["accountId"] = _account.Id,
            ["apiInfo"] = new JsonObject
            {
                ["storageApi"] = new JsonObject
                {
                    ["absoluteMinimumPartSize"] = 5_000_000,
                    ["allowed"] = allowed,
                    ["apiUrl"] = root + ApiHost,
                    ["downloadUrl"] = root + DownloadHost,
                    ["infoType"] = "storageApi",
                    ["recommendedPartSize"] = 100_000_000,
                    ["s3ApiUrl"] = root + "/s3",
                },
            },
            ["applicationKeyExpirationTimestamp"] = null,
            ["authorizationToken"] = token,
        });
    }

    private B2Key KeyOf(HttpContext http)
    {
        return _tokens.GetValueOrDefault(http.Request.Headers.Authorization.ToString()) switch
        {
            { } token when !_account.Keys.Contains(token.Key) => throw new B2Refusal(401, "bad_auth_token", "Invalid authorization token"),
            { HasExpired: true } => throw new B2Refusal(401, "expired_auth_token", "Authorization token has expired"),
            { } token => token.Key,
            null => throw new B2Refusal(401, "bad_auth_token", "Invalid authorization token"),
        };
    }

    private B2Key Allowed(HttpContext http, string capability)
    {
        var key = KeyOf(http);
        return key.Can(capability) ? key : throw B2Refusal.Unauthorized($"{capability} is required");
    }

    private static void Reaches(B2Key key, string bucketId)
    {
        if (!key.Reaches(bucketId))
        {
            throw B2Refusal.Unauthorized("the key is restricted to another bucket");
        }
    }

    private static void ReachesName(B2Key key, string name)
    {
        if (key.Prefix is { } prefix && !name.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw B2Refusal.Unauthorized("the key is restricted to another name prefix");
        }
    }

    private void IsAccount(B2Fields fields)
    {
        if (!string.Equals(fields.Text("accountId"), _account.Id, StringComparison.Ordinal))
        {
            throw B2Refusal.Unauthorized("accountId is of another account");
        }
    }

    // ---- baldes

    private Reply CreateBucket(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "writeBuckets");
        // O "defaultRetention" não é campo daqui: a trava que vale para todos entra depois, pelo b2_update_bucket
        var fields = B2Fields.Read(
            http.Request, body, ["accountId", "bucketName", "bucketType"], ["bucketInfo", "corsRules", "fileLockEnabled", "lifecycleRules", "defaultServerSideEncryption"]);
        IsAccount(fields);
        var locks = fields.Flag("fileLockEnabled") ?? false;
        Requires(key, "writeBucketRetentions", locks);
        Requires(key, "writeBucketEncryption", fields.Object("defaultServerSideEncryption") is not null);
        var bucket = _account.CreateBucket(
            fields.Text("bucketName"), fields.Text("bucketType"), fields.Object("bucketInfo")?.ToJsonString() ?? "{}", locks, RulesOf(fields) ?? []);
        return Json(Describe(bucket, key));
    }

    private Reply UpdateBucket(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "writeBuckets");
        var fields = B2Fields.Read(
            http.Request,
            body,
            ["bucketId"],
            ["accountId", "bucketType", "bucketInfo", "corsRules", "defaultRetention", "defaultServerSideEncryption", "fileLockEnabled", "lifecycleRules", "ifRevisionIs"]);
        if (fields.OptionalText("accountId") is not null)
        {
            IsAccount(fields);
        }

        Reaches(key, fields.Text("bucketId"));
        var retention = fields.Object("defaultRetention");
        Requires(key, "writeBucketRetentions", retention is not null || fields.Flag("fileLockEnabled") == true);
        Requires(key, "writeBucketEncryption", fields.Object("defaultServerSideEncryption") is not null);
        var bucket = _account.UpdateBucket(
            fields.Text("bucketId"),
            fields.OptionalText("bucketType"),
            fields.Object("bucketInfo")?.ToJsonString(),
            fields.Flag("fileLockEnabled"),
            (retention is not null && !ForgetsTheLock, RetentionOf(retention)),
            RulesOf(fields),
            fields.Number("ifRevisionIs"));
        return Json(Describe(bucket, key));
    }

    private Reply ListBuckets(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "listBuckets");
        var fields = B2Fields.Read(http.Request, body, ["accountId"], ["bucketId", "bucketName", "bucketTypes"]);
        IsAccount(fields);
        var (id, name, types) = (fields.OptionalText("bucketId"), fields.OptionalText("bucketName"), fields.Texts("bucketTypes"));
        var found = _account.Buckets
            .Where(bucket => (id is null || string.Equals(bucket.Id, id, StringComparison.Ordinal))
                && (name is null || string.Equals(bucket.Name, name, StringComparison.OrdinalIgnoreCase))
                && (types is null or ["all"] || types.Contains(bucket.Type, StringComparer.Ordinal)))
            .OrderBy(bucket => bucket.Name, StringComparer.Ordinal)
            .ToList();

        // "listing all buckets with a key restricted to one bucket returns unauthorized"
        if (key.Buckets is not null && ((id is null && name is null) || found.Exists(bucket => !key.Reaches(bucket.Id))))
        {
            throw B2Refusal.Unauthorized("the key is restricted to a bucket: bucketId or bucketName is required");
        }

        return Json(new JsonObject { ["buckets"] = List(found.Select(bucket => Describe(bucket, key))) });
    }

    private static void Requires(B2Key key, string capability, bool isNeeded)
    {
        if (isNeeded && !key.Can(capability))
        {
            throw B2Refusal.Unauthorized($"{capability} is required");
        }
    }

    private static List<B2LifecycleRule>? RulesOf(B2Fields fields) => fields.Array("lifecycleRules")?.Select(each =>
    {
        string[] known = ["daysFromHidingToDeleting", "daysFromUploadingToHiding", "daysFromStartingToCancelingUnfinishedLargeFiles", "fileNamePrefix"];
        var rule = each as JsonObject ?? throw B2Refusal.BadRequest("illegal lifecycle rule");
        if (rule.Any(field => !known.Contains(field.Key, StringComparer.Ordinal)))
        {
            throw B2Refusal.BadRequest("unknown field in lifecycle rule");
        }

        return new B2LifecycleRule(
            B2Fields.TextOf(rule["fileNamePrefix"], "fileNamePrefix") ?? throw B2Refusal.BadRequest("fileNamePrefix is required"),
            B2Fields.NumberOf(rule["daysFromUploadingToHiding"], "daysFromUploadingToHiding"),
            B2Fields.NumberOf(rule["daysFromHidingToDeleting"], "daysFromHidingToDeleting"));
    }).ToList();

    private static B2Retention? RetentionOf(JsonObject? retention)
    {
        if (retention?["mode"] is null)
        {
            return null;
        }

        var period = retention["period"] as JsonObject ?? throw B2Refusal.BadRequest("defaultRetention.period is required");
        return new B2Retention(
            B2Fields.TextOf(retention["mode"], "mode")!,
            B2Fields.NumberOf(period["duration"], "duration") ?? throw B2Refusal.BadRequest("duration is required"),
            B2Fields.TextOf(period["unit"], "unit") ?? throw B2Refusal.BadRequest("unit is required"));
    }

    private JsonObject Describe(B2Bucket bucket, B2Key key)
    {
        var lockValue = new JsonObject
        {
            ["defaultRetention"] = new JsonObject
            {
                ["mode"] = bucket.Retention?.Mode,
                ["period"] = bucket.Retention is { } retention ? new JsonObject { ["duration"] = retention.Duration, ["unit"] = retention.Unit } : null,
            },
            ["isFileLockEnabled"] = bucket.HasFileLock,
        };
        return new JsonObject
        {
            ["accountId"] = _account.Id,
            ["bucketId"] = bucket.Id,
            ["bucketInfo"] = JsonNode.Parse(bucket.Info),
            ["bucketName"] = bucket.Name,
            ["bucketType"] = bucket.Type,
            ["corsRules"] = new JsonArray(),
            ["defaultServerSideEncryption"] = Readable(key, "readBucketEncryption", new JsonObject { ["algorithm"] = "AES256", ["mode"] = "SSE-B2" }),
            ["fileLockConfiguration"] = Readable(key, "readBucketRetentions", lockValue),
            ["lifecycleRules"] = List(bucket.Rules.Select(rule => new JsonObject
            {
                ["daysFromHidingToDeleting"] = rule.DeleteAfter,
                ["daysFromStartingToCancelingUnfinishedLargeFiles"] = null,
                ["daysFromUploadingToHiding"] = rule.HideAfter,
                ["fileNamePrefix"] = rule.Prefix,
            })),
            ["options"] = new JsonArray("s3"),
            ["revision"] = bucket.Revision,
        };
    }

    private static JsonObject Readable(B2Key key, string capability, JsonObject value) =>
        new() { ["isClientAuthorizedToRead"] = key.Can(capability), ["value"] = key.Can(capability) ? value : null };

    // ---- chaves

    private Reply CreateKey(HttpContext http, byte[] body)
    {
        Allowed(http, "writeKeys");
        // "bucketId", no singular, é das versões de antes da 4
        var fields = B2Fields.Read(http.Request, body, ["accountId", "capabilities", "keyName"], ["validDurationInSeconds", "bucketIds", "namePrefix"]);
        IsAccount(fields);
        if (fields.Number("validDurationInSeconds") is < 1 or > 86_400_000)
        {
            throw B2Refusal.BadRequest("illegal validDurationInSeconds");
        }

        var key = _account.CreateKey(fields.Text("keyName"), fields.Texts("capabilities")!, fields.Texts("bucketIds"), fields.OptionalText("namePrefix"));
        _secrets.Add(key.Secret);
        var answer = Describe(key);
        answer.Insert(1, "applicationKey", key.Secret);
        return Json(answer);
    }

    private Reply ListKeys(HttpContext http, byte[] body)
    {
        Allowed(http, "listKeys");
        var fields = B2Fields.Read(http.Request, body, ["accountId"], ["maxKeyCount", "startApplicationKeyId"]);
        IsAccount(fields);
        var most = Math.Min(Count(fields, "maxKeyCount"), PageSize);
        var start = fields.OptionalText("startApplicationKeyId") ?? "";
        var keys = _account.Keys.Where(key => key != _account.Master && string.CompareOrdinal(key.Id, start) >= 0).OrderBy(key => key.Id, StringComparer.Ordinal).ToList();
        return Json(new JsonObject { ["keys"] = List(keys.Take(most).Select(Describe)), ["nextApplicationKeyId"] = keys.Skip(most).FirstOrDefault()?.Id });
    }

    private Reply DeleteKey(HttpContext http, byte[] body)
    {
        Allowed(http, "deleteKeys");
        return Json(Describe(_account.DeleteKey(B2Fields.Read(http.Request, body, ["applicationKeyId"], []).Text("applicationKeyId"))));
    }

    private JsonObject Describe(B2Key key) => new()
    {
        ["accountId"] = _account.Id,
        ["applicationKeyId"] = key.Id,
        ["bucketIds"] = key.Buckets is null ? null : Texts(key.Buckets),
        ["capabilities"] = Texts(key.Capabilities),
        ["expirationTimestamp"] = null,
        ["keyName"] = key.Name,
        ["namePrefix"] = key.Prefix,
        ["options"] = new JsonArray("s3"),
    };

    // ---- arquivos

    private Reply GetUploadUrl(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "writeFiles");
        var bucket = _account.Bucket(B2Fields.Read(http.Request, body, ["bucketId"], []).Text("bucketId"));
        Reaches(key, bucket.Id);
        var token = $"4_{key.Id}_{RandomNumberGenerator.GetHexString(8, lowercase: true)}_{RandomNumberGenerator.GetHexString(6, lowercase: true)}_upld_{NewTokenEnd()}";
        var path = $"{UploadHost}{Version}{UploadOperation}/{bucket.Id}/c005_v0001404_t{RandomNumberGenerator.GetInt32(1000, 9999).ToString(CultureInfo.InvariantCulture)}";
        _targets[token] = new UploadTarget(key, bucket.Id, path);
        _secrets.Add(token);
        return Json(new JsonObject { ["authorizationToken"] = token, ["bucketId"] = bucket.Id, ["uploadUrl"] = $"{http.Request.Scheme}://{http.Request.Host}{path}" });
    }

    private Reply Upload(HttpContext http, byte[] body)
    {
        var token = http.Request.Headers.Authorization.ToString();
        try
        {
            return Receive(http, token, body);
        }
        catch (B2Refusal)
        {
            // "valid for 24 hours or until the endpoint rejects an upload"
            _targets.Remove(token);
            throw;
        }
    }

    private Reply Receive(HttpContext http, string token, byte[] body)
    {
        if (!HttpMethods.IsPost(http.Request.Method))
        {
            throw new B2Refusal(405, "method_not_allowed", "Only POST is supported");
        }

        var target = TargetOf(http, token);
        var headers = http.Request.Headers;
        if (ForbiddenUploadHeaders.FirstOrDefault(headers.ContainsKey) is { } forbidden)
        {
            throw B2Refusal.BadRequest($"{forbidden} is not allowed");
        }

        var bucket = _account.Bucket(target.BucketId);
        var encoded = Header("X-Bz-File-Name") ?? throw B2Refusal.BadRequest("Missing header: X-Bz-File-Name");
        var info = headers.Where(header => header.Key.StartsWith("X-Bz-Info-", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(header => header.Key["X-Bz-Info-".Length..].ToLowerInvariant(), header => Decode(header.Value.ToString()), StringComparer.Ordinal);
        if (bucket.HasFileLock && encoded.Length + info.Sum(pair => pair.Key.Length + pair.Value.Length) > MostHeaderBytes)
        {
            throw B2Refusal.BadRequest("file name and file info are too long");
        }

        if (string.IsNullOrEmpty(http.Request.ContentType))
        {
            throw B2Refusal.BadRequest("Missing header: Content-Type");
        }

        if (headers.ContainsKey("X-Bz-Custom-Upload-Timestamp"))
        {
            throw new B2Refusal(400, "custom_timestamp_not_allowed", "The account is not allowed to set a custom upload timestamp.");
        }

        var now = TimeProvider.System.GetUtcNow();
        var (mode, until) = LockOf(headers, target.Key, now);
        var name = Decode(encoded);
        ReachesName(target.Key, name);
        var version = _account.Upload(bucket.Id, name, Checked(body, Header("X-Bz-Content-Sha1")), UploadTime ?? now, http.Request.ContentType, info, mode, until);
        return Json(Describe(version, target.Key));

        string? Header(string header) => headers.TryGetValue(header, out var value) ? value.ToString() : null;
    }

    private UploadTarget TargetOf(HttpContext http, string token)
    {
        var target = _targets.GetValueOrDefault(token);
        if (target is null || !_account.Keys.Contains(target.Key) || !string.Equals(target.Path, http.Request.Path.Value, StringComparison.Ordinal))
        {
            throw new B2Refusal(401, "bad_auth_token", "Invalid upload authorization token");
        }

        if (target.HasExpired)
        {
            throw new B2Refusal(401, "expired_auth_token", "Upload authorization token has expired");
        }

        return target;
    }

    // A trava pedida no próprio envio. Sem nenhuma, vale a do balde.
    private static (string? Mode, DateTimeOffset? Until) LockOf(IHeaderDictionary headers, B2Key key, DateTimeOffset now)
    {
        string? mode = headers["X-Bz-File-Retention-Mode"], until = headers["X-Bz-File-Retention-Retain-Until-Timestamp"];
        Requires(key, "writeFileRetentions", mode is not null || until is not null);
        Requires(key, "writeFileLegalHolds", headers.ContainsKey("X-Bz-File-Legal-Hold"));
        if (headers.ContainsKey("X-Bz-File-Legal-Hold"))
        {
            throw B2Refusal.BadRequest("o B2 falso não tem legal hold");
        }

        if (mode is null && until is null)
        {
            return (null, null);
        }

        return mode is "compliance" or "governance" && long.TryParse(until, NumberStyles.None, CultureInfo.InvariantCulture, out var millis)
            && DateTimeOffset.FromUnixTimeMilliseconds(millis) > now
            ? (mode, DateTimeOffset.FromUnixTimeMilliseconds(millis))
            : throw B2Refusal.BadRequest("illegal retention headers");
    }

    // O SHA-1 é obrigatório. Ele pode vir no fim do corpo, com 40 letras a mais no Content-Length.
    private static byte[] Checked(byte[] body, string? sha1)
    {
        if (string.Equals(sha1, "hex_digits_at_end", StringComparison.Ordinal) && body.Length >= 40)
        {
            sha1 = Encoding.ASCII.GetString(body[^40..]);
            body = body[..^40];
        }

        return string.Equals(sha1, B2Account.HexSha1(body), StringComparison.OrdinalIgnoreCase)
            ? body
            : throw B2Refusal.BadRequest(sha1 is null ? "Missing header: X-Bz-Content-Sha1" : "Sha1 did not match data received");
    }

    // Fora destes caracteres, tudo vem como %XX. O "+" é um espaço.
    private static string Decode(string value)
    {
        const string Safe = "._-/~!$'()*;=:@";
        for (var at = 0; at < value.Length; at++)
        {
            var isEscape = value[at] == '%' && at + 2 < value.Length && char.IsAsciiHexDigit(value[at + 1]) && char.IsAsciiHexDigit(value[at + 2]);
            if (!isEscape && value[at] != '+' && !char.IsAsciiLetterOrDigit(value[at]) && !Safe.Contains(value[at], StringComparison.Ordinal))
            {
                throw B2Refusal.BadRequest("Bad percent-encoding");
            }
        }

        return Uri.UnescapeDataString(value.Replace('+', ' '));
    }

    private Reply ListVersions(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "listFiles");
        var fields = B2Fields.Read(http.Request, body, ["bucketId"], ["startFileName", "startFileId", "maxFileCount", "prefix"]);
        var (startName, startId) = (fields.OptionalText("startFileName"), fields.OptionalText("startFileId"));
        if (startId is not null && startName is null)
        {
            throw B2Refusal.BadRequest("startFileName must also be provided");
        }

        var most = Math.Min(Count(fields, "maxFileCount"), PageSize);
        var versions = Listed(key, fields).Where(version => startName is null || string.CompareOrdinal(version.Name, startName) >= 0).ToList();
        if (startId is not null)
        {
            var start = versions.FindIndex(version => string.Equals(version.Id, startId, StringComparison.Ordinal));
            versions = start < 0 ? throw new B2Refusal(400, "invalid_file_id", "Invalid startFileId") : versions[start..];
        }

        var next = versions.Skip(most).FirstOrDefault();
        return Json(new JsonObject { ["files"] = List(versions.Take(most).Select(version => Describe(version, key))), ["nextFileId"] = next?.Id, ["nextFileName"] = next?.Name });
    }

    // Só a versão mais nova de cada nome, e nada do que está escondido.
    private Reply ListNames(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "listFiles");
        var fields = B2Fields.Read(http.Request, body, ["bucketId"], ["startFileName", "maxFileCount", "prefix"]);
        var start = fields.OptionalText("startFileName") ?? "";
        var most = Math.Min(Count(fields, "maxFileCount"), PageSize);
        var files = Listed(key, fields).GroupBy(version => version.Name, StringComparer.Ordinal).Select(versions => versions.First())
            .Where(version => !version.IsHideMarker && string.CompareOrdinal(version.Name, start) >= 0).ToList();
        return Json(new JsonObject { ["files"] = List(files.Take(most).Select(version => Describe(version, key))), ["nextFileName"] = files.Skip(most).FirstOrDefault()?.Name });
    }

    private IEnumerable<B2Version> Listed(B2Key key, B2Fields fields)
    {
        var bucket = _account.Bucket(fields.Text("bucketId"));
        Reaches(key, bucket.Id);
        var prefix = fields.OptionalText("prefix") ?? "";
        ReachesName(key, prefix);
        return _account.Versions.Where(version => string.Equals(version.BucketId, bucket.Id, StringComparison.Ordinal) && version.Name.StartsWith(prefix, StringComparison.Ordinal));
    }

    private Reply Download(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "readFiles");
        var version = _account.Find(B2Fields.Read(http.Request, body, ["fileId"], []).Text("fileId"));
        Reaches(key, version.BucketId);
        ReachesName(key, version.Name);
        if (version.IsHideMarker)
        {
            throw new B2Refusal(404, "not_found", "File is not in B2 Cloud Storage.");
        }

        var headers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["X-Bz-Content-Sha1"] = version.Sha1,
            ["X-Bz-File-Id"] = version.Id,
            ["X-Bz-File-Name"] = WebUtility.UrlEncode(version.Name).Replace("%2F", "/", StringComparison.Ordinal),
            ["X-Bz-Upload-Timestamp"] = version.UploadedAt.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture),
        };
        if (version.LockMode is not null && key.Can("readFileRetentions"))
        {
            headers["X-Bz-File-Retention-Mode"] = version.LockMode;
            headers["X-Bz-File-Retention-Retain-Until-Timestamp"] = version.LockedUntil!.Value.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        }

        foreach (var (name, value) in version.Info)
        {
            headers[$"X-Bz-Info-{name}"] = WebUtility.UrlEncode(value);
        }

        return new Reply(version.ContentType, OnTheWay?.Invoke(version.Content) ?? version.Content, headers, true);
    }

    private Reply Hide(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "writeFiles");
        var fields = B2Fields.Read(http.Request, body, ["bucketId", "fileName"], []);
        Reaches(key, fields.Text("bucketId"));
        ReachesName(key, fields.Text("fileName"));
        return Json(Describe(_account.Hide(fields.Text("bucketId"), fields.Text("fileName"), UploadTime ?? TimeProvider.System.GetUtcNow()), key));
    }

    private Reply DeleteVersion(HttpContext http, byte[] body)
    {
        var key = Allowed(http, "deleteFiles");
        var fields = B2Fields.Read(http.Request, body, ["fileName", "fileId"], ["bypassGovernance"]);
        var bypass = fields.Flag("bypassGovernance") ?? false;
        Requires(key, "bypassGovernance", bypass);
        ReachesFile(key, fields.Text("fileId"));
        var version = _account.Delete(fields.Text("fileId"), fields.Text("fileName"), TimeProvider.System.GetUtcNow(), bypass);
        return Json(new JsonObject { ["fileId"] = version.Id, ["fileName"] = version.Name });
    }

    private Reply UpdateRetention(HttpContext http, byte[] body)
    {
        var key = KeyOf(http);
        if (!key.Can("writeFileRetentions"))
        {
            throw new B2Refusal(403, "access_denied", "writeFileRetentions is required");
        }

        var fields = B2Fields.Read(http.Request, body, ["fileName", "fileId", "fileRetention"], ["bypassGovernance"]);
        var bypass = fields.Flag("bypassGovernance") ?? false;
        Requires(key, "bypassGovernance", bypass);
        ReachesFile(key, fields.Text("fileId"));
        var retention = fields.Object("fileRetention")!;
        var until = retention["retainUntilTimestamp"] is JsonValue value && value.TryGetValue<long>(out var millis) ? DateTimeOffset.FromUnixTimeMilliseconds(millis) : (DateTimeOffset?)null;
        var version = _account.ChangeLock(
            fields.Text("fileId"), fields.Text("fileName"), B2Fields.TextOf(retention["mode"], "mode"), until, TimeProvider.System.GetUtcNow(), bypass);
        return Json(new JsonObject { ["fileId"] = version.Id, ["fileName"] = version.Name, ["fileRetention"] = DescribeLock(version, key) });
    }

    private void ReachesFile(B2Key key, string fileId)
    {
        if (_account.Versions.FirstOrDefault(version => string.Equals(version.Id, fileId, StringComparison.Ordinal)) is { } version)
        {
            Reaches(key, version.BucketId);
        }
    }

    private static int Count(B2Fields fields, string name) => fields.Number(name) switch
    {
        null or 0 => 100,
        < 0 or > 10_000 => throw new B2Refusal(400, "out_of_range", $"{name} is out of range"),
        { } count => Math.Min(count, MostNamesPerCall),
    };

    private JsonObject Describe(B2Version version, B2Key key)
    {
        var file = new JsonObject
        {
            ["accountId"] = _account.Id,
            ["action"] = version.IsHideMarker ? "hide" : "upload",
            ["bucketId"] = version.BucketId,
            ["contentLength"] = version.Content.Length,
            ["contentMd5"] = null,
            ["contentSha1"] = version.IsHideMarker ? null : version.Sha1,
            ["contentType"] = version.ContentType,
            ["fileId"] = version.Id,
            ["fileInfo"] = new JsonObject(version.Info.Select(pair => KeyValuePair.Create(pair.Key, (JsonNode?)pair.Value))),
            ["fileName"] = version.Name,
        };
        if (!version.IsHideMarker)
        {
            file["fileRetention"] = DescribeLock(version, key);
            file["legalHold"] = new JsonObject { ["isClientAuthorizedToRead"] = key.Can("readFileLegalHolds"), ["value"] = null };
            file["serverSideEncryption"] = new JsonObject { ["algorithm"] = "AES256", ["mode"] = "SSE-B2" };
        }

        file["uploadTimestamp"] = version.UploadedAt.ToUnixTimeMilliseconds();
        return file;
    }

    private static JsonObject DescribeLock(B2Version version, B2Key key) => Readable(
        key, "readFileRetentions", new JsonObject { ["mode"] = version.LockMode, ["retainUntilTimestamp"] = version.LockedUntil?.ToUnixTimeMilliseconds() });

    private static JsonArray List(IEnumerable<JsonObject> items) => [.. items];

    private static JsonArray Texts(IEnumerable<string> items) => [.. items.Select(item => (JsonNode)item)];

    // Como os de verdade, termina em "=" e pode ter "-" e "_".
    private static string NewTokenEnd() => $"{RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789-_", 27)}=";

    private sealed class AccountToken(B2Key key)
    {
        public B2Key Key => key;

        public bool HasExpired { get; set; }
    }

    private sealed class UploadTarget(B2Key key, string bucketId, string path)
    {
        public B2Key Key => key;

        public string BucketId => bucketId;

        public string Path => path;

        public bool HasExpired { get; set; }
    }

    private sealed class Failure(string operation, B2Refusal refusal)
    {
        public string Operation => operation;

        public B2Refusal Refusal => refusal;

        public int Left { get; set; }
    }

    private sealed record Reply(string ContentType, byte[] Body, IReadOnlyDictionary<string, string> Headers, bool IsFile);
}
