using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// O que uma conta do B2 guarda, com as regras dela: nomes, poderes de cada chave, versões, trava e limpeza. Não sabe de HTTP. As páginas
/// de onde saem as regras estão em <see cref="FakeBackblaze"/>.
/// </summary>
internal sealed partial class B2Account
{
    private const int MostBuckets = 100;
    private const int MostRules = 100;
    private const int LongestRetention = 3000;

    private static readonly string[] OnlyForWholeAccount = ["listKeys", "writeKeys", "deleteKeys"];

    private static readonly string[] AllCapabilities =
    [
        .. OnlyForWholeAccount, "listAllBucketNames", "listBuckets", "readBuckets", "writeBuckets", "deleteBuckets", "readBucketRetentions",
        "writeBucketRetentions", "readBucketEncryption", "writeBucketEncryption", "readBucketReplications", "writeBucketReplications",
        "readBucketNotifications", "writeBucketNotifications", "readBucketLogging", "writeBucketLogging", "listFiles", "readFiles", "shareFiles",
        "writeFiles", "deleteFiles", "readFileLegalHolds", "writeFileLegalHolds", "readFileRetentions", "writeFileRetentions", "bypassGovernance",
    ];

    private readonly List<B2Key> _keys = [];
    private readonly List<B2Bucket> _buckets = [];
    private readonly List<B2Version> _versions = [];
    private int _next = RandomNumberGenerator.GetInt32(0x1000, 0x7fffffff);

    public B2Account()
    {
        Master = NewKey(Id, "Master Application Key", AllCapabilities, null, null);
        _keys.Add(Master);
    }

    public string Id { get; } = RandomNumberGenerator.GetHexString(12, lowercase: true);

    public B2Key Master { get; }

    public IReadOnlyList<B2Key> Keys => [.. _keys];

    public IReadOnlyList<B2Bucket> Buckets => [.. _buckets];

    /// <summary>Todas as versões, pelo nome e, no mesmo nome, da mais nova para a mais antiga.</summary>
    public IReadOnlyList<B2Version> Versions => [.. _versions.OrderBy(version => version.Name, StringComparer.Ordinal).ThenByDescending(version => version.UploadedAt).ThenByDescending(_versions.IndexOf)];

    public B2Bucket Bucket(string id) =>
        _buckets.Find(bucket => string.Equals(bucket.Id, id, StringComparison.Ordinal)) ?? throw new B2Refusal(400, "bad_bucket_id", $"invalid bucketId: {id}");

    public B2Bucket CreateBucket(string name, string type, string info, bool hasFileLock, IReadOnlyList<B2LifecycleRule> rules)
    {
        if (name.Length is < 6 or > 63 || !BucketName().IsMatch(name) || name.StartsWith("b2-", StringComparison.OrdinalIgnoreCase) || name.StartsWith('.')
            || name.EndsWith('.') || name.Contains("..", StringComparison.Ordinal) || (name.Count(each => each == '.') == 3 && IPAddress.TryParse(name, out _)))
        {
            throw B2Refusal.BadRequest("Invalid bucket name");
        }

        CheckType(type);
        CheckRules(rules);
        if (_buckets.Exists(bucket => string.Equals(bucket.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new B2Refusal(400, "duplicate_bucket_name", "Bucket name is already in use.");
        }

        if (_buckets.Count >= MostBuckets)
        {
            throw new B2Refusal(400, "too_many_buckets", "Account has the maximum number of buckets.");
        }

        var bucket = new B2Bucket(RandomNumberGenerator.GetHexString(24, lowercase: true), name, type) { HasFileLock = hasFileLock, Rules = rules, Info = info };
        _buckets.Add(bucket);
        return bucket;
    }

    /// <summary>Troca o que veio. Nulo deixa como está.</summary>
    public B2Bucket UpdateBucket(
        string id, string? type, string? info, bool? hasFileLock, (bool Sent, B2Retention? Value) retention, IReadOnlyList<B2LifecycleRule>? rules, int? ifRevisionIs)
    {
        var old = Bucket(id);
        if (ifRevisionIs is not null && ifRevisionIs != old.Revision)
        {
            throw new B2Refusal(409, "conflict", "ifRevisionIs does not match");
        }

        if (hasFileLock == false && old.HasFileLock)
        {
            throw new B2Refusal(400, "file_lock_conflict", "File Lock cannot be disabled once enabled.");
        }

        var locks = old.HasFileLock || hasFileLock == true;
        if (retention is { Sent: true, Value: var value })
        {
            CheckRetention(value, locks);
        }

        if (type is not null)
        {
            CheckType(type);
        }

        CheckRules(rules ?? []);
        var changed = old with
        {
            Type = type ?? old.Type,
            Info = info ?? old.Info,
            HasFileLock = locks,
            Retention = retention.Sent ? retention.Value : old.Retention,
            Rules = rules ?? old.Rules,
            Revision = old.Revision + 1,
        };
        _buckets[_buckets.IndexOf(old)] = changed;
        return changed;
    }

    public B2Key CreateKey(string name, IReadOnlyList<string> capabilities, IReadOnlyList<string>? buckets, string? prefix)
    {
        if (!KeyName().IsMatch(name))
        {
            throw B2Refusal.BadRequest("keyName may contain only letters, digits and hyphens, up to 100 characters");
        }

        if (capabilities.Count == 0 || capabilities.Any(each => !AllCapabilities.Contains(each, StringComparer.Ordinal)))
        {
            throw B2Refusal.BadRequest("unknown or missing capabilities");
        }

        // "not allowed for app keys that are restricted to a bucket"
        if (buckets is not null && (buckets.Count == 0 || capabilities.Any(each => OnlyForWholeAccount.Contains(each, StringComparer.Ordinal) || each is "writeBuckets" or "deleteBuckets")))
        {
            throw B2Refusal.BadRequest("capabilities not allowed for a key restricted to a bucket");
        }

        foreach (var bucket in buckets ?? [])
        {
            Bucket(bucket);
        }

        var key = NewKey($"005{RandomNumberGenerator.GetHexString(12, lowercase: true)}{Next():x10}", name, capabilities, buckets, prefix);
        _keys.Add(key);
        return key;
    }

    public B2Key DeleteKey(string id)
    {
        var key = _keys.Find(each => string.Equals(each.Id, id, StringComparison.Ordinal) && each != Master) ?? throw B2Refusal.BadRequest("key not found");
        _keys.Remove(key);
        return key;
    }

    /// <summary>Guarda uma versão nova. A trava é a do pedido ou, sem ela, a que o balde dá a todos.</summary>
    public B2Version Upload(
        string bucketId, string name, byte[] content, DateTimeOffset at, string contentType, IReadOnlyDictionary<string, string> info, string? lockMode, DateTimeOffset? lockedUntil)
    {
        var bucket = Bucket(bucketId);
        CheckFileName(name);
        if (lockMode is not null && !bucket.HasFileLock)
        {
            throw B2Refusal.BadRequest("Bucket is not File Lock enabled");
        }

        return Add(new B2Version(NewFileId(bucketId, at), bucketId, name, false, content, at)
        {
            ContentType = contentType,
            Sha1 = HexSha1(content),
            Info = info,
            LockMode = lockMode ?? bucket.Retention?.Mode,
            LockedUntil = lockedUntil ?? bucket.Retention?.Until(at),
        });
    }

    /// <summary>Esconde um arquivo. A trava não impede: as versões de antes continuam guardadas.</summary>
    public B2Version Hide(string bucketId, string name, DateTimeOffset at)
    {
        Bucket(bucketId);
        return _versions.Exists(version => IsOf(version, bucketId, name))
            ? Add(new B2Version(NewFileId(bucketId, at), bucketId, name, true, [], at) { ContentType = "application/x-bz-hide-marker" })
            : throw new B2Refusal(404, "not_found", "File is not in B2 Cloud Storage.");
    }

    public B2Version Find(string id) =>
        _versions.Find(version => string.Equals(version.Id, id, StringComparison.Ordinal)) ?? throw new B2Refusal(404, "not_found", "File is not in B2 Cloud Storage.");

    public B2Version Delete(string id, string name, DateTimeOffset now, bool bypassGovernance)
    {
        var version = _versions.Find(each => string.Equals(each.Id, id, StringComparison.Ordinal) && string.Equals(each.Name, name, StringComparison.Ordinal))
            ?? throw new B2Refusal(400, "file_not_present", "File not present");
        if (version.IsLockedAt(now) && !(bypassGovernance && string.Equals(version.LockMode, "governance", StringComparison.Ordinal)))
        {
            throw new B2Refusal(401, "access_denied", "The delete was refused because Object Lock is enabled on the file.");
        }

        _versions.Remove(version);
        return version;
    }

    public void Empty() => _versions.Clear();

    /// <summary>Muda a trava de um arquivo. Em <c>compliance</c>, ela só cresce, com qualquer chave.</summary>
    public B2Version ChangeLock(string id, string name, string? mode, DateTimeOffset? until, DateTimeOffset now, bool bypassGovernance)
    {
        var old = Find(id);
        if (!string.Equals(old.Name, name, StringComparison.Ordinal) || !Bucket(old.BucketId).HasFileLock || mode is null != until is null || mode is not (null or "compliance" or "governance"))
        {
            throw B2Refusal.BadRequest("illegal retention");
        }

        if (old.IsHideMarker)
        {
            throw new B2Refusal(405, "method_not_allowed", "The target file is a hide marker.");
        }

        var weaker = until is null || until < old.LockedUntil || !string.Equals(mode, old.LockMode, StringComparison.Ordinal);
        if (old.IsLockedAt(now) && weaker && !(bypassGovernance && string.Equals(old.LockMode, "governance", StringComparison.Ordinal)))
        {
            throw new B2Refusal(403, "access_denied", "Retention can only be extended.");
        }

        var changed = old with { LockMode = mode, LockedUntil = until };
        _versions[_versions.IndexOf(old)] = changed;
        return changed;
    }

    /// <summary>
    /// A passada diária das regras de limpeza, como se fosse este instante. "A rule takes effect at the first daily run after the full
    /// number of days has elapsed"; entre regras que valem para o mesmo arquivo, vence o menor número; o que está travado não é apagado;
    /// e a marca de esconder some quando não resta nada atrás dela.
    /// </summary>
    public void RunLifecycle(DateTimeOffset at)
    {
        foreach (var file in Versions.GroupBy(version => (version.BucketId, version.Name)).ToList())
        {
            var rules = Bucket(file.Key.BucketId).Rules.Where(rule => file.Key.Name.StartsWith(rule.Prefix, StringComparison.Ordinal)).ToList();
            if (rules.Count == 0)
            {
                continue;
            }

            var versions = file.ToList();
            if (rules.Min(rule => rule.HideAfter) is { } hideAfter && !versions[0].IsHideMarker && at - versions[0].UploadedAt >= TimeSpan.FromDays(hideAfter))
            {
                versions.Insert(0, Hide(file.Key.BucketId, file.Key.Name, at));
            }

            if (rules.Min(rule => rule.DeleteAfter) is { } deleteAfter)
            {
                // Uma versão está escondida desde que chegou a seguinte
                var hidden = versions.Zip(versions.Skip(1), (newer, older) => (Since: newer.UploadedAt, Version: older)).Where(each => !each.Version.IsHideMarker).ToList();
                foreach (var (_, version) in hidden.Where(each => at - each.Since >= TimeSpan.FromDays(deleteAfter) && !each.Version.IsLockedAt(at)))
                {
                    versions.Remove(version);
                    _versions.Remove(version);
                }
            }

            while (versions is [.., { IsHideMarker: true } oldest])
            {
                versions.Remove(oldest);
                _versions.Remove(oldest);
            }
        }
    }

    public static string HexSha1(byte[] content) =>
#pragma warning disable CA5350 // É o que a API do B2 usa para conferir o envio; não protege nada
        Convert.ToHexStringLower(SHA1.HashData(content));
#pragma warning restore CA5350

    private static bool IsOf(B2Version version, string bucketId, string name) =>
        string.Equals(version.BucketId, bucketId, StringComparison.Ordinal) && string.Equals(version.Name, name, StringComparison.Ordinal);

    // O segredo de verdade tem letras, números, "/" e "+": quem o puser sem cuidado num endereço ou numa configuração erra.
    private static B2Key NewKey(string id, string name, IReadOnlyList<string> capabilities, IReadOnlyList<string>? buckets, string? prefix) =>
        new(id, $"K005{RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789", 12)}/+{RandomNumberGenerator.GetHexString(13)}", name, capabilities, buckets, prefix);

    private static void CheckType(string type)
    {
        if (type is not ("allPrivate" or "allPublic"))
        {
            throw B2Refusal.BadRequest($"illegal bucketType: {type}");
        }
    }

    private static void CheckRules(IReadOnlyList<B2LifecycleRule> rules)
    {
        if (rules.Count > MostRules || rules.Any(rule => rule is { HideAfter: null, DeleteAfter: null } or { HideAfter: < 1 } or { DeleteAfter: < 1 }))
        {
            throw B2Refusal.BadRequest("illegal lifecycle rule: a positive number of days is required");
        }
    }

    private static void CheckRetention(B2Retention? retention, bool locks)
    {
        if (!locks)
        {
            throw B2Refusal.BadRequest("defaultRetention needs a File Lock enabled bucket");
        }

        if (retention is not null && (retention.Mode is not ("compliance" or "governance") || retention.Unit is not ("days" or "years") || retention.Duration is < 1 or > LongestRetention))
        {
            throw B2Refusal.BadRequest("illegal defaultRetention");
        }
    }

    // Nome com "../" ou "/" no começo passa: a página só proíbe os caracteres de controle e o tamanho.
    private static void CheckFileName(string name)
    {
        if (Encoding.UTF8.GetByteCount(name) is < 1 or > 1024 || name.Any(each => each < ' ' || each == '\u007f'))
        {
            throw B2Refusal.BadRequest("illegal file name");
        }
    }

    private B2Version Add(B2Version version)
    {
        _versions.Add(version);
        return version;
    }

    private string NewFileId(string bucketId, DateTimeOffset at) => string.Create(
        CultureInfo.InvariantCulture, $"4_z{bucketId}_f{Next():x16}_d{at.UtcDateTime:yyyyMMdd}_m{at.UtcDateTime:HHmmss}_c005_v0001404_t0012_u{at.ToUnixTimeMilliseconds():d17}");

    private int Next() => ++_next;

    [GeneratedRegex("^[A-Za-z0-9.-]+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BucketName();

    [GeneratedRegex("^[A-Za-z0-9-]{1,100}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KeyName();
}
