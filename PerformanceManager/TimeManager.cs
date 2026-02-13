namespace PerformanceManager;

public class TimeManager
{
    private TimeSpan _limit;
    private TimeSpan _cumulativeTime;
    private HashSet<string> _distractionKeywords;
    private readonly object _lock = new();

    public TimeManager(TimeSpan limit, IEnumerable<string> distractionKeywords)
    {
        _limit = limit;
        _distractionKeywords = new HashSet<string>(distractionKeywords, StringComparer.OrdinalIgnoreCase);
        _cumulativeTime = TimeSpan.Zero;
    }

    public void UpdateSettings(TimeSpan limit, IEnumerable<string> distractionKeywords)
    {
        lock (_lock)
        {
            _limit = limit;
            _distractionKeywords = new HashSet<string>(distractionKeywords, StringComparer.OrdinalIgnoreCase);
        }
    }

    public bool IsDistraction(string title, string url)
    {
        lock (_lock)
        {
            // Check Title
            foreach (var keyword in _distractionKeywords)
            {
                if (title.Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
            }

            // Check URL
            if (!string.IsNullOrEmpty(url))
            {
                foreach (var keyword in _distractionKeywords)
                {
                    if (url.Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }

            return false;
        }
    }

    public void AddTime(TimeSpan time)
    {
        lock (_lock)
        {
            _cumulativeTime += time;
        }
    }

    public bool IsLimitExceeded()
    {
        lock (_lock)
        {
            return _cumulativeTime >= _limit;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _cumulativeTime = TimeSpan.Zero;
        }
    }

    public string GetStatus()
    {
        lock (_lock)
        {
            return $"Distraction Time: {_cumulativeTime:mm\\:ss} / {_limit:mm\\:ss}";
        }
    }
}
