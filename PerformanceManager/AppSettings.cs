namespace PerformanceManager;

public class AppSettings
{
    public List<string> DistractionKeywords { get; set; } = new() { "reddit.com", "news.com.au" };
    public int TimeLimitSeconds { get; set; } = 300;
    public bool EnableLogging { get; set; } = false;
    public bool AllowPause { get; set; } = false;
}
