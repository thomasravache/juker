namespace Juker.Infrastructure.Security;

/// <summary>O <see cref="IAttemptLimiter"/> do host, com janela deslizante no relógio do <see cref="TimeProvider"/>.</summary>
public sealed class AttemptLimiter : IAttemptLimiter
{
    private const int MaxKeysPerRule = 10_000;

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, RuleKeys> _rules = new(StringComparer.Ordinal);

    public AttemptLimiter(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
    }

    public bool TryReserve(AttemptRule rule, string key)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(key);

        lock (_lock)
        {
            if (!_rules.TryGetValue(rule.Name, out var keys))
            {
                keys = new RuleKeys();
                _rules[rule.Name] = keys;
            }

            var now = _time.GetUtcNow();
            var reservations = keys.Find(key);
            reservations?.RemoveAll(reservedAt => reservedAt + rule.Window <= now);
            if ((reservations?.Count ?? 0) >= rule.Limit)
            {
                return false;
            }

            keys.Touch(key).Add(now);
            return true;
        }
    }

    public void Release(AttemptRule rule, string key)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(key);

        lock (_lock)
        {
            if (_rules.GetValueOrDefault(rule.Name)?.Find(key) is { Count: > 0 } reservations)
            {
                reservations.RemoveAt(reservations.Count - 1);
            }
        }
    }

    /// <summary>
    /// As reservas de cada chave de uma regra, na ordem de chegada. A lista ligada guarda quem reservou há mais tempo na
    /// frente: achar a chave que sai custa o mesmo com uma ou com 10.000.
    /// </summary>
    private sealed class RuleKeys
    {
        private readonly Dictionary<string, LinkedListNode<(string Key, List<DateTimeOffset> Reservations)>> _nodes = new(StringComparer.Ordinal);
        private readonly LinkedList<(string Key, List<DateTimeOffset> Reservations)> _oldestFirst = new();

        public List<DateTimeOffset>? Find(string key) => _nodes.TryGetValue(key, out var node) ? node.Value.Reservations : null;

        /// <summary>Põe a chave como a que reservou por último e, se ela é nova e não cabe, tira a mais antiga.</summary>
        public List<DateTimeOffset> Touch(string key)
        {
            if (_nodes.TryGetValue(key, out var node))
            {
                _oldestFirst.Remove(node);
                _oldestFirst.AddLast(node);
                return node.Value.Reservations;
            }

            if (_nodes.Count == MaxKeysPerRule && _oldestFirst.First is { } oldest)
            {
                _oldestFirst.Remove(oldest);
                _nodes.Remove(oldest.Value.Key);
            }

            node = _oldestFirst.AddLast((key, []));
            _nodes[key] = node;
            return node.Value.Reservations;
        }
    }
}
